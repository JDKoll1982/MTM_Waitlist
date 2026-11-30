# Dependency and Modernization Specification — Generic Work Center and New Request workflows

**Workspace**: `MTM_Waitlist` (JDKoll1982/MTM_Waitlist)
**Research date**: 2026-11-29
**Audit scope**: all areas, narrowed to the Generic Work Center workflow and the New Request workflow
**Source register**: this document, section 19 (authoritative)
**Input to**: `/speckit.specify`

---

## 1. Overview

### 1.1 Purpose

This specification records what a read-only modernization audit found in the two request workflows of the
MTM_Waitlist application, what the application owner approved, and what an implementation agent must do to
realize the approved work without disturbing the rest of the application.

### 1.2 Objectives

1. Keep the two workflows free of vulnerable, deprecated or stale dependencies.
2. Replace hand-written code that duplicates a framework or already-installed capability.
3. Remove one real correctness gap in each workflow: a submit guard that cannot fail, and a duplicate check
   that cannot see another workstation's work.
4. Reduce avoidable work on the two hottest paths: the first New Request screen and the generic part step.
5. Bring the four remaining New Request screens up to the localization standard the rest of the wizard uses.
6. Correct the AI instruction file so an agent is not told to move views that are correct where they are.
7. Bring the two workflows' XAML onto the repository's own design-system rules — 4-epx spacing, the type ramp,
   theme brushes.
8. Take the four convention rules whose findings sit in these workflows deliberately, rather than leaving them
   in a grandfathering backlog no one ever drains.
9. Close the database-artifact and deployment-tool gaps the convention export surfaced.

### 1.2a Second pass — the convention export

The first pass researched the workspace from its code, its instructions and its package manifests. A second
pass read `convention-violations.csv` (576 rows across 11 rules) and `convention-violations.json` (414
violations across 8 rules), the output of a convention export run on 2026-11-29. Eighty-nine rows land inside
the two workflows and the rest are repository-wide.

That export is a *different* measurement from the repository's own guards. It re-states three rules the
repository already enforces and whose pre-existing findings were **grandfathered by owner decision D-4**
(2026-09-20, amended 2026-10-10) — private-static-field casing, the `Async` suffix, and one public type per
file — and it adds rules the repository never carried: 4-epx spacing, raw `FontSize`, theme-resource colours,
`PaneDisplayMode`, thin code-behind, plural table names, rollback siblings and no-SQL-in-C#. Those decisions
are honoured below: nothing was reopened in bulk, and each rule was put to the owner on its own.

### 1.3 Scope

The audit examined every area — dependencies, modernization, security, performance, user experience,
architecture, tests, database, documentation, localization and the AI development environment — but reported
findings only for code reachable from these two workflows:

| Workflow | Projects | Views |
| --- | --- | --- |
| Generic Work Center | `MTM_Waitlist.GenericRequest`, `MTM_Waitlist.GenericRequest.Data`, `Module_GenericRequest` | 11 XAML files in the flow library, 1 page in the app |
| New Request | `MTM_Waitlist.Waitlist.NewRequest`, app views under `Module_Waitlist/Views/NewRequest*` | 13 XAML pages in the app |

Shared code reached by both workflows was examined where a finding depended on it: `WaitlistRequestService`,
`ImageLocationService`, `VisualReadFallback`, `VisualQueryExecutor`, `PageService`, `NavigationService`.

**Second pass additions.** Four proposals come from the convention export for code the two workflows do not
own but that the audit touched anyway: `App.xaml.cs`, `Module_Core/Views/ShellPage.xaml`,
`MTM_Waitlist.Mock.Service/Views/ServiceShellWindow.xaml` and `MTM_Database_Deployment.Core`. They are in scope
because the owner took them deliberately; the repository-wide remainder stays backlog (section 18).

### 1.4 What this document is not

It is not an implementation. Nothing was installed, edited, migrated or deployed during the audit. Approval in
section 19 means "may appear in the specification", never "already done".

---

## 2. Workspace Context

### 2.1 Solution shape

| Item | Value |
| --- | --- |
| Solution | `MTM_Waitlist.sln` |
| Projects | 17 (`MTM_Waitlist` app, 15 libraries, 1 test project) |
| Application type | WinUI 3 desktop, unpackaged development build, packaged publish profiles |
| Target frameworks | `net10.0-windows10.0.19041.0` (app and all libraries), `net10.0-windows10.0.22621.0` (`MTM_Database_Deployment`), `net10.0` (`MTM_Database_Deployment.Core`) |
| SDK | .NET 10 SDK 10.0.404; no `global.json` |
| Package management | Central, `ManagePackageVersionsCentrally=true` in `Directory.Build.props`; 20 pinned versions in `Directory.Packages.props`; no `PackageReference` carries a `Version` |
| Windows SDK override | `WindowsSdkPackageVersion` 10.0.28000.87, which supplies `WinRT.Runtime` 2.3.1.0 for DevWinUI 11.1.0 |
| Databases | MySQL Server 8.0 (internal stores), Infor Visual over SQL Server (external reads) |
| Tests | MSTest 4.5.3 with 18 `*AuditTests` guardrails inside `MTM_Waitlist.Tests` |
| CI | none (no workflow file; warnings are not errors) |

### 2.2 Architecture the change must preserve

- One host-managed window, a Template Studio-style shell, and navigation driven by view-model full name.
- `App.xaml.cs` builds the DI host; pages, view models and services are registered in
  `Services/DependencyInjection/ServiceRegistrationExtensions.cs`.
- View models derive from `ObservableRecipient` (toolkit) or from the generic flow's `ObservableObject` base,
  use `[ObservableProperty]`/`[RelayCommand]`, and implement `INavigationAware` with loading in
  `OnNavigatedTo`.
- UI strings resolve through `"ResourceKey".GetLocalized()` or `x:Uid`.
- Every data operation goes through a stored procedure; each schema artifact ships `create.sql` and
  `rollback.sql`.
- Internal stores are always read and written live; only Infor Visual reads fall back to the `mtm_mock` mirror,
  and only on a settled unreachable verdict.
- No demo or mock mode may be reintroduced (`RetiredSymbolAuditTests`).

### 2.3 The two workflows as built

**Generic Work Center** (specs 015–022, all `Draft` status at the audit date):

- Screens and view models live in the `MTM_Waitlist.GenericRequest` library, with their own
  `Strings/en-us/Resources.resw` (109 keys). One page — the dunnage catalogue — lives in the app's
  `Module_GenericRequest/Views` because it is the shared dunnage catalogue shown as a page.
- `IGenericRequestStepData` is the read seam; `IGenericRequestPartData` and `IGenericRequestDieData` carry the
  part and die answers; `IGenericRequestSubmitter` carries the write.
- Every Infor Visual read travels a read shape through `IVisualReadFallback`; the WIP floor is read live.
- `GenericRequestPageServices` is a static locator the pages use to resolve their view models from the
  parameterless constructor, configured once in `App.xaml.cs`.
- Size: 63 files, 7,117 lines (code, XAML, resources, project file).

**New Request** (work-order flow):

- 13 XAML pages in the app under `Module_Waitlist/Views`, view models in
  `MTM_Waitlist.Waitlist.NewRequest`, services in the same library.
- Availability comes from `IRequestJobPartAvailabilityProvider`; the part search is a live-only Visual read
  (`PartMatchSearchService`) with no mirror, by design; submission goes through
  `IWaitlistRequestService.SubmitAsync`.
- Size: 35 files, 4,380 lines in the library, plus 13 pages and 13 code-behind files.

### 2.4 Shared components both workflows depend on

| Component | Location | Role |
| --- | --- | --- |
| `WaitlistRequestService` | `MTM_Waitlist.Waitlist.View/Services/WaitlistRequestService.cs` (1,246 lines) | The single write door both flows use; also holds the in-memory request board |
| `ImageLocationService` | `MTM_Waitlist.Settings/Services/ImageLocationService.cs` | Resolves picture paths, including work-center pictures |
| `IVisualReadFallback` | `MTM_Waitlist.Mock/Services/VisualReadFallback.cs` | Live-then-cached read algorithm for every Visual shape |
| `VisualQueryExecutor` | `MTM_Waitlist.Mock/Services/VisualQueryExecutor.cs` | Executes a Visual read script and classifies the outcome |
| `NavigationService` / `PageService` | `MTM_Waitlist.Core/Services/` | Maps a view-model name to a page type and navigates the frame |
| `INavigationAware` | `MTM_Waitlist.Core/Contracts/ViewModels/INavigationAware.cs` | Void navigation contract every page follows |

---

## 3. Dependency Inventory

### 3.1 Verdict

- **Vulnerable packages: none.** `dotnet list MTM_Waitlist.sln package --vulnerable --include-transitive`
  reported no vulnerable package in any of the 17 projects on 2026-11-29, against nuget.org.
- **Deprecated packages: none.** `dotnet list MTM_Waitlist.sln package --deprecated` reported none.
- **Outdated packages: one.** `DevWinUI` 11.1.0 has 11.2.0 available; it is pinned centrally and consumed by
  three projects.

### 3.2 Declared and resolved versions

Every package below is declared once in `Directory.Packages.props` and resolves to the declared version
(`dotnet list package` reports "all projects are up-to-date for restore" and no resolved-version drift).

| Package | Declared | Resolved | Latest stable | Used by the audited workflows | Status |
| --- | --- | --- | --- | --- | --- |
| Microsoft.WindowsAppSDK | 2.7.0 | 2.7.0 | 2.7.0 | yes (via both flow libraries) | current |
| Microsoft.Windows.SDK.BuildTools | 10.0.28000.2957 | same | same | indirectly | current |
| Microsoft.Xaml.Behaviors.WinUI.Managed | 3.0.1 | 3.0.1 | 3.0.1 | app | current |
| WinUIEx | 2.9.3 | 2.9.3 | 2.9.3 | app | current |
| DevWinUI | 11.1.0 | 11.1.0 | **11.2.0** | app (dialog host) | update available |
| CommunityToolkit.Mvvm | 8.4.2 | 8.4.2 | 8.4.2 | yes (both) | current |
| CommunityToolkit.WinUI.Controls.SettingsControls | 8.2.251219 | same | same | app | current |
| CommunityToolkit.WinUI.Animations | 8.2.251219 | same | same | app | current |
| Microsoft.Extensions.Hosting | 11.0.0 | 11.0.0 | 11.0.0 | app, Core, Logging, Startup | current |
| Microsoft.Extensions.Configuration.Abstractions | 11.0.0 | 11.0.0 | 11.0.0 | several libraries | current |
| Microsoft.Extensions.DependencyInjection.Abstractions | 11.0.0 | 11.0.0 | 11.0.0 | several libraries | current |
| Microsoft.Extensions.Logging.Abstractions | 11.0.0 | 11.0.0 | 11.0.0 | Logging, Mock | current |
| Microsoft.Extensions.Options | 11.0.0 | 11.0.0 | 11.0.0 | Mock, app | current |
| MySqlConnector | 3.0.0 | 3.0.0 | 3.0.0 | via Core/Mock | current |
| Microsoft.Data.SqlClient | 8.0.0 | 8.0.0 | 8.0.0 | via Mock (Visual reads) | current |
| System.Security.Cryptography.ProtectedData | 11.0.0 | 11.0.0 | 11.0.0 | Mock.Service | current |
| Microsoft.NET.Test.Sdk | 18.12.0 | 18.12.0 | 18.12.0 | tests | current |
| MSTest.TestAdapter | 4.5.3 | 4.5.3 | 4.5.3 | tests | current |
| MSTest.TestFramework | 4.5.3 | 4.5.3 | 4.5.3 | tests | current |
| coverlet.collector | 10.1.1 | 10.1.1 | 10.1.1 | tests | current |

