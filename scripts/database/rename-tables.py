#!/usr/bin/env python3
"""Enumerate, classify and (only when proved) rewrite the store's table names.

DB-002 asks for one thing the owner made non-negotiable: the 37 non-plural table names are renamed by a tool that
first reports every reference it can change and every one it cannot, on a scratch database, before any store is
touched. No hand rename and no find-and-replace across the tree are permitted at any step.

The report this writes is the contract in
``specs/026-dependency-modernization-apply/contracts/rename-tool-report.md``: one entry per reference, a class, an
action, and a ``complete`` flag that is true only when nothing is left unclassified. ``--apply`` refuses to run
unless that flag is true and a scratch-database proof recorded for *this* report exists.

The tool never writes a store. It rewrites files; every store write goes through ``Database/DeployDatabase.cmd``,
which copies the database to ``{database}_backup`` before its first statement.

Usage
-----
    python scripts/database/rename-tables.py --dry-run
    python scripts/database/rename-tables.py --record-scratch-proof "note"
    python scripts/database/rename-tables.py --apply

Exit codes: 0 success, 1 usage, 2 dry run left something unclassified, 3 apply refused.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from datetime import datetime, timezone
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]

REPORT_JSON = Path("scripts/database/rename-report.json")
REPORT_MD = Path("scripts/database/rename-report.md")
SCRATCH_PROOF = Path("scripts/database/rename-scratch-proof.json")

# The register's count, from the audit's DB-002 entry. The tree governs; this is only what the report compares to.
REGISTER_TABLE_COUNT = 37

TABLE_ROOTS = ("Database/Tables", "Database/Mock/Tables")
SCRIPT_ROOTS = ("Database/Bootstrap", "Database/Seeds")

# Every extension the tool reads, and the class its hits take. `.md` is decided per line (reference vs prose).
CODE_EXTENSIONS = {".cs", ".xaml", ".cmd", ".bat", ".ps1"}
CONFIG_EXTENSIONS = {".json", ".yaml", ".yml"}
SQL_EXTENSIONS = {".sql"}
DOC_EXTENSIONS = {".md"}

SKIP_DIRECTORIES = {".git", "bin", "obj", "node_modules", ".vs", ".specify", "__pycache__"}

# Files the tool writes are never references to anything.
GENERATED_FILES = {REPORT_JSON, REPORT_MD, SCRATCH_PROOF, Path(__file__).resolve().relative_to(REPO_ROOT)}

CREATE_TABLE_RE = re.compile(
    r"CREATE\s+TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?`?([A-Za-z0-9_]+)`?",
    re.IGNORECASE,
)

FENCE_RE = re.compile(r"^\s*```\s*([A-Za-z0-9_+-]*)")

SQL_LINE_RE = re.compile(
    r"\b(FROM|JOIN|INTO|UPDATE|TABLE|EXISTS|REFERENCES|TRUNCATE|ALTER\s+TABLE)\b",
    re.IGNORECASE,
)

# The last segment of a table name is its count noun. Words that are not counted keep their form.
UNCOUNTABLE = {"data", "visibility", "inventory", "information"}

# Collective nouns the schema uses as the last segment, which pluralize irregularly.
IRREGULAR = {
    "history": "histories",
    "registry": "registries",
    "catalog": "catalogs",
    "queue": "queues",
    "audit": "audits",
    "result": "results",
    "stage": "stages",
    "status": "statuses",
    "summary": "summaries",
    "entry": "entries",
}

CLASS_TO_ACTION = {
    "sql-artifact": "rename",
    "code": "rename",
    "config": "rename",
    "doc-reference": "rename",
    "doc-prose": "report-only",
    "unclassified": "stop",
}


def relative(path: Path) -> str:
    """The repository-relative path as the contract writes it: forward slashes, no leading ``./``."""
    return path.relative_to(REPO_ROOT).as_posix()


def read_text(path: Path) -> str:
    return path.read_text(encoding="utf-8-sig", errors="replace")


def plural_target(table: str) -> str:
    """The plural snake_case target for one table name.

    Only the last segment is the count noun; the qualifiers before it name the thing being counted and do not move.
    A name whose last segment is already plural, or is not a count noun at all, comes back unchanged, which is how a
    table leaves the rename set without a hand-written exclusion list.
    """
    parts = table.split("_")
    last = parts[-1]

    if last in UNCOUNTABLE:
        return table

    if last in IRREGULAR:
        return "_".join(parts[:-1] + [IRREGULAR[last]])

    if last.endswith(("ss", "us", "is")):
        return "_".join(parts[:-1] + [last + "es"])

    if last.endswith("s"):
        return table

    if last.endswith("y") and len(last) > 1 and last[-2] not in "aeiou":
        return "_".join(parts[:-1] + [last[:-1] + "ies"])

    if last.endswith(("x", "z", "ch", "sh")):
        return "_".join(parts[:-1] + [last + "es"])

    return "_".join(parts[:-1] + [last + "s"])


def folder_table_name(folder: Path) -> str:
    """A table folder's name without the numeric ordering prefix (``18_waitlist_requests_queue``)."""
    return re.sub(r"^\d+_", "", folder.name)


