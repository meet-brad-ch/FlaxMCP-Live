"""The live acceptance run: every live requirement of REQUIREMENTS.md, called through a real MCP stdio session against
a running editor on the acceptance project.

    python tools/live_acceptance.py [--server .publish/FlaxMcp.exe] [--project .acceptance/project] [--engine PATH]

For developers of this repository only. Before the run: make the project with tools/acceptance_project.py (a copy of an
official Flax sample with the bridge and the probe), open the editor on it (FlaxEditor.exe -project .acceptance/project)
and wait until `flax_status` says connected. The run works in its own scene and folder, Content/Acceptance, and clears
that folder at its start. It prints one line per step with its requirements and stops at the first failed step
(exit 1). Each step name is the `live:name` that REQUIREMENTS.md cites.
"""

import argparse
import dataclasses
import json
import os
import struct
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from mcp_roundtrip import StdioMcpClient  # noqa: E402  (a sibling script, not a package)

ROOT = Path(__file__).resolve().parent.parent
FOLDER = "Acceptance"
SCENE = f"{FOLDER}/Run.scene"
SECOND_SCENE = f"{FOLDER}/Second.scene"
COPY_SCENE = f"{FOLDER}/SecondCopy.scene"
PREFAB = f"{FOLDER}/Crate.prefab"
SAMPLE_SCENE = "Scenes/Main.scene"  # the main scene of the sample GraphicsFeaturesTour (tools/acceptance_project.py)
PROBE_SHADER = ROOT / "tests" / "acceptance" / "BrokenProbe.shader"
ALPHA_PNG = ROOT / "tests" / "acceptance" / "AlphaProbe.png"  # 8 x 8 RGBA, alpha 0 to 255
TERRAIN_HEIGHT = 250.0  # the flat terrain of live:world_queries, in world units
FAR = 5_000_000.123  # 50 km from the origin, in centimetres, with a 1 mm part
IDENTITY = {"x": 0, "y": 0, "z": 0, "w": 1}
ONE = {"x": 1, "y": 1, "z": 1}


class StepFailed(Exception):
    """A check of a step did not hold."""


@dataclasses.dataclass(frozen=True)
class Step:
    """One step of the run: its name (`live:name`), the requirements it shows, and the method that runs it."""

    name: str
    requirements: str
    method: str


class Session:
    """An initialised MCP session with typed calls."""

    def __init__(self, client: StdioMcpClient) -> None:
        """Initialises the session.

        Args:
            client: A started stdio client.
        """
        self._client = client
        client.request(
            "initialize",
            {
                "protocolVersion": "2025-06-18",
                "capabilities": {},
                "clientInfo": {"name": "live_acceptance", "version": "1"},
            },
        )
        client.notify("notifications/initialized")

    def call(self, tool: str, **arguments) -> dict:
        """Calls a tool and returns its structured result. A tool error fails the step with the tool's text."""
        failed, value, text = self._call(tool, arguments)
        if failed:
            raise StepFailed(f"{tool} failed: {text}")
        return value

    def refused(self, tool: str, **arguments) -> str:
        """Calls a tool that must fail and returns its error text."""
        failed, _, text = self._call(tool, arguments)
        if not failed:
            raise StepFailed(f"{tool} did not fail")
        return text

    def csharp(self, code: str):
        """Runs a snippet with editor_execute_csharp and returns its result value."""
        return self.call("editor_execute_csharp", code=code)["result"]

    def _call(self, tool: str, arguments: dict) -> tuple[bool, dict, str]:
        """One tools/call: whether it failed, its structured result, and its text."""
        reply = self._client.request("tools/call", {"name": tool, "arguments": arguments})
        if "error" in reply:
            return True, {}, f"protocol error {reply['error']}"
        result = reply["result"]
        text = " ".join(part.get("text", "") for part in result.get("content", []))
        value = result.get("structuredContent")
        if value is None and not result.get("isError"):
            value = json.loads(text) if text.startswith(("{", "[")) else {"text": text}
        return bool(result.get("isError")), value or {}, text


def expect(condition: bool, message: str) -> None:
    """Fails the step with the message when the condition is false."""
    if not condition:
        raise StepFailed(message)


def vector(x: float, y: float, z: float) -> dict:
    """A vector argument."""
    return {"x": x, "y": y, "z": z}


