# AGENTS.md

Orientation for AI agents working in this repository. Keep this file short; every line is paid on
every request.

## Commands (verified against the solution, not prose)

```powershell
dotnet build MTM_Waitlist.sln
dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj
dotnet run --project MTM_Waitlist.csproj
```

There is no CI workflow and no `.editorconfig`. Warnings are not errors. SonarQube is the only linter:
`Directory.Build.props` turns the SDK's .NET analyzers and the MSTest analyzers off, and the rules that matter
are reported by the scan in `Invoke-SonarScan.ps1`. The test project carries a
suite of `*AuditTests` guardrails that fail the build on architecture regressions — read the failing test
before assuming the failure is environmental.

## Stack

.NET 10, `net10.0-windows10.0.19041.0`, WinUI 3. 17 projects, one target framework each. Twenty
packages are versioned **only** in `Directory.Packages.props` — read it for exact versions; no
`PackageReference` carries a `Version`. `Directory.Build.props` pins `WindowsSdkPackageVersion`, which
is what supplies the `WinRT.Runtime` that `DevWinUI` is compiled against.

## Layout

- `MTM_Waitlist.csproj` — app and composition root. XAML views live in `Module_*/Views/` and `.cs`
  beside them; SDK default globs include them, so **never add explicit `<Page>` items** (that is
  `NETSDK1022`).
  A view already living in a class library whose screens the app hosts stays there — the library that
  owns the flow owns its screens (`MTM_Waitlist.GenericRequest/Views/`,
  `Module_Shared/Controls/DunnageCatalogueView`). The rule above is about new views, never a reason to
  relocate a correct one.
- `MTM_Waitlist.Core` — `PageService`, `NavigationService`; `MTM_Waitlist.Shared`, `.Logging`,
  `.Settings`, `.Startup`, `.Setup`, `.Mock`, `.Mock.Service`, `.GenericRequest[.Data]`,
  `.Waitlist.Controls|View|NewRequest`.
- `Services/DependencyInjection/ServiceRegistrationExtensions.cs` — register pages, view models and
  services here, not ad hoc.
- `Database/` — stored procedures, tables, seeds, Infor Visual queue SQL. `docs/database/` — Infor
  Visual schema CSV exports: tab-delimited, nested across 11 type folders, **no files at the root**,
  so path a query to the subfolder.
- `specs/`, `.specify/` — Spec Kit feature specifications.

## Where changes actually land

Six-month churn concentrates in `Strings/en-us/Resources.resw`,
`Services/DependencyInjection/ServiceRegistrationExtensions.cs`,
`Database/StoredProcedures/AllSPs.sql`, `MTM_Waitlist.csproj`, and
`Module_Settings/Views/SettingsPage.xaml`. Start orientation there rather than reading the tree.

Several files exceed 1000 lines and the set changes weekly, so find them rather than carrying a list:

```powershell
Get-ChildItem -Recurse -Include *.cs,*.xaml |
  Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' -and (Get-Content $_).Count -gt 1000 }
```

Slice one with `git log -L<start>,<end>:<file>` or `git blame -C` instead of reading it whole.

## Conventions

- Commit subjects: mixed style. Roughly a third use `feat:`/`fix:`/`chore:` prefixes, most do not;
  subjects average ~80 characters and generally carry no issue reference. Some commits use an `NNN:`
  spec-task prefix. Match the surrounding history rather than importing Conventional Commits.
- View models derive from `ObservableRecipient`, use `[ObservableProperty]`/`[RelayCommand]`, implement
  `INavigationAware` with loading in `OnNavigatedTo`, and localize through `"Key".GetLocalized()`. The
  rules live in `.github/copilot-instructions.md` and
  `.github/instructions/winui3-api-rules.instructions.md`.

## Always-on budget

Instruction text that loads on every request is capped, not merely trimmed. Measured 2026-12-04 after the
documentation cleanup: 44,003 characters (about 11,000 tokens) across six files — five in the repository
(`AGENTS.md`, `.github/copilot-instructions.md`, `mcp-doc-research.instructions.md`,
`response-format.instructions.md`, `spec-kit.instructions.md` = 40,824 characters) and one in
`~/.copilot/instructions/` (`ask-user-tool` = 3,179; a second, `subagent-model`, was deleted on 2026-12-04
because `copilot-instructions.md` and the `subagent-model-guard` hook already carry that rule). That is down
from twelve repository files and 83,689 characters measured on 2026-11-30. Four rules keep it there:

- Every new instruction file declares `applyTo`. No `applyTo` means always-on, which needs an explicit
  decision, not a default.
- A skill carries `disable-model-invocation: true` unless the model must find it by itself.
- A change that adds always-on text reports the new total in the same commit or report.
- Environment detail belongs in `.github/memories/repo/`, which the note index in
  `.github/copilot-instructions.md` makes reachable, not in an always-on file.

## Data rules

- Every data operation goes through a stored procedure, and internal stores are always read and written
  live with no demo/mock mode; `InlineSqlAuditTests` and `RetiredSymbolAuditTests` fail the build
  otherwise. The rules live in `.github/instructions/database-schema-rules.instructions.md` and
  `.github/copilot-instructions.md`. Never print, copy or commit a secret value from
  `appsettings.json`.

## Build gotchas

- `PRI175` / `PRI224` (stale PRI artifacts or a running app), `WMC9999` (a masked XAML error, never an
  environment fault), `[RelayCommand]` stripping a trailing `Async` from the generated command name, and
  `CS0579` from a leftover nested `obj\` project all have documented fixes. Read "Known Build Quirks"
  in `.github/copilot-instructions.md` before assuming a failure is environmental.

## Instructions in force

Always applied: `.github/copilot-instructions.md`, plus
`.github/instructions/{mcp-doc-research,response-format,spec-kit}.instructions.md`. Every other file in
`.github/instructions/` declares `applyTo` and loads only when a matching file is in play; the note
index in `.github/copilot-instructions.md` reaches `.github/memories/repo/` and
`.github/instructions/records/`, which nothing auto-loads.

## Before editing

Check `git status` and the working diff first. Never discard uncommitted work, rewrite history,
reset, clean, or force-push.