def enumerate_tables() -> dict[str, str]:
    """Every table the artifact tree creates, mapped to the artifact that declares it.

    Read from the tree rather than a hand-written list, because the tree is what the rename has to keep working.
    """
    tables: dict[str, str] = {}

    for root_name in TABLE_ROOTS:
        root = REPO_ROOT / root_name
        if not root.is_dir():
            continue

        for folder in sorted(root.iterdir()):
            if not folder.is_dir():
                continue

            declared: set[str] = set()
            evidence = relative(folder)

            for script in sorted(folder.rglob("*.sql")):
                if script.name == "rollback.sql":
                    continue
                declared.update(
                    name
                    for name in CREATE_TABLE_RE.findall(read_text(script))
                    if name.upper() != "IF"
                )

            if not declared:
                declared = {folder_table_name(folder)}

            for name in sorted(declared):
                tables.setdefault(name, evidence)

    for root_name in SCRIPT_ROOTS:
        root = REPO_ROOT / root_name
        if not root.is_dir():
            continue

        for script in sorted(root.rglob("*.sql")):
            for name in CREATE_TABLE_RE.findall(read_text(script)):
                if name.upper() != "IF":
                    tables.setdefault(name, relative(script))

    return tables


def candidate_files() -> list[Path]:
    """Every file whose text could name a table, in a stable order."""
    extensions = CODE_EXTENSIONS | CONFIG_EXTENSIONS | SQL_EXTENSIONS | DOC_EXTENSIONS
    files: list[Path] = []

    for path in REPO_ROOT.rglob("*"):
        if not path.is_file():
            continue
        if any(part in SKIP_DIRECTORIES for part in path.relative_to(REPO_ROOT).parts):
            continue
        if path.suffix.lower() not in extensions:
            continue
        if path.resolve().relative_to(REPO_ROOT) in GENERATED_FILES:
            continue
        files.append(path)

    return sorted(files)


def classify(path: Path, line: str, in_backticks: bool, in_sql_fence: bool, is_line_label: bool) -> str:
    """Which class one hit belongs to, and therefore whether the rename may rewrite it.

    A document is the only place the answer is not decided by the extension: a name in backticks — on its own or as
    ``table.column`` — in a SQL fence, on a line that is about a schema, or inside a path is a reference; a name in an
    ordinary sentence is prose and stays. Anything this cannot decide is ``unclassified``, which stops ``--apply`` by
    design.
    """
    suffix = path.suffix.lower()

    if suffix in SQL_EXTENSIONS:
        return "sql-artifact"

    if suffix in CODE_EXTENSIONS:
        return "code"

    if suffix in CONFIG_EXTENSIONS:
        return "config"

    if suffix in DOC_EXTENSIONS:
        if in_sql_fence or in_backticks:
            return "doc-reference"

        if SQL_LINE_RE.search(line):
            return "doc-reference"

        if is_line_label:
            # A heading or a diagram line that starts with the name is naming the table, not using the words.
            return "doc-reference"

        if "/" in line:
            # A name inside a path names the artifact folder that will be renamed with it, which is a reference even
            # when the document lists paths rather than quoting them.
            return "doc-reference"

        if "|" in line:
            # A Markdown table row that names a table without quoting it could be a schema table or could be prose in
            # a comparison table. A person decides; the report is where they say so.
            return "unclassified"

        return "doc-prose"

    return "unclassified"


