# MTM_Waitlist Database Ruleset

## Decision Lock
This document applies your completed naming conventions and database architecture decisions as hard requirements for MySQL Server 8.0 schema work.

## Engine and Environment
- MySQL Server 8.0 (8.0.46 on both the plant host and the local development instance).
- MySQL Workbench 8.0 is the client used to inspect and query the stores. MAMP is retired and is not part of this
  environment.
- utf8mb4 / utf8mb4_unicode_ci.
- Separate dev/test/prod databases.
- Production identity/session data stays production-only.
- Non-prod must use masked/synthetic data.

## Naming Standards (Locked)
- Table names: plural, lowercase snake_case, structured module pattern:
- `{category}_{table}_{action_or_purpose}`
- Primary key column: `id`.
- Public UUID column: `public_id`.
- FK column format: relationship descriptor + `_id` (for example, `user_id`, `workstation_id`).
- UTC datetime suffix: `_utc`.
- Boolean prefix: `is_` or `has_`.

## Constraint and Index Naming
- PK naming: MySQL default (`PRIMARY`).
- FK naming: `fk_<from_table>_<to_table>_<column>`.
- Unique naming: `uq_<table>_<column_or_purpose>`.
- Index naming: `idx_<table>_<column_or_purpose>`.
- Composite index ordering: left-to-right by filter/selectivity.
- MySQL identifier max length: 64 characters (hard limit for key/constraint/index names).
- If a generated constraint/index name exceeds 64 characters, shorten descriptive middle segments while preserving required prefixes and meaning.

## Allowed and Banned Terms
- Allowed abbreviations: `id`, `utc`, `mac`, `ip`, `rbac`, `uuid`.
- Banned abbreviations: `cfg`, `usr`, `ws`, `sess`, `rpt`.
- Banned words: `class`, `delete`, `order`.
- Approved exceptions:
  - `value_type` is explicitly accepted.
  - `order` is allowed where it forms the domain compound `work_order` (for example `work_order`,
    `normalized_work_order`, `open_work_order_quantity`), because that is established Infor Visual
    vocabulary. A bare `order` identifier is still banned.

## Core Startup Tables
- `core_users_profiles`
- `core_computers_registry`
- `auth_roles_catalog`
- `auth_roles_assignments`
- `auth_sessions_tokens`
- `ops_startup_logs`
- `config_settings_values`
- `config_settings_history`

## Session and Security
- Session tokens: salted hash + metadata only, never plaintext.
- Session validity checked against DB UTC source via function call.
- Workstation identity relies on normalized hostname + MAC fields.

## Data Lifecycle and Auditing
- Hard delete policy for primary records.
- Use `_history` tables for change auditability.
- Retention windows are dynamic settings values from `config_settings_values`.

## Settings Scope and Resolution
- Settings are persisted in `config_settings_values`; changes are recorded in `config_settings_history`.
- Supported scope types are `workstation`, `all_users`, `role`, `user`, `admin`, and `developer`.
- Scope resolution is ordered from fallback to override:
  `workstation` -> `all_users` -> `role` -> `admin` -> `developer` -> `user`.
- **The order is the corrected one, re-ranked by 006-user-management-and-permissions (T006).** The `role` scope is
  new, and `user` moved from third to last so that **a person's own value wins**: before the re-rank an `admin` or
  `developer` row outranked the value chosen for the person themselves, and the person's own choice was silently
  overridden with nothing reporting it. `fn_config_settings_scope_rank` is the one place the numbers live, and the
  effective read keeps taking the highest-ranked applicable row.
- The re-rank ships **before** the first per-person permission row is ever written (T054), because a row written
  under the old order would read as if it had no effect. That ordering is a gate rather than advice.
- `scope_key` is required and is `workstation:<id>`, `all_users`, `role:<role_code>`, `user:<id>`, `admin`, or
  `developer`.