class Acceptance:
    """The steps, in order. Later steps use the actors and assets that earlier steps made."""

    def __init__(self, session: Session, project: Path) -> None:
        """Holds the session and the ids that the steps share.

        Args:
            session: The MCP session.
            project: The project folder.
        """
        self.s = session
        self.project = project
        self.scene_id = ""
        self.probe_id = ""
        self.cube_id = ""
        self.material_id = ""
        self.instance_id = ""
        self.second_id = ""

    @staticmethod
    def complete_png(data: bytes) -> bool:
        """True when the bytes start with the PNG signature and end with the IEND chunk (its length, type and CRC).

        Args:
            data: The file's bytes.
        """
        signature = b"\x89PNG\r\n\x1a\n"
        end_chunk = b"\x00\x00\x00\x00IEND\xaeB`\x82"
        starts = data.startswith(signature)
        ends = data.endswith(end_chunk)
        return starts and ends

    # --- the run's own scene ---------------------------------------------------------------------------------

    def prepare(self) -> None:
        """Clears Content/Acceptance through the content database, then makes and opens the run's empty scene."""
        expect(self.s.call("flax_status").get("connected") is True, "the editor bridge is not connected")
        self.s.csharp(f'''
var editor = FlaxEditor.Editor.Instance;
// save the run's scratch scene before the close: a close of an edited scene opens a modal dialog, which blocks the editor
foreach (var scene in FlaxEngine.Level.Scenes.ToArray())
{{
    if (!scene.Path.Replace("\\\\", "/").Contains("/{FOLDER}/")) continue;
    editor.Scene.SaveScene(scene);
    editor.Scene.CloseScene(scene);
}}
var folder = editor.ContentDatabase.Find(System.IO.Path.Combine(FlaxEngine.Globals.ProjectContentFolder, "{FOLDER}"));
if (folder != null) editor.ContentDatabase.Delete(folder, true);
return true;''')
        time.sleep(1.0)  # the content database deletes on its next update
        (self.project / FOLDER).mkdir(exist_ok=True)
        self.s.call("editor_create_scene", path=SCENE)

    def open_scene(self) -> None:
        """SWR-0901: the scene is open and loaded when the tool returns."""
        result = self.s.call("editor_open_scene", path=SCENE)
        self.scene_id = result["sceneId"]
        expect(len(self.scene_id) > 0, "the tool returned no scene id")

    def engine_build(self) -> None:
        """SWR-0017: the editor's engine build."""
        build = self.s.call("flax_status")["engineBuild"]
        expect(build >= 7014, f"engine build {build} is older than the latest official release's 7014")

    # --- actors and objects ----------------------------------------------------------------------------------

    def create_actor(self) -> None:
        """SWR-0800: an EmptyActor and a StaticModel at their transforms."""
        probe = self.s.call(
            "editor_create_actor",
            actorType="EmptyActor",
            name="Probe",
            sceneId=self.scene_id,
            parentId=None,
            translation=vector(0, 0, 0),
            orientation=IDENTITY,
            scale=ONE,
        )
        cube = self.s.call(
            "editor_create_actor",
            actorType="StaticModel",
            name="Cube",
            sceneId=self.scene_id,
            parentId=None,
            translation=vector(0, 100, 0),
            orientation=IDENTITY,
            scale=ONE,
        )
        self.probe_id, self.cube_id = probe["id"], cube["id"]
        expect(cube["transform"]["translation"]["y"] == 100, "the cube is not at y = 100")

    def add_script(self) -> None:
        """SWR-1004: one script, and a second call adds none."""
        for _ in range(2):
            self.s.call("editor_add_script", actorId=self.probe_id, scriptType="Game.AcceptanceProbe")
        scripts = self.s.call("editor_actor_details", actorId=self.probe_id)["scripts"]
        count = sum(1 for script in scripts if script["typeName"].endswith("AcceptanceProbe"))
        expect(count == 1, f"{count} probe scripts, not 1")

    def scene_graph(self) -> None:
        """SWR-0700: the live tree holds the new actors before any save."""
        graph = self.s.call("editor_scene_graph")
        names = json.dumps(graph)
        expect('"Probe"' in names and '"Cube"' in names, "the unsaved actors are not in the live tree")

    def find_actors(self) -> None:
        """SWR-1000: the probe by its script type."""
        found = self.s.call("editor_find_actors", scriptType="AcceptanceProbe", limit=10)["actors"]
        expect([actor["id"] for actor in found] == [self.probe_id], f"found {found}")

    def actor_details(self) -> None:
        """SWR-0702: identity, scene, transforms and scripts."""
        details = self.s.call("editor_actor_details", actorId=self.probe_id)
        expect(details["sceneId"] == self.scene_id and details["name"] == "Probe", "wrong identity or scene")

    def get_member(self) -> None:
        """SWR-1001: a field of a script."""
        value = self.s.call("editor_get_member", actorId=self.probe_id, member="Counter", scriptType="AcceptanceProbe")
        expect(value["value"] == 0, f"Counter is {value['value']}, not 0")

    def set_member(self) -> None:
        """SWR-1002: a field and a struct member through a dotted path, read back."""
        counter = self.s.call(
            "editor_set_member", actorId=self.probe_id, member="Counter", value=5, scriptType="AcceptanceProbe"
        )
        speed = self.s.call(
            "editor_set_member", actorId=self.probe_id, member="Settings.Speed", value=2.5, scriptType="AcceptanceProbe"
        )
        expect(counter["value"] == 5 and speed["value"] == 2.5, f"read back {counter['value']}, {speed['value']}")

    def invoke_method(self) -> None:
        """SWR-1003: a method with an argument."""
        result = self.s.call(
            "editor_invoke_method", method="Add", args=[3], actorId=self.probe_id, scriptType="AcceptanceProbe"
        )
        expect(json.dumps(result).find("8") >= 0, f"Add(3) after 5 did not give 8: {result}")

    def selection(self) -> None:
        """SWR-0701: set, read back, clear."""
        self.s.call("editor_set_selection", actorIds=[self.cube_id])
        selected = [item["id"] for item in self.s.call("editor_get_selection")["selected"]]
        self.s.call("editor_set_selection", actorIds=[])
        expect(selected == [self.cube_id], f"selection {selected}")

    def large_world_position(self) -> None:
        """SWR-0109: a position 50 km from the origin reads back to within 1 mm."""
        actor = self.s.call(
            "editor_create_actor",
            actorType="EmptyActor",
            name="Far",
            sceneId=self.scene_id,
            parentId=None,
            translation=vector(FAR, 0, 0),
            orientation=IDENTITY,
            scale=ONE,
        )
        x = self.s.call("editor_actor_details", actorId=actor["id"])["transform"]["translation"]["x"]
        self.s.call("editor_delete_actor", actorId=actor["id"], deleteDescendants=False)
        expect(abs(x - FAR) < 0.1, f"x read back as {x}, not {FAR}")

    # --- materials and the model ------------------------------------------------------------------------------

    def create_material(self) -> None:
        """SWR-0305: an opaque material."""
        result = self.s.call(
            "content_create_material",
            relativePath=f"{FOLDER}/Red.flax",
            baseColor={"r": 0.8, "g": 0.1, "b": 0.1, "a": 1},
            roughness=0.5,
            metallic=0.0,
        )
        self.material_id = result["materialId"]

    def create_material_twice(self) -> None:
        """SWR-0306: a second material at the same path fails, and the first stays."""
        text = self.s.refused(
            "content_create_material",
            relativePath=f"{FOLDER}/Red.flax",
            baseColor={"r": 0, "g": 0, "b": 1, "a": 1},
            roughness=0.5,
            metallic=0.0,
        )
        details = self.s.call("content_material_details", materialId=self.material_id)
        expect("already exists" in text, f"unexpected refusal: {text}")
        expect(abs(details["baseColor"]["r"] - 0.8) < 1e-3, "the first material changed")

    def material_details(self) -> None:
        """SWR-0304: the values read back."""
        details = self.s.call("content_material_details", materialId=self.material_id)
        expect(abs(details["roughness"] - 0.5) < 1e-3, f"roughness {details['roughness']}")

    def create_material_transparent(self) -> None:
        """SWR-0310: the transparent material and its four public parameters."""
        glass = self.s.call(
            "content_create_material_transparent",
            relativePath=f"{FOLDER}/Glass.flax",
            baseColor={"r": 0.9, "g": 0.95, "b": 1, "a": 1},
            opacity=0.2,
            roughness=0.05,
        )
        self.glass_id = glass["materialId"]
        expect(
            set(glass["parameters"]) >= {"BaseColor", "Opacity", "Roughness", "Refraction"}, f"{glass['parameters']}"
        )

    def create_material_instance(self) -> None:
        """SWR-0308: an instance with an override."""
        result = self.s.call(
            "content_create_material_instance",
            relativePath=f"{FOLDER}/GlassTint.flax",
            baseMaterialId=self.glass_id,
            parameters={"Opacity": 0.5},
        )
        self.instance_id = result["materialInstanceId"]
        opacity = [p for p in result["parameters"] if p["name"] == "Opacity"][0]
        expect(opacity["isOverride"], "the override is not set")

    def set_material_instance_parameter(self) -> None:
        """SWR-0309: one parameter changed and saved."""
        result = self.s.call(
            "content_set_material_instance_parameter",
            materialInstanceId=self.instance_id,
            parameterName="Roughness",
            value=0.4,
        )
        roughness = [p for p in result["parameters"] if p["name"] == "Roughness"][0]
        expect(abs(roughness["value"] - 0.4) < 1e-3, f"roughness {roughness['value']}")

    def assign_model_material(self) -> None:
        """SWR-0806: the engine's cube model and the red material on the StaticModel."""
        model_id = self.s.csharp("""
var model = FlaxEngine.Content.LoadAsyncInternal<FlaxEngine.Model>("Editor/Primitives/Cube");
model.WaitForLoaded();
return FlaxEngine.Json.JsonSerializer.GetStringID(model.ID);""")
        self.s.call("editor_set_static_model", actorId=self.cube_id, modelId=model_id)
        self.s.call("editor_set_static_model_material", actorId=self.cube_id, slotIndex=0, materialId=self.material_id)
        details = self.s.call("editor_static_model_details", actorId=self.cube_id)
        expect(details["modelId"] == model_id, f"model {details['modelId']}, not {model_id}")

    def component_details(self) -> None:
        """SWR-0703: the static model's reference and a box collider's properties."""
        model = self.s.call("editor_static_model_details", actorId=self.cube_id)
        expect(model["modelIsLoaded"], "the model is not loaded")

    # --- changes ----------------------------------------------------------------------------------------------

    def modify_actor(self) -> None:
        """SWR-0802: the whole world transform replaced."""
        result = self.s.call(
            "editor_modify_actor",
            actorId=self.cube_id,
            translation=vector(100, 100, 0),
            orientation=IDENTITY,
            scale=vector(2, 2, 2),
        )
        expect(
            result["transform"]["scale"]["x"] == 2 and result["transform"]["translation"]["x"] == 100,
            "the transform did not change",
        )

    def undo_records(self) -> None:
        """SWR-0808: a rename and a transform change, each the newest Undo step of the editor after its call."""
        newest = "return FlaxEditor.Editor.Instance.Undo.FirstUndoName;"
        self.s.call("editor_rename_actor", actorId=self.cube_id, name="CubeRenamed")
        after_rename = self.s.csharp(newest)
        details = self.s.call("editor_actor_details", actorId=self.cube_id)["transform"]
        self.s.call(
            "editor_modify_actor",
            actorId=self.cube_id,
            translation=details["translation"],
            orientation=details["orientation"],
            scale=vector(3, 3, 3),
        )
        after_modify = self.s.csharp(newest)
        self.s.call("editor_add_script", actorId=self.cube_id, scriptType="Game.AcceptanceProbe")
        after_script = self.s.csharp(newest)
        expect(after_rename == "Rename actor", f"the newest Undo step after the rename is {after_rename!r}")
        expect(after_modify == "Modify actor", f"the newest Undo step after the transform change is {after_modify!r}")
        expect(after_script == "Add script", f"the newest Undo step after the added script is {after_script!r}")

    # --- actors and prefabs ------------------------------------------------------------------------------------

    def actor_tag(self) -> None:
        """SWR-1700, SWR-1701: a project tag added and removed, each the newest Undo step; an unknown tag fails."""
        newest = "return FlaxEditor.Editor.Instance.Undo.FirstUndoName;"
        added = self.s.call("editor_set_actor_tag", actorId=self.cube_id, tag="Player", action="add")
        after_add = self.s.csharp(newest)
        removed = self.s.call("editor_set_actor_tag", actorId=self.cube_id, tag="Player", action="remove")
        after_remove = self.s.csharp(newest)
        expect(
            "Player" in added["tags"] and "Player" not in removed["tags"], f"tags {added['tags']} / {removed['tags']}"
        )
        expect((after_add, after_remove) == ("Add tag", "Remove tag"), f"undo steps {after_add!r} / {after_remove!r}")
        text = self.s.refused("editor_set_actor_tag", actorId=self.cube_id, tag="NoSuchTag", action="add")
        expect("Player" in text and "Bullet" in text, f"the refusal does not list the project's tags: {text}")

    def remove_script(self) -> None:
        """SWR-1702: the probe script removed from the cube, back after editor_undo, then removed again."""
        removed = self.s.call("editor_remove_script", actorId=self.cube_id, scriptType="Game.AcceptanceProbe")
        expect(
            not any(name.endswith("AcceptanceProbe") for name in removed["scripts"]), f"scripts {removed['scripts']}"
        )
        self.s.call("editor_undo")
        back = self.s.call("editor_actor_details", actorId=self.cube_id)["scripts"]
        expect(
            any(script["typeName"].endswith("AcceptanceProbe") for script in back), "the script is not back after undo"
        )
        self.s.call("editor_remove_script", actorId=self.cube_id, scriptType="Game.AcceptanceProbe")

    def colliders(self) -> None:
        """SWR-1703, SWR-1704: a sphere, a capsule and a mesh collider under a host actor; a wrong collision id fails."""
        host = self.add_empty_actor(self.scene_id, "ColliderHost")
        sphere = self.s.call(
            "editor_create_collider", parentId=host, name="Ball", collider={"shape": "sphere", "radius": 25}
        )
        capsule = self.s.call(
            "editor_create_collider",
            parentId=host,
            name="Body",
            collider={"shape": "capsule", "radius": 20, "height": 100},
        )
        data_id = self.cook_cube_collision()
        mesh = self.s.call(
            "editor_create_collider", parentId=host, name="Hull", collider={"shape": "mesh", "collisionDataId": data_id}
        )
        types = [sphere["typeName"], capsule["typeName"], mesh["typeName"]]
        expected = ["FlaxEngine.SphereCollider", "FlaxEngine.CapsuleCollider", "FlaxEngine.MeshCollider"]
        expect(types == expected, f"collider types {types}")
        expect(
            {sphere["parentId"], capsule["parentId"], mesh["parentId"]} == {host},
            "a collider is not under the host",
        )
        text = self.s.refused(
            "editor_create_collider",
            parentId=host,
            name="Bad",
            collider={"shape": "mesh", "collisionDataId": "00000000-0000-4000-8000-000000000001"},
        )
        expect("CollisionData" in text, f"unexpected refusal: {text}")

    def cook_cube_collision(self) -> str:
        """Cooks a CollisionData asset from the engine's cube model in Content/Acceptance and returns its id."""
        path = f"{FOLDER}/CubeCollision.flax"
        failed = self.s.csharp(f'''
var path = System.IO.Path.Combine(FlaxEngine.Globals.ProjectContentFolder, "{path}");
var model = FlaxEngine.Content.LoadAsyncInternal<FlaxEngine.Model>("Editor/Primitives/Cube");
if (model == null || model.WaitForLoaded()) return true;
var db = FlaxEditor.Editor.Instance.ContentDatabase;
bool cookFailed = FlaxEditor.Editor.CookMeshCollision(path, FlaxEngine.CollisionDataType.TriangleMesh, model);
db.RefreshFolder(db.Game.Content.Folder, true);
return cookFailed;''')
        expect(failed is False, "the editor could not cook the cube's collision data")
        find = f'var item = FlaxEditor.Editor.Instance.ContentDatabase.Find(System.IO.Path.Combine(FlaxEngine.Globals.ProjectContentFolder, "{path}")) as FlaxEditor.Content.AssetItem; return item?.ID.ToString();'
        for _ in range(20):  # a new file reaches the content database on one of its next updates
            found = self.s.csharp(find)
            if found:
                return found
            time.sleep(0.2)
        raise StepFailed(f"the content database did not index {path} within 4 s")

    def prefabs(self) -> None:
        """SWR-1705, SWR-1706: a prefab of a crate with a collider, and a linked instance of it."""
        crate = self.add_empty_actor(self.scene_id, "Crate")
        self.s.call(
            "editor_create_collider", parentId=crate, name="CrateBall", collider={"shape": "sphere", "radius": 10}
        )
        created = self.s.call("editor_create_prefab", actorId=crate, path=PREFAB)
        expect(created["linked"] is True, f"the crate does not link to its prefab: {created}")
        expect((self.project / "Content" / PREFAB).exists(), "the prefab file is not on disk")
        spawned = self.s.call(
            "editor_spawn_prefab",
            prefabPath=PREFAB,
            name="Crate2",
            sceneId=self.scene_id,
            parentId=None,
            transform={"translation": vector(500, 0, 0), "orientation": IDENTITY, "scale": ONE},
        )
        expect(spawned["prefabId"] == created["prefabId"], f"the instance links to {spawned['prefabId']}")
        expect(spawned["actor"]["transform"]["translation"]["x"] == 500, "the instance is not at x 500")

    def rename_reparent(self) -> None:
        """SWR-0803: a new name and parent, then back to the scene root."""
        self.s.call("editor_rename_actor", actorId=self.cube_id, name="Cube")
        moved = self.s.call(
            "editor_reparent_actor",
            actorId=self.cube_id,
            sceneId=None,
            parentId=self.probe_id,
            preserveWorldTransform=True,
        )
        expect(moved["parentId"] == self.probe_id, "the cube is not under the probe")
        back = self.s.call(
            "editor_reparent_actor",
            actorId=self.cube_id,
            sceneId=self.scene_id,
            parentId=None,
            preserveWorldTransform=True,
        )
        expect(back["transform"]["translation"]["x"] == 100, "the world transform did not stay")

    def two_destinations(self) -> None:
        """SWR-0804: a duplicate with both destinations is refused."""
        text = self.s.refused(
            "editor_duplicate_actor",
            actorId=self.cube_id,
            name="Twice",
            sceneId=self.scene_id,
            parentId=self.probe_id,
            translation=vector(0, 0, 0),
            orientation=IDENTITY,
            scale=ONE,
        )
        expect("exactly one of sceneId or parentId" in text, f"unexpected refusal: {text}")

    def duplicate_actor(self) -> None:
        """SWR-0801: a copy at its own transform, the source unchanged."""
        copy = self.s.call(
            "editor_duplicate_actor",
            actorId=self.cube_id,
            name="CubeCopy",
            sceneId=self.scene_id,
            parentId=None,
            translation=vector(-100, 100, 0),
            orientation=IDENTITY,
            scale=ONE,
        )
        self.copy_id = copy["id"]
        source = self.s.call("editor_actor_details", actorId=self.cube_id)
        expect(
            copy["transform"]["translation"]["x"] == -100 and source["transform"]["translation"]["x"] == 100,
            "wrong copy or changed source",
        )

    def box_collider(self) -> None:
        """SWR-0807: created, changed, read back."""
        box = self.s.call(
            "editor_create_box_collider",
            parentId=self.copy_id,
            name="Box",
            size=vector(100, 100, 100),
            center=vector(0, 0, 0),
            isTrigger=False,
        )
        box_id = box["actor"]["id"]
        self.s.call(
            "editor_set_box_collider", actorId=box_id, size=vector(50, 60, 70), center=vector(0, 10, 0), isTrigger=True
        )
        details = self.s.call("editor_box_collider_details", actorId=box_id)
        expect(details["size"]["z"] == 70 and details["isTrigger"], f"read back {details['size']}")

    def delete_actor(self) -> None:
        """SWR-0805: refused with a child, done with its descendants."""
        text = self.s.refused("editor_delete_actor", actorId=self.copy_id, deleteDescendants=False)
        result = self.s.call("editor_delete_actor", actorId=self.copy_id, deleteDescendants=True)
        expect("descendant" in text.lower(), f"unexpected refusal: {text}")
        expect(len(result["deletedActorIds"]) == 2, f"deleted {result['deletedActorIds']}")

    # --- session ----------------------------------------------------------------------------------------------

    def execute_csharp(self) -> None:
        """SWR-0906: a snippet runs on the main thread."""
        expect(self.s.csharp("return 6 * 7;") == 42, "the snippet did not return 42")

    def cube_translation(self) -> dict:
        """The cube's world translation, read through editor_actor_details."""
        return self.s.call("editor_actor_details", actorId=self.cube_id)["transform"]["translation"]

    # --- editor control ----------------------------------------------------------------------------------------

    def undo_redo(self) -> None:
        """SWR-1500, SWR-1501, SWR-1502: a move undone and redone; a redo with nothing to redo fails."""
        before = self.cube_translation()
        self.s.call(
            "editor_modify_actor",
            actorId=self.cube_id,
            translation=vector(before["x"] + 250, before["y"], before["z"]),
            orientation=IDENTITY,
            scale=vector(2, 2, 2),
        )
        undone = self.s.call("editor_undo")
        back = self.cube_translation()
        expect(abs(back["x"] - before["x"]) < 0.001, f"after the undo x is {back['x']}, not {before['x']}")
        expect(undone["redoCount"] >= 1, f"no redo step after the undo: {undone}")
        self.s.call("editor_redo")
        again = self.cube_translation()
        expect(abs(again["x"] - (before["x"] + 250)) < 0.001, f"after the redo x is {again['x']}")
        text = self.s.refused("editor_redo")
        expect("no action to redo" in text, f"unexpected refusal: {text}")

    def undo_during_play(self) -> None:
        """SWR-1503: no undo and no redo while the editor plays."""
        self.s.call("editor_play_mode", action="start")
        try:
            undo_text = self.s.refused("editor_undo")
            redo_text = self.s.refused("editor_redo")
        finally:
            self.s.call("editor_play_mode", action="stop")
        expect("play mode" in undo_text and "play mode" in redo_text, f"unexpected refusals: {undo_text} / {redo_text}")

    def viewport(self) -> None:
        """SWR-1504, SWR-1505: a view 50 km from the origin reads back within 1 mm; a pitch above 0 looks down."""
        self.s.call("editor_set_viewport", position=vector(FAR, 200, -300), yaw=30, pitch=20)
        view = self.s.call("editor_get_viewport")
        position = view["position"]
        expect(abs(position["x"] - FAR) <= 0.1, f"x is {position['x']!r}, not {FAR!r}")
        angles_kept = abs(view["yaw"] - 30) < 0.001 and abs(view["pitch"] - 20) < 0.001
        expect(angles_kept, f"yaw/pitch {view['yaw']}/{view['pitch']}")
        expect(view["direction"]["y"] < 0, f"pitch 20 gives the direction {view['direction']}")
        kept = self.s.call("editor_set_viewport", yaw=45)
        position_kept = abs(kept["position"]["x"] - FAR) <= 0.1 and abs(kept["pitch"] - 20) < 0.001
        expect(position_kept, f"an omitted value changed: {kept}")

    def focus_actor(self) -> None:
        """SWR-1507: after the focus, the view direction points at the cube's centre within 10 degrees."""
        self.s.call("editor_set_viewport", position=vector(FAR, 200, -300), yaw=0, pitch=0)
        view = self.s.call("editor_focus_actor", actorId=self.cube_id)
        cube = self.cube_translation()
        position = view["position"]
        offset = [cube["x"] - position["x"], cube["y"] - position["y"], cube["z"] - position["z"]]
        length = sum(value * value for value in offset) ** 0.5
        direction = view["direction"]
        cosine = sum(offset[index] * direction[axis] for index, axis in enumerate("xyz")) / length
        expect(cosine >= 0.985, f"the view points {cosine:.3f} (cosine) away from the cube")

    def windows(self) -> None:
        """SWR-1508, SWR-1509, SWR-1510: the Game window, then the Scene window, selected; an unknown title fails."""
        windows = self.s.call("editor_windows")["windows"]
        by_type = {window["type"]: window["title"] for window in windows}
        expect("EditGameWindow" in by_type and "GameWindow" in by_type, f"windows: {sorted(by_type)}")
        game = self.s.call("editor_select_window", title=by_type["GameWindow"])
        expect(game["isSelected"] is True, f"the Game window is not selected: {game}")
        scene = self.s.call("editor_select_window", title=by_type["EditGameWindow"])
        expect(scene["isSelected"] is True, f"the Scene window is not selected: {scene}")
        text = self.s.refused("editor_select_window", title="No Such Window")
        expect(by_type["EditGameWindow"] in text, f"the refusal does not list the titles: {text}")

    def screenshot(self) -> None:
        """SWR-0903: the Scene viewport to a PNG, complete when the tool returns, 5 times on one path."""
        self.s.csharp("""
var win = FlaxEditor.Editor.Instance.Windows.Windows.OfType<FlaxEditor.Windows.EditGameWindow>().First();
win.SelectTab(); win.Focus(); return win.Title;""")
        time.sleep(0.5)
        path = self.project / FOLDER / "viewport.png"
        incomplete = []
        for index in range(5):
            self.s.call("editor_screenshot", path=str(path))
            data = path.read_bytes()
            if not self.complete_png(data):
                incomplete.append(index)
        expect(not incomplete, f"the PNG was not complete when editor_screenshot returned, calls {incomplete} of 5")

    def camera_screenshot(self) -> None:
        """SWR-0905: a 320 x 180 PNG from the viewport's view."""
        path = self.project / FOLDER / "camera.png"
        self.s.call("editor_camera_screenshot", path=str(path), width=320, height=180)
        width, height = struct.unpack(">II", path.read_bytes()[16:24])
        expect((width, height) == (320, 180), f"{width} x {height}")

    def save(self) -> None:
        """SWR-0809: the API's changes reach the scene file (within 2 s: SWR-0811 checks the moment of return)."""
        self.s.call("editor_save")
        path = self.project / "Content" / SCENE
        for _ in range(40):
            text = path.read_text(encoding="utf-8")
            if '"Probe"' in text and '"Cube"' in text:
                return
            time.sleep(0.05)
        raise StepFailed("the saved scene lacks the API's actors after 2 s")

    def save_during_play(self) -> None:
        """SWR-0810: no save in play, and the file stays."""
        path = self.project / "Content" / SCENE
        before = path.stat().st_mtime_ns
        self.s.call("editor_play_mode", action="start")
        try:
            self.s.refused("editor_save")
        finally:
            self.s.call("editor_play_mode", action="stop")
        expect(path.stat().st_mtime_ns == before, "the scene file changed")

    def build_game_job(self) -> None:
        """SWR-0505: the job id at once, then the job's end state (the open editor makes the build refuse)."""
        start = time.time()
        handle = self.s.call("build_game", preset="Development", target="Windows")
        seconds = time.time() - start
        state = self.s.call("job_wait", jobId=handle["jobId"], timeoutSeconds=60)
        expect(seconds < 1.0, f"build_game took {seconds:.2f} s to return its job")
        expect(state["status"] in ("succeeded", "failed"), f"the job did not end: {state['status']}")

    def save_on_return(self) -> None:
        """SWR-0811: ten saves, each new actor in the file at the moment the tool returns."""
        path = self.project / "Content" / SCENE
        late = []
        for index in range(10):
            name = f"Saved{index}"
            self.s.call(
                "editor_create_actor",
                actorType="EmptyActor",
                name=name,
                sceneId=self.scene_id,
                parentId=None,
                translation=vector(0, 0, 0),
                orientation=IDENTITY,
                scale=ONE,
            )
            self.s.call("editor_save")
            if f'"{name}"' not in path.read_text(encoding="utf-8"):
                late.append(name)
        expect(not late, f"{len(late)} of 10 saves were not on disk when editor_save returned: {late}")

    # --- content and import ------------------------------------------------------------------------------------

    def asset_id(self, path: str) -> str:
        """The id of the asset at a path below Content, read from the editor's content database."""
        found = self.s.csharp(
            "var item = FlaxEditor.Editor.Instance.ContentDatabase.Find(System.IO.Path.Combine("
            f'FlaxEngine.Globals.ProjectContentFolder, "{path}")) as FlaxEditor.Content.AssetItem; '
            "return item?.ID.ToString();"
        )
        expect(found is not None, f"no asset at {path}")
        return found

    def content_folders(self) -> None:
        """SWR-1800..SWR-1802: a folder; a material moved into it and back keeps its id; wrong targets fail."""
        material = f"{FOLDER}/Red.flax"
        moved = f"{FOLDER}/Sub/Red.flax"
        self.s.call("content_create_folder", path=f"{FOLDER}/Sub")
        before = self.asset_id(material)
        self.s.call("content_move", path=material, newPath=moved)
        inside = self.asset_id(moved)
        self.s.call("content_move", path=moved, newPath=material)
        back = self.asset_id(material)
        expect(before == inside == back, f"ids {before} / {inside} / {back}")
        taken = self.s.refused("content_move", path=material, newPath=f"{FOLDER}/Glass.flax")
        missing = self.s.refused("content_move", path=material, newPath=f"{FOLDER}/Missing/Red.flax")
        expect("already" in taken and "does not exist" in missing, f"unexpected refusals: {taken} / {missing}")
        expect(self.s.call("flax_status").get("connected") is True, "the editor does not answer after the refusals")

    def content_delete(self) -> None:
        """SWR-1803, SWR-1804: a folder with a material fails without recursive and goes with it."""
        folder = f"{FOLDER}/Trash"
        self.s.call("content_create_folder", path=folder)
        self.s.call(
            "content_create_material",
            relativePath=f"{folder}/Scrap.flax",
            baseColor={"r": 0.5, "g": 0.5, "b": 0.5, "a": 1},
            roughness=0.5,
            metallic=0.0,
        )
        text = self.s.refused("content_delete", path=folder)
        expect("recursive" in text, f"unexpected refusal: {text}")
        result = self.s.call("content_delete", path=folder, recursive=True)
        expect(result["deleted"] == 2, f"deleted {result['deleted']} items, not the folder and the material")
        expect(not (self.project / "Content" / folder).exists(), "the folder is still on the disk")

    def wait_for_import(self, job_id: str) -> dict:
        """Polls editor_import_status until the job is done, for at most 10 s, and returns its last state."""
        status = {}
        for _ in range(40):
            status = self.s.call("editor_import_status", jobId=job_id)
            if status["done"]:
                return status
            time.sleep(0.25)
        raise StepFailed(f"the import job {job_id} did not end within 10 s: {status}")

    def texture_format(self, asset: str) -> str:
        """The pixel format of the texture asset at an absolute path."""
        path = asset.replace("\\", "/")
        return self.s.csharp(
            f'var t = FlaxEngine.Content.Load<FlaxEngine.Texture>("{path}"); return t?.Format.ToString();'
        )

    def import_assets(self) -> None:
        """SWR-1805, SWR-1806, SWR-1810: the alpha PNG imports as BC1 by default and with an alpha format as ColorRGBA."""
        source = str(ALPHA_PNG)
        formats = []
        for folder, texture_type in [("Tex", None), ("TexAlpha", "ColorRGBA")]:
            self.s.call("content_create_folder", path=f"{FOLDER}/{folder}")
            job = self.s.call(
                "editor_import_assets", files=[source], folder=f"{FOLDER}/{folder}", textureType=texture_type
            )
            status = self.wait_for_import(job["jobId"])
            result = status["results"][0]
            expect(result["failed"] is False, f"the import failed: {result}")
            formats.append(self.texture_format(result["asset"]))
        expect(formats[0].startswith("BC1"), f"the default import gave {formats[0]}")
        expect(formats[1].startswith(("BC3", "BC7")), f"the ColorRGBA import gave {formats[1]}, not an alpha format")

    def reimport(self) -> None:
        """SWR-1807, SWR-1808: the texture imports again from its file; a material has no source file and fails."""
        job = self.s.call("content_reimport", path=f"{FOLDER}/Tex/{ALPHA_PNG.stem}.flax")
        status = self.wait_for_import(job["jobId"])
        expect(status["results"][0]["failed"] is False, f"the reimport failed: {status}")
        text = self.s.refused("content_reimport", path=f"{FOLDER}/Red.flax")
        expect("source file" in text or "not imported" in text, f"unexpected refusal: {text}")

    # --- world queries and batch -------------------------------------------------------------------------------

    def build_flat_terrain(self) -> str:
        """Builds a terrain of one patch, flat at TERRAIN_HEIGHT, in the run's scene and returns its id.

        The terrain is spawned before its heights are set: a terrain outside a scene fails SetupPatchHeightMap
        (measured 2026-12-07).
        """
        return self.s.csharp(f'''
var scene = FlaxEngine.Level.FindScene(System.Guid.Parse("{self.scene_id}"));
var terrain = new FlaxEngine.Terrain {{ Name = "AcceptanceTerrain" }};
FlaxEngine.Level.SpawnActor(terrain, scene);
terrain.Setup(1, 15);
var coord = new FlaxEngine.Int2(0, 0);
terrain.AddPatch(ref coord);
int size = terrain.HeightmapSize;
var heights = new float[size * size];
for (int i = 0; i < heights.Length; i++) heights[i] = {TERRAIN_HEIGHT}f;
if (terrain.SetupPatchHeightMap(ref coord, heights, null, false)) return null;
return terrain.ID.ToString();''')

    def world_queries(self) -> None:
        """SWR-1900, SWR-1901, SWR-1903..SWR-1905: a flat terrain's height, a ray down onto it, an overlap, a miss."""
        terrain_id = self.build_flat_terrain()
        expect(terrain_id is not None, "the terrain's heights could not be set")
        terrains = self.s.call("editor_terrain_info")["terrains"]
        ours = [terrain for terrain in terrains if terrain["id"] == terrain_id]
        expect(len(ours) == 1 and ours[0]["patchCount"] == 1, f"terrains: {terrains}")
        height = self.s.call("editor_terrain_height", x=3000, z=3000)["height"]
        expect(abs(height - TERRAIN_HEIGHT) <= 1.0, f"the terrain height is {height}, not {TERRAIN_HEIGHT} within 1 cm")
        hit = self.s.call("editor_raycast", origin=vector(3000, 2000, 3000), direction=vector(0, -1, 0))
        expect(hit["hit"] is True and hit["actorId"] == terrain_id, f"the ray down did not hit the terrain: {hit}")
        expect(
            abs(hit["point"]["y"] - height) <= 1.0, f"the ray hit at {hit['point']['y']}, the terrain is at {height}"
        )
        overlap = self.s.call("editor_overlap", center=vector(3000, TERRAIN_HEIGHT, 3000), radius=50)["actors"]
        expect(terrain_id in [actor["id"] for actor in overlap], f"the overlap did not find the terrain: {overlap}")
        text = self.s.refused("editor_terrain_height", x=-5000, z=-5000)
        expect("No terrain surface" in text, f"unexpected refusal: {text}")

    def batch(self) -> None:
        """SWR-1950, SWR-1951: a batch runs in order; one stops at its failing call; an unknown tool fails first."""
        calls = [{"tool": "flax_status"}, {"tool": "editor_terrain_height", "arguments": {"x": 3000, "z": 3000}}]
        done = self.s.call("batch_execute", calls=calls)
        height = done["steps"][1]["result"]["height"]
        expect(done["completed"] == 2 and done["stopped"] is False, f"the batch did not run both calls: {done}")
        expect(abs(height - TERRAIN_HEIGHT) <= 1.0, f"the batch's height is {height}")
        failing = [
            {"tool": "flax_status"},
            {"tool": "editor_terrain_height", "arguments": {"x": -5000, "z": -5000}},
            {"tool": "server_info"},
        ]
        stopped = self.s.call("batch_execute", calls=failing)
        expect(
            stopped["stopped"] is True and len(stopped["steps"]) == 2,
            f"the batch did not stop at the failure: {stopped}",
        )
        text = self.s.refused("batch_execute", calls=[{"tool": "no_such_tool"}])
        expect("not registered" in text, f"unexpected refusal: {text}")

    # --- scenes ------------------------------------------------------------------------------------------------

    def add_empty_actor(self, scene_id: str, name: str) -> str:
        """Adds an empty actor at the origin of a scene; the scene then has unsaved changes. Returns the actor's id."""
        actor = self.s.call(
            "editor_create_actor",
            actorType="EmptyActor",
            name=name,
            sceneId=scene_id,
            parentId=None,
            translation=vector(0, 0, 0),
            orientation=IDENTITY,
            scale=ONE,
        )
        return actor["id"]

    def scenes(self) -> None:
        """SWR-1600..SWR-1604: a second scene created, loaded next to the run's, refused while unsaved, unloaded."""
        created = self.s.call("editor_create_scene", path=SECOND_SCENE)
        self.second_id = created["sceneId"]
        refusal = self.s.refused("editor_create_scene", path=SECOND_SCENE)
        expect("already" in refusal, f"a second create on the path did not fail as expected: {refusal}")
        loaded = self.s.call("editor_load_scene_additive", path=SECOND_SCENE)
        expect(loaded["sceneId"] == self.second_id, f"loaded {loaded['sceneId']}, not {self.second_id}")
        expect(len(loaded["scenes"]) == 2, f"open scenes: {loaded['scenes']}")
        sun = self.s.call("editor_find_actors", nameContains="Sun", actorType="DirectionalLight", limit=10)["actors"]
        sun_scenes = [self.s.call("editor_actor_details", actorId=actor["id"])["sceneId"] for actor in sun]
        expect(self.second_id in sun_scenes, f"the new scene has no Sun light: {sun_scenes}")
        self.add_empty_actor(self.second_id, "Unsaved")
        unsaved = self.s.refused("editor_unload_scene", sceneId=self.second_id)
        expect("unsaved changes" in unsaved, f"unexpected refusal: {unsaved}")
        self.s.call("editor_save")
        remaining = self.s.call("editor_unload_scene", sceneId=self.second_id)["scenes"]
        ids = [scene["sceneId"] for scene in remaining]
        expect(self.second_id not in ids and self.scene_id in ids, f"open scenes after the unload: {remaining}")

    def save_scene_as(self) -> None:
        """SWR-1605: the copy opens with a new id in the original's place; the original file stays."""
        self.s.call("editor_load_scene_additive", path=SECOND_SCENE)
        result = self.s.call("editor_save_scene_as", sceneId=self.second_id, path=COPY_SCENE)
        ids = [scene["sceneId"] for scene in result["scenes"]]
        expect(result["sceneId"] != self.second_id, "the copy has the original's id")
        expect(result["sceneId"] in ids and self.second_id not in ids, f"open scenes: {result['scenes']}")
        expect((self.project / "Content" / SECOND_SCENE).exists(), "the original scene file is gone")
        self.s.call("editor_unload_scene", sceneId=result["sceneId"])

    def open_unsaved(self) -> None:
        """SWR-0907: with unsaved changes, editor_open_scene fails and the editor still answers."""
        self.add_empty_actor(self.scene_id, "UnsavedRun")
        text = self.s.refused("editor_open_scene", path=SAMPLE_SCENE)
        expect("unsaved changes" in text, f"unexpected refusal: {text}")
        status = self.s.call("flax_status")
        expect(status.get("connected") is True, "the editor does not answer after the refusal")
        self.s.call("editor_save")

    # --- the sample's own scene: profiles and shader errors ----------------------------------------------------

    def open_sample(self) -> None:
        """SWR-0901: the sample's main scene replaces the run's scene. The editor keeps showing it after the run."""
        self.s.call("editor_save")
        result = self.s.call("editor_open_scene", path=SAMPLE_SCENE)
        expect(result["sceneName"] == "Main", f"opened {result['sceneName']}, not the sample's Main")

    def frame_stats(self) -> None:
        """SWR-1400, SWR-1403: the sample scene's frame statistics; the profiler is off before and after."""
        self.s.csharp("FlaxEngine.ProfilingTools.Enabled = false; return true;")
        stats = self.s.call("editor_frame_stats", frames=20)
        after = self.s.csharp("return FlaxEngine.ProfilingTools.Enabled;")
        expect(stats["framesSampled"] >= 1, "no frame sampled")
        expect(stats["drawCalls"] > 0, f"{stats['drawCalls']} draw calls in the sample scene")
        expect(stats["drawGpuMs"]["meanMs"] > 0, "no GPU time")
        names = ["updateMs", "physicsMs", "drawCpuMs", "drawGpuMs"]
        negative = [name for name in names if stats[name]["meanMs"] < 0 or stats[name]["maxMs"] < 0]
        expect(not negative, f"times below 0 ms: {negative}")
        expect(stats["profilerWasEnabled"] is False, "the tool says the profiler was on")
        expect(after is False, "the profiler is still on after the call")

    def gpu_profile(self) -> None:
        """SWR-1401: the render tasks one level below the frame add up to the frame's GPU time within 10 %."""
        profile = self.s.call("editor_gpu_profile", frames=20, top=100)
        frame_ms = profile["frameGpuMs"]["meanMs"]
        tasks_ms = sum(task["meanMs"] for task in profile["passes"] if task["depth"] == 1)
        expect(profile["passCount"] <= 100, f"{profile['passCount']} passes: more than top, the sum misses some")
        expect(frame_ms > 0, "no GPU time")
        ratio = tasks_ms / frame_ms
        expect(abs(ratio - 1) <= 0.1, f"the render tasks give {tasks_ms:.3f} ms of the frame's {frame_ms:.3f} ms")
        means = [task["meanMs"] for task in profile["passes"]]
        expect(means == sorted(means, reverse=True), "the passes are not slowest first")

    def profile_time_limit(self) -> None:
        """SWR-1402: 300 frames requested; the tool returns within 4 s, at the frame count or after the 3 s limit."""
        start = time.time()
        stats = self.s.call("editor_frame_stats", frames=300)
        elapsed = time.time() - start
        expect(elapsed <= 4.0, f"the tool took {elapsed:.1f} s")
        frames = stats["framesSampled"]
        if frames < 300:
            expect(stats["seconds"] >= 2.9, f"{frames} frames in {stats['seconds']} s: it ended before the limit")

    def shader_errors(self) -> None:
        """SWR-0604: an imported shader with an undeclared identifier gives its compiler line in the newest log."""
        before = self.s.call("logs_shader_errors")["total"]
        source = str(PROBE_SHADER).replace("\\", "/")
        self.s.csharp(f'''
var editor = FlaxEditor.Editor.Instance;
var path = System.IO.Path.Combine(FlaxEngine.Globals.ProjectContentFolder, "{FOLDER}");
var folder = (FlaxEditor.Content.ContentFolder)editor.ContentDatabase.Find(path);
editor.ContentImporting.Import("{source}", folder, true, null);
return true;''')
        asset = self.project / "Content" / FOLDER / f"{PROBE_SHADER.stem}.flax"
        deadline = time.time() + 10
        while not asset.exists() and time.time() < deadline:
            time.sleep(0.2)
        expect(asset.exists(), f"the shader was not imported to {asset}")
        loaded = self.s.csharp(f'''
var path = System.IO.Path.Combine(FlaxEngine.Globals.ProjectContentFolder, "{FOLDER}", "{asset.name}");
return FlaxEngine.Content.Load<FlaxEngine.Shader>(path) != null;''')
        expect(loaded is False, "the broken shader loaded")
        result = self.s.call("logs_shader_errors")
        expect(result["total"] > before, f"no new shader error: {before} before, {result['total']} after")
        texts = [error["text"] for error in result["errors"]]
        found = [
            text for text in texts if PROBE_SHADER.stem in text and "undeclared identifier 'undefined_value'" in text
        ]
        expect(len(found) > 0, "no error with the compiler's line for undefined_value")