def backtick_spans(line: str) -> list[tuple[int, int]]:
    """The character ranges one line wraps in backticks, so a hit can be told from a quoted reference."""
    spans: list[tuple[int, int]] = []
    open_at: int | None = None

    for index, character in enumerate(line):
        if character != "`":
            continue
        if open_at is None:
            open_at = index
        else:
            spans.append((open_at + 1, index))
            open_at = None

    return spans


def find_references(table: str, files: list[Path]) -> list[dict[str, object]]:
    """Every hit of one table name, with its line, column, class and action."""
    pattern = re.compile(rf"\b{re.escape(table)}\b")
    references: list[dict[str, object]] = []

    for path in files:
        text = read_text(path)
        if table not in text:
            continue

        in_sql_fence = False

        for number, line in enumerate(text.splitlines(), start=1):
            fence = FENCE_RE.match(line)
            if fence:
                language = fence.group(1).lower()
                in_sql_fence = (not in_sql_fence) and language in {"sql", "mysql"}
                continue

            spans = backtick_spans(line)

            for match in pattern.finditer(line):
                quoted = any(start <= match.start() and match.end() <= end for start, end in spans)
                stripped = line.strip()
                label = stripped.startswith("#") or stripped.startswith(match.group(0))
                hit_class = classify(path, line, quoted, in_sql_fence, label)
                references.append(
                    {
                        "path": relative(path),
                        "line": number,
                        "column": match.start() + 1,
                        "class": hit_class,
                        "action": CLASS_TO_ACTION[hit_class],
                        "context": line.strip(),
                    }
                )

    return references


def build_report(mode: str, tables: dict[str, str]) -> dict[str, object]:
    files = candidate_files()
    entries: list[dict[str, object]] = []
    unchanged: list[str] = []

    for table, evidence in sorted(tables.items()):
        target = plural_target(table)

        if target == table:
            unchanged.append(table)
            continue

        references = find_references(table, files)
        entries.append(
            {
                "table": table,
                "newName": target,
                "declaredBy": evidence,
                "references": references,
                "referenceCount": len(references),
            }
        )

    by_class = {name: 0 for name in CLASS_TO_ACTION}
    by_action = {"rename": 0, "report-only": 0, "stop": 0}

    for entry in entries:
        for reference in entry["references"]:
            by_class[reference["class"]] += 1
            by_action[reference["action"]] += 1

    complete = by_class["unclassified"] == 0

    note_parts = [
        f"the artifact tree yields {len(tables)} tables",
        f"{len(entries)} of them have a plural target that differs from today's name",
        f"{len(unchanged)} are already plural or are not count nouns and are left alone",
    ]

    if len(entries) != REGISTER_TABLE_COUNT:
        note_parts.append(
            f"the register counts {REGISTER_TABLE_COUNT}, so the tree differs by {len(entries) - REGISTER_TABLE_COUNT}"
        )

    return {
        "generatedUtc": datetime.now(timezone.utc).replace(microsecond=0).isoformat().replace("+00:00", "Z"),
        "mode": mode,
        "setNote": "; ".join(note_parts) + ".",
        "unchanged": unchanged,
        "tables": entries,
        "counts": {"byClass": by_class, "byAction": by_action},
        "complete": complete,
    }


