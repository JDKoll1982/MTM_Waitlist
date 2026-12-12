# MTM_Waitlist — Repository Instructions

## Repo-Specific Focus
The prioritized MCP-backed validation list lives in `.github/instructions/mcp-doc-research.instructions.md`.
Repository-specific additions:
- Module_Setup shell-workflow implementation (now `MTM_Waitlist.Setup` + app Views) and the SQL queue persistence path for Infor Visual lookups under `Database/InforVisual/Queues/Module_*/`.
## Project notes — read the one that matches, not all of them
`.github/memories/repo/` and `.github/instructions/records/` hold notes that nothing auto-loads. Read
only the row that matches the work in hand.

| Note | Read it when |
| --- | --- |
| `memories/repo/mcp-tooling.md` | an MCP tool is missing, reports itself disabled, or throws |
| `memories/repo/subagent-models.md` | launching a subagent — model id and provenance |
| `memories/repo/tool-budget.md` | measuring or reducing instruction and context cost |
| `memories/repo/ui-automation-drive.md` | a driven UI Automation run misbehaves |
| `memories/repo/ui-designs.md` | producing a BEFORE/AFTER UI design |
| `memories/repo/workflow-diagrams.md` | editing or rendering workflow diagrams |
| `memories/repo/infor-visual-disposition.md` | Infor Visual schema, mirror or disposition questions |
| `memories/repo/mysql-hosts-and-mock-capture.md` | choosing which MySQL host to read |
| `memories/repo/workstation-secrets.md` | service secrets on the plant host |
| `memories/repo/workstation-elevation.md` | a step genuinely needs administrator rights |
| `memories/repo/github-artifact-staleness.md` | GitHub Actions artifacts look stale |
| `memories/repo/copilot-cli-install.md` | the `copilot` CLI install or PATH |
| `memories/repo/tasks-md-id-allocation.md` | allocating IDs in a `tasks.md` |
| `memories/repo/display-scale-testing.md` | changing display scale or text scale to test DPI — and restoring it |
| `instructions/records/ui-automation-verification.md` | UI Automation verification record |

## Infor Visual Schema Exports
- The schema exports live under `docs/database`, split into 11 folders by type (`tables/`, `column-details/`, `indexes/`, `foreign-keys/`, …). Each file is named `database-inforvisual-<type>-<object>.csv`. **Every export is tab-delimited, not comma-delimited**, and **no file sits at the root** — path a read to its subfolder.
- Read them with `Import-Csv -Delimiter "`t"`, or with `Get-Content` for a quick look. Treat them as read-only reference data; do not edit them.

## UI Automation (what works today)
- `scripts/ui-automation/` drives the real application window through `UIAutomationClient`. Six driver faults that stopped a driven run were found and fixed on 2026-10-19 (an empty `-Exe` default from `$PSScriptRoot` in a parameter default, a thrown connection string, a hardcoded sign-in account, a missing `TogglePattern` arm, single-look finds, and a `NumberBox` that ignored a `ValuePattern` write). The recipe that works on this workstation, and each fault with its fix, are in
  **`.github/memories/repo/ui-automation-drive.md`** and **§11 of `docs/scripts/scripts-automation-ui-automation.md`** — read them before debugging a driven run, because every one of those faults complains in the app's voice.

