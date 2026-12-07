"""Makes the project of the live acceptance run: a copy of an official Flax sample with the bridge and the probe.

    python tools/acceptance_project.py [--samples PATH] [--sample GraphicsFeaturesTour] [--fresh]

For developers of this repository only. The build, the unit tests, CI and the published server do not use it.

The samples come from https://github.com/FlaxEngine/FlaxSamples at the commit SAMPLES_COMMIT. The script uses an
existing clone (--samples, or the environment variable FLAX_SAMPLES_PATH). Without one, it clones into
.acceptance/FlaxSamples. A clone at another commit stops the script. The repository stores no sample file: the copy
is in .acceptance/project, which git ignores.

The copy gets three changes, and the clone gets none:
  - the .flaxproj references src/FlaxMcpBridge (as $(ProjectPath)/../../src/FlaxMcpBridge/FlaxMcpBridge.flaxproj);
  - Source/Game gets tests/acceptance/AcceptanceProbe.cs;
  - Source/Game/Game.Build.cs gets the dependency on the bridge's runtime module.

An existing copy is used again (the editor keeps its cache there). --fresh deletes it and copies again: close the
editor on it first. Then open the editor on .acceptance/project and run tools/live_acceptance.py.
"""

import argparse
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
WORK = ROOT / ".acceptance"
SAMPLES_URL = "https://github.com/FlaxEngine/FlaxSamples.git"
SAMPLES_COMMIT = "5f762a1a0862268c595ba2b8d6281b2379c79767"
BRIDGE_REFERENCE = "$(ProjectPath)/../../src/FlaxMcpBridge/FlaxMcpBridge.flaxproj"
PROBE = ROOT / "tests" / "acceptance" / "AcceptanceProbe.cs"
SETUP_ANCHOR = "base.Setup(options);"
DEPENDENCY_LINE = 'options.PrivateDependencies.Add("FlaxMcpBridge");'


class SetupFailed(Exception):
    """A step of the setup cannot continue. The message names the cause."""


class SamplesClone:
    """A samples clone at a pinned commit."""

    def __init__(self, path: Path, url: str, commit: str) -> None:
        """Holds the clone's folder, the repository to clone and the pinned commit.

        Args:
            path: The clone's folder. It may not exist yet. Its parent folder must exist or be creatable by git.
            url: The repository that a missing clone is cloned from.
            commit: The full hash of the pinned commit.
        """
        self.path = path
        self.url = url
        self.commit = commit

    def ensure(self) -> None:
        """Clones the samples when the folder does not exist, then checks the commit.

        Raises:
            SetupFailed: The clone failed, or the clone is at another commit.
        """
        if not self.path.exists():
            print(f"cloning {self.url} into {self.path}", flush=True)
            self.path.parent.mkdir(parents=True, exist_ok=True)
            self._git(["clone", self.url, str(self.path)], self.path.parent)
            self._git(["checkout", "--quiet", self.commit], self.path)
        head = self._git(["rev-parse", "HEAD"], self.path)
        if head != self.commit:
            raise SetupFailed(
                f"{self.path} is at {head}, not at the pinned commit {self.commit}. "
                f"Check out the pinned commit, or change SAMPLES_COMMIT after a full acceptance run."
            )

    @staticmethod
    def _git(arguments: list[str], folder: Path) -> str:
        """Runs git and returns its output.

        Args:
            arguments: The git arguments, without "git".
            folder: The folder that git runs in.

        Returns:
            The standard output, without the white space at its ends.

        Raises:
            SetupFailed: git returned an error.
        """
        command = ["git", *arguments]
        result = subprocess.run(command, cwd=folder, capture_output=True, text=True, check=False)
        if result.returncode != 0:
            command_text = " ".join(command)
            error_text = result.stderr.strip()
            raise SetupFailed(f"{command_text} failed in {folder}: {error_text}")
        output = result.stdout.strip()
        return output


