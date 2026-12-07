"""Check REQUIREMENTS.md: the form of each requirement, Appendix A against the code, and the trace to the tests.

python tools/requirements_check.py          # every check; FAILED and exit 1 on any finding
python tools/requirements_check.py --table  # print Appendix A as the code gives it

The rules are the document's own "Rules" section:
- form: one EARS sentence with "shall", at most 25 words, no semicolon, none of the banned words (outside `code`),
  every field, a known method, a unique ID;
- Appendix A: the same tools, toolsets, read-only and code-execution flags as the [McpServerTool] attributes, and every
  tool named by a requirement that exists;
- trace: a requirement verified by test names at least one test, every `TestClass.TestMethod` names a test that exists,
  and every `live:step` names a step of tools/live_acceptance.py.
"""

import argparse
import re
import sys
from dataclasses import dataclass, field
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DOCUMENT = ROOT / "REQUIREMENTS.md"
TOOLS_FOLDER = ROOT / "src" / "FlaxMcp" / "Tools"
TOOLSETS_FILE = ROOT / "src" / "FlaxMcp" / "Configuration" / "Toolsets.cs"
COMPANIONS_FILE = ROOT / "src" / "FlaxMcp" / "Configuration" / "ToolsetCompanions.cs"
TESTS_FOLDER = ROOT / "tests" / "FlaxMcp.Tests"
LIVE_SCRIPT = ROOT / "tools" / "live_acceptance.py"

FIELDS = ("Statement", "Rationale", "Method", "Criteria")
METHODS = ("test", "analysis", "inspection", "demonstration")
MAX_WORDS = 25
BANNED = ("fast", "quickly", "slow", "appropriate", "adequate", "sufficient", "user-friendly", "easy", "etc",
          "and/or", "as needed", "as appropriate", "if possible", "usually", "normally", "minimal",
          "maximum possible", "state of the art", "robust", "flexible", "efficient", "may", "should", "could",
          "some", "several", "many")
EARS_STARTS = ("FlaxMCP-Live shall", "The bridge host shall", "The bridge shall", "When ", "If ", "While ", "Where ")


@dataclass(frozen=True)
class Finding:
    """One rule that the document breaks."""

    where: str
    rule: str
    message: str

    def __str__(self) -> str:
        """The finding as one line of the report."""
        return f"{self.where}: {self.rule}: {self.message}"


@dataclass
class Requirement:
    """One requirement block: its ID line and its fields."""

    ident: str
    title: str
    line: int
    fields: dict[str, str] = field(default_factory=dict)


@dataclass(frozen=True)
class ToolRow:
    """One tool as Appendix A lists it, or as the code declares it."""

    name: str
    toolset: str
    read_only: bool
    code_execution: bool
    requirements: tuple[str, ...] = ()

    def flags(self) -> tuple[str, bool, bool]:
        """The toolset and flags, the part the code and the table must agree on."""
        return (self.toolset, self.read_only, self.code_execution)


class RequirementDocument:
    """REQUIREMENTS.md read into its requirements and its Appendix A rows."""

    HEADING = re.compile(r"^### (SWR-\d{4}) (.+)$")
    FIELD = re.compile(r"^- \*\*(\w+):\*\* ?(.*)$")
    ROW = re.compile(r"^\| `(\w+)` \| (\w+) \| (yes|no) \| (yes|no) \| ([^|]*)\|$")

    def __init__(self, text: str) -> None:
        """Reads the document text.

        Args:
            text: The whole of REQUIREMENTS.md.
        """
        self.requirements: list[Requirement] = []
        self.rows: list[ToolRow] = []
        self._read(text.splitlines())

    def _read(self, lines: list[str]) -> None:
        """Splits the lines into requirement blocks and table rows. A field's text runs on until the next field."""
        current: Requirement | None = None
        field_name = ""
        for number, line in enumerate(lines, start=1):
            heading = self.HEADING.match(line)
            row = self.ROW.match(line)
            if heading:
                current = Requirement(heading.group(1), heading.group(2), number)
                self.requirements.append(current)
                field_name = ""
            elif row:
                self.rows.append(self._row(row))
                current = None
            elif line.startswith("#"):
                current = None
            elif current is not None:
                field_name = self._add_to_field(current, field_name, line)

    def _add_to_field(self, requirement: Requirement, field_name: str, line: str) -> str:
        """Adds one line to a requirement's fields and returns the field that the next line continues."""
        match = self.FIELD.match(line)
        if match:
            requirement.fields[match.group(1)] = match.group(2).strip()
            return match.group(1)
        if field_name and line.startswith("  "):
            requirement.fields[field_name] += " " + line.strip()
        return field_name

    @staticmethod
    def _row(match: re.Match[str]) -> ToolRow:
        """One Appendix A row."""
        idents = tuple(part.strip() for part in match.group(5).split(",") if part.strip())
        return ToolRow(match.group(1), match.group(2), match.group(3) == "yes", match.group(4) == "yes", idents)