## Code exploration — Serena declared (owner decision, 2026-12-04)
- **Serena is declared in `.mcp.json`** (`uvx --from serena-agent serena start-mcp-server --context claude-code
  --project-from-cwd`). It supplies LSP-backed symbol search and editing and reads this repository locally; its
  per-project data stays in `.serena/` (untracked) and its global config in `%USERPROFILE%\.serena\`.
- Use Serena's tools for symbol work, falling back to the editor's code intelligence (symbol lookup, find
  references) and `grep`/`glob`/`view` — both always work and need no setup, so a stale tool snapshot or an
  unavailable server never blocks exploration.
- The retired **CodeGraphy** decision (2026-10-11) stands separately: its graph duplicated work the built-in tools
  already do, its `.codegraphy/` workspace config is gone, and older notes that mention it must not be acted on.

---

# Architecture & Structural Guidelines

## Project Snapshot
- WinUI 3 desktop app on .NET 10 (`MTM_Waitlist.csproj`) with per-module class libraries. Non-view code lives in `MTM_Waitlist.*` libraries (e.g. `MTM_Waitlist.Core` holds `PageService`, `NavigationService`); XAML Views stay in the app under `Module_*/Views` (composition root).
   - **The library-hosted exception.** A view that already lives in a class library whose screens the application hosts is *not* moved into the app project. Ten pages of the generic request flow live in `MTM_Waitlist.GenericRequest/Views/` and one control in `Module_Shared/Controls/`, and that is where they belong: the library that owns the flow owns its screens, and the app reaches them as routes rather than by compiling them. Moving them would split one flow across two projects and change nothing a person sees, so the rule above is about *new* views, never a reason to relocate a correct one.
- The app uses a single host-managed window and a Template Studio-style shell/navigation setup.

## Architecture to Preserve (DI & Routing)
- `App.xaml.cs` builds the Dependency Injection (DI) host and registers pages, view models, and services; prefer adding dependencies there rather than creating objects manually.
- `ActivationService`, `NavigationService`, `NavigationViewService`, and `PageService` drive page navigation by view-model full name.
- `ShellPage.xaml` is the main shell; `MainWindow.xaml.cs` handles window-level lifecycle and title-bar/theme hooks.

## Code Patterns in This Repo
- View models commonly derive from `ObservableRecipient` and use MVVM Toolkit source generators (`[ObservableProperty]`, `[RelayCommand]`).
- Navigation-aware view models implement `INavigationAware` and load data in `OnNavigatedTo`.
- UI strings are localized through `"ResourceKey".GetLocalized()`.
- Custom title-bar behavior is centralized in `MTM_Waitlist.Core/Helpers/TitleBarHelper.cs` and uses `App.AppTitlebar`.

## AI Feature Guidance (forward-looking standard — NOT yet implemented)
- **Status — verified 2026-09-09:** there is currently **no AI integration** in this repo. `Foundry`, `phi-4-mini`, and `localhost:5272` appear nowhere in code or `appsettings.json`, and `Azure.AI.OpenAI` is not a `PackageReference`. Treat the bullets below as the intended standard for new work, not as a description of existing behavior.
- Default local AI integration target is Foundry Local OpenAI-compatible endpoint: `http://localhost:5272/openai/v1`.
- Default local model name: `phi-4-mini` unless requirements specify otherwise.
- Use `Azure.AI.OpenAI` for chat-completion style calls.
- Keep AI features privacy-first: local inference by default, no external endpoint assumptions, and no hardcoded secrets.
- Add defensive error handling and clear fallback UX when local model service is unavailable.

## Cached-Fallback & Helper Server Guidance (supersedes the retired mock-toggle standard)
- **There is no manual demo/mock mode, and none may be reintroduced** (FR-003/FR-014, constitution II). The retired
  `Feature.InforVisualMockData` / `Feature.RecvMockData` keys, `MockToggleService`, the mock routing/auto-force
  stack, the sample catalogs and `ISampleDataService` are all deleted; `RetiredSymbolAuditTests` fails the build
  if any of them returns. Do not add a feature toggle that substitutes demo data.
- **Internal stores are always read and written live.** `mtm_waitlist`, `mtm_wip_application_winforms` and
  `mtm_receiving_application` are the operational stores: every read and write goes to MySQL, and a failure is
  reported as a per-screen unavailable state (`Store`/`LastAttemptUtc`/`RetryCount`/`NextRetryUtc` + a manual
  retry), never substituted with sample rows and never turned into a persistent banner (FR-001, FR-021).
- **External reads fall back automatically, never on request.** Only Infor Visual reads use the cache: the twelve
  read shapes are resolved through `MTM_Waitlist.Mock` (`IVisualReadFallback<TRequest,TRow>`), which serves
  `sp_visual_<shape>_get` from the `mtm_mock` mirror with an identical result shape (FR-002/FR-004) when the
  reachability probe's **settled verdict** is `Cached` (it skips the live attempt entirely, and the verdict is
  established during startup so the shell never opens mid-decision) or when a live attempt finds the source
  **unreachable**. The verdict is the probe's, never the read's own failure; one successful probe returns it to
  `Live` and the next read goes live again. A **reachable-but-empty** live result is a real answer and is never
  replaced by cached data. The cache is never consulted for an internal-store read (FR-027).
- **The generic request's reads travel shapes like every other Visual read.** Its part completions, sequence list,
  operation state and part-wide quantity are shapes 9, 10, 11 and 7, and its die search is shape 12, so the whole
  generic flow keeps working off the plant network. Do not reach `IVisualQueryExecutor` directly from a generic
  request read: that is what left those screens answering "unavailable" while the work-order flow kept working
  (`VisualReadRouteAuditTests`).
- **The application never refreshes the cache.** Keeping the mirror warm is the on-host
  `MTM_Waitlist.Mock.Service`'s job (3-hour default cadence on the local-midnight grid). The app only *probes*
  reachability and reports cached-data age (FR-025).
- **Every data operation goes through a stored procedure** (constitution III): no inline or hard-coded statement
  text in application code, DML through the non-query seam that reports affected rows, and every schema artifact
  ships `create.sql` + `rollback.sql` in the same change. `InlineSqlAuditTests` (T098) fails the build otherwise.