- A **role baseline** is one `role`-scoped row per permission per role, keyed `role:<role_code>` with
  `value_type` `bool`. It is shipped as data by `Seeds/seed_permission_role_baselines`, so what a role may do is
  changed without a code change. A **person permission value** is a `user`-scoped row in the same table, written
  only when the person's answer differs from their role's baseline, and it is written through
  `sp_config_permissions_user_set` rather than through `sp_config_settings_upsert`.
- Workstation and user scopes use `workstation_id` and `user_id` foreign keys respectively.
- Admin and developer scope writes require role authorization; raw secrets must remain outside the settings table.
- Effective reads must use `sp_config_settings_get_effective`; writes must use `sp_config_settings_upsert`, except
  the permission writes named above, which have their own procedures and their own history record.
- **A value row cannot be deleted and still be recorded.** `config_settings_history.config_setting_id` is a foreign
  key to `config_settings_values.id`, so a removal cannot write a history row naming the row it removed. A reversal
  therefore restores the *value* that was in force rather than the absence of a row.

## Part Picture Storage (008-part-pictures)

Every part the application can name may carry a picture of its own, kept apart by system so a Visual part and a WIP
part that share a number are two pictures. The store already held what this needed; what follows is what the feature
added or changed inside it.

- **The five `config_images_locations.scope` values** are `request_item`, `request_category`, `work_center`,
  `visual_part` and `wip_part`. The column and the unique key `uq_config_images_locations_scope_item` are unchanged:
  a part picture is one row per scope-and-item, exactly as a request-item picture always was. A part is identified by
  its system and its number together, never by the part number alone, so the two part scopes are two rows.
- **`config_images_locations_history` is new** and is the change record FR-027 asks for: nine columns, a
  `uq_config_images_locations_history_public_id` unique key, an `idx_config_images_locations_history_scope_item`
  index, and two `ON DELETE SET NULL` foreign keys so a record outlives the row it describes. A row is written in the
  same transaction as the write it records — a first picture carries a null predecessor, a replacement carries the
  path it replaced — by `sp_config_images_locations_insert` and `sp_config_images_locations_update`, and it is read
  through `sp_config_images_locations_history_get`. No application code writes it.
- **The layout inside the configured root** is compiled, while the root itself stays a setting. Every picture sits
  inside a collection folder: `Waitlist` (everything the application pictures for its own screens, one folder per
  kind inside it), `Visual` and `WIP` (the two part systems). Inside a part collection a picture is kept in the
  folder its part number's prefix decides — `MMC`, `MMF`, `FGT` — with `Categorized Parts` as the catch-all for a
  number no prefix recognises, and the file is named after the part. What makes a recorded value portable is that it
  is stored **relative** to the root, not that these folders are configurable: a value is read against whichever
  root the plant is configured with, so a picture recorded under a drive letter resolves under a UNC path.
- **The three kinds inside the application's own collection have their own folders**, named for their scopes
  verbatim. That is what settles the case-only collision between the item `other` and the category `Other`: neither
  name is changed, and neither can resolve to the other's file (FR-038).
- **The move of everything already stored** is `sp_config_images_locations_paths_move`, which rewrites each
  recorded path and reports through affected rows, with its own paired `rollback.sql`; the files themselves are
  moved by `scripts/database/Move-PartPictureLayout.ps1`. **The seed that used to pair the row move is retired**
  (`Seeds/seed_picture_layout_move`, removed with its block in `AllSeeds.sql`): the application defaults out on
  first use, so no migration is needed to reach a working default, and a row whose file is absent already falls
  back to the application's own no-image path. `AllTables.sql`, `AllSPs.sql` and `AllSeeds.sql` are regenerated in
  the same change, and the schema is proved by `Database/Validation/part_pictures_schema/validate.sql`.
- **A replaced picture is kept, then cleaned up.** The storage service copies the picture it replaces into an
  `Archive` folder beside it, and the startup cache step removes an archived file once
  `image_storage.archive_keep_days` days have passed. The period is a stored setting owned by the storage screen and
  defaults to ninety days (FR-037); it is not compiled into the application.
