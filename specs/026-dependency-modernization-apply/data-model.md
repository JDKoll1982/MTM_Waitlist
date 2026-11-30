# Data Model: Dependency and Modernization for the Generic Work Center and New Request Workflows

**Feature**: `specs/026-dependency-modernization-apply`

This feature adds no table and changes no column. It introduces one read result, one audit-test record and one tool record, and it changes the name of an existing artifact type. Everything else it touches keeps its shape.

## New: Active Request Match

The zero-or-one answer the store gives when asked whether an active request already exists for the same building, work center, item and input value (`FR-003`). It is a read result. It creates nothing.

| Field | Source | Notes |
| --- | --- | --- |
| `public_id` | `waitlist_requests_queue.public_id` | identifies the existing request the operator is being refused against |
| everything the caller's duplicate result already carries | the same row shape `sp_waitlist_request_get` returns | the caller hands this entity to `WaitlistRequestSubmitResult.DuplicateWarning`, exactly as the in-memory path does |

**Cardinality**: zero rows means no active match and the submission continues. One row means a duplicate. More than one row is impossible by construction: the procedure filters on the four key values and an active-state predicate and carries `LIMIT 1`.

**Validation rules drawn from the requirements**

1. A failed, thrown or timed-out read is treated as zero rows (`FR-005`). The caller must not surface a failure state to the operator.
2. The match predicate is the same active-state predicate `sp_waitlist_request_list` uses for its open-only rule, so one request cannot be active to the duplicate check and closed to the board.
3. The in-memory check stays ahead of the store read as a fast path (`FR-004`), so a request raised on this workstation is refused without a round trip.
4. The procedure takes no privilege beyond what the existing request reads hold, and uses no dynamic SQL (`FR-006`).

**Lifecycle**: none. The read has no state between calls.

## New: Deployment Exclusion Entry

One row of the audit test's per-statement account for a SQL statement that stays in the deployment tool's C# (`FR-026`, `FR-027`).

| Field | Meaning |
| --- | --- |
| `file` | repository-relative path, for example `MTM_Database_Deployment.Core/Services/DatabaseBackup.cs` |
| `ordinal` | which statement in that file, counted in source order |
| `purpose` | one line saying what the statement does, in plain words |
| `disposition` | `moved-to-artifact` or `justified-in-code` |
| `reason` | required when the disposition is `justified-in-code`; says why the statement cannot become a procedure |

**Validation rules**

1. The set of entries covers every statement in the three files the register names: `AppliedSeedLedger.cs` (3), `DatabaseBackup.cs` (13), `Service_MySqlGateway.cs` (2). That is 17 statements, and 17 entries.
2. An entry whose statement no longer exists fails the audit, the same way `EverySchemaToolAllowlistEntryIsStillAccurate` fails a stale file entry today.
3. A statement that stays in code keeps the existing quoting and escaping helper, and gains no path where a request-supplied value becomes statement text (`FR-028`).
4. Success is "every statement accounted for". It is never "no statements in code" (`FR-027`).

**State transitions**: an entry starts as `justified-in-code` only if the statement cannot move. When step 10.2 moves a statement, its entry changes to `moved-to-artifact` and its `reason` is removed. An entry with a disposition and no matching statement is a build failure.

## New: Rename Reference

One hit the rename tool reports for one table name (`FR-021`).

| Field | Meaning |
| --- | --- |
| `table` | the current table name |
| `new_name` | the plural snake_case target |
| `path` | repository-relative file path |
| `line` | one-based line number |
| `column` | one-based column where the name starts |
| `class` | `sql-artifact`, `code`, `config`, `doc-reference`, `doc-prose` or `unclassified` |
| `action` | `rename`, `report-only` (prose) or `stop` (unclassified) |
| `context` | the matched line, trimmed, so a human audits the classification |

**Validation rules**

