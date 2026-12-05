# .github Artifact Staleness Audit — Decisions #2 corrected

The full 2026-09-09 audit of `.github/{prompts,instructions,skills,scripts,memories,agents,workflows}`
lives in the machine-local Copilot memory store (see *Where the original lives*, below). This file is the
**committed** record, and it carries one correction to that audit that a later reader would otherwise
believe.

## Correction (verified 2026-09-20) — the two "inert" files were **not** deleted

Decisions #2 of the original audit records, on the owner's instruction *"if its not used by anything
anymore remove it"*, that both of the following were **DELETED**:

- `.github/copilot-startup-steps.yaml`
- `.github/scripts/restructure-database-layout.ps1`

**Both files are present in the tree.** They were not deleted; they were **retained and annotated**. The
correction matters because the original wording invites a future reader — or agent — to "re-delete" a file
that is already gone in their reading, or to conclude the tree has drifted when it has not.

| File | Present? | What it now says of itself |
| --- | --- | --- |
| `.github/copilot-startup-steps.yaml` | **yes** | Header marks it **"REFERENCE ONLY — NOT consumed by VS Code or GitHub Copilot (verified 2026-09-09)"**. It is a readable summary of the environment's setup steps; nothing reads it, and nothing should. |
| `.github/scripts/restructure-database-layout.ps1` | **yes** | Header marks it **"ARCHIVED ONE-SHOT MIGRATION — DO NOT RE-RUN (verified spent 2026-09-09)"**. It reads the now-absent `Database/Migrations` + `Database/Rollbacks`, so a re-run would throw and would recreate unprefixed folders. |

**The substantive finding in Decisions #2 still stands** and is the reason the annotation was chosen over
deletion: neither file is *consumed* by anything. `copilot-startup-steps.yaml` declares an `on_task_start:`
trigger and an `instruction_files:` step key that no VS Code Copilot mechanism reads, and the script is a
spent migration. **Inert is not the same as absent**, and this audit's job is to tell the reader which is
which.

**Do not delete either file.** Deleting them would remove the only record of *why* the layout is what it is,
and the annotations already neutralise the risk the deletion was meant to remove.

## What the original audit got right (unchanged, still worth knowing)

- **Reference facts:** .NET SDK `10.0.404`; TFM `net10.0-windows10.0.19041.0`;
  `Microsoft.WindowsAppSDK` **2.7.0**; canonical build
  `dotnet build MTM_Waitlist.sln -p:Configuration=Debug -p:Platform=x64 /m:1 /nodeReuse:false`.
  Re-measured on this workstation 2026-11-26; both figures were `10.0.401` / `2.3.1` when the audit
  recorded them (the SDK has since moved to `10.0.404` and the platform to `2.7.0`).
- **MCP tool scopes.** The repository `.mcp.json` registers `microsoft-learn` (http), and `context7`,
  `winapp` and `serena` (stdio). There is no `.vscode/mcp.json`, and both user-scope files
  (`%APPDATA%\Code\User\mcp.json` and `%USERPROFILE%\.copilot\mcp-config.json`) are empty. Re-read this
  bullet before auditing an MCP claim: the registry changed twice, on 2026-11-26 (the CSV and Playwright
  servers retired) and on 2026-12-04 (winapp and Serena added). The tool ids a session lists are the
  authority — `context7-*`, `microsoft-learn-*`, `winapp-*` and `serena-*` are the live scopes, and
  `mcp_context7/*`, `mcp_microsoft_lea/*`, `csv-mcp-server/*` and `xamlmcp/*` match nothing.
- **`XamlMcp` is not wired**: no `.cs`/`.xaml` reference, no `PackageReference`, and `xamlmcp` is not
  registered either — it returns in the same change that adds the in-process agent it attaches to.
- **No AI integration exists.** `Foundry` / `phi-4-mini` / `localhost:5272` appear only in docs;
  `Azure.AI.OpenAI` is not a `PackageReference`.
- **DB layout is file-per-artifact**: `Database/<Artifact>/<NN_name>/{create,rollback}.sql`,
  `Database/Validation/<name>/validate.sql`, aggregates `AllTables/AllSPs/AllViews/AllFunct/AllSeeds.sql`.
  `Database/Migrations` and `Database/Rollbacks` do not exist.
- **Decisions #1 (SQL banned words)** — `validate-sql-naming.ps1` bans `@('class','delete','order')` with a
  `work_order` exemption; the remaining violations are real SQL (boolean columns that should be
  `is_*`/`has_*`/`*_bool`, and `mock_parts` / `mock_locations` / `mock_requesters` table names needing a
  third underscore segment). **Fix in SQL, not in the validator.**
- **Decisions #3 — outside `.github` scope, still open:** `Directory.Build.props:30` said "the **2.3.0** in
  use" (actual 2.3.1 — corrected 2026-09-20 by
  `specs/004-unified-card-item-picker` T210; the figure moved to 2.4.0 on 2026-11-26 (re-measured) and to
  2.7.0 in the same day's platform upgrade);
  and
  `Documents/Development/CompletedImplementations/Complete-Waitlist-Request-Workflow-Checklist.md:570` uses
  the stale `-p:WinUISDKReferences=false` build command, which is **still** stale.

## Where the original lives

`%APPDATA%\Code\User\workspaceStorage\<ws>\GitHub.copilot-chat\memory-tool\memories\repo\github-artifact-staleness.md`

That store is **machine-local and is not committed on push** — which is exactly why this committed
corrected record exists. Per `.github/memories/README.md`, canonical repo facts belong in committed files
under `.github/memories/` and the ephemeral store should point here rather than the other way round.

Related: `docs/living-specs/living-specs-drift-ledger.md` records the documentation-drift half of the same problem.