def write_report(report: dict[str, object]) -> None:
    json_path = REPO_ROOT / REPORT_JSON
    json_path.parent.mkdir(parents=True, exist_ok=True)
    json_path.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")

    counts = report["counts"]
    lines: list[str] = [
        "# Rename report — non-plural table names",
        "",
        f"Generated {report['generatedUtc']} in `{report['mode']}` mode.",
        "",
        report["setNote"],
        "",
        "## Counts",
        "",
        "| Class | Hits | Action |",
        "| --- | --- | --- |",
    ]

    for name, count in counts["byClass"].items():
        lines.append(f"| `{name}` | {count} | `{CLASS_TO_ACTION[name]}` |")

    lines.extend(
        [
            "",
            f"`complete`: **{str(report['complete']).lower()}** — a report is complete only when nothing is"
            " `unclassified`.",
            "",
            "## Tables",
            "",
            "| Table | Target | References |",
            "| --- | --- | --- |",
        ]
    )

    for entry in report["tables"]:
        lines.append(f"| `{entry['table']}` | `{entry['newName']}` | {entry['referenceCount']} |")

    prose = [
        {"table": entry["table"], **reference}
        for entry in report["tables"]
        for reference in entry["references"]
        if reference["class"] == "doc-prose"
    ]

    lines.extend(
        [
            "",
            "## Ordinary-word uses (reported, never rewritten)",
            "",
            "A person reads every row below and confirms the name is ordinary English rather than a reference."
            " This is the audit step 9.1 requires before `--apply` may run.",
            "",
            "| # | Table | Where | Context |",
            "| --- | --- | --- | --- |",
        ]
    )

    for index, reference in enumerate(prose, start=1):
        context = str(reference["context"]).replace("|", "\\|")
        lines.append(
            f"| {index} | `{reference['table']}` | `{reference['path']}:{reference['line']}` | {context} |"
        )

    unclassified = [
        {"table": entry["table"], **reference}
        for entry in report["tables"]
        for reference in entry["references"]
        if reference["class"] == "unclassified"
    ]

    lines.extend(
        [
            "",
            "## Undecided references (a person must classify these)",
            "",
            "| # | Table | Where | Context |",
            "| --- | --- | --- | --- |",
        ]
    )

    for index, reference in enumerate(unclassified, start=1):
        context = str(reference["context"]).replace("|", "\\|")
        lines.append(
            f"| {index} | `{reference['table']}` | `{reference['path']}:{reference['line']}` | {context} |"
        )

    lines.extend(
        [
            "",
            "## Applying",
            "",
            "1. Audit this report reference by reference, starting with the ordinary-word uses above.",
            "2. Prove the tool on a scratch database: rename it, deploy through `Database/DeployDatabase.cmd`, run"
            " the full suite, compare the store, restore it.",
            "3. Record that proof for this report:"
            " `python scripts/database/rename-tables.py --record-scratch-proof \"what the scratch run showed\"`.",
            "4. Only then `--apply`, and deploy through the same command.",
            "",
        ]
    )

    (REPO_ROOT / REPORT_MD).write_text("\n".join(lines), encoding="utf-8")


def load_report() -> dict[str, object]:
    path = REPO_ROOT / REPORT_JSON
    if not path.is_file():
        raise SystemExit(
            "no report to apply: run `--dry-run` first, audit it, then prove it on a scratch database."
        )
    return json.loads(path.read_text(encoding="utf-8"))


def record_scratch_proof(note: str) -> int:
    report = load_report()

    if not report.get("complete"):
        print(
            "refusing to record a proof: the report is not complete, so there is nothing to prove yet "
            "(an unclassified reference is a person's decision, not the scratch run's).",
            file=sys.stderr,
        )
        return 3

    proof = {
        "reportGeneratedUtc": report["generatedUtc"],
        "outcome": "passed",
        "recordedUtc": datetime.now(timezone.utc).replace(microsecond=0).isoformat().replace("+00:00", "Z"),
        "note": note,
    }

    path = REPO_ROOT / SCRATCH_PROOF
    path.write_text(json.dumps(proof, indent=2) + "\n", encoding="utf-8")
    print(f"recorded the scratch proof for the report generated {report['generatedUtc']} in {SCRATCH_PROOF}")
    return 0