1. Only `unclassified` stops the run, and the report is the outcome when it does (`FR-022`).
2. `doc-prose` is reported and never rewritten: a table name that is an ordinary English word in a sentence is not a reference.
3. The table set is read from the artifact tree, not from the register's count, so a dry run that finds a different set governs and the difference is recorded.
4. The tool's `--apply` mode refuses to run while any reference is `unclassified`.

**State transitions**: none per reference. The run as a whole moves `dry-run` to `applied` only after the scratch-database proof in step 9.2 has passed.

## Changed: Table Artifact

An existing artifact whose name changes (`FR-023`). Its structure stays as it is.

| Aspect | Before | After |
| --- | --- | --- |
| folder under `Database/Tables` or `Database/Mock/Tables` | numeric prefix plus the current table name, for example `01_core_users_profiles` | the same prefix plus the plural snake_case name |
| `create.sql` | DDL naming the current table | DDL naming the new table |
| `rollback.sql` | drop of the current table | drop of the new table |
| `AllTables.sql` | concatenation naming the current tables | regenerated concatenation naming the new tables |
| seeds, mirror procedures, deployment-tool discovery, scripts, documents | name the current tables | name the new tables |
| references in specifications | name the current tables in fences and backticks | renamed as references; ordinary-word prose reported only |

**Validation rules**

1. A stale reference anywhere in the solution fails `FR-025`, and the deployment tool must report no drift.
2. No hand rename and no find-and-replace across the tree. Folder name, DDL, aggregate, seeds and documents all come from one tool run.
3. A rename reaches a store only through `Database/DeployDatabase.cmd`, which copies to `{database}_backup` before its first statement (`FR-024`).

## Changed: Stored Procedure Artifact

Two existing procedures change from a loose file to the folder convention (`FR-019`). No parameter, body or grant changes.

| Procedure | Before | After |
| --- | --- | --- |
| `sp_Dunnage_Parts_Insert` | `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert.sql` | `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert/create.sql` plus `rollback.sql` |
| `sp_Dunnage_Types_Insert` | `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Types_Insert.sql` | `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Types_Insert/create.sql` plus `rollback.sql` |

**Validation rules**

1. Each rollback restores the schema to what it was before the create script ran, which for a create-or-replace procedure means dropping the procedure and, where the create script introduced one, restoring the prior definition.
2. The four `All*.sql` aggregates gain no rollback sibling (`FR-020`). They are regenerated concatenations of artifacts that already carry one.
3. `Service_ObjectCatalog` discovers one folder per object and reads its `create.sql`, ignoring aggregates, so the repack is what the tool already expects.

## Entities the feature reads but does not change

| Entity | Where it lives | Why it appears here |
| --- | --- | --- |
| Work Center availability | `MTM_Waitlist.Settings/Models/RequestJobPartAvailability.cs`, read through `Services/RequestJobAvailabilityProvider.cs:60` | the current job FR-001 compares against the captured job |
| Captured job | `MTM_Waitlist.Waitlist.NewRequest/Models/NewRequestFlowState.cs:176` (`ActiveSetupJobId`) | the job the draft was filled from |
| Picture configuration | read in batch through `IImageOverrideReadService.GetOverridesByScopeAsync("work_center")` | FR-007's one read per page load |
| Part completion and sequence reads | `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs` | FR-009's two reads started together |
| Convention finding | the convention export's CSV and JSON | the measurement this feature reduces, never a runtime entity |
| AI surface item | `.github/agents`, `.github/skills`, `.specify/extensions.yml`, `.specify/companion.yml` | FR-046's removal, and FR-048's report-only investigation |

## Relationships

- One Active Request Match belongs to one existing request, and is produced by one call with four key values. It has no relationship to the in-memory fast path beyond both answering the same question.
- One Deployment Exclusion Entry names one statement in one file. Many entries per file.
- One Rename Reference names one table hit in one file. Many references per table, and the largest tables carry the most.
- One Table Artifact has exactly one `create.sql` and one `rollback.sql`. One Stored Procedure Artifact, after this change, has the same pair.