class ProjectCopy:
    """The copy of one sample with the bridge and the probe."""

    def __init__(self, source: Path, target: Path, probe: Path) -> None:
        """Holds the sample's folder, the copy's folder and the probe script.

        Args:
            source: The sample's folder in the clone.
            target: The copy's folder.
            probe: The probe script that the copy's Source/Game folder gets.
        """
        self.source = source
        self.target = target
        self.probe = probe

    def make(self, fresh: bool) -> None:
        """Copies the sample when there is no copy (or always with fresh), then applies the three changes.

        Args:
            fresh: Delete an existing copy first.

        Raises:
            SetupFailed: The sample is missing, or a file of the copy does not have the expected form.
        """
        if not self.source.is_dir():
            raise SetupFailed(f"the sample {self.source} does not exist")
        if fresh and self.target.exists():
            print(f"deleting {self.target}", flush=True)
            shutil.rmtree(self.target)
        if not self.target.exists():
            print(f"copying {self.source} to {self.target}", flush=True)
            shutil.copytree(self.source, self.target)
        self._reference_bridge()
        probe_target = self.target / "Source" / "Game" / self.probe.name
        shutil.copy2(self.probe, probe_target)
        self._add_dependency()

    def _project_file(self) -> Path:
        """The copy's one .flaxproj file.

        Raises:
            SetupFailed: The copy has no .flaxproj file or more than one.
        """
        files = sorted(self.target.glob("*.flaxproj"))
        if len(files) != 1:
            raise SetupFailed(f"{self.target} has {len(files)} .flaxproj files, not 1")
        return files[0]

    def _reference_bridge(self) -> None:
        """Adds the bridge to the project's references, once.

        Raises:
            SetupFailed: The project has no References list: every Flax project references the engine.
        """
        path = self._project_file()
        source_text = path.read_text(encoding="utf-8-sig")
        project = json.loads(source_text)
        if "References" not in project:
            raise SetupFailed(f"{path} has no References list")
        references = project["References"]
        names = [reference.get("Name") for reference in references]
        if BRIDGE_REFERENCE in names:
            return
        references.append({"Name": BRIDGE_REFERENCE})
        project_text = json.dumps(project, indent="\t") + "\n"
        path.write_text(project_text, encoding="utf-8")

    def _add_dependency(self) -> None:
        """Adds the bridge's runtime module to the game module's dependencies, once.

        Raises:
            SetupFailed: Game.Build.cs has no base.Setup(options) line.
        """
        path = self.target / "Source" / "Game" / "Game.Build.cs"
        raw = path.read_bytes()
        encoding = "utf-16" if raw[:2] == b"\xff\xfe" else "utf-8-sig"
        text = raw.decode(encoding)
        if DEPENDENCY_LINE in text:
            return
        if SETUP_ANCHOR not in text:
            raise SetupFailed(f"{path} has no '{SETUP_ANCHOR}' line to add the dependency after")
        replacement = f"{SETUP_ANCHOR}\r\n        {DEPENDENCY_LINE}"
        text = text.replace(SETUP_ANCHOR, replacement, 1)
        data = text.encode(encoding)
        path.write_bytes(data)


def main() -> int:
    """Makes the acceptance project and prints its folder."""
    description = __doc__.splitlines()[0]
    default_samples = os.environ.get("FLAX_SAMPLES_PATH", str(WORK / "FlaxSamples"))
    parser = argparse.ArgumentParser(description=description)
    parser.add_argument(
        "--samples",
        default=default_samples,
        help="a FlaxSamples clone; default: FLAX_SAMPLES_PATH, else .acceptance/FlaxSamples",
    )
    parser.add_argument("--sample", default="GraphicsFeaturesTour", help="the sample's folder in the clone")
    parser.add_argument("--fresh", action="store_true", help="delete the existing copy and copy again")
    arguments = parser.parse_args()
    samples_path = Path(arguments.samples).resolve()
    clone = SamplesClone(samples_path, SAMPLES_URL, SAMPLES_COMMIT)
    sample_path = clone.path / arguments.sample
    copy = ProjectCopy(sample_path, WORK / "project", PROBE)
    try:
        clone.ensure()
        copy.make(arguments.fresh)
    except SetupFailed as failure:
        print(f"FAILED: {failure}")
        return 1
    print(f"acceptance project ready: {copy.target}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