- **The picture entitlement was widened, the storage entitlement was not.** `permission.settings.part_pictures`
  becomes 1 for `role:setup_lead` and `role:plant_manager` as well as the IT Department and Developer, while
  `permission.settings.storage_paths` keeps its members: the folders stay with IT Department and Developer (FR-017,
  FR-025). Both live in `Seeds/seed_permission_role_baselines`, whose rollback restores exactly the two changed rows.

## Artifact Layout and Release Governance
- Use a file-per-artifact layout under `Database/`.
- Bootstrap database creation lives in `Database/Bootstrap/create_database.sql`.
- Table and column description updates live in `Database/Bootstrap/update_table_descriptions.sql`.
- Updating `Database/Bootstrap/update_table_descriptions.sql` is mandatory whenever any SQL artifact is added, modified, or removed under `Database/`.
- Table artifacts live in `Database/Tables/<table_name>/create.sql` and `rollback.sql`.
- Stored procedure artifacts live in `Database/StoredProcedures/<procedure_name>/create.sql` and `rollback.sql`.
- View artifacts live in `Database/Views/<view_name>/create.sql` and `rollback.sql`.
- Seed artifacts live under `Database/Seeds/Clean/<seed_name>/` or `Database/Seeds/Migrate/<seed_name>/`, each with
  `create.sql` and `rollback.sql`. The folder is the seed's deployment scope, not a taste: a `Clean` seed shapes a
  database that is being created and may empty the tables it owns, and a `Migrate` seed is brought to a store that
  already holds data and must never empty a table. The deployment tool offers a `Clean` seed only when the target
  database holds no tables.
- Validation artifacts live in `Database/Validation/<validation_name>/validate.sql`.
- The reviewed SQL artifacts are the source of truth and are run as files; there is no FluentMigrator runner
  and no migration-runner layer in this repository.
- Production rollout: manual DBA-reviewed promotion with rollback prepared.
- Naming drift in SQL must fail CI/PR checks.
- Exceptions require explicit written approval in PR notes.

### Review note — rollback-only artifact folders (approved 2026-09-20)

Some folders under `Database/Tables/` hold **only** a `rollback.sql` and no `create.sql`. That is by design, not a
truncated artifact, and it must not be "tidied" away:

- `Database/Tables/20_mock_master_tables_registry` through `27_mock_request_types` are the retained drops for the
  retired in-database `mock_*` tables; `Database/Tables/28_waitlist_request_types` and
  `29_waitlist_request_subtypes` are the same pattern for the retired request-type catalog. The objects are gone
  from the schema, and the only remaining obligation is that an environment promoted from an older build still has
  a reviewed statement that removes them.
- These folders are deliberately exempt from the retired-symbol audit — `rollback.sql` **is** the drop statement for
  a retired object, so naming a removed object there is the record *of* the removal, not a stale reference
  (`MTM_Waitlist.Tests/Module_Mock/RetiredSymbolAuditTests.cs`, `IsExemptFromSqlAudit`). The matching instances are
  listed under the "Retired objects" sections of `Database/Bootstrap/update_table_descriptions.sql`.
- A rollback-only folder creates nothing, so it is **not** a duplicate of any create artifact and is outside the
  duplicate-object rule the retired `validate-database-schema.ps1` used to check: two folders under one kind that
  both create the same object name is still the defect, and it is now caught by review rather than by a script.
- The same convention applies to retired procedures under `Database/StoredProcedures/`.

### Review note — the installer and the validator are gone; one tool replaces them (approved 2026-11-16)

`Database/install_local_database.bat`, `Database/install_local_database.vbs` and
`.github/scripts/validate-database-schema.ps1` were deleted. The two review notes below record what they did wrong;
they are kept as history, not as instructions, and the switches they describe (`-ApplySchema`, `-ApplySeeds`) no
longer exist.