### 3.3 Tooling note

The NuGet MCP tools (`NuGet-upgrade_packages_to_latest`, `NuGet-fix_vulnerable_packages`) failed on this
workstation with an assembly-load error inside the .NET SDK 10.0.404 (`NuGet.Frameworks 7.9.0.0`), so the
inventory above was produced with `dotnet list package` and the NuGet v3 flat-container API instead. The
`NuGet-review_supply_chain_security` check was not available for the same reason; see section 10.2.

---

## 4. Approved Dependency Updates

### DEP-001 — Upgrade DevWinUI 11.1.0 to 11.2.0

| Field | Value |
| --- | --- |
| Proposal ID | DEP-001 |
| Package | `DevWinUI` |
| Current version | 11.1.0 (declared and resolved) |
| Target version | 11.2.0 |
| Projects | `MTM_Waitlist`, `MTM_Waitlist.Shared`, `MTM_Database_Deployment` (all through `Directory.Packages.props`) |
| Files | `Directory.Packages.props` |
| Required work | Change the single pinned version; restore; build the solution; exercise a `WindowedContentDialog` in the running app |
| Compatibility | 11.2.0 declares the same dependencies as 11.1.0 (`DevWinUI.Base` 11.1.0, `Microsoft.Graphics.Win2D` 1.4.0, `Microsoft.WindowsAppSDK.WinUI` 2.3.6), so the `WindowsSdkPackageVersion` 10.0.28000.87 pin for `WinRT.Runtime` 2.3.1.0 stays valid |
| Benefit | Fixes in message-box, growl and status-centre behaviour, and a uniform `AppWindow` parent for dialogs — the dialog path this repo actually uses |
| Breaking changes | Release notes rename `FileSystemOperationReturnResult` to `OperationReturnResult`. This repository does not reference that type (7 DevWinUI references, all `WindowedContentDialog`) |
| Security impact | None known; no advisory affects 11.1.0 and none is introduced |
| Migration | None expected; the upgrade is a version edit |
| Risks | The release is dated the day of the audit (29 Nov 2026), so it has no field history. The dialog path is exercised by `WindowedDialogHost`, `SetupWorkOrderSearchDialog` and `SetupWorkCenterPage` |
| Effort | Small |
| Sources | NuGet flat container `devwinui` index and 11.2.0 nuspec; GitHub release `v11.2.0` (29 Nov 2026); both checked 2026-11-29 |
| Approval | APPROVED (section 19) |

---

## 5. Existing Custom Functionality

Each row is existing behaviour this specification either protects or replaces.

| Proposal | Path and member | Current behaviour | Limitation | Reason to change | Decision |
| --- | --- | --- | --- | --- | --- |
| MOD-001 | `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs:355` (`SubmitAsync`) | Calls `NewRequestFlowRules.ValidateCurrentJobState(_state.WorkCenter, _state.WorkCenter)` | Compares the work centre with itself; never reads the store; cannot fail for the reason its message describes | A guard that cannot fail is a false assurance, and its message claims a check nobody performed | APPROVED |
| MOD-002 | `MTM_Waitlist.GenericRequest/Services/GenericRequestPageServices.cs:14`, `App.xaml.cs:204` | Static locator holding a mutable `IServiceProvider`; 11 pages resolve their view models through it | Second path to the same object graph the DI container already owns; hidden dependency; untestable without the static | One DI path, as the rest of the app uses through `App.GetService<T>()` | APPROVED |
| MOD-003 | `MTM_Waitlist.Core/Contracts/ViewModels/INavigationAware.cs:5`, six New Request view models | `void OnNavigatedTo`; data loads in `async void` methods | Navigation completes before data exists; an exception outside the inner `catch` is unobservable | Deterministic screen state and a crash-proof navigation contract | APPROVED |
| MOD-004 | `MTM_Waitlist.GenericRequest/Contracts/IGenericRequestStepData.cs:21`; `Services/GenericRequestLiveStepData.cs:179` | `ReadPartsAsync` exists on the seam and always returns `Unavailable` | No caller; the part step uses `IGenericRequestPartData` | Dead surface with a contract that promises an answer it never gives | APPROVED |
| PERF-001 | `MTM_Waitlist.Waitlist.NewRequest/Services/NewRequestFlowService.cs:96–118` | `BuildWorkCenterImageLookupAsync` awaits `ResolveWorkCenterImagePathAsync` once per active work center, in a `foreach` at line 110 | `ResolveWorkCenterImagePathAsync` performs one `sp_config_images_locations_get` call per work center through `ImageOverrideReadService.GetOverrideAsync` | Work-center page load waits on one round trip per work center before it can draw | APPROVED |
| PERF-002 | `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs:87–90`, `146–150` | Visual read awaited, then floor read awaited | Two independent reads run one after the other | Part step latency is the sum of both, not the slower one | APPROVED |
| PERF-003 | `GenericRequestPartData.cs:389–391`, `MTM_Waitlist.Waitlist.NewRequest/Services/PartMatchSearchService.cs:69–71` | An already-asynchronous SQL read is wrapped in `Task.Run` | A thread-pool thread is occupied to start work that returns immediately | Removes a known anti-pattern, subject to measurement (Infor Visual is unreachable on this workstation) | APPROVED |
| UX-001 | `Module_Waitlist/Views/NewRequestDetailsPage.xaml`, `NewRequestResultPage.xaml`, `NewRequestSummaryPage.xaml`, `NewRequestWorkCenterPage.xaml`; view models | 31 text-bearing elements carry literal English and no `x:Uid`; several view models build English in code | The other 9 New Request pages and every generic request page are localized | One wizard, two standards | APPROVED |
| DEV-002 | `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestDieData.cs:135–144` | Two `<summary>` blocks stacked on `DieSearchPartNumber` | The tooltip and IntelliSense show the wrong description | Comment accuracy | APPROVED |
| DB-001 | `MTM_Waitlist.Waitlist.View/Services/WaitlistRequestService.cs:314`, `:1198` | Duplicate detection filters `_requests`, an in-memory dictionary; the store insert has no guard | A duplicate raised from another workstation is invisible until this client refreshes | Two operators can raise the same request twice | APPROVED |
| DEV-003 | 24 XAML files in the two workflows; 21 spacing findings alone in `Module_Waitlist/Controls/WaitlistLineCardView.xaml` | 31 spacing values off the 4-epx scale, 30 raw `FontSize` attributes, 1 literal `#FF000000` colour | The other surfaces follow the design system; these two workflows do not | Visual inconsistency and a design system nobody can hold to | APPROVED |
| DEV-004 | `MTM_Waitlist.GenericRequest/Views/GenericRequestPartPage.xaml.cs` (8 statements from :41), `Module_Waitlist/Controls/WaitlistLineCardView.xaml.cs:212` (9), `Module_Waitlist/Controls/WaitlistStatusFlyout.xaml.cs:64` (6) | The part page's exact-match acceptance and typed-number refusal live in the code-behind | A business rule in a file the test suite cannot reach; the rule text itself says so | Testable rules, thin code-behind | APPROVED |
| DEV-005 | `WaitlistCardCellTemplateSelector.cs:107`, `WaitlistLineCardDetailTemplateSelector.cs:104`, `GenericRequestPartKind.cs:42`, `GenericRequestPartPage.xaml.cs:21` | Four private static fields are PascalCase, not `s_camelCase` | The repository rule names them `s_camelCase`; these four are in files the audit already opens | One casing rule, four trivial renames | APPROVED |
| MOD-005 | `App.xaml.cs:489`, `:645`; `SetupPartSelectionViewModel.cs:56`, `SetupReviewViewModel.cs:128`, `WaitlistViewDetailViewModel.cs:517`, `WaitlistViewViewModel.cs:636` | Five non-handler members are `async void`; `TryFlushLogStore` awaits without the suffix | MOD-003 fixes the two workflows and leaves the rest; the export measures the whole repository | Finish the contract rather than fix half of it | APPROVED |
| DEV-006 | 9 files in the two workflows, widest is `MTM_Waitlist.GenericRequest/Models/GenericRequestOptions.cs` with 10 public types | Files declare two to ten public types each | Owner decision, taken against the recommendation: D-4 grandfathers this rule and the guard reports 48 findings on it | Consistency, chosen deliberately | APPROVED |
| UX-002 | `Module_Core/Views/ShellPage.xaml:283`, `MTM_Waitlist.Mock.Service/Views/ServiceShellWindow.xaml:58` | `PaneDisplayMode="Left"` pins the pane | Owner decision, taken against the recommendation: the mode is not in this repository's rules and a fixed rail is a design choice | A pane that adapts to window width | APPROVED |
| DB-002 | 37 tables across 76 rows, e.g. `waitlist_requests_queue` (95 references), `config_settings_history` (57), `visual_part_matches_result` (41) | Names like `_queue`, `_audit`, `_registry`, `_history`, `_catalog`, `_result` are not plural | D-7 grandfathers pre-existing SQL naming; the blast radius is the largest in this audit | Plural naming, with a tool and a test proving the rename first | APPROVED |
| DB-003 | `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert.sql`, `sp_Dunnage_Types_Insert.sql` | Two procedures sit loose in the folder; the two newer ones beside them use `create.sql`/`rollback.sql` folders | No rollback for either, against the file-per-artifact rule | One artifact convention | APPROVED |
| SEC-001 | `MTM_Database_Deployment.Core/Services/AppliedSeedLedger.cs`, `DatabaseBackup.cs`, `Service_MySqlGateway.cs` | 17 SQL statements are written in C# | `InlineSqlAuditTests` excludes this project by name for its own documented reason | No SQL text in code, if the tool can be made to comply | APPROVED |

---

## 6. Approved Replacements

### 6.1 MOD-001 — make the current-job guard real

- **Existing**: `ValidateCurrentJobState(_state.WorkCenter, _state.WorkCenter)`.
- **Replacement**: read the work centre's current active job at submit time and compare it with the job the
  draft was filled from; block only on a proven difference.
- **Mechanism**: `IRequestJobPartAvailabilityProvider.GetAvailabilityAsync(workCenter)` (already registered) and
  the existing `NewRequestFlowRules.ValidateActiveJobsForWorkCenter(workCenter, new[] { capturedJob })`.
- **Alternatives considered**: remove the guard (loses the intent entirely); keep the self-comparison (nothing
  improves); call `IActiveJobItemResolverService` directly (the composition root is the only permitted place to
  see both `MTM_Waitlist.Setup` and the Settings snapshot).