def apply_report() -> int:
    report = load_report()

    if not report.get("complete"):
        print(
            "refusing to apply: the report has unclassified references, so the rename does not begin.",
            file=sys.stderr,
        )
        return 3

    proof_path = REPO_ROOT / SCRATCH_PROOF
    if not proof_path.is_file():
        print(
            "refusing to apply: no scratch-database proof is recorded. Rename the scratch store, deploy it, run the"
            " full suite, compare and restore it, then `--record-scratch-proof`.",
            file=sys.stderr,
        )
        return 3

    proof = json.loads(proof_path.read_text(encoding="utf-8"))
    if proof.get("reportGeneratedUtc") != report.get("generatedUtc") or proof.get("outcome") != "passed":
        print(
            "refusing to apply: the recorded scratch proof belongs to a different report, or did not pass.",
            file=sys.stderr,
        )
        return 3

    by_path: dict[str, list[dict[str, object]]] = {}
    for entry in report["tables"]:
        for reference in entry["references"]:
            if reference["action"] == "rename":
                by_path.setdefault(reference["path"], []).append(
                    {"table": entry["table"], "newName": entry["newName"], **reference}
                )

    rewritten = 0
    replacements = 0

    for path_text, references in sorted(by_path.items()):
        path = REPO_ROOT / path_text
        raw = path.read_bytes()
        had_bom = raw.startswith(b"\xef\xbb\xbf")
        text = raw.decode("utf-8-sig", errors="replace")
        lines = text.splitlines(keepends=True)

        by_line: dict[int, list[dict[str, object]]] = {}
        for reference in references:
            by_line.setdefault(reference["line"], []).append(reference)

        for number, references_on_line in by_line.items():
            line = lines[number - 1]
            for reference in references_on_line:
                old = str(reference["table"])
                new = str(reference["newName"])
                line, count = re.subn(rf"\b{re.escape(old)}\b", new, line)
                if count == 0:
                    raise SystemExit(
                        f"line {number} of {path_text} no longer carries '{old}', so the report is stale:"
                        " re-run the dry run."
                    )
                replacements += count
            lines[number - 1] = line

        path.write_text("".join(lines), encoding="utf-8-sig" if had_bom else "utf-8", newline="")
        rewritten += 1

    renamed_folders = 0
    for root_name in TABLE_ROOTS:
        root = REPO_ROOT / root_name
        if not root.is_dir():
            continue
        for folder in sorted(root.iterdir()):
            if not folder.is_dir():
                continue
            name = folder_table_name(folder)
            for entry in report["tables"]:
                if entry["table"] == name and entry["newName"] != name:
                    folder.rename(folder.with_name(folder.name.replace(name, str(entry["newName"]))))
                    renamed_folders += 1
                    break

    print(
        f"applied: {replacements} references across {rewritten} files, {renamed_folders} table folders renamed."
        " Deploy through Database/DeployDatabase.cmd; this tool never writes a store."
    )
    return 0


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(
        description="Report, and only when proved, rewrite the store's non-plural table names (DB-002)."
    )
    modes = parser.add_mutually_exclusive_group()

    modes.add_argument("--dry-run", action="store_true", help="write the report and change nothing")
    modes.add_argument("--apply", action="store_true", help="rewrite every reference the report marks rename")
    modes.add_argument(
        "--record-scratch-proof",
        metavar="NOTE",
        help="record that the current report was proved on a scratch database",
    )

    args = parser.parse_args(argv)

    if args.dry_run:
        report = build_report("dry-run", enumerate_tables())
        write_report(report)
        counts = report["counts"]["byClass"]
        print(
            f"dry run: {len(report['tables'])} tables to rename, {sum(counts.values())} references,"
            f" {counts['unclassified']} unclassified. Report: {REPORT_JSON.as_posix()}"
        )
        return 0 if report["complete"] else 2

    if args.apply:
        return apply_report()

    if args.record_scratch_proof is not None:
        return record_scratch_proof(args.record_scratch_proof)

    parser.print_usage(sys.stderr)
    print(
        "choose --dry-run, --record-scratch-proof <note> or --apply; no store is ever written by this tool.",
        file=sys.stderr,
    )
    return 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