- Module_Setup dunnage workflow now mirrors receiving-app UI patterns (type selection, part selection, tabbed review) but saves setup pair assignments instead of label-data rows.
- Quick Add in Module_Setup writes dunnage type/part definitions to `mtm_receiving_application` and is restricted to roles: Admin, Developer, Plant Manager, Setup Lead, Production Lead.

---

# Interaction & Execution Guidance

## Ask Clarifying Questions
- When a requirement is ambiguous or has multiple reasonable interpretations, ask a small number of clarifying questions before implementing (use the questions tool when available). Do not guess on ambiguous scope, naming, behavior, or layout.
- Respect terse feedback loops: keep questions focused and minimal.

## Persona Adherence
- When a task names a persona (Database Engineer, Backend Engineer, Frontend Engineer, Tech Lead, Full Stack Engineer), adopt that persona's working style and output format. See `.github/skills/checklist-execution/SKILL.md` for the persona styles.
- When the user references a checklist file (`checklist.md`, a `tasks.md` under `specs/`, or any task checklist) or asks to "work through" / "execute" / "validate" a checklist, **auto-invoke the `checklist-execution` skill** and drive it task-by-task using each task's declared persona — do not wait for the user to re-paste the skill instructions or drive every task manually.

## Large-Task Resilience
- For whole-repo exploration or validation (e.g., "validate all tasks in `<checklist>`", "summarize all docs"), delegate read-only research to the `Explore` subagent instead of reading many files into the main context.
- Work in small, verifiable steps and state progress as you go. If a long operation fails or is interrupted, explicitly say what completed and resume from that point rather than restarting from scratch.

## Subagent Model (owner instruction, 2026-10-11)
- **Every background/subagent task MUST run on `deepseek/deepseek-flash`** (DeepSeek V4.1 Flash),
  passed as `model:` on the `task` call.
- It is **not** the same model as `deepseek/deepseek-v4-flash` (V4). Do not substitute a GitHub-hosted
  model, and do not fall back to one if DeepSeek is unavailable: say so and stop.
- `reasoning_effort` and `context_tier` stay unset unless the request in hand names them.
- Provenance, the full model-id table and the earlier correction are in
  `.github/memories/repo/subagent-models.md`.

## Workstation Elevation (this environment)
- **The normal loop needs no elevation** — `dotnet build`, `dotnet test`, the unpackaged `MTM_Waitlist.exe`,
  `MTM_Waitlist.Mock.Service.exe` and its per-user `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` entry all
  run as the signed-in developer. Use the local admin account in `.github/memories/repo/workstation-elevation.md`
  only when administrator rights are genuinely required, typing the password at the prompt — never on a command
  line. That note's owner-approved exception to the no-hardcoded-secrets rule is scoped to that one workstation;
  never carry the pattern into `appsettings.json`, code, tests, other docs or another host.
## Workstation Service Secrets (this environment)
- **`MTM_Waitlist.Mock.Service` runs on the shared host `172.16.1.104`** (`V-MTMFG-5`), *not* the `MTMFG-161`
  development workstation. **Never run `MTM_Waitlist.Mock.Service/deploy/install-mock-service.ps1` unless this
  machine IS that server** — it refuses with exit code 2 otherwise, and neither the guard (`-AllowNonServerHost`)
  nor the steps may be worked around; hand the deployment to someone on the host. Rationale:
  `docs/operations/operations-mock-service-install-script.md`.
- **The service secrets are per-user environment variables set by that install script**; the owner-approved
  exception (2026-09-11) to the no-hardcoded-secrets rule is scoped to that host and those development
  credentials only. Exact variable names, values, verification steps and service state location:
  `.github/memories/repo/workstation-secrets.md`.
## Database Environment (MySQL Server 8.0, MySQL Workbench)
- **MySQL Server 8.0 is the only engine** (plant host and the local `MySQL80` instance both run 8.0.46), and
  **Workbench 8.0 is the client**. **MAMP is retired and must not come back** — not in a script, an instruction,
  a memory note or a document; a MAMP discovery branch is dead code to delete, not restore.
- **Which host to read is a decision, not a default**, and the store layout, version verification and capture
  detail live in `.github/memories/repo/mysql-hosts-and-mock-capture.md`.