- A store is created or brought up to date with **one** tool: `Database/DeployDatabase.cmd` (a double-clickable
  launcher) or `dotnet run --project MTM_Database_Deployment`. It reads the artifact folders named above, shows
  every difference on a review page, and writes only when the operator presses Save.
- **It copies the chosen database into `{database}_backup` before its first statement**, in both modes, and stops
  without writing if a copied table does not hold every row of its source. On a host with binary logging off this
  copy is the only undo a deployment has.
- There is no repair path. There is no switch that migrates a store as a side effect of checking it. The failure
  mode those two review notes describe cannot recur, because nothing checks a store without the operator reading
  what it is about to do.
- Guide: `docs/guides/guides-database-deployment-tool.md`.

### Review note — validation never writes seed data (approved 2026-09-27)

`.github/scripts/validate-database-schema.ps1` used to apply every `Database/Seeds/**/create.sql` file whenever
validation passed, and again after a failed repair attempt. That made a read-only check into a writer:
`seed_dev_masked_baseline` truncates and rewrites `core_users_profiles`, `auth_roles_catalog`,
`auth_roles_assignments`, `config_settings_values` and `core_computers_registry`. Because the script points at
whatever store its connection strings name — and in `.github/workflows/database-schema-validation.yml` those are
secrets pointing at a real store — a pull request touching any `Database/**/*.sql` file silently replaced that
store's accounts, their credentials and the permission baselines. A credential set by hand survived only until the
next validation run.

- Seed application is now opt-in: pass **`-ApplySeeds`** to populate a store. Validation on its own writes nothing.
- The same switch gates the seed step of the install path, so a repair run no longer populates either.
- A schema that validates needs no seed data to be judged, so nothing is lost by the default. A store that is
  installed and wants data is the case the switch exists for.

### Review note — a seed must run after the seed that truncates its table (2026-11-15)

`AllSeeds.sql` is one file and its statements run in order, so **a seed that writes into a table another seed
truncates must come after that truncating seed**. A seed that ran first was silently undone, which is how a freshly
installed store came up with no `image_storage.*` rows at all:

- `seed_config_image_storage_settings` wrote its four picture-storage overrides, and `seed_dev_masked_baseline`
  then truncated `config_settings_values` and wrote its own baseline over the top. The overrides were gone by the
  end of the seed phase, and every consumer fell back to the shipped defaults without saying so.
- The four rows now sit **after** the baseline in `AllSeeds.sql`, and the seed **upserts** rather than truncating,
  so re-running it can never remove a setting another seed owns.
- `Validation/settings_schema/validate.sql` now reports each of the four as a missing plant preference, so the
  installer's validation step fails loudly if the ordering is ever broken again.
- The seeded folder path is the plant share (`AppStoragePaths.ImagesRootDefault`), not the retired `X:` mapping: a
  drive letter means nothing on a machine that has no mapping, and the settings value overrides the shipped default
  wherever it is written.

### Review note — seeds are split into clean and migrate (approved 2026-11-30)

The truncating baseline was previously kept out of every deployment by a `seed_dev_` name prefix, which meant a
store the tool built came up with no role catalogue at all and first-run account creation failed with
`mtm_role_catalog_empty`. The exclusion is replaced by an explicit deployment scope:

- `Database/Seeds/Clean/<seed>/` holds seeds that shape a database being created from nothing and **may** truncate
  the tables they own. `seed_dev_masked_baseline` is the only one today.
- `Database/Seeds/Migrate/<seed>/` holds every other seed. These are the ones the "a seed inserts only what is
  missing" rule applies to, and they must never truncate.
- The tool offers a `Clean` seed only when the chosen database holds no tables, and a rebuild — which drops and
  recreates the database — is a clean install by definition, so it runs `Clean` first and `Migrate` after.
- `DeploymentTreeAuditTests` enforces both halves: no `Migrate` seed may contain `TRUNCATE`, and a `Clean` seed that
  contains none belongs in `Migrate` instead.
