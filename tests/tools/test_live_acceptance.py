"""Unit tests of the file checks in tools/live_acceptance.py.

python -m unittest discover -s tests/tools
"""

import sys
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[2] / "tools"
sys.path.insert(0, str(TOOLS))
from live_acceptance import Acceptance  # noqa: E402  (a script folder, not a package)

SIGNATURE = b"\x89PNG\r\n\x1a\n"
END_CHUNK = b"\x00\x00\x00\x00IEND\xaeB`\x82"


class CompletePngTests(unittest.TestCase):
    """The check that a screenshot file was complete when the tool returned."""

    def test_complete_file_passes(self) -> None:
        """Signature first and IEND chunk last: complete."""
        data = SIGNATURE + b"pixels" + END_CHUNK
        self.assertTrue(Acceptance.complete_png(data))

    def test_file_cut_before_its_end_fails(self) -> None:
        """A file that the writer has not finished has no IEND chunk at its end."""
        data = SIGNATURE + b"pixels" + END_CHUNK
        self.assertFalse(Acceptance.complete_png(data[:-4]))

    def test_empty_file_fails(self) -> None:
        """A file that the writer has only created is empty."""
        self.assertFalse(Acceptance.complete_png(b""))

    def test_other_file_fails(self) -> None:
        """A file without the PNG signature is not a PNG, even with an IEND chunk."""
        data = b"GIF89a" + END_CHUNK
        self.assertFalse(Acceptance.complete_png(data))


if __name__ == "__main__":
    unittest.main()