## Known Build Quirks
- `PRI175` / `PRI224 root node not found` during `dotnet build` is usually stale PRI artifacts or a running `MTM_Waitlist.exe` locking the output — not a code error. Stop the running app, delete stale `*.pri` under `obj/`/`bin/`, and rebuild before debugging the code.
- `WMC9999: Could not find any resources appropriate for the specified culture ... ErrorMessages.resources` during `dotnet build` is a **MASKED XAML error, not an environment problem**. This machine's WindowsAppSDK 2.4.0 `XamlCompiler` (in `tools\net472` of the `microsoft.windowsappsdk.winui` package) is missing its `ErrorMessages.resources` satellite, so the compiler cannot report the underlying cause — any real XAML compile error (bad type, bad binding, wrong member name) surfaces only as this generic WMC9999. Treat WMC9999 as "there is a real XAML error somewhere; the tool can't tell you where." To surface the real error: temporarily introduce a deliberate C# error (e.g. duplicate a command) so the compiler reports the actual file/type problem, or bisect by simplifying the recently-changed XAML files.
- CommunityToolkit.Mvvm `[RelayCommand]` STRIPS a trailing `Async` from the method name when generating the command: `private async Task ContinueToReviewAsync()` must be bound in XAML as `Command="{x:Bind ViewModel.ContinueToReviewCommand}"` (NOT `...AsyncCommand`). Binding the wrong name is a silent XAML failure that shows up only as the masked `WMC9999` above.
- **Do not add explicit `<Page>` items for Views that live in the app project.** The SDK's default items already include `Module_*/Views/**/*.xaml`, so naming them again raises `NETSDK1022` (duplicate `Page` items). When a View must be excluded, use a `Remove` item (as the `mtm_waitlist.Mock.Service` exclusion does), never an `Include`.
- `CS0579 Duplicate 'System.Reflection.AssemblyTitleAttribute'` pointing at a *nested* `obj\` folder (for example a leftover `Temp*.Preview\obj\`) happens because `MTM_Waitlist.csproj` compiles `**\*.cs` from the project directory and MSBuild only excludes the top-level `bin\` and `obj\`. Find the leftover with `git status --ignored` and remove the stale temp project before rebuilding.
- When an edit spans layers, change the view model, its XAML and its DI registration in the same pass, and never orphan a class: a half-applied multi-file change is the most common source of a silent `WMC9999`.

## Destructive-Tooling Traps (read before running anything under `Database/`)

- **There is no install script and no schema validator any more.** `Database/install_local_database.bat`, its `.vbs`
  GUI twin, and `.github/scripts/validate-database-schema.ps1` were deleted on 2026-11-16. A store is created or
  brought up to date with **one** tool: `Database/DeployDatabase.cmd` (or `dotnet run --project
  MTM_Database_Deployment`). It shows every difference before it writes, and it copies the chosen database into
  `{database}_backup` before its first statement. Full guide:
  `docs/guides/guides-database-deployment-tool.md`. Do not reintroduce a check-then-repair script: that shape is
  what destroyed the live `mtm_waitlist` on 2026-10-16 (record:
  `docs/defects/defects-database-critical-schema-validator-dropped-the-live-waitlist-store.md`).
- **Every script names `mtm_waitlist`, and the tool alone re-points it.** Each artifact under `Database/**` opens
  with `USE mtm_waitlist;` so it can be pasted into a client, and that line sits underneath a header comment. The
  deployment tool rewrites it to the database chosen on the first page; nothing else does. A hand-run script, or a
  new tool that forgets this, writes to the live store whatever connection string it was given.
- **The plant host has `log_bin = OFF`.** There are no MySQL binary logs off `172.16.1.104`, so there is no
  point-in-time recovery: the Mock service's daily dump under
  `%LOCALAPPDATA%\MTM_Waitlist.Mock.Service\backups\<database>\` is the only other copy, and it is a day old. Treat
  every write to a store on that host as irreversible for the last day, and treat `{database}_backup` as the only
  undo a deployment has.
- **Several repo scripts write when run.** `refresh_schema_drift.ps1 -Apply` and `verify_mtm_mock_deploy.ps1`
  (drops `mtm_mock`) rewrite a store. Read the switch before running either; the read-only forms are the drift
  report with no `-Apply`, `build_mtm_mock_masters.ps1 -Check`, and
  `Database/Mock/Validation/read_shape_metadata/validate.sql`.

<!-- BEGIN token-budget concise-mode -->
<!-- toggled: 2026-09-12 -->

## Token Budget — concise mode (active)

When executing any `/speckit.*` command (constitution, specify,
clarify, plan, tasks, analyze, implement, checklist,
token-budget.*), follow these output rules:

- Do not narrate plans, intentions, or steps. Run them.
- Do not recap the user's prompt back to them.
- Do not announce file writes ("I'll create...", "Now writing..."). Just write.
- After completing the command, output only:
  1. The list of files created or changed, one per line.
  2. Any blocking question or unmet assumption, in one sentence.
  3. The single line "Done." if there is nothing else to report.
- Tables, fenced code, and structured data inside artifacts are
  unaffected — this rule governs only the chat-channel prose around
  them.
- Override on request: if the user explicitly asks "explain", "walk
  me through", "why", or "what did you do", drop concise mode for
  that single reply and answer normally.

These rules apply only inside `/speckit.*` workflows. Conversational
replies outside SDD steps are not affected.

<!-- END token-budget concise-mode -->
