# Contract: rename tool report

**Owner proposal**: DB-002 · **Requirements**: FR-021, FR-022, FR-023, FR-024, FR-025 · **Plan steps**: 9.1, 9.2, 9.3

The report is the contract between the tool, the person who audits it, and the `--apply` mode that refuses to run until the audit passes. A dry run that leaves any reference unclassified is the outcome of the step, not a warning.

## Modes

| Mode | Behaviour | Exit code |
| --- | --- | --- |
| `--dry-run` | enumerate every reference for every table, classify it, write the report. Change nothing. | `0` when nothing is `unclassified`; `2` when any reference is `unclassified` |
| `--apply` | rewrite every reference whose action is `rename`. Refuses to start while any reference is `unclassified`. | `0` on success; `3` when refused |
| neither | print usage | `1` |

`--apply` must also refuse while the scratch-database proof for the current report has not been recorded, so the owner's condition cannot be skipped by using the flag first.

## Table set

Read from the artifact tree under `Database/Tables`, `Database/Mock/Tables`, `Database/Bootstrap` and `Database/Seeds`, never from a hand-written list. Each table's target name is its plural snake_case form. When the tree yields a different set from the register's 37, the tree governs and the report records the difference in its `setNote` field.

## Report document

One JSON document, path `tools/rename-report.json` by default, with a human-readable companion at `tools/rename-report.md`.

| Field | Type | Meaning |
| --- | --- | --- |
| `generatedUtc` | string | ISO 8601 timestamp of the run |
| `mode` | string | `dry-run` or `apply` |
| `setNote` | string or null | the difference from the register's set, when there is one |
| `tables` | array | one entry per table, described below |
| `counts` | object | totals by class and by action |
| `complete` | boolean | true only when no reference has class `unclassified` |

### `tables[]`

| Field | Type | Meaning |
| --- | --- | --- |
| `table` | string | the current table name, for example `waitlist_requests_queue` |
| `newName` | string | the plural snake_case target |
| `references` | array | one entry per hit, described below |
| `referenceCount` | integer | `references.length`, so a reader can compare tables without walking the arrays |

### `tables[].references[]`

| Field | Type | Meaning |
| --- | --- | --- |
| `path` | string | repository-relative path with forward slashes |
| `line` | integer | one-based line number |
| `column` | integer | one-based column where the name starts |
| `class` | string | `sql-artifact`, `code`, `config`, `doc-reference`, `doc-prose`, `unclassified` |
| `action` | string | `rename`, `report-only`, `stop` |
| `context` | string | the matched line, trimmed, for a human to audit |

### Class to action

| Class | Action | Reason |
| --- | --- | --- |
| `sql-artifact` | `rename` | a `create.sql`, `rollback.sql`, bootstrap, seed or aggregate script names a real table |
| `code` | `rename` | C#, XAML, CMD or PowerShell names a real table |
| `config` | `rename` | JSON or YAML that configures a store names a real table |
| `doc-reference` | `rename` | a document or specification names a real table in backticks, in a SQL fence or in a schema table cell |
| `doc-prose` | `report-only` | the name is ordinary English inside a sentence, and rewriting it would corrupt the sentence |
| `unclassified` | `stop` | the tool cannot decide, so a person must |

## `counts`

```json sketch tools/rename-report.json
{
  "counts": {
    "byClass": { "sql-artifact": 0, "code": 0, "config": 0, "doc-reference": 0, "doc-prose": 0, "unclassified": 0 },
    "byAction": { "rename": 0, "report-only": 0, "stop": 0 }
  },
  "complete": false
}
```

`complete` is `true` only when `byClass.unclassified` is zero. A report with `complete: false` is the finished output of a run that found something a person must decide.

## What the run must demonstrate before the real rename

| Step | Evidence |
| --- | --- |
| 9.1 | a dry-run report with `complete: true` over the current tree, reviewed reference by reference for the prose calls |
| 9.2 | a scratch database renamed, deployed through `Database/DeployDatabase.cmd`, the full suite run green, the store compared, then restored |
| 9.3 | after `--apply` and a real deployment, the tool run again reporting zero references, and the deployment tool reporting no drift |

## Invariants

1. The tool never writes a store. It rewrites files. Every write to a store goes through `Database/DeployDatabase.cmd`, which copies to `{database}_backup` before its first statement.
2. A table name inside a comment, a string literal or a document is reported and classified, never rewritten blindly.
3. Every reference the tool changes appears in the report, so the count of rewritten files can be checked against the report before the change is committed.
4. No hand rename and no find-and-replace across the tree, at any step.