class CodeTools:
    """The tools that the server's code declares, with their toolsets and flags."""

    TOOLSET = re.compile(r'\[(?:"(\w+)"|ServerToolset)\]\s*=\s*typeof\((\w+)\)')
    COMPANION = re.compile(r"\[typeof\((\w+)\)\]\s*=\s*\[([^\]]*)\]")
    ATTRIBUTE = re.compile(r'\[McpServerTool\(Name\s*=\s*"(\w+)"([^\]]*)\]')

    def rows(self) -> list[ToolRow]:
        """Every tool of the code, in the order of the files."""
        toolset_of_class = self._toolset_of_class()
        found: list[ToolRow] = []
        for path in sorted(TOOLS_FOLDER.glob("*.cs")):
            toolset = toolset_of_class.get(path.stem, "")
            found.extend(self._rows_of(path.read_text(encoding="utf-8"), toolset))
        return found

    def _toolset_of_class(self) -> dict[str, str]:
        """The toolset of each tool class, the companions included."""
        result: dict[str, str] = {}
        for name, cls in self.TOOLSET.findall(TOOLSETS_FILE.read_text(encoding="utf-8")):
            result[cls] = name or "server"
        for main, companions in self.COMPANION.findall(COMPANIONS_FILE.read_text(encoding="utf-8")):
            for companion in re.findall(r"typeof\((\w+)\)", companions):
                result[companion] = result[main]
        return result

    def _rows_of(self, source: str, toolset: str) -> list[ToolRow]:
        """The tools of one class file. A [RequiresCodeExecution] attribute within the 3 lines above or below counts."""
        lines = source.splitlines()
        found: list[ToolRow] = []
        for index, line in enumerate(lines):
            match = self.ATTRIBUTE.search(line)
            if not match:
                continue
            near = "\n".join(lines[max(0, index - 3):index + 4])
            read_only = re.search(r"ReadOnly\s*=\s*true", match.group(2)) is not None
            found.append(ToolRow(match.group(1), toolset, read_only, "[RequiresCodeExecution]" in near))
        return found


class TestCatalog:
    """The test methods of the test project, as `Class.Method`, and the steps of the live acceptance script."""

    TEST = re.compile(r"\[(?:Fact|Theory)[^\]]*\][\s\S]*?public\s+(?:async\s+)?\w+(?:<[^>]*>)?\s+(\w+)\s*\(")
    CLASS = re.compile(r"\bclass\s+(\w+)")
    STEP = re.compile(r'^\s*Step\(\s*"(\w+)"', re.MULTILINE)

    def tests(self) -> set[str]:
        """Every test method by its class's name (the first class of the file)."""
        names: set[str] = set()
        for path in TESTS_FOLDER.rglob("*.cs"):
            if "obj" in path.parts or "bin" in path.parts:
                continue
            source = path.read_text(encoding="utf-8")
            owner = self.CLASS.search(source)
            if owner:
                names.update(f"{owner.group(1)}.{method}" for method in self.TEST.findall(source))
        return names

    def live_steps(self) -> set[str]:
        """The step names of tools/live_acceptance.py, or none when the script does not exist yet."""
        if not LIVE_SCRIPT.exists():
            return set()
        return set(self.STEP.findall(LIVE_SCRIPT.read_text(encoding="utf-8")))


class FormCheck:
    """The form rules of each requirement."""

    def run(self, requirements: list[Requirement]) -> list[Finding]:
        """Every form finding."""
        findings: list[Finding] = []
        seen: set[str] = set()
        for requirement in requirements:
            if requirement.ident in seen:
                findings.append(Finding(requirement.ident, "unique", "the ID is used twice"))
            seen.add(requirement.ident)
            findings.extend(self._fields(requirement))
            findings.extend(self._statement(requirement))
        return findings

    @staticmethod
    def _fields(requirement: Requirement) -> list[Finding]:
        """Every field is present and the method is known."""
        findings = [Finding(requirement.ident, "fields", f"no {name}") for name in FIELDS
                    if not requirement.fields.get(name)]
        method = requirement.fields.get("Method", "")
        if method and method not in METHODS:
            findings.append(Finding(requirement.ident, "method", f"'{method}' is not one of {', '.join(METHODS)}"))
        return findings

    @staticmethod
    def _statement(requirement: Requirement) -> list[Finding]:
        """The statement is one EARS sentence of at most 25 words, with no semicolon and no banned word."""
        statement = requirement.fields.get("Statement", "")
        plain = re.sub(r"`[^`]*`", "code", statement)
        findings: list[Finding] = []
        if " shall " not in plain:
            findings.append(Finding(requirement.ident, "EARS", "no 'shall'"))
        if not statement.startswith(EARS_STARTS):
            findings.append(Finding(requirement.ident, "EARS", "does not start with an EARS form"))
        if ";" in plain:
            findings.append(Finding(requirement.ident, "words", "a semicolon"))
        words = len(plain.split())
        if words > MAX_WORDS:
            findings.append(Finding(requirement.ident, "words", f"{words} words, more than {MAX_WORDS}"))
        lowered = f" {plain.lower()} "
        for banned in BANNED:
            if re.search(rf"[^\w-]{re.escape(banned)}[^\w-]", lowered):
                findings.append(Finding(requirement.ident, "words", f"the banned word '{banned}'"))
        return findings