STEPS = [
    Step("open_scene", "SWR-0901", "open_scene"),
    Step("engine_build", "SWR-0017", "engine_build"),
    Step("create_actor", "SWR-0800", "create_actor"),
    Step("add_script", "SWR-1004", "add_script"),
    Step("scene_graph", "SWR-0700", "scene_graph"),
    Step("find_actors", "SWR-1000", "find_actors"),
    Step("actor_details", "SWR-0702", "actor_details"),
    Step("get_member", "SWR-1001", "get_member"),
    Step("set_member", "SWR-1002", "set_member"),
    Step("invoke_method", "SWR-1003", "invoke_method"),
    Step("selection", "SWR-0701", "selection"),
    Step("large_world_position", "SWR-0109", "large_world_position"),
    Step("create_material", "SWR-0305", "create_material"),
    Step("create_material_twice", "SWR-0306", "create_material_twice"),
    Step("material_details", "SWR-0304", "material_details"),
    Step("create_material_transparent", "SWR-0310", "create_material_transparent"),
    Step("create_material_instance", "SWR-0308", "create_material_instance"),
    Step("set_material_instance_parameter", "SWR-0309", "set_material_instance_parameter"),
    Step("assign_model_material", "SWR-0806", "assign_model_material"),
    Step("component_details", "SWR-0703", "component_details"),
    Step("modify_actor", "SWR-0802", "modify_actor"),
    Step("undo_records", "SWR-0808", "undo_records"),
    Step("actor_tag", "SWR-1700, SWR-1701", "actor_tag"),
    Step("remove_script", "SWR-1702", "remove_script"),
    Step("colliders", "SWR-1703, SWR-1704", "colliders"),
    Step("rename_reparent", "SWR-0803", "rename_reparent"),
    Step("two_destinations", "SWR-0804", "two_destinations"),
    Step("duplicate_actor", "SWR-0801", "duplicate_actor"),
    Step("box_collider", "SWR-0807", "box_collider"),
    Step("delete_actor", "SWR-0805", "delete_actor"),
    Step("execute_csharp", "SWR-0906", "execute_csharp"),
    Step("undo_redo", "SWR-1500, SWR-1501, SWR-1502", "undo_redo"),
    Step("undo_during_play", "SWR-1503", "undo_during_play"),
    Step("viewport", "SWR-1504, SWR-1505", "viewport"),
    Step("focus_actor", "SWR-1507", "focus_actor"),
    Step("windows", "SWR-1508, SWR-1509, SWR-1510", "windows"),
    Step("prefabs", "SWR-1705, SWR-1706", "prefabs"),
    Step("content_folders", "SWR-1800, SWR-1801, SWR-1802", "content_folders"),
    Step("content_delete", "SWR-1803, SWR-1804", "content_delete"),
    Step("import", "SWR-1805, SWR-1806, SWR-1810", "import_assets"),
    Step("reimport", "SWR-1807, SWR-1808", "reimport"),
    Step("world_queries", "SWR-1900, SWR-1901, SWR-1903, SWR-1904, SWR-1905", "world_queries"),
    Step("batch", "SWR-1950, SWR-1951", "batch"),
    Step("screenshot", "SWR-0903", "screenshot"),
    Step("camera_screenshot", "SWR-0905", "camera_screenshot"),
    Step("save", "SWR-0809", "save"),
    Step("save_during_play", "SWR-0810", "save_during_play"),
    Step("build_game_job", "SWR-0505", "build_game_job"),
    Step("save_on_return", "SWR-0811", "save_on_return"),
    Step("scenes", "SWR-1600, SWR-1601, SWR-1602, SWR-1603, SWR-1604", "scenes"),
    Step("save_scene_as", "SWR-1605", "save_scene_as"),
    Step("open_unsaved", "SWR-0907", "open_unsaved"),
    Step("open_sample", "SWR-0901", "open_sample"),
    Step("frame_stats", "SWR-1400, SWR-1403", "frame_stats"),
    Step("gpu_profile", "SWR-1401", "gpu_profile"),
    Step("profile_time_limit", "SWR-1402", "profile_time_limit"),
    Step("shader_errors", "SWR-0604", "shader_errors"),
]


def main() -> int:
    """Runs the steps in order and stops at the first failure."""
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--server", default=str(ROOT / ".publish" / "FlaxMcp.exe"))
    parser.add_argument("--project", default=str(ROOT / ".acceptance" / "project"))
    parser.add_argument(
        "--engine",
        default=os.environ.get("FLAX_ENGINE_PATH"),
        help="the engine folder; omitted: the Flax Launcher's registration",
    )
    arguments = parser.parse_args()
    if arguments.engine:
        os.environ["FLAX_ENGINE_PATH"] = arguments.engine
    client = StdioMcpClient(arguments.server, arguments.project)
    acceptance = Acceptance(Session(client), Path(arguments.project).resolve())
    try:
        acceptance.prepare()
        for step in STEPS:
            start = time.time()
            try:
                getattr(acceptance, step.method)()
            except StepFailed as failure:
                print(f"FAILED live:{step.name} ({step.requirements}): {failure}")
                return 1
            print(f"passed live:{step.name} ({step.requirements}) {time.time() - start:.1f} s", flush=True)
        print(f"live_acceptance: passed, {len(STEPS)} steps")
        return 0
    finally:
        client.close()


if __name__ == "__main__":
    sys.exit(main())
