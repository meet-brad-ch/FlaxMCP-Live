"""Unit tests of tools/acceptance_project.py: the sample copy and its three changes, and the pinned clone.

python -m unittest discover -s tests/tools
"""

import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[2] / "tools"
sys.path.insert(0, str(TOOLS))
import acceptance_project as tool  # noqa: E402  (a script folder, not a package)

GAME_BUILD = """using Flax.Build;

public class Game : GameModule
{
    public override void Setup(BuildOptions options)
    {
        base.Setup(options);
    }
}
"""


class FakeSample:
    """A sample folder with the files that the copy changes: a .flaxproj and a UTF-16 Game.Build.cs."""

    def __init__(self, root: Path, references: bool = True, setup_line: bool = True) -> None:
        """Writes the sample and a probe script under a root folder.

        Args:
            root: An empty folder.
            references: Give the .flaxproj a References list.
            setup_line: Give Game.Build.cs its base.Setup(options) line.
        """
        self.folder = root / "Sample"
        self.probe = root / "Probe.cs"
        game_folder = self.folder / "Source" / "Game"
        game_folder.mkdir(parents=True)
        project = {"Name": "Sample"}
        if references:
            project["References"] = [{"Name": "$(EnginePath)/Flax.flaxproj"}]
        project_text = json.dumps(project, indent="\t")
        (self.folder / "Sample.flaxproj").write_text(project_text, encoding="utf-8")
        build_text = GAME_BUILD
        if not setup_line:
            build_text = build_text.replace(tool.SETUP_ANCHOR, "")
        build_data = build_text.replace("\n", "\r\n").encode("utf-16")
        (game_folder / "Game.Build.cs").write_bytes(build_data)
        self.probe.write_text("// probe\n", encoding="utf-8")


class ProjectCopyTests(unittest.TestCase):
    """The copy of a sample: made once, patched once, the sample unchanged."""

    def setUp(self) -> None:
        """Makes a temporary folder for each test."""
        self._temp = tempfile.TemporaryDirectory()
        self.root = Path(self._temp.name)

    def tearDown(self) -> None:
        """Deletes the temporary folder."""
        self._temp.cleanup()

    def _copy(self, sample: FakeSample) -> tool.ProjectCopy:
        """A copy of the sample into the root's Copy folder."""
        target = self.root / "Copy"
        return tool.ProjectCopy(sample.folder, target, sample.probe)

    def test_make_twice_patches_the_copy_once(self) -> None:
        """Two runs give one bridge reference, one dependency line and the probe, and leave the sample unchanged."""
        sample = FakeSample(self.root)
        sample_build = (sample.folder / "Source" / "Game" / "Game.Build.cs").read_bytes()
        copy = self._copy(sample)
        copy.make(fresh=False)
        copy.make(fresh=False)
        project = json.loads((copy.target / "Sample.flaxproj").read_text(encoding="utf-8"))
        names = [reference["Name"] for reference in project["References"]]
        self.assertEqual(names.count(tool.BRIDGE_REFERENCE), 1)
        build_data = (copy.target / "Source" / "Game" / "Game.Build.cs").read_bytes()
        self.assertEqual(build_data[:2], b"\xff\xfe")
        self.assertEqual(build_data.decode("utf-16").count(tool.DEPENDENCY_LINE), 1)
        self.assertTrue((copy.target / "Source" / "Game" / "Probe.cs").is_file())
        self.assertEqual((sample.folder / "Source" / "Game" / "Game.Build.cs").read_bytes(), sample_build)

    def test_existing_copy_is_kept_without_fresh(self) -> None:
        """Without fresh, a file in an existing copy stays."""
        copy = self._copy(FakeSample(self.root))
        copy.make(fresh=False)
        marker = copy.target / "marker.txt"
        marker.write_text("kept", encoding="utf-8")
        copy.make(fresh=False)
        self.assertTrue(marker.exists())

    def test_fresh_copies_again(self) -> None:
        """With fresh, the existing copy is deleted and copied again."""
        copy = self._copy(FakeSample(self.root))
        copy.make(fresh=False)
        marker = copy.target / "marker.txt"
        marker.write_text("deleted", encoding="utf-8")
        copy.make(fresh=True)
        self.assertFalse(marker.exists())

    def test_missing_sample_fails(self) -> None:
        """A sample folder that does not exist stops the setup with its path."""
        sample = FakeSample(self.root)
        copy = tool.ProjectCopy(self.root / "Missing", self.root / "Copy", sample.probe)
        with self.assertRaisesRegex(tool.SetupFailed, "Missing"):
            copy.make(fresh=False)

    def test_project_without_references_fails(self) -> None:
        """A .flaxproj without References stops the setup: there is no list to add the bridge to."""
        copy = self._copy(FakeSample(self.root, references=False))
        with self.assertRaisesRegex(tool.SetupFailed, "no References list"):
            copy.make(fresh=False)

    def test_build_file_without_setup_line_fails(self) -> None:
        """A Game.Build.cs without base.Setup(options) stops the setup: there is no place for the dependency."""
        copy = self._copy(FakeSample(self.root, setup_line=False))
        with self.assertRaisesRegex(tool.SetupFailed, "base.Setup"):
            copy.make(fresh=False)


class SamplesCloneTests(unittest.TestCase):
    """The clone at the pinned commit, with real temporary git repositories."""

    def setUp(self) -> None:
        """Makes an origin repository with two commits."""
        self._temp = tempfile.TemporaryDirectory()
        self.root = Path(self._temp.name)
        self.origin = self.root / "origin"
        self.origin.mkdir()
        self._git(["init", "--quiet"], self.origin)
        self.first = self._commit("first")
        self.second = self._commit("second")

    def tearDown(self) -> None:
        """Deletes the temporary folder."""
        self._temp.cleanup()

    def _git(self, arguments: list[str], folder: Path) -> str:
        """Runs git with a fixed identity and returns its output; fails the test on an error."""
        command = ["git", "-c", "user.name=Test", "-c", "user.email=test@example.com", *arguments]
        result = subprocess.run(command, cwd=folder, capture_output=True, text=True, check=True)
        return result.stdout.strip()

    def _commit(self, text: str) -> str:
        """Writes a file, commits it and returns the commit's hash."""
        (self.origin / "file.txt").write_text(text, encoding="utf-8")
        self._git(["add", "file.txt"], self.origin)
        self._git(["commit", "--quiet", "-m", text], self.origin)
        return self._git(["rev-parse", "HEAD"], self.origin)

    def test_clone_at_the_pinned_commit_passes(self) -> None:
        """An existing clone at the pinned commit is accepted."""
        clone = tool.SamplesClone(self.origin, "unused", self.second)
        clone.ensure()

    def test_clone_at_another_commit_fails(self) -> None:
        """An existing clone at another commit stops the setup and names both commits."""
        clone = tool.SamplesClone(self.origin, "unused", self.first)
        with self.assertRaisesRegex(tool.SetupFailed, self.first):
            clone.ensure()

    def test_missing_clone_is_cloned_at_the_pinned_commit(self) -> None:
        """A missing folder is cloned from the URL and checked out at the pinned commit, not at the newest."""
        target = self.root / "work" / "clone"
        clone = tool.SamplesClone(target, str(self.origin), self.first)
        clone.ensure()
        head = self._git(["rev-parse", "HEAD"], target)
        self.assertEqual(head, self.first)


if __name__ == "__main__":
    unittest.main()