class TraceCheck:
    """The trace from each requirement to its tests and live steps."""

    TEST_REF = re.compile(r"`([A-Z]\w+\.\w+)`")
    LIVE_REF = re.compile(r"`live:(\w+)`")

    def __init__(self, tests: set[str], steps: set[str]) -> None:
        """Holds what exists.

        Args:
            tests: Every test method as `Class.Method`.
            steps: Every step of the live acceptance script.
        """
        self._tests = tests
        self._steps = steps

    def run(self, requirements: list[Requirement]) -> list[Finding]:
        """Every trace finding."""
        findings: list[Finding] = []
        for requirement in requirements:
            criteria = requirement.fields.get("Criteria", "")
            named = self.TEST_REF.findall(criteria)
            for test in named:
                if test not in self._tests:
                    findings.append(Finding(requirement.ident, "trace", f"names {test}, which is not a test"))
            for step in self.LIVE_REF.findall(criteria):
                if step not in self._steps:
                    findings.append(Finding(requirement.ident, "trace", f"names live:{step}, which is not a step"))
            if requirement.fields.get("Method") == "test" and not named:
                findings.append(Finding(requirement.ident, "trace", "verified by test, but names no test"))
            if requirement.fields.get("Method") == "demonstration" and not self.LIVE_REF.search(criteria):
                findings.append(Finding(requirement.ident, "trace", "verified by demonstration, but names no live step"))
        return findings


class AppendixCheck:
    """Appendix A against the code's tools and the requirements."""

    def run(self, document: RequirementDocument, code: list[ToolRow]) -> list[Finding]:
        """Every Appendix A finding."""
        listed = {row.name: row for row in document.rows}
        declared = {row.name: row for row in code}
        idents = {requirement.ident for requirement in document.requirements}
        findings: list[Finding] = []
        for name in sorted(declared.keys() - listed.keys()):
            findings.append(Finding(name, "appendix", "a tool of the code that Appendix A lacks"))
        for name in sorted(listed.keys() - declared.keys()):
            findings.append(Finding(name, "appendix", "listed in Appendix A, but not a tool of the code"))
        for name in sorted(listed.keys() & declared.keys()):
            if listed[name].flags() != declared[name].flags():
                findings.append(Finding(name, "appendix",
                                        f"table {listed[name].flags()} against code {declared[name].flags()}"))
        for row in document.rows:
            findings.extend(self._requirements_of(row, idents))
        return findings

    @staticmethod
    def _requirements_of(row: ToolRow, idents: set[str]) -> list[Finding]:
        """A tool names at least one requirement, and each one exists."""
        if not row.requirements:
            return [Finding(row.name, "appendix", "names no requirement")]
        return [Finding(row.name, "appendix", f"names {ident}, which the document lacks")
                for ident in row.requirements if ident not in idents]


class RequirementsCheck:
    """All checks of REQUIREMENTS.md, and the report."""

    def run(self) -> int:
        """Runs every check, prints the findings, and returns the exit code."""
        document = RequirementDocument(DOCUMENT.read_text(encoding="utf-8"))
        catalog = TestCatalog()
        findings = FormCheck().run(document.requirements)
        findings += AppendixCheck().run(document, CodeTools().rows())
        findings += TraceCheck(catalog.tests(), catalog.live_steps()).run(document.requirements)
        for finding in findings:
            print(finding)
        count = len(document.requirements)
        if findings:
            print(f"requirements_check: FAILED, {len(findings)} findings in {count} requirements")
            return 1
        print(f"requirements_check: passed, {count} requirements, {len(document.rows)} tools")
        return 0

    @staticmethod
    def print_table() -> None:
        """Prints Appendix A's rows as the code gives them, without the requirement column."""
        for row in CodeTools().rows():
            flags = ("yes" if row.read_only else "no", "yes" if row.code_execution else "no")
            print(f"| `{row.name}` | {row.toolset} | {flags[0]} | {flags[1]} | |")


def main() -> int:
    """The command line."""
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--table", action="store_true", help="print Appendix A as the code gives it")
    arguments = parser.parse_args()
    if arguments.table:
        RequirementsCheck.print_table()
        return 0
    return RequirementsCheck().run()


if __name__ == "__main__":
    sys.exit(main())