- `Database/Seeds/AllSeeds.sql` is the clean-install aggregate; `Database/Seeds/Migrate/AllMigrateSeeds.sql` is the
  subset an existing store is brought up to date with. Both are regenerated concatenations, and
  `DatabaseAggregateRegistrationTests` fails once a seed is added without rebuilding them.

### Review note — validation never migrates a store either (2026-10-16)

`.github/scripts/validate-database-schema.ps1` had the same defect one step worse. When its schema check found a
gap it applied the object files — and the bootstrap — without being asked, and `Database/Bootstrap/create_database.sql`
begins with `DROP DATABASE IF EXISTS mtm_waitlist;` (its own header: "the FIRST step of the fresh-store path, and
only that"). Pointed at an existing store that was merely one deploy behind, the repair path therefore **dropped
that store and recreated every table empty**. It did exactly that on 2026-10-16 to the plant's live `mtm_waitlist`. The store was restored from the Mock
service's own 01:00 backup — the only copy that exists, because MySQL binary logging is off on that host, so there
is no point-in-time recovery and nothing closer than the last daily dump. Nothing is known to have written to the
store between that backup and the incident, so the recovered state is believed complete; what matters here is the
mechanism, which is data loss on a store somebody is using, and a checking tool must never be able to do that.
- **Schema repair is now opt-in**: pass **`-ApplySchema`** to migrate the named store. A run without the switch
  reports the gap count and exits non-zero instead of writing.
- **The bootstrap applies only when the database is genuinely absent** (`Test-DatabaseExists`), so the
  `DROP DATABASE IF EXISTS` it starts with always has nothing to remove. The fresh-store path is unchanged, because
  a missing database is the case the bootstrap exists for.
- **Ordering was a second hazard the same change removes.** Because a repair applied the object files exactly as
  written, a repository change that renames a column and updates the routines that name it was applied as
  routines-first on any store that still had the old column — which is the ordering the owner's own comparison warns
  about (`docs/operations/operations-database-live-and-mock-updates.md` Part 1, "Apply 1.1 before 1.3"). Repair no longer happens as a side effect
  of a check, so the two are applied deliberately and in order.
- Default-run behaviour on a current store is unchanged: it validates, reports, and exits 0. A store that is behind
  now says so instead of being silently migrated under the person checking it.

### Review note — the `mtm_mock` mirror schema lives only under `Database/Mock/`

- The six `visual_*_result` mirror tables, their `_stage` twins and the `sp_visual_*` procedures are defined
  **once**, under `Database/Mock/Tables`, `Database/Mock/StoredProcedures` and `Database/Mock/Seeds`.
- `Database/Tables/AllTables.sql` does **not** list any `mtm_mock` object; the mirror ships through the generated
  `Database/Mock/All*.sql` masters.
- The `2x_mock_*` folders under `Database/Tables/` are the rollback-only retired-object drops above and create
  nothing, so no mirror object is defined twice. The folder names invite the opposite conclusion; this note is the
  record that the opposite conclusion is wrong.

### Review note — generated master lists for the `mtm_mock` cache (approved 2026-09-11)

The rule above that a master list is "hand-maintained" does not fit the `mtm_mock` cache, so the deviation is
recorded here rather than left implicit (task T121 of `specs/001-module-mock-visual-fallback`):

- **Deviation.** `Database/Mock/AllTables.sql`, `Database/Mock/AllSPs.sql` and `Database/Mock/AllSeeds.sql`
  are **generated**, not hand-maintained, by `Database/CopilotScripts/build_mtm_mock_masters.ps1`, which
  concatenates the file-per-artifact `create.sql` sources in dependency order.
- **Why.** The cache ships one mirror table and one stage twin per read shape, plus that shape's `get` and
  `refresh`, through the same file-per-artifact
  convention the rest of `Database/` uses. Hand-copying those bodies into a second place is exactly the drift
  the naming rule exists to prevent, and it is unreviewable in a diff: a change to one artifact would have to
  be mirrored by hand in an aggregate no one reads line by line.
- **Why it is safe.** The generator is not a build-time code path — the master lists are committed files and a
  DBA reviews them exactly as before. `-Check` regenerates in memory and exits non-zero when a committed list
  is stale, which is the staleness gate `verify_mtm_mock_deploy.ps1` runs, so a hand-edited or forgotten list
  fails instead of shipping.
- **Scope.** `mtm_mock` only. The aggregates for the internal stores
  (`Database/Tables/AllTables.sql`, `Database/StoredProcedures/AllSPs.sql`, `Database/Seeds/AllSeeds.sql`) stay
  hand-maintained and are edited directly.
- **Still mandatory, unchanged.** Every artifact continues to ship `create.sql` + `rollback.sql` in the same
  change and to be registered in `Database/Mock/Bootstrap/update_table_descriptions.sql`.

## Waitlist Request Persistence Guidance
- For waitlist request persistence work, prefer the existing MySQL stored-procedure pattern and current operational tables before introducing new schema objects.
- Reuse the established helper-server execution style (`MySqlHelperServer` + parameterized stored procedures / SQL) instead of creating ad hoc direct SQL wiring in each feature service.
- A new table is allowed only when the workflow clearly requires a distinct domain model that cannot be represented by the current operational data model without breaking invariants.
- All new or modified SQL artifacts must still follow the file-per-artifact convention and must update `Database/Bootstrap/update_table_descriptions.sql` when applicable.
- Blockpoint: do not duplicate persistence logic across feature services; centralize the request creation contract through the helper-server pattern and make any new stored procedure contract explicit in the repo documentation before implementation.

### What the card layout work added (012-waitlist-card-layout, recorded 2026-10-10)

The waitlist card redesign added **two nullable columns and one stored procedure**, and nothing else. Both columns
are on the existing `waitlist_requests_queue` table (`Database/Tables/18_waitlist_requests_queue/`, `create.sql` with
`rollback.sql` beside it):

- **`handler_status VARCHAR(32) NULL`** — the one condition the assigned material handler has reported against the
  request: one of the four verbatim condition strings, or NULL when none is set. It is **deliberately separate from
  `status`**, because the card has to keep reading the lifecycle word underneath a reported condition; a condition is
  never written over the lifecycle status.
- **`answers_json JSON NULL`** — the answers a request captured **beyond** `input_value`, as a label-to-value map
  keyed by the declared field label the Item asked under. It exists because `input_value` holds exactly one answer
  and two Items now ask more than one question. It follows the schema's existing structured-declaration pattern
  (`detail_fields_json`, `options_json`).

**`sp_waitlist_request_handler_status_update`** is the new procedure: it writes `handler_status` and returns its
affected-row count, so a lost race is reported rather than shown as success. It is gated on the expected material
handler, and the gate is never relaxed — an absent or empty expected handler matches nothing rather than meaning
"unconditional", so a caller that does not know the handler cannot write a condition. Two existing procedures were
extended in place rather than replaced: `sp_waitlist_request_list` returns both new columns on every row, and
`sp_waitlist_request_insert` takes `p_answers_json`. `AllSPs.sql`, `AllSeeds.sql` and
`update_table_descriptions.sql` moved in the same change.

### What the lugger arrangement added (013-lugger-location-config, recorded 2026-10-17)

The `Lugger Location` cell on a `pickup-scrap` card became a live read, and the arrangement behind it is **three new
tables and eleven new procedures**. Each artifact ships `create.sql` with `rollback.sql` beside it, and
`Database/Tables/AllTables.sql`, `Database/StoredProcedures/AllSPs.sql`, `Database/Seeds/AllSeeds.sql` and
`Database/Bootstrap/update_table_descriptions.sql` moved in the same change. The feature's own read-only check is
`Database/Validation/lugger_arrangement_schema/validate.sql`.

**Tables.**

- **`waitlist_lugger_locations`** (`Database/Tables/36_waitlist_lugger_locations/`) — one row per named lugger: its
  name (unique on the case-insensitive collation), its own `status` (`Available`, `Backup`, `Full`, `Do Not Use`,
  defaulting to `Backup`), the `status_reason` a blocked lugger carries, and its `display_position`. A name is never
  reserved: every row can be renamed, removed and re-created.
- **`waitlist_lugger_scrap_assignments`** (`Database/Tables/37_waitlist_lugger_scrap_assignments/`) — one row per
  scrap type and lugger pairing: the entered spelling, its normalised key (`LOWER(TRIM(...))`, the value every
  lookup matches on), `is_dump_point`, and `sort_position`. The unique key is `(scrap_type_key, lugger_id)` and the
  foreign key to the luggers carries `ON DELETE CASCADE`, so removing a lugger leaves no assignment pointing at it.
  The dump-point role lives here rather than on the lugger because a lugger that takes two scrap types can hold the
  role for one and be a backup for the other.
- **`waitlist_lugger_arrangement_changes`** (`Database/Tables/38_waitlist_lugger_arrangement_changes/`) — the
  append-only record of every edit: one of the eight `change_kind` values, the lugger's name as text, the affected
  scrap type where there is one, the value before and after, the reason, and who made the change and when. It has
  **no foreign key** to the luggers on purpose: a cascade would delete the audit with the lugger.

**Procedures.** `sp_waitlist_lugger_locations_list|insert|rename|delete|status_set|promote`,
`sp_waitlist_lugger_scrap_assignments_list|set|delete`, and
`sp_waitlist_lugger_arrangement_list` and `sp_waitlist_lugger_arrangement_changes_list`. The writes share three
conventions this repository already uses and one that is specific to them:

- A refusal is `SIGNAL SQLSTATE '45000'` with a plain sentence, and the application shows that sentence.
- Every write runs in one transaction, appends its own change rows inside it, and holds each affected scrap type's
  assignment rows with `SELECT ... FOR UPDATE` for the whole transaction, so two leads changing at once produce one
  outcome rather than a half-moved arrangement.
- Every write **ends with `SELECT v_affected AS affected_rows`** rather than relying on the provider's affected-row
  count. A `COMMIT` is the last statement a transaction-wrapped procedure runs, and the C API reports *that*
  statement's count (0), so the count is answered as a result set and `LuggerArrangementService` reads it.
- The dump-point rule is in one shape inside each procedure that needs it: usable luggers (`Available`, `Backup`)
  sort before blocked ones (`Full`, `Do Not Use`), exactly one usable row holds `is_dump_point = 1`, a holder that
  can no longer receive hands the role to the first usable lugger in order, and an emptied lugger does not take the
  role back from a lugger that holds it.

**Seeds.** `seed_waitlist_lugger_arrangement_defaults` writes the seven pinned luggers and seven pinned assignments
only when `waitlist_lugger_locations` is empty, so it lands on an installed store without a reinstall and a second
run writes nothing. `seed_permission_role_baselines` gained nine rows for
`permission.settings.lugger_arrangement`; because `AllSeeds.sql` is the hand-maintained aggregate the installer
runs, that block was synced into it in the same change — the artifact alone would not have reached a fresh store.

### What the generic request foundation added (016-generic-wc-request-foundation, recorded 2026-11-03)

A generic request is a real request with no work order. **One table was reshaped and four procedures moved**; no
table was added. Each artifact ships `create.sql` with `rollback.sql` beside it, and `Database/Tables/AllTables.sql`,
`Database/StoredProcedures/AllSPs.sql` and `Database/Bootstrap/update_table_descriptions.sql` moved in the same
change.

- **`active_setup_job_id VARCHAR(64) NULL`** — a generic request has no work order, so the column had to accept NULL
  (FR-008). Writing the value through `NULLIF(TRIM(COALESCE(...)), '')` in the insert makes an absent job id store as
  NULL rather than as an empty string, which is the same idiom `input_value` and `note` already use.
- **`is_generic TINYINT(1) NOT NULL DEFAULT 0`** — the row states which kind it is. Inferring it from a null job id
  was rejected because a null also looks like a value that went missing, and every read, card and export would then
  answer the same question with its own expression (research R2).
- **`description VARCHAR(500) NULL`** — the requester's own words (FR-016). It is deliberately not `note`: that
  column is the material handler's note through `UpdateNoteAsync`, so sharing it would let two authors overwrite one
  field.
- **`accepted_warnings_json JSON NULL`** — every warning the requester accepted (FR-019), written through as it
  arrives for the same reason `answers_json` is.
- **Index** `idx_waitlist_requests_queue_is_generic` — the board reads both kinds in one list and a surface that
  narrows to one kind should not scan the queue.

`sp_waitlist_request_insert` gained **three appended parameters** (`p_is_generic`, `p_description`,
`p_accepted_warnings_json`). Appending rather than interleaving keeps every existing caller's parameter dictionary
valid: a caller that passes none of the three writes a work-order request exactly as before.
`sp_waitlist_request_list` and `sp_waitlist_request_get` now return the three columns, and the get read also gained
`handler_status` and `answers_json`, which the list already returned — a detail page must not disagree with the list
about the same request. `sp_setup_work_centers_catalog_get` was left alone: the read the New Request wizard actually
loads is `sp_setup_work_centers_get_all`, which already projects `is_generic`.

**Writing a generic request.** The only write is `sp_waitlist_request_insert`, reached through the one seam every
request already uses (`IWaitlistRequestService.SubmitAsync`). That seam refuses a blank job id **only** when the draft
is not generic, so the work-order path keeps its guard and the generic path is not made to invent a job.

### What the inventoried-goods cards added (recorded 2026-12-01)

The generic request's item step stopped asking which **material** the request is about and started asking which
**system the number is looked up in**. Coil, flatstock and component were three cards per category; they are now two
cards — one per plant system — and the part number the requester states decides which catalogue item the request
becomes. **One table, one procedure and one migrate seed were added**; no existing table changed.

- **`waitlist_part_classifications`** (`Database/Tables/40_waitlist_part_classifications`) — one row per plant
  classification code, naming the code in words and the part kind it means. Its `part_type` column spells a
  `RequestPartType` member exactly, so the read needs no second conversion, and `Unknown` is a real answer: it lets
  the other column decide instead of one overriding the other. The empty string is a row ("No commodity code") because
  285 of the plant's 8,895 parts carry no commodity code and 40 carry no product code at all.
- **`sp_waitlist_part_classifications_get`** — the read, no parameters, active rows only, ordered so a screen that
  lists the codes reads them the same way every time.
- **`Database/Seeds/Migrate/seed_waitlist_part_classifications`** — the 19 commodity codes and 10 product codes read
  from the live install on 2026-12-01, inserted with `ON DUPLICATE KEY UPDATE` against `(source, code_kind, code)` so
  a re-run refreshes the wording and never makes a second row. It is a **migrate** seed, because an existing store
  needs the conversion as much as a new one.

**No part kind is guessed from a part number any more.** `MMC`/`MMF` were read as coil and flatstock; on this install
`MMC` also holds five flatstock parts and `MMF` eight coil parts, so the guess read the plant's own master wrong. The
kind now comes from `PRODUCT_CODE` and `COMMODITY_CODE` through the table. The one place a prefix still decides is a
customer-supplied part's suffix (`MMCCS`, `MMFCS`, `MMRCS`), where the code says only that the customer supplied the
material and the plant's own convention is the only signal there is.

**Shape 9 (`part_matches`) carries the codes.** `GetPartMatches.sql` and its `mtm_mock` twin now select
`ProductCode` and `CommodityCode` beside the number and description, so the part step can tell a coil from a
component without a second read. Both mirror tables gained the two columns in the same statement set, because the
refresh procedure swaps them by `RENAME` and two twins of different shapes would break the swap.