- **Chosen behaviour when the read fails**: allow submission. The provider already reports a failed read as
  `RequestJobPartAvailability.None`, and blocking on an unreadable store would refuse work the floor can raise
  today — the reason the original fix was reverted on 2026-10-16.
- **Effort**: medium.

### 6.2 MOD-002 — resolve pages through DI instead of a static locator

- **Existing**: `Frame.Navigate(pageType)` requires a parameterless constructor, so each generic request page
  resolves its own view model from `GenericRequestPageServices`.
- **Replacement**: `NavigationService` resolves the page instance from the host `IServiceProvider` and sets it as
  the frame content, so a page can take its view model by constructor. Delete `GenericRequestPageServices`, its
  `Configure` call in `App.xaml.cs`, and the 11 parameterless constructors.
- **Alternatives considered**: keep the locator (retains two paths); give the library its own copy of
  `App.GetService` (impossible — the library cannot reference the app); leave pages DI-registered and the
  locator as a fallback (that is today's duplicate path).
- **Compatibility**: `NavigationService` is shared by every screen, so this must be done as one change with the
  full test suite green; the audit test suite includes `ShellHostingAuditTests` and `PageActivationAuditTests`.
- **Effort**: medium-large.

### 6.3 MOD-003 — an awaitable navigation load

- **Existing**: `INavigationAware.OnNavigatedTo(object)` returns `void`.
- **Replacement**: add `Task OnNavigatedToAsync(object)` with a default implementation that calls the existing
  method, and have `NavigationService` await it before the navigation event completes. Convert the six New
  Request view models (and optionally the four other `async void` cases) to the async member.
- **Alternatives considered**: leave as-is (crash surface stays); wrap every load in a try/catch at the call site
  (does not make navigation wait, and tests still cannot await the load).
- **Effort**: medium-large.

### 6.4 MOD-004 — delete the dead seam member

- **Existing**: `IGenericRequestStepData.ReadPartsAsync`, which answers `Unavailable` by design.
- **Replacement**: delete it from the interface, from `GenericRequestLiveStepData`, and from the two test
  doubles (`GenericRequestTestDoubles`, `GenericRequestDieSearchTests`).
- **Alternatives considered**: implement it against `IGenericRequestPartData` (adds a second path to the same
  answer, which is the problem it was left to avoid).
- **Effort**: small.

### 6.5 PERF-001 — one batch read for work-center pictures

- **Existing**: `foreach (var workCenter in activeWorkCenters) await ResolveWorkCenterImagePathAsync(...)`.
- **Replacement**: call `IImageOverrideReadService.GetOverridesByScopeAsync("work_center")` once — the interface
  documents it as the batch form — and resolve each work center's picture from that map, still falling back to
  `ImageLocationDefaults.WorkCenterDefaultPath` exactly as today.
- **Alternatives considered**: parallelise the existing loop (`Task.WhenAll`) — still N round trips and N files;
  cache the lookup across visits (stale pictures, and it would hide a store failure).
- **Acceptance evidence**: the work-center page issues one override read per page load, verified by the
  service's own log line count.
- **Effort**: small.

### 6.6 PERF-002 — run the two part reads together

- **Existing**: `await` the Visual shape, then `await` the floor read.
- **Replacement**: start both, await both, then apply the existing rule: if either did not answer, the step
  reports `Unavailable`. An empty live Visual answer is still an answer.
- **Alternatives considered**: drop the floor read (loses the floor-only part numbers); drop the Visual read
  (loses descriptions).
- **Acceptance evidence**: a part-step load shows one wait on the slower of the two reads; measured with the
  existing timing test's approach (`GenericRequestPartSearchTimingTests`) rather than a new benchmark.
- **Effort**: small-medium.

### 6.7 PERF-003 — remove `Task.Run` around an async read

- **Existing**: `Task.Run(async () => await shape.ReadAsync(...))`.
- **Replacement**: await the read directly.
- **Constraint**: Infor Visual was unreachable from the audit workstation, so the timing claim cannot be settled
  here. Measure on the plant network (or on the cached path with the probe verdict `Cached`) before removing the
  wrapper; keep the wrapper where a measurement shows a UI stall.
- **Alternatives considered**: keep `Task.Run` everywhere (costs a thread per keystroke-driven read);
  `ConfigureAwait(false)` only (already present inside the read).
- **Effort**: small.

### 6.8 DB-001 — a store-backed duplicate check

- **Existing**: `WaitlistRequestService.SubmitAsync` asks `GetActiveRequests(building)`, which filters the
  in-memory `_requests` dictionary.
- **Replacement**: new read procedure `sp_waitlist_request_active_match_get(p_building, p_work_center, p_item,
  p_input_value)` returning the matching active request's public id, plus `rollback.sql`; `SubmitAsync` calls it
  before `sp_waitlist_request_insert` and keeps the in-memory check as a fast path. A read that fails must not
  block a legitimate request.
- **Alternatives considered**: extend `sp_waitlist_request_list` with predicates (the board's read is already
  carrying 17 columns and a retention window; a second caller would inherit both); a unique index on the queue
  (rejected — a resolved request must be raisable again); rely on the in-memory check (today's behaviour).
- **Effort**: medium.

### 6.9 UX-001 — localize the four remaining pages

- **Existing**: 31 literal strings across `NewRequestDetailsPage` (3), `NewRequestResultPage` (5),
  `NewRequestSummaryPage` (15), `NewRequestWorkCenterPage` (8); plus English built in code, e.g.
  `$"Work Center: {state.WorkCenter}"` in six view models.
- **Replacement**: add `x:Uid` to each element and an entry to `Strings/en-us/Resources.resw`; move code-built
  text behind `GetLocalized()`/`LocalizeOrDefault` like the rest of the wizard.
- **Alternatives considered**: move all text into view-model properties (loses the `x:Uid` convention the other
  nine pages follow).
- **Effort**: small-medium.

### 6.10 DEV-001 — a localization guardrail for both workflows

- **Existing**: `SettingsPageMarkupTests` verifies every `x:Uid` resolves to a resource entry, for settings only.
- **Replacement**: one audit test over both workflows asserting (a) every literal `Text`/`Content`/`Header`/
  `PlaceholderText` on a text-bearing element carries an `x:Uid`, and (b) every `x:Uid` in those files resolves
  in any shipped `.resw`.
- **Alternatives considered**: rely on review (that is what let 31 literals accumulate).
- **Effort**: small.

### 6.11 AI-001 — disable the unused wireframe extension

- **Existing**: nine Spec Kit extensions installed, 90 `speckit.*` agents (623 KB). The `wireframe` extension
  contributes seven commands and four hook entries in `.specify/extensions.yml`.
- **Replacement**: remove its hook entries and its seven agent/skill files, or keep them only if wireframes are
  planned.
- **Evidence**: no `wireframes/` directory exists under any of the 25 specs; UI design in this repository runs
  through `docs/ui-designs` and the `qol-ui-design` skill.
- **Alternatives considered**: leave installed (loads seven unused agent descriptions into every session).
- **Effort**: small, reversible.

### 6.12 AI-003 — investigate four silent extensions

- **Existing**: `assess`, `harness`, `optimize` and `spectest` are installed; no artifact from any of them exists
  under `specs/` (25 features, 25 `.spec-context.json` files, 10 compacted artifacts).
- **Replacement**: none yet. Record whether each is intended for future use, then decide per extension in a
  later change.
- **Alternatives considered**: prune now (absence of artifacts is not proof of intent).
- **Effort**: small.

### 6.13 DEV-003 — design-system conformance for the two workflows' XAML

- **Existing**: 31 spacing values off the 4-epx scale (21 in `Module_Waitlist/Controls/WaitlistLineCardView.xaml`
  alone), 30 raw `FontSize` attributes, and one literal `#FF000000` at `WaitlistLineCardView.xaml:108`. The rules
  are already written down in `.github/instructions/winui3-scaling-routing.instructions.md` and
  `winui3-adoption.instructions.md`.
- **Replacement**: snap every margin, padding and spacing to 0/4/8/12/16/24; replace each numeric `FontSize` with
  the type-ramp style that carries that size; replace the literal colour with the theme brush that means it.
- **Scope boundary**: the two workflows only. The repository-wide remainder — a further 161 spacing findings and
  65 font-size findings — stays backlog (section 18).
- **Alternatives considered**: take the whole 216-row backlog (a 24-file-per-workflow change becomes a
  repository-wide one for no extra user benefit); leave it (two surfaces drifting from the design system).
- **Two findings rejected as false positives**: 11 of the 14 colour findings are keyed `SolidColorBrush`
  definitions in `Styles/TooltipDeveloper.xaml` and `Styles/TooltipStandard.xaml`, and the rule's own statement
  says a resource dictionary is where the theme lives. Only three are real uses.
- **Effort**: medium.

### 6.14 DEV-004 — move real logic out of page code-behind

- **Existing**: `GenericRequestPartPage.xaml.cs` holds eight statements from line 41, including the rule that a
  typed part number is accepted only when a source names exactly that number, and the refusal otherwise.
  `WaitlistLineCardView.xaml.cs` (nine statements from line 212) and `WaitlistStatusFlyout.xaml.cs` (six from
  line 64) hold similar work.
- **Replacement**: move each decision to the view model where an existing test project can reach it, and leave
  the code-behind with event wiring only.
- **Scope boundary**: the eleven one-statement handlers the export also flags
  (`if (e.ClickedItem is X option) { ViewModel.Command.Execute(option); }`) are click-forwarding glue. They
  stay, and the report says why rather than pretending the rule was met.
- **Alternatives considered**: rewrite every flagged file (eleven files changed for one statement each, to
  satisfy a rule whose implementation cannot tell glue from logic).
- **Effort**: medium.

### 6.15 DEV-005 — `s_camelCase` for four private static fields

- **Existing**: `EmptyTemplate` in `WaitlistCardCellTemplateSelector.cs:107` and
  `WaitlistLineCardDetailTemplateSelector.cs:104`, `CoilOrFlatstockItemCodes` in `GenericRequestPartKind.cs:42`,
  `PauseAfterTyping` in `GenericRequestPartPage.xaml.cs:21`.
- **Replacement**: rename to `s_emptyTemplate`, `s_coilOrFlatstockItemCodes`, `s_pauseAfterTyping`.
- **Scope boundary**: the other 32 findings in this rule stay grandfathered under D-4.
- **Alternatives considered**: take all 36 (a bulk pass, which D-4 forbids); leave these four (they are in files
  the audit already edits, and the rule is otherwise unenforced where no one looks).
- **Effort**: small.

### 6.16 MOD-005 — finish the async contract outside the two workflows

- **Existing**: the export measures 16 `async void` members. Six are the New Request `OnNavigatedTo` that MOD-003
  converts; five are genuine event handlers the rule's own statement permits (`OnSearchTextChanged`,
  `OnQuerySubmitted`, `OnItemInvoked`, `OnLuggerDragItemsCompleted`, `OnRefreshTick`). Five remain:
  `App.xaml.cs:489 OnLaunchShellReady`, `SetupPartSelectionViewModel.cs:56`, `SetupReviewViewModel.cs:128`,
  `WaitlistViewDetailViewModel.cs:517` and `WaitlistViewViewModel.cs:636`. Separately,
  `App.xaml.cs:645 TryFlushLogStore` awaits asynchronous flow without the `Async` suffix.
- **Replacement**: convert the five to the awaited form MOD-003 introduces, and rename
  `TryFlushLogStore` to `TryFlushLogStoreAsync` at its three call sites (`:620`, `:689`, `:784`).
- **Dependency**: MOD-003 must land first, because it is what provides the awaited navigation member.
- **Alternatives considered**: leave them (the crash surface MOD-003 removes from two workflows stays in four
  more places); rename every async method the guard flags (D-4 grandfathers the other nine).
- **Effort**: small once MOD-003 is in.

### 6.17 DEV-006 — one public type per file, inside the two workflows

- **Existing**: nine files in the two workflows declare more than one public type. The widest is
  `MTM_Waitlist.GenericRequest/Models/GenericRequestOptions.cs` with ten option records. Two of the nine are the
  generic and non-generic pair both named `GenericRequestStepResult` in `GenericRequestStepResult.cs`.
- **Replacement**: split eight files, one type per file, named after the type. The `GenericRequestStepResult`
  pair cannot be split without renaming one of them, so either rename the non-generic form or record it as an
  accepted exception in the same change.
- **Owner note**: this was **approved against the audit's recommendation**. D-4 grandfathers the rule and the
  repository guard reports 48 findings on it; taking it here is a deliberate decision to drain this rule inside
  the two workflows. The remaining 73 findings stay backlog.
- **Alternatives considered**: keep the co-location the generic flow was built with (the recommendation);
  split all 82 (a repository-wide rename for no behavioural gain).
- **Effort**: medium — mostly file moves and namespace churn.

### 6.18 UX-002 — let the navigation pane adapt

- **Existing**: `PaneDisplayMode="Left"` at `Module_Core/Views/ShellPage.xaml:283` and
  `MTM_Waitlist.Mock.Service/Views/ServiceShellWindow.xaml:58`.
- **Replacement**: remove the attribute in both files so the `NavigationView` uses its default `Auto` and the
  pane adapts to window width.
- **Owner note**: approved **against the audit's recommendation**. The mode is not in this repository's own
  ruleset — it comes only from the export tool — and a fixed left rail is a deliberate design choice.
- **Risk**: the navigation appearance changes at narrow widths. Drive both shells at compact and expanded widths
  before accepting the change.
- **Effort**: small.

### 6.19 DB-002 — rename the 37 non-plural tables

- **Existing**: 37 distinct tables across 76 artifact rows. The largest blast radiuses are
  `waitlist_requests_queue` (95 references), `config_settings_history` (57) and `visual_part_matches_result`
  (41). Twenty-four of the 37 are `mtm_mock` mirror tables named `visual_<shape>_result` and
  `visual_<shape>_result_stage`.
- **Replacement**: rename to plural snake_case across the artifact tree, the deployment tool's object catalog,
  the mirror procedures, the seed ledgers and every script and document that names them.
- **Owner condition — non-negotiable**: **build a rename tool and test it before touching a store.** The owner's
  decision was explicit. No hand-rename, no find-and-replace across the tree.
- **Why the audit recommended keeping them**: D-7 grandfathers pre-existing SQL naming; most names are honest
  collective nouns (`_queue`, `_audit`, `_registry`, `_history`, `_catalog`); and the plant host has no binary
  logs, so a half-applied rename is not recoverable to the minute.
- **Mandatory precautions**: the tool reports every reference it will change and every one it cannot, runs
  against a scratch database first, and the change is deployed only through `Database/DeployDatabase.cmd`, which
  copies the database to `{database}_backup` before its first statement.
- **Effort**: large. **Risk**: highest in this audit.

### 6.20 DB-003 — give the two loose receiving procedures a rollback

- **Existing**: `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert.sql` and
  `sp_Dunnage_Types_Insert.sql` sit directly in the folder as single files. The two newer procedures beside them
  (`sp_receiving_dunnage_types_get_all`, `sp_receiving_history_average_coil_weight`) use the
  `create.sql`/`rollback.sql` folder convention.
- **Replacement**: repack the two into the folder convention with a rollback each.
- **Not in scope**: the four `All*.sql` files (`AllTables`, `AllSPs`, `AllViews`, `AllSeeds`).
  `Database/Database-Ruleset.md` describes them as regenerated aggregates of artifacts that already carry their
  own rollback; a rollback beside a concatenation of rollbacks means nothing.
- **Effort**: small.

### 6.21 SEC-001 — remove SQL text from the deployment tool

- **Existing**: 17 SQL statements written in C#, all in `MTM_Database_Deployment.Core` —
  `AppliedSeedLedger.cs` (3), `DatabaseBackup.cs` (13) and `Service_MySqlGateway.cs` (2).
  `MTM_Waitlist.Tests/Module_Mock/InlineSqlAuditTests.cs` already excludes this project by name, with a
  documented reason: it is the schema tool, not application behaviour.
- **Replacement**: move each statement behind a reviewed artifact or a procedure where the shape allows it, and
  record in the audit test's exclusion list any statement that cannot move, with the reason.
- **Honest constraint**: the tool's job is to discover and copy a schema whose contents it does not know in
  advance. `INSERT INTO … SELECT * FROM …` across a discovered table list, and the catalog queries over
  `information_schema`, cannot become procedure calls without the tool first knowing the schema it exists to
  find. The proposal is therefore "make each statement classified and justified", not "no SQL anywhere".
- **Owner note**: approved **against the audit's recommendation** to keep the documented exclusion.
- **Effort**: large.

---

## 7. File-Level Change Requirements

| Path | Existing implementation | Required modification | Proposal | Reason | Mandatory | Expected outcome | Approval |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `Directory.Packages.props` | `DevWinUI` 11.1.0 | Pin 11.2.0 | DEP-001 | Fixes in the dialog path, no API this repo uses renamed | yes | solution builds on 11.2.0 | APPROVED |
| `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs` | Self-comparing guard at 355; English status strings | Re-read the work centre's job and compare; route messages through the resource mechanism | MOD-001, UX-001 | Real guard; localized messages | yes | a changed job blocks, an unreadable store does not | APPROVED |
| `MTM_Waitlist.Waitlist.NewRequest/Services/NewRequestFlowRules.cs` | `ValidateCurrentJobState`, `ValidateActiveJobsForWorkCenter` | Reuse as-is; no signature change required | MOD-001 | The rule already supports a real comparison | no | unchanged behaviour with real inputs | APPROVED |
| `MTM_Waitlist.Core/Services/NavigationService.cs` | `_frame.Navigate(pageType, parameter)` | Resolve the page from the host provider and navigate to the instance | MOD-002 | Removes the need for a parameterless constructor | yes | every page is constructed by DI | APPROVED |
| `MTM_Waitlist.GenericRequest/Services/GenericRequestPageServices.cs` | Static locator | Delete | MOD-002 | Duplicate path to the same objects | yes | one locator in the app, none in libraries | APPROVED |
| `MTM_Waitlist.GenericRequest/Views/*` (10 pages), `Module_GenericRequest/Views/GenericRequestDunnagePage.xaml.cs` | Parameterless ctor resolving through the locator | Constructor takes its view model | MOD-002 | DI construction | yes | pages resolve through DI only | APPROVED |
| `App.xaml.cs` | `GenericRequestPageServices.Configure(Host.Services)` at 204 | Delete the call | MOD-002 | Locator deleted | yes | no static provider | APPROVED |
| `MTM_Waitlist.Core/Contracts/ViewModels/INavigationAware.cs` | `void OnNavigatedTo` | Add `Task OnNavigatedToAsync(object)` with a default implementation | MOD-003 | Awaitable navigation | yes | navigation awaits the load | APPROVED |
| `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequest*ViewModel.cs` (6 files) | `async void OnNavigatedTo` | Implement `OnNavigatedToAsync` | MOD-003 | Deterministic load | yes | no `async void` in these six | APPROVED |
| `MTM_Waitlist.GenericRequest/Contracts/IGenericRequestStepData.cs` | `ReadPartsAsync` | Delete the member | MOD-004 | Dead seam | yes | seam compiles without it | APPROVED |
| `MTM_Waitlist.GenericRequest/Services/GenericRequestLiveStepData.cs` | Always-unavailable implementation at 179 | Delete | MOD-004 | Dead code | yes | no phantom answer | APPROVED |
| `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestTestDoubles.cs`, `GenericRequestDieSearchTests.cs` | Implement the member | Delete the implementations | MOD-004 | Test doubles follow the seam | yes | tests compile | APPROVED |
| `MTM_Waitlist.Waitlist.NewRequest/Services/NewRequestFlowService.cs` and `INewRequestFlowService.cs` | Per-work-center override read | One batch override read, then map paths | PERF-001 | One round trip per page load | yes | same pictures, one query | APPROVED |
| `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs` | Sequential reads; `Task.Run` | Concurrent reads; direct await | PERF-002, PERF-003 | Latency and thread cost | yes (PERF-002); conditional (PERF-003) | same answers, less waiting | APPROVED |
| `MTM_Waitlist.Waitlist.NewRequest/Services/PartMatchSearchService.cs` | `Task.Run` wrapper | Direct await | PERF-003 | Thread cost | conditional | measured before and after | APPROVED |
| `Module_Waitlist/Views/NewRequestDetailsPage.xaml` (+ `.cs`) | 3 literals, no `x:Uid` | Add `x:Uid` and resource entries | UX-001 | Localization parity | yes | all text resolves | APPROVED |
| `Module_Waitlist/Views/NewRequestResultPage.xaml` | 5 literals | as above | UX-001 | as above | yes | as above | APPROVED |
| `Module_Waitlist/Views/NewRequestSummaryPage.xaml` | 15 literals | as above | UX-001 | as above | yes | as above | APPROVED |
| `Module_Waitlist/Views/NewRequestWorkCenterPage.xaml` | 8 literals | as above | UX-001 | as above | yes | as above | APPROVED |
| `Strings/en-us/Resources.resw` | Holds the other pages' keys | Add the new keys | UX-001 | Resolution | yes | every new `x:Uid` has an entry | APPROVED |
| `MTM_Waitlist.Tests/` (new audit test) | `SettingsPageMarkupTests` pattern | Add a two-workflow localization guardrail | DEV-001 | Prevents recurrence | yes | test fails on a literal without `x:Uid` | APPROVED |
| `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestDieData.cs` | Duplicate `<summary>` at 135–144 | Keep one summary | DEV-002 | Comment accuracy | yes | IntelliSense shows the real description | APPROVED |
| `MTM_Waitlist.Waitlist.View/Services/WaitlistRequestService.cs` | In-memory duplicate check at 1198 | Ask the store before inserting; keep the fast path | DB-001 | Cross-workstation duplicates | yes | a duplicate from another client is refused | APPROVED |
| `Database/StoredProcedures/sp_waitlist_request_active_match_get/create.sql` | does not exist | New read procedure | DB-001 | Store-side match | yes | returns zero or one active match | APPROVED |
| `Database/StoredProcedures/sp_waitlist_request_active_match_get/rollback.sql` | does not exist | Drop the procedure | DB-001 | Constitution III | yes | rollback restores the schema | APPROVED |
| `.specify/extensions.yml` and `.github/agents/speckit.wireframe.*`, `.github/skills/speckit-wireframe-*` | Wireframe hooks and seven agents | Remove | AI-001 | Unused surface cost | yes | no wireframe hooks or agents | APPROVED |
| `.github/copilot-instructions.md`, `AGENTS.md` | "XAML Views stay in the app" | State the documented exception | AI-002 | Instruction accuracy | yes | an agent is not told to move correct views | APPROVED |
| 24 XAML files: `Module_Waitlist/Controls/WaitlistLineCardView.xaml`, `WaitlistLineCardDetailTemplates.xaml`, `WaitlistStatusFlyout.xaml`, 13 `Module_Waitlist/Views/NewRequest*.xaml`, 6 `MTM_Waitlist.GenericRequest/Views/*.xaml` | 31 off-scale spacing values, 30 raw `FontSize`, 1 literal colour | Snap to the 4-epx scale, use type-ramp styles and theme brushes | DEV-003 | Design-system conformance | yes | no off-scale spacing, raw size or literal colour in these files | APPROVED |
| `MTM_Waitlist.GenericRequest/Views/GenericRequestPartPage.xaml.cs` | 8 statements from :41, including the exact-match acceptance rule | Move the rule to `GenericRequestPartViewModel`; leave event wiring | DEV-004 | A rule the tests can reach | yes | the accept/refuse behaviour is unchanged and now tested | APPROVED |
| `Module_Waitlist/Controls/WaitlistLineCardView.xaml.cs`, `WaitlistStatusFlyout.xaml.cs` | 9 and 6 statements of logic | Move to the owning view model or a behaviour | DEV-004 | Thin code-behind | yes | code-behind holds wiring only | APPROVED |
| `WaitlistCardCellTemplateSelector.cs`, `WaitlistLineCardDetailTemplateSelector.cs`, `GenericRequestPartKind.cs`, `GenericRequestPartPage.xaml.cs` | 4 private static fields in PascalCase | Rename to `s_camelCase` | DEV-005 | Repository naming rule | yes | fields follow `s_camelCase` | APPROVED |
| `App.xaml.cs` | `OnLaunchShellReady` at 489 is `async void`; `TryFlushLogStore` at 645 lacks the suffix | Convert and rename; update three call sites | MOD-005 | Async contract | yes | no non-handler `async void` there | APPROVED |
| `MTM_Waitlist.Setup/ViewModels/SetupPartSelectionViewModel.cs`, `SetupReviewViewModel.cs`; `MTM_Waitlist.Waitlist.View/ViewModels/WaitlistViewDetailViewModel.cs`, `WaitlistViewViewModel.cs` | `async void OnNavigatedTo` | Implement the awaited member from MOD-003 | MOD-005 | Async contract | yes | those four load deterministically | APPROVED |
| 9 files in the two workflows, incl. `MTM_Waitlist.GenericRequest/Models/GenericRequestOptions.cs` | 2–10 public types per file | Split one type per file; resolve the `GenericRequestStepResult` pair by rename or recorded exception | DEV-006 | File layout | yes | one public type per file, or a recorded exception | APPROVED |
| `Module_Core/Views/ShellPage.xaml`, `MTM_Waitlist.Mock.Service/Views/ServiceShellWindow.xaml` | `PaneDisplayMode="Left"` | Remove the attribute | UX-002 | Adaptive pane | yes | the pane follows the window width | APPROVED |
| 37 table artifacts across `Database/Tables`, `Database/Mock/Tables`, `Database/Bootstrap`, `Database/Seeds`, plus `AllTables.sql` copies | Non-plural names | Rename with a tested tool; update the object catalog, mirror procedures and every reference | DB-002 | Naming, chosen deliberately | yes | 37 renamed, no reference left stale | APPROVED |
| `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert.sql`, `sp_Dunnage_Types_Insert.sql` | Loose files, no rollback | Repack into `create.sql`/`rollback.sql` folders | DB-003 | Artifact convention | yes | both carry a rollback | APPROVED |
| `MTM_Database_Deployment.Core/Services/AppliedSeedLedger.cs`, `DatabaseBackup.cs`, `Service_MySqlGateway.cs`; `MTM_Waitlist.Tests/Module_Mock/InlineSqlAuditTests.cs` | 17 SQL statements in C#, excluded from the audit test | Move each behind an artifact where the shape allows; justify the rest in the exclusion list | SEC-001 | Constitution III | yes | every statement is either an artifact or a justified entry | APPROVED |

---

## 8. Cross-Project Changes

| Change | Projects | Why it cannot be split |
| --- | --- | --- |
| Page construction through DI (MOD-002) | `MTM_Waitlist.Core`, `MTM_Waitlist`, `MTM_Waitlist.GenericRequest`, `Module_GenericRequest` | A half-applied change leaves either a page with no constructor DI can satisfy or a locator with no caller |
| Awaitable navigation (MOD-003) | `MTM_Waitlist.Core`, `MTM_Waitlist.Waitlist.NewRequest`, and every view model implementing `INavigationAware` | The interface and its implementations must compile together; the default implementation keeps the other modules unchanged |
| Duplicate check (DB-001) | `MTM_Waitlist.Waitlist.View`, `Database/StoredProcedures` | The procedure and its caller ship together, with the rollback |
| Localization (UX-001) + guardrail (DEV-001) | app XAML, `Strings/en-us/Resources.resw`, tests | The guardrail is what proves the localization is complete |
| DevWinUI (DEP-001) | `MTM_Waitlist`, `MTM_Waitlist.Shared`, `MTM_Database_Deployment` | One central version serves all three |
| Table rename (DB-002) | every project, every SQL artifact, the deployment tool, `docs/` and `specs/` | A rename that reaches only some of them leaves a store the app can no longer read |
| Deployment-tool SQL (SEC-001) | `MTM_Database_Deployment.Core`, `MTM_Waitlist.Tests` | Each statement moves with its exclusion-list entry, or the audit test fails the build |
| Async contract (MOD-003 then MOD-005) | `MTM_Waitlist.Core`, then `MTM_Waitlist.Setup`, `MTM_Waitlist.Waitlist.View`, `MTM_Waitlist`, `Services/` | MOD-005 has nothing to implement until MOD-003 supplies the awaited member |

Shared components touched by exactly one proposal each: `NavigationService` (MOD-002), `INavigationAware`
(MOD-003), `WaitlistRequestService` (DB-001), `ImageLocationService`'s read service (PERF-001, read-only use),
`Resources.resw` (UX-001), the two `NavigationView` shells (UX-002), `InlineSqlAuditTests` (SEC-001).

**Ordering that matters**:

1. MOD-002 and MOD-003 both change navigation. They must be separate changes, never interleaved; both need the
   full test suite green before the next starts.
2. MOD-005 must follow MOD-003.
3. DEV-003 and DEV-004 both rewrite the same 24 XAML files from different angles. Land DEV-003 first (a purely
   mechanical attribute change), then DEV-004, so a visual regression is attributable to one of them.
4. DB-002 goes last of everything, and only after its rename tool exists and has been proved on a scratch
   database.

---

## 9. AI Development Environment

### 9.1 Installed today

| Surface | Count | Notes |
| --- | --- | --- |
| Always-applied instructions | 5 | `copilot-instructions.md` (19.8 KB), `mcp-doc-research`, `response-format`, `spec-kit`, `document-authoring` |
| Path-scoped instructions | 10 | 0.6–12.3 KB each; the largest are `test-conventions` (12.3 KB) and `startup-rebuild` (10.7 KB) |
| Custom agents | 92 files | 90 are `speckit.*`; two are the module workflows (`Module Create Agent`, `Work Center Setup Change Agent`) |
| Skills | 82 directories | project, plugin and SDK scopes |
| Prompt files | 0 | `.github/prompts` is empty (removed in favour of agents and skills) |
| MCP servers | 2 | `microsoft-learn` (HTTP) and `context7` (stdio via `npx`), declared together in `.mcp.json` |
| Spec Kit extensions | 9 | `assess`, `bug`, `companion`, `harness`, `optimize`, `review`, `spectest`, `token-budget`, `wireframe` |
| Hooks | 2 | `userPromptSubmitted` and `agentStop` → `.specify/events.py` |

### 9.2 What is installed but evidently unused

| Extension | Agent files | Evidence of use | Proposal |
| --- | --- | --- | --- |
| `wireframe` | 7 | none — no `wireframes/` folder under any of the 25 specs | AI-001 |
| `assess` | 5 | none found | AI-003 |
| `harness` | 5 | none found | AI-003 |
| `optimize` | 3 | none found | AI-003 |
| `spectest` | 4 | none found | AI-003 |
| `companion` | ~20 | 25 `.spec-context.json` files | keep |
| `token-budget` | 5 | 10 compacted artifacts (`*.full.md`) | keep |
| `review`, `bug` | 9 | used per the spec workflow conventions | keep |

### 9.3 Statement the audit corrected

`.github/copilot-instructions.md` line 32 states that XAML views stay in the app under `Module_*/Views`. Ten
pages of the generic request flow live in `MTM_Waitlist.GenericRequest/Views` and its step control in
`MTM_Waitlist.GenericRequest/Controls` by design (spec 015, `research.md` "screen wording lives in each
library's own resw"), and `docs/guides/guides-xaml-surface-inventory.md` records them there. The instruction is
therefore incomplete rather than the code wrong — a distinction an agent cannot make without the correction
(AI-002).

### 9.4 What was not done

- `/agent-performance-audit` is manual-invocation only; it was **not** run and its findings are not claimed here.
- The `mcp-doctor` probe was not needed: both servers are declared and this session used Microsoft Learn tools;
  the NuGet MCP tools failed for a local SDK reason recorded in section 3.3.
- No MCP server is proposed. Context7 and Microsoft Learn cover this repository's documentation needs, and the
  retired code-graph server is not to be reintroduced (owner decision 2026-10-17).

---

## 10. Security Requirements

### 10.1 Findings

- **No vulnerable package** in any of the 17 projects (2026-11-29, nuget.org).
- **No deprecated package.**
- **No credential in `appsettings.json`.** Every connection-string and password value is empty and supplied
  through a per-user environment variable; the file was read structurally (keys and value lengths only) and no
  value was printed, copied or logged.
- **No unsanitised SQL** in the two workflows: reads travel checked-in script files or stored procedures, and
  the insert is a parameterised procedure call (`sp_waitlist_request_insert`).
- **The Visual connection attempt is bounded** to the probe's two-second timeout before it is opened
  (`VisualQueryExecutor.BoundConnectAttempt`), which is a deliberate fail-fast rather than a security control.
- **17 SQL statements are written in C#** in the deployment tool (`MTM_Database_Deployment.Core`). They are the
  tool's own catalog and copy statements, they run with the tool's own credentials, and the audit test excludes
  that project by name. None of them takes a value from a request or a user; the database and table names they
  interpolate are read from `information_schema` and are backtick-quoted or literal-escaped by the tool's own
  `Quote`/`Literal` helpers. This is a constitution-III regularity finding, not an injection finding — but it is
  the only place in the solution where statement text lives in C#, so SEC-001 exists.

### 10.2 Not verified

`NuGet-review_supply_chain_security` (central package management, package source mapping, NuGet audit,
`NuGet.Config` validity) could not run — the same SDK assembly fault as section 3.3. Central package management
is demonstrably on (`ManagePackageVersionsCentrally=true`, no per-reference versions). Source mapping and audit
mode are unverified and should be read with the skill once the tool works.

### 10.3 Requirements carried by approved work

1. DB-001 adds a read procedure only; no new privilege, no dynamic SQL, parameters bound by name.
2. MOD-002 removes a static provider reference, narrowing the reachable object graph rather than widening it.
3. UX-001 moves text into resources; no user-controlled value becomes a format string.
4. DEP-001 introduces no new dependency.
5. SEC-001 must not weaken the deployment tool: every statement that stays in C# keeps its existing
   quoting/escaping helper, and the exclusion list it adds is a written justification, never a silent skip.
6. DB-002's rename tool runs read-only until the owner accepts its report, and the store is written only through
   `Database/DeployDatabase.cmd`, which backs up first.

---

## 11. Performance Requirements

| Proposal | Change | How it is validated |
| --- | --- | --- |
| PERF-001 | One override read per work-center page load instead of one per work center | Count the `sp_config_images_locations_get` executions logged by `ImageOverrideReadService` during one page load: today N+1, after: N+1 → 1 batch read plus no per-center reads |
| PERF-002 | Visual and floor reads run together | Time the part step with `GenericRequestPartSearchTimingTests`'s approach: elapsed ≈ max(Visual, floor) instead of the sum |
| PERF-003 | No `Task.Run` around an async read | Measure on the plant network (Infor Visual was unreachable at audit time). Record before/after elapsed and UI responsiveness; keep the wrapper where a stall is measured |

No performance claim in this document is a measured number. The audit did not benchmark; it recorded where the
work is and how to prove the change. That is deliberate: an invented benchmark is worse than none.

---

## 12. UX and Maintainability Requirements

1. Every screen in both workflows resolves its text through `x:Uid` or `GetLocalized()`; no literal English in
   markup and no English built in code (UX-001).
2. The four localized pages keep their current layout, wording and behaviour — the change is where the text comes
   from, not what it says.
3. A guardrail test fails the build if a new literal text element arrives without `x:Uid` in either workflow
   (DEV-001).
4. Both flows keep their existing unavailable/empty/populated presentation rules; nothing in this specification
   adds or removes a state.
5. A failed duplicate read at submit does not block a request; the operator is not shown a new failure mode
   (DB-001).
6. A failed work-center picture lookup still draws the default picture, exactly as today (PERF-001).
7. No visual or interaction behaviour changes in the two workflows: the spacing, type-ramp and colour work
   (DEV-003) alters how a value is expressed, not what the screen does, and the same is true of the pane change
   (UX-002).
8. The part page accepts and refuses exactly what it accepts and refuses today (DEV-004) — the rule moves, it
   does not change. Its existing behaviour is the acceptance test.
9. Nothing in the convention work adds a rule that a reviewer must remember: each rule that is adopted gets a
   test or a guard, and each rule that is deliberately left alone is named with its reason in the report.

---

## 13. Architecture and Compatibility Requirements

1. **One DI path.** After MOD-002 no library holds a static `IServiceProvider`; pages are constructed by the
   container.
2. **Navigation contract.** `INavigationAware` keeps its existing members; the async member is additive with a
   default implementation, so modules outside this scope compile unchanged.
3. **Project graph unchanged.** No new project reference is introduced by any approved proposal. MOD-002 removes
   a static dependency from `MTM_Waitlist.GenericRequest` on the host's lifetime.
4. **Framework and SDK unchanged.** .NET 10, Windows App SDK 2.7.0 and the `WindowsSdkPackageVersion` pin stay
   as they are; DEP-001 changes only DevWinUI's version.
5. **Constitution III.** Every data operation stays on a stored procedure; DB-001 ships `create.sql` and
   `rollback.sql` in the same change.
6. **No demo mode.** Nothing in this specification substitutes sample data; `RetiredSymbolAuditTests` must stay
   green.
7. **Live-then-cached rule unchanged.** PERF-002 and PERF-003 change when reads run, not when the mirror is
   consulted; a reachable-but-empty Visual answer remains a real answer.
8. **One convention rule per change.** DEV-003, DEV-004, DEV-005, DEV-006 and MOD-005 are each their own commit,
   so a rule can be reviewed and reverted on its own — the discipline D-4 requires even where the owner has taken
   a rule out of the backlog.
9. **The two resource dictionaries are not touched.** `Styles/TooltipDeveloper.xaml` and
   `Styles/TooltipStandard.xaml` define keyed brushes; the theme lives there by the rule's own statement.

---

## 14. Implementation Plan

### Phase 1 — Safety and hygiene (no behaviour change)

| Step | Work | Proposals | Completion |
| --- | --- | --- | --- |
| 1.1 | Fix the duplicated doc comment | DEV-002 | builds; IntelliSense shows one summary |
| 1.2 | Delete the dead `ReadPartsAsync` seam member and its doubles | MOD-004 | solution builds; generic request tests green |
| 1.3 | Rename the four private static fields to `s_camelCase` | DEV-005 | builds; no reference left stale |
| 1.4 | Repack the two loose receiving procedures into `create.sql`/`rollback.sql` folders | DB-003 | both carry a rollback that restores the schema |
| 1.5 | Add `sp_waitlist_request_active_match_get` with rollback, deploy it through `Database/DeployDatabase.cmd` | DB-001 (schema half) | procedure exists; rollback restores |

Prerequisites: database deployment uses the repo tool; every write to a plant-host store needs the pre-write
backup the tool performs (there are no binary logs).

### Phase 2 — Dependencies

| Step | Work | Proposals | Completion |
| --- | --- | --- | --- |
| 2.1 | Pin DevWinUI 11.2.0; restore; build; open each dialog once | DEP-001 | clean build; three dialogs open and close |

### Phase 3 — Performance

| Step | Work | Proposals | Completion |
| --- | --- | --- | --- |
| 3.1 | Batch the work-center override read | PERF-001 | one batch read per page load; pictures unchanged |
| 3.2 | Run the Visual and floor part reads together | PERF-002 | part step returns after the slower read |
| 3.3 | Measure, then remove `Task.Run` around async reads | PERF-003 | measurement recorded; wrapper kept where a stall shows |

### Phase 4 — Correctness

| Step | Work | Proposals | Completion |
| --- | --- | --- | --- |
| 4.1 | Make the submit-time job check real, with the allow-on-unreadable rule | MOD-001 | a changed job blocks with the existing message; an unreadable store does not |
| 4.2 | Call the duplicate procedure from `SubmitAsync` | DB-001 (client half) | a duplicate raised elsewhere is refused; failed read does not block |

### Phase 5 — Navigation and async

| Step | Work | Proposals | Completion |
| --- | --- | --- | --- |
| 5.1 | Resolve pages from DI in `NavigationService`; delete the locator and the 11 parameterless constructors | MOD-002 | every screen still navigates; full suite green |
| 5.2 | Add `OnNavigatedToAsync`; convert the six New Request view models | MOD-003 | no `async void` navigation in the two workflows |
| 5.3 | Convert the four `OnNavigatedTo` members outside the two workflows and `OnLaunchShellReady`; rename `TryFlushLogStoreAsync` | MOD-005 | no non-handler `async void` remains; async methods carry the suffix |

5.1, 5.2 and 5.3 are separate changes. 5.1 lands first because it touches the frame's navigation path; 5.3 has
nothing to implement until 5.2 supplies the awaited member.

### Phase 6 — Localization

| Step | Work | Proposals | Completion |
| --- | --- | --- | --- |
| 6.1 | Add `x:Uid` and resource entries to the four pages; move code-built text into resources | UX-001 | no literal English left in either workflow |
| 6.2 | Add the guardrail test | DEV-001 | the test passes on the fixed tree and fails on a literal |

### Phase 7 — AI environment

| Step | Work | Proposals | Completion |
| --- | --- | --- | --- |
| 7.1 | Correct the view-placement rule in the instructions and `AGENTS.md` | AI-002 | both files describe the library exception |
| 7.2 | Remove the wireframe extension's hooks and agents | AI-001 | no wireframe agents or hooks remain |
| 7.3 | Investigate the four silent extensions and report | AI-003 | a written finding per extension, with a recommendation |

### Phase 8 — Convention conformance (the two workflows)

| Step | Work | Proposals | Completion |
| --- | --- | --- | --- |
| 8.1 | Snap spacing to the 4-epx scale across the 24 files | DEV-003 | no off-scale value remains in those files |
| 8.2 | Replace 30 raw `FontSize` values with type-ramp styles | DEV-003 | no numeric `FontSize` remains in those files |
| 8.3 | Replace the one literal colour with a theme brush | DEV-003 | no literal colour remains in those files |
| 8.4 | Move the part page's accept/refuse rule to its view model; move the two controls' logic to a seam | DEV-004 | behaviour unchanged; new tests cover the moved rule |
| 8.5 | Split the eight splittable multi-type files | DEV-006 | one public type per file, or a recorded exception for the `GenericRequestStepResult` pair |
| 8.6 | Remove `PaneDisplayMode="Left"` in both shells; drive both at compact and expanded width | UX-002 | pane follows the window width and both shells render |

8.1 to 8.3 are one proposal but land as three commits, in that order, so a visual regression is attributable.
8.4 follows 8.1–8.3 because both edit the same files.

### Phase 9 — Database normalization

| Step | Work | Proposals | Completion |
| --- | --- | --- | --- |
| 9.1 | **Build the rename tool and test it.** It enumerates every reference to each table across SQL, C#, scripts, docs and specs, and reports what it cannot classify | DB-002 (prerequisite) | a dry run on the current tree reports a complete reference set with nothing unclassified |
| 9.2 | Prove the tool on a scratch database: rename, deploy, run the full suite, compare, restore | DB-002 (prerequisite) | the scratch store deploys and reads identically after the rename |
| 9.3 | Rename the 37 tables and the object catalog, mirror procedures and seeds | DB-002 | no stale reference; suite green; deploy tool reports no drift |

9.1 and 9.2 are **mandatory before 9.3** — the owner's condition on approving DB-002. No hand-rename. Every
write goes through `Database/DeployDatabase.cmd`, which copies to `{database}_backup` first.

### Phase 10 — Deployment-tool SQL

| Step | Work | Proposals | Completion |
| --- | --- | --- | --- |
| 10.1 | Classify each of the 17 statements: move behind an artifact, or record it in the audit test's exclusion list with a written reason | SEC-001 | every statement accounted for; `InlineSqlAuditTests` still passes |
| 10.2 | Move the ones the shape allows, one statement per commit | SEC-001 | the tool still backs up, diffs and deploys |

### Phase 11 — Verification

| Step | Work | Completion |
| --- | --- | --- |
| 11.1 | Full solution build and full test suite | green |
| 11.2 | Drive both workflows once in the running app (UI Automation recipe), at two window widths | every screen renders and submits or refuses as specified |
| 11.3 | Re-run `dotnet list package --vulnerable --deprecated --outdated` | no vulnerable or deprecated package; only intended versions changed |
| 11.4 | Re-run the convention export and diff it against the baseline | every taken rule's in-scope count is zero; the remaining counts are the tracked backlog |

---

## 15. Testing and Verification Strategy

| Area | Method |
| --- | --- |
| Build | `dotnet build MTM_Waitlist.sln`; treat `PRI175`/`PRI224` as stale artifacts and `WMC9999` as a real XAML error |
| Unit and guardrail | `dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj`; the 18 `*AuditTests` are the architecture contract |
| New tests | localization guardrail (DEV-001); submit guard with a changed job, an unchanged job and an unreadable provider (MOD-001); duplicate found, duplicate absent and read failure (DB-001); one batch override read (PERF-001); part step unavailable when either read fails (PERF-002) |
| Navigation | `PageActivationAuditTests`, `ShellHostingAuditTests`, plus a driven run of both workflows |
| UI | `scripts/ui-automation` against the built `MTM_Waitlist.exe`; verify both workflows end to end |
| Database | deploy through `Database/DeployDatabase.cmd` (shows differences before writing, copies to `{database}_backup`); verify rollback on a scratch database |
| Performance | the method stated in section 11; no invented numbers |
| Dependency | `dotnet list package --vulnerable --deprecated --outdated`; build after the version pin |
| AI environment | `copilot skill list`, `copilot mcp list`, `/env` to prove the removed extension and corrected instruction are actually loaded |
| Conventions — XAML | the convention export re-run and diffed; the in-scope `xaml.spacing-scale`, `xaml.no-raw-fontsize` and `xaml.themeresource-colours` counts fall to zero for the 24 files, and the two `Styles/Tooltip*.xaml` findings stay as recorded false positives |
| Conventions — code | re-run export plus a build. `naming.static-field-s`, `async.no-async-void`, `naming.async-suffix` and `layout.one-public-type-per-file` counts are checked against the section 18.1 backlog rather than assumed |
| Conventions — code-behind | the moved part-page rule gets view-model tests covering the exact match, a contains-only match, no match, and a failed read. `DEV-004` changes no behaviour, so the existing page tests must pass unchanged |
| Database naming (DB-002) | the rename tool's dry-run report reviewed before any write; a scratch database renamed, deployed and compared; the full suite green; `DeployDatabase.cmd` reporting no drift afterwards |
| Deployment tool (SEC-001) | after each statement moves, run a backup, a diff and a deploy against a scratch database; `InlineSqlAuditTests` green |

Rollback: each proposal is independently revertible. DEP-001 is a one-line pin. DB-001 rolls back with
`rollback.sql`. MOD-002, MOD-003 and MOD-005 are separate commits. UX-001 is additive resources. DEV-003's three
commits revert in reverse order. DB-002 reverts by the same tool in the opposite direction, or by restoring the
`{database}_backup` copy the deployment tool made.

---

## 16. Acceptance Criteria

1. `DevWinUI` is 11.2.0 in `Directory.Packages.props` and the solution builds; the three dialogs open and close.
2. `dotnet list package --vulnerable` and `--deprecated` report nothing for all 17 projects.
3. No package other than DevWinUI changed version.
4. `IGenericRequestStepData` no longer declares `ReadPartsAsync`, and nothing references it.
5. `GenericRequestPageServices` no longer exists; no library holds a static `IServiceProvider`; every generic
   request page is constructed by the container; all screens still navigate.
6. `INavigationAware` exposes an awaitable load; the six New Request view models no longer use `async void` for
   navigation, and a load failure leaves the screen usable rather than terminating the process.
7. Submitting after the work centre's job has changed is refused with the existing message; submitting when the
   availability read fails is allowed.
8. The work-center page performs one batch override read per load, and every work center still shows its
   configured picture or the default.
9. The generic part step returns after the slower of the Visual and floor reads, and still reports unavailable
   when either fails.
10. `Task.Run` is removed from the two read paths only where a measurement is recorded; where it is kept, the
    measurement is recorded too.
11. A duplicate that another workstation raised is refused with the existing duplicate result; a failed
    duplicate read does not block submission.
12. No literal `Text`/`Content`/`Header`/`PlaceholderText` in either workflow lacks an `x:Uid`, and every `x:Uid`
    resolves in a shipped `.resw`.
13. The new localization guardrail test fails when a literal is reintroduced.
14. `GenericRequestDieData` has one summary per member.
15. The wireframe extension's hooks and agents are gone; the corrected view-placement sentence is present in
    `.github/copilot-instructions.md` and `AGENTS.md`.
16. A written finding exists for each of `assess`, `harness`, `optimize` and `spectest` (AI-003).
17. The full test suite passes, including all 18 `*AuditTests`.
18. No rejected, deferred or unasked change was implemented. The register carries no such items in this run, so
    the criterion reduces to: nothing outside the 24 approved proposals changed behaviour.
19. No off-scale spacing value, numeric `FontSize` or literal colour remains in the 24 files listed by DEV-003,
    and the two `Styles/Tooltip*.xaml` dictionaries are unchanged.
20. The part page accepts and refuses exactly as it does today, and the rule now has a test in the view-model
    test project (DEV-004).
21. The four static fields are `s_camelCase` and nothing outside their files changed (DEV-005).
22. No non-handler `async void` remains in the solution, and every async method that awaits asynchronous flow
    ends with `Async` where D-4 has been taken (MOD-005).
23. Each file that declared several public types now declares one, or the `GenericRequestStepResult` pair is
    recorded as an accepted exception in the same change (DEV-006).
24. Neither `NavigationView` pins `PaneDisplayMode`, and both shells render at compact and expanded width
    (UX-002).
25. Every one of the 37 renamed tables has no stale reference anywhere in the solution, the deployment tool
    reports no drift, and the rename tool's dry run is recorded before the rename landed (DB-002).
26. Both receiving procedures carry `create.sql` and a `rollback.sql` that restores the schema (DB-003).
27. Each of the 17 SQL statements in the deployment tool is either an artifact or a justified entry in the audit
    test's exclusion list, and `InlineSqlAuditTests` still passes (SEC-001).
28. The re-run convention export reports zero findings for every rule taken in the two workflows, and the
    remaining counts match the backlog listed in section 18.

---

## 17. Risks and Constraints

| Risk | Impact | Mitigation |
| --- | --- | --- |
| MOD-002 touches the frame's only navigation path | Every screen fails if the change is wrong | Land alone; full suite plus a driven run of both workflows; revert is one commit |
| MOD-003 changes a contract ten view models implement | Compile breakage across modules | Additive default implementation; convert the two workflows first |
| MOD-001 changes submit behaviour | A legitimate request could be blocked | Allow when the read fails or returns no job; test all three cases |
| DB-001 adds a read to every submission | A store problem could block work | Treat a failed read as "no match" and proceed; the procedure is read-only |
| DEP-001 is a zero-day release | A regression in the dialog path | It is the path this repo uses; build and open each dialog before merging |
| PERF-003 has no local measurement | Removing `Task.Run` could make the UI stutter | Measure on the plant network first; keep the wrapper where a stall is shown |
| Infor Visual unreachable at audit time | Timing claims cannot be closed locally | All timing acceptance is stated as a method, not a number |
| Plant host has no binary logs | A schema mistake is not point-in-time recoverable | Deploy only through `Database/DeployDatabase.cmd`; it copies to `{database}_backup` first |
| DB-002 renames 37 tables | A missed reference breaks the app, the deploy tool or the mirror, and it is the least recoverable change in this audit | Its own tool, tested on a scratch database first; dry-run report reviewed; deployed last of everything |
| DEV-003 changes 31 spacing values and 30 font sizes | Visual drift nobody notices until a plant-floor screen looks wrong | Three commits in a fixed order; drive both workflows at two widths; no behaviour change |
| DEV-006 splits files | Namespace and `using` churn for no behavioural gain | One file per commit; the `GenericRequestStepResult` pair is resolved by rename or recorded exception |
| SEC-001 moves deployment-tool SQL | The tool that backs the plant host up is the tool being changed | Move one statement per commit; prove backup, diff and deploy after each |
| 24 proposals in one release | Hard to attribute a regression | Phase order, one-proposal-per-change commits, and the re-run export in 11.4 |

---

## 18. Out of Scope

- **Every other workflow**: the work-order New Request is in scope, the waitlist board, Module_Setup, Module_Settings
  and the startup flow are not. Findings in them were not researched and are not proposed.
- **Reintroducing a code-graph or indexed-exploration MCP server** (retired by owner decision, 2026-10-17).
- **Any demo/mock mode** (constitution II; `RetiredSymbolAuditTests`).
- **Adding inline SQL** or bypassing the stored-procedure rule (constitution III).
- **Moving the generic request views into the app.** The library placement is a documented decision (spec 015);
  only the instruction that says otherwise is corrected (AI-002).
- **Removing the other four silent Spec Kit extensions.** AI-003 investigates; removal would be a separate,
  separately approved change.
- **`NuGet-review_supply_chain_security` recommendations** — the tool could not run (section 3.3).
- **Fixing the repository-wide convention backlog.** Section 18.1 lists it with counts. Taking a rule inside the
  two workflows does not take it anywhere else, and D-4's "one rule at a time, each estimated and put to the
  owner" discipline governs what happens next.

### 18.1 Convention export — what was left alone, and why

The export reported 576 rows. 89 sit inside the two workflows; the rest are repository-wide. This is the
remainder, with the reason each was not proposed.

| Rule | Rows in export | In scope | Remaining | Why the remainder stays |
| --- | ---: | ---: | ---: | --- |
| `xaml.spacing-scale` | 192 | 31 | 161 | Only the two workflows were taken; the rest is a separate, much larger visual change |
| `xaml.no-raw-fontsize` | 95 | 30 | 65 | Same |
| `xaml.themeresource-colours` | 14 | 1 | 13 | **11 are false positives** — keyed brushes defined in `Styles/TooltipDeveloper.xaml` and `Styles/TooltipStandard.xaml`, which the rule's own statement says is where the theme lives. The 2 real ones (`ShellPage.xaml:31`, `ClickToEnlargeImageView.xaml:13`) stay backlog |
| `mvvm.thin-codebehind` | 55 | 14 | 41 | Only the three material cases were taken. The rest are one-statement event-handler branches |
| `layout.one-public-type-per-file` | 82 | 9 | 73 | D-4 grandfathers it; taking it inside the two workflows is the owner's deliberate exception |
| `naming.static-field-s` | 36 | 4 | 32 | D-4 grandfathers it; the four taken are in files the audit already edits |
| `naming.async-suffix` | 1 | 1 | 0 | Taken in full |
| `async.no-async-void` (JSON only) | 16 | 11 | 5 | The five remaining are genuine event handlers the rule's own statement permits |
| `sql.table-naming` | 76 | 0 | 76 | All 37 tables are taken by DB-002 — none of them belongs to a workflow |
| `sql.rollback-sibling` | 6 | 2 | 4 | The four `All*.sql` aggregates are regenerated concatenations whose parts already carry rollbacks |
| `data.no-inline-sql` | 17 | 17 | 0 | All taken by SEC-001; every row is in the deployment tool |
| `xaml.pane-display-auto` | 2 | 2 | 0 | Taken in full by UX-002 |

**Three rules from the repository's own guard are not addressed at all**, because the export and the guard
measure the same thing and D-4 already governs it: `RESW key` format (168 findings), `public type matches file
name` (48) and `private field casing` (4). They are not in the CSV and are not reopened here.

---

## 19. User Decisions and Approval Register

Every decision below was given individually on 2026-11-29. No approval here extends to another proposal.

| Proposal ID | Proposed Change | Category | Priority | Decision | Notes |
| --- | --- | --- | --- | --- | --- |
| DEP-001 | Upgrade DevWinUI 11.1.0 → 11.2.0 | dependency | low | APPROVED | Only outdated package; same dependencies; dialog fixes; one-day-old release so build and open each dialog |
| MOD-001 | Make the submit-time job check real, allow on unreadable | modernization | medium | APPROVED | Today the work centre is compared with itself and the guard cannot fail |
| MOD-002 | Resolve pages through DI; delete the static page locator | modernization | medium | APPROVED | Two locator paths today; one DI path after |
| MOD-003 | Awaitable navigation load instead of `async void` | modernization | medium | APPROVED | Six New Request view models; contract change in Core, additive |
| MOD-004 | Delete the dead `ReadPartsAsync` seam member | modernization | low | APPROVED | No caller; always answers unavailable |
| PERF-001 | One batch read for work-center pictures | performance | high | APPROVED | N+1 stored-procedure calls on the first New Request screen |
| PERF-002 | Run Visual and floor part reads concurrently | performance | medium | APPROVED | Two independent reads currently summed |
| PERF-003 | Measure, then drop `Task.Run` around async Visual reads | performance | low | APPROVED | Owner note: Infor Visual is not currently available, so measure on the plant network |
| UX-001 | Localize the four remaining New Request pages | ux | medium | APPROVED | 31 literals plus code-built English |
| DEV-001 | Add a localization guardrail test for both workflows | dev | medium | APPROVED | Reuses the settings markup test's approach |
| DEV-002 | Fix the duplicated XML doc comment | dev | low | APPROVED | `GenericRequestDieData` lines 135–144 |
| DB-001 | Store-backed duplicate detection on submit | database | medium | APPROVED | In-memory check cannot see another workstation |
| AI-001 | Disable the unused wireframe Spec Kit extension | ai | low | APPROVED | Seven agents, four hooks, no `wireframes/` folder in 25 specs |
| AI-002 | Correct the view-placement rule in the instructions | ai | medium | APPROVED | Ten library-hosted pages plus one control contradict the blanket rule |
| AI-003 | Investigate the four silent Spec Kit extensions | ai | low | APPROVED | Report only; removal would be a separate decision |
| DEV-003 | Design-system conformance for both workflows' XAML | dev | medium | APPROVED | 31 off-scale spacing values, 30 raw `FontSize`, 1 literal colour across 24 files. The 11 colour findings in `Styles/Tooltip*.xaml` are false positives and stay |
| DEV-004 | Move real logic out of page code-behind | dev | high | APPROVED | Part page holds the exact-match accept/refuse rule in 8 statements; two waitlist controls in 9 and 6. The 11 one-statement handlers stay |
| DEV-005 | `s_camelCase` for four private static fields | dev | medium | APPROVED | Two `EmptyTemplate`, `CoilOrFlatstockItemCodes`, `PauseAfterTyping`. The other 32 stay grandfathered under D-4 |
| MOD-005 | Finish the async contract outside the two workflows | modernization | medium | APPROVED | Four `OnNavigatedTo` plus `OnLaunchShellReady`; `TryFlushLogStore` → `TryFlushLogStoreAsync`. Five event handlers are permitted by the rule and stay |
| DEV-006 | One public type per file, inside the two workflows | dev | high | APPROVED | **Taken against the audit's recommendation**; D-4 grandfathers this rule and the guard reports 48 findings on it. The other 73 stay backlog |
| UX-002 | Let the navigation pane adapt (remove `PaneDisplayMode="Left"`) | ux | medium | APPROVED | **Taken against the audit's recommendation**; the rule is not in this repository's own ruleset and a fixed rail is a design choice. Both shells change |
| DB-002 | Rename the 37 non-plural tables | database | high | APPROVED | **Approved with a condition**: build a rename tool and test it before touching a store. 76 rows, 37 tables, `waitlist_requests_queue` alone has 95 references. Highest-risk item in this audit; deployed last |
| DB-003 | Give the two loose receiving procedures a rollback | database | high | APPROVED | `sp_Dunnage_Parts_Insert.sql`, `sp_Dunnage_Types_Insert.sql`. The four `All*.sql` aggregates are regenerated concatenations and stay |
| SEC-001 | Remove SQL text from the deployment tool | security | high | APPROVED | **Taken against the audit's recommendation**; the 17 statements are all in `MTM_Database_Deployment.Core`, which `InlineSqlAuditTests` already excludes by name. Each statement is either moved or justified in the exclusion list |

Counts: 24 proposals, 24 approved, 0 rejected, 0 deferred, 0 pending, 0 keep-current, 0 more-research.

Two rows above were approved **against** the audit's recommendation, two more were approved **with a stated
condition or constraint**, and one (`DEV-003`) carries a scope boundary that deliberately excludes 11 findings the
audit judged to be false positives. All of that is recorded rather than smoothed over.

---

## 20. Decisions Required

None. Every proposal in the register carries a decision. Three matters are deliberately settled at execution
time rather than by a further owner decision:

1. **PERF-003** — whether the `Task.Run` wrapper stays on each path is decided by the measurement, per section
   11. If the measurement cannot be taken before that phase, the wrapper stays and the phase closes as
   "measurement outstanding", not as done.
2. **AI-003** — the investigation may conclude "keep" for any of the four extensions; that conclusion is recorded
   and no removal happens without a new approval.
3. **DB-002** — the rename does not start until the tool exists and has been proved on a scratch database
   (section 14, steps 9.1 and 9.2). If the dry run cannot classify every reference, the rename stops there and
   reports; it does not proceed on a partial map.
4. **SEC-001** — where a statement genuinely cannot leave C#, the exclusion-list entry is the outcome, not a
   failure. The criterion is that every statement is accounted for, not that the count reaches zero.

---

## 21. Research References

### Packages and releases

- NuGet flat container, `devwinui` version index — https://api.nuget.org/v3-flatcontainer/devwinui/index.json (checked 2026-11-29)
- NuGet flat container, `devwinui` 11.2.0 nuspec — https://api.nuget.org/v3-flatcontainer/devwinui/11.2.0/devwinui.nuspec (checked 2026-11-29)
- NuGet flat container, `devwinui` 11.1.0 nuspec (dependency comparison) — https://api.nuget.org/v3-flatcontainer/devwinui/11.1.0/devwinui.nuspec (checked 2026-11-29)
- DevWinUI release `v11.2.0` — https://github.com/ghost1372/DevWinUI/releases/tag/v11.2.0 (checked 2026-11-29)
- DevWinUI repository — https://github.com/ghost1372/DevWinUI

### Repository evidence

- `Directory.Packages.props`, `Directory.Build.props` — pinned versions and the `WindowsSdkPackageVersion` rationale
- `MTM_Waitlist.Tests` — 18 `*AuditTests` guardrails, `SettingsPageMarkupTests` (the localization pattern copied by DEV-001)
- `specs/015-generic-wc-ui-shell/research.md`, `plan.md`, `tasks.md` — the decision to host generic request screens in a library with its own `.resw`
- `docs/guides/guides-xaml-surface-inventory.md` — the authoritative XAML surface, including library-hosted views
- `docs/defects/defects-newrequest-partial-high-queue-and-wait-time-is-hardcoded.md` — closed; explains why a fabricated figure must not return
- `docs/defects/defects-newrequest-high-visit-replaces-card-images-with-the-placeholder.md` — closed; explains the picture-policy rule PERF-001 must preserve
- `docs/diagrams/diagram-workflow-refactor-notes.md` — records the duplicate-detection hotspot confirmed as DB-001
- `.specify/extensions.yml`, `.github/agents`, `.github/skills`, `.mcp.json` — the AI environment inventory
- `Database/StoredProcedures/sp_waitlist_request_insert/create.sql`, `sp_waitlist_request_list/create.sql` — the insert has no duplicate guard; the list read has no per-item predicates

### Convention export (second pass)

- `convention-violations.csv` — 576 rows, 11 rules, exported 2026-11-29 18:51; the second pass's input
- `convention-violations.json` — 414 violations across 8 rules with the full rule statements, severities and
  source links; the authority for what each rule means
- `.github/instructions/csharp-xaml-naming-rules.instructions.md` — the repository's own statement of the
  static-field, `Async`-suffix and one-public-type rules
- `.github/instructions/winui3-scaling-routing.instructions.md`,
  `.github/instructions/winui3-adoption.instructions.md` — the 4-epx spacing, type-ramp and theme-brush rules
- `.github/instructions/database-schema-rules.instructions.md`, `Database/Database-Ruleset.md` — the file-per-
  artifact and rollback rules, and the statement that the `All*.sql` files are regenerated aggregates
- `.github/reports/csharp-xaml-naming-violations.md` — decision **D-4** (owner, 2026-09-20, amended 2026-10-10):
  267 pre-existing findings grandfathered, normalized one rule at a time, each estimated and taken deliberately
- `.github/reports/sql-naming-violations.md` — decision **D-7** (owner, 2026-09-20): 11 pre-existing SQL naming
  findings grandfathered; new violations still fail the guard
- `MTM_Waitlist.Tests/Module_Mock/InlineSqlAuditTests.cs` — the audit test that excludes
  `MTM_Database_Deployment.Core` by name, with its own documented reason

### Commands used

```
dotnet list MTM_Waitlist.sln package --vulnerable --include-transitive
dotnet list MTM_Waitlist.sln package --deprecated
dotnet list MTM_Waitlist.sln package --outdated
dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj
```

### What could not be checked

- `NuGet-upgrade_packages_to_latest`, `NuGet-fix_vulnerable_packages` and
  `NuGet-review_supply_chain_security` — unavailable on .NET SDK 10.0.404 (assembly load failure in
  `Microsoft.NET.TargetFrameworkInference.targets`).
- Live Infor Visual timings — the plant system was unreachable from the audit workstation.
- Live row counts in the plant stores — no connection was used; no store was read or written by this audit.
- Whether any convention rule is enforced by CI — there is no CI workflow, so the export and the two
  `.github/scripts/validate-*.ps1` guards are run deliberately and nothing blocks a merge.
