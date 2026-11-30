# Implementation Plan: Dependency and Modernization for the Generic Work Center and New Request Workflows

**Feature**: `specs/026-dependency-modernization-apply` · **Size**: oversized · **Source register**: `Dependency_Assessment/2026-11-29-generic-workflows-full/DEPENDENCY_AND_MODERNIZATION_SPECIFICATION.md`

## Scale note

This change spans about 160 files across 17 projects, the SQL artifact tree, the deployment tool and the AI instruction surface, and it is delivered as eleven ordered phases rather than one commit. A reader should watch four things: the three hard gates (DB-002's proven tool, PERF-003's measurement, SEC-001's accounting criterion), the two orderings that exist because changes share files or a dependency (DEV-003 before DEV-004, MOD-003 before MOD-005), and the fact that every store write is an interactive wizard run through `Database/DeployDatabase.cmd`, so Phase 1, 9 and 10 each stop for an operator.

**Wireframe sign-off (plan node hook)**: `spec.md` carries no `## UI Mockup` section and `specs/026-dependency-modernization-apply/wireframes/` does not exist, so there are no wireframes to sign off and none are planned for this release. That absence is also what permits FR-046, the removal of the wireframe extension. Continuing.

## Summary

The plan realizes all 24 approved proposals as eleven dependency-ordered phases. Four proposals carry user-visible behaviour (MOD-001, DB-001, PERF-001, PERF-002), one moves a business rule where a test can reach it (DEV-004), four stop a person seeing two standards in one wizard (UX-001, DEV-001, DEV-003, UX-002), and the rest are hygiene, contract and environment work that must not change behaviour.

The technical approach is to land each convention rule as its own commit, keep every store operation on a stored procedure with a `rollback.sql` beside its `create.sql`, and prove the highest-risk item (the 37 table renames) with a purpose-built tool on a scratch database before a plant store is touched. The one new procedure is `sp_waitlist_request_active_match_get`, shipped with its rollback in the same change.

Two repository facts shape the ordering and are not negotiable. `Database/DeployDatabase.cmd` builds and then opens an interactive deployment wizard, so every store write is an operator step, which is why the rename lands last and why its proof needs a scratch database. `.NET 10`, the Windows App SDK version and `WindowsSdkPackageVersion` 10.0.28000.87 stay as they are, and only `DevWinUI` moves to 11.2.0 in `Directory.Packages.props`.

## Project Structure

```text
Directory.Packages.props                     DevWinUI 11.1.0 → 11.2.0 (DEP-001)
AGENTS.md                                   view-placement exception (AI-002)
.github/
  copilot-instructions.md                   view-placement exception (AI-002)
  agents/speckit.wireframe.*.agent.md       6 files, removed (AI-001)
  skills/speckit-wireframe-{generate,inspect,prep,review,screenshots,view}/   removed (AI-001)
.specify/
  extensions.yml                            wireframe install entry + 3 anchor hooks, removed (AI-001)
  companion.yml                             3 wireframe prompt hooks, removed (AI-001)
  memory/constitution.md                    the gate this plan is checked against
App.xaml.cs                                  locator Configure call removed (MOD-002), async contract (MOD-005)
Services/
  DependencyInjection/ServiceRegistrationExtensions.cs   page + view-model registration (MOD-002)
  RequestJobAvailabilityProvider.cs          the availability read MOD-001 reuses
MTM_Waitlist.Core/
  Contracts/ViewModels/INavigationAware.cs   adds OnNavigatedToAsync with a default (MOD-003)
  Contracts/Services/INavigationService.cs   awaitable navigation entry (MOD-003)
  Services/NavigationService.cs              container-resolved page, awaited load (MOD-002, MOD-003)
  Services/PageService.cs                    unchanged key→page-type map, now also resolved from DI
MTM_Waitlist.GenericRequest/
  Services/GenericRequestPageServices.cs     deleted (MOD-002)
  Views/*.xaml + .xaml.cs                    10 pages: constructor takes its view model (MOD-002),
                                             conformance and localization (DEV-003, UX-001)
  Views/GenericRequestPartPage.xaml.cs        accept-or-refuse rule leaves the code-behind (DEV-004)
  ViewModels/GenericRequestPartViewModel.cs  receives the moved rule (DEV-004)
  Models/GenericRequestOptions.cs            split to one type per file (DEV-006)
  Models/GenericRequestStepResult.cs         generic and non-generic pair, accepted exception (DEV-006)
  Contracts/IGenericRequestStepData.cs       ReadPartsAsync deleted (MOD-004)
  Services/GenericRequestLiveStepData.cs     its implementation deleted (MOD-004)
  Strings/en-us/Resources.resw               keys for the localized pages (UX-001)
Module_GenericRequest/Views/GenericRequestDunnagePage.xaml.cs   constructor takes its view model (MOD-002)
MTM_Waitlist.GenericRequest.Data/Services/
  GenericRequestPartData.cs                  concurrent reads (PERF-002), wrapper decision (PERF-003)
  GenericRequestDieData.cs                   duplicate summary removed (DEV-002)
MTM_Waitlist.Waitlist.NewRequest/
  ViewModels/NewRequest*ViewModel.cs         real job comparison (MOD-001), awaited load (MOD-003),
                                             code-built text to resources (UX-001)
  Services/NewRequestFlowRules.cs            reused, no signature change (MOD-001)
  Services/NewRequestFlowService.cs          one batched picture read (PERF-001)
  Services/PartMatchSearchService.cs         wrapper decision (PERF-003)
MTM_Waitlist.Waitlist.View/Services/
  WaitlistRequestService.cs                  store-backed duplicate check (DB-001)
Module_Waitlist/
  Views/NewRequest*.xaml                     13 pages: localization (UX-001), conformance (DEV-003)
  Controls/WaitlistLineCardView.xaml(.cs)    conformance, literal colour, logic out of code-behind
  Controls/WaitlistStatusFlyout.xaml(.cs)    conformance, logic out of code-behind
  Controls/WaitlistLineCardDetailTemplates.xaml, *TemplateSelector.cs   conformance, s_camelCase
Module_Core/Views/ShellPage.xaml             PaneDisplayMode removed (UX-002)
MTM_Waitlist.Mock.Service/Views/ServiceShellWindow.xaml   PaneDisplayMode removed (UX-002)
Strings/en-us/Resources.resw                 keys for the localized pages (UX-001)
MTM_Database_Deployment.Core/
  Services/AppliedSeedLedger.cs              3 statements classified (SEC-001)
  Services/DatabaseBackup.cs                 13 statements classified (SEC-001)
  Services/Service_MySqlGateway.cs           2 statements classified (SEC-001)
  Services/Service_ObjectCatalog.cs          folder discovery, unaffected by names
MTM_Waitlist.Tests/
  Module_Mock/InlineSqlAuditTests.cs         statement account widened (SEC-001)
  Module_Waitlist/ViewModels/                moved-rule tests, duplicate and job tests
  new localization guardrail test            (DEV-001)
Database/
  StoredProcedures/sp_waitlist_request_active_match_get/{create.sql,rollback.sql}   new (DB-001)
  MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert/{create.sql,rollback.sql}  new (DB-003)
  MTMReceivingApp/StoredProcedures/sp_Dunnage_Types_Insert/{create.sql,rollback.sql}  new (DB-003)
  Tables/, Mock/Tables/, Bootstrap/, Seeds/, AllTables.sql   37 renames (DB-002)
tools/ (or scripts/) rename tool + its dry-run report        new (DB-002)
docs/, specs/                               references the rename must reach or classify (DB-002)
```

**Structure Decision**: no new project and no new project reference. The rename tool is a script under the repository's existing tooling folder, not a project, because it must run before `MTM_Database_Deployment` is rebuilt against renamed artifacts and because it is disposable after the rename. The one new SQL procedure follows the existing folder convention under `Database/StoredProcedures`, and the two repacked receiving procedures follow the same convention under `Database/MTMReceivingApp/StoredProcedures`.

## Call paths

```calls Submit decision, from the confirm screen to the insert
  SubmitAsync() @ MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs:342
~   ValidateCurrentJobState() @ MTM_Waitlist.Waitlist.NewRequest/Services/NewRequestFlowRules.cs:88
+   GetAvailabilityAsync() @ Services/RequestJobAvailabilityProvider.cs:60
~   SubmitAsync() @ MTM_Waitlist.Waitlist.View/Services/WaitlistRequestService.cs:1167
+     active match read() **new** @ Database/StoredProcedures/sp_waitlist_request_active_match_get/create.sql
```
note: the second line is reused as the shape check it already is; the comparison against the job the draft was filled from is new code beside it.

```calls Navigation, from a page key to a loaded screen
  NavigateTo() @ MTM_Waitlist.Core/Services/NavigationService.cs
~   GetPageType() @ MTM_Waitlist.Core/Services/PageService.cs:18
+   container resolve() @ Services/DependencyInjection/ServiceRegistrationExtensions.cs:228
+   OnNavigatedToAsync() @ MTM_Waitlist.Core/Contracts/ViewModels/INavigationAware.cs
    OnNavigatedTo() @ MTM_Waitlist.Core/Contracts/ViewModels/INavigationAware.cs
```
note: the awaited member is additive with a default implementation that calls the existing one, so modules outside this change compile unchanged.

```calls Generic part step, from the page to its two reads
  LoadAsync() @ MTM_Waitlist.GenericRequest/ViewModels/GenericRequestPartViewModel.cs
    ReadCompletionsAsync() @ MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs:76
~     TryReadAsync() @ MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs:381
~       Run() @ MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs:389
~     FindMatchesAsync() @ MTM_Waitlist.Waitlist.NewRequest/Services/PartMatchSearchService.cs:53
~       Run() @ MTM_Waitlist.Waitlist.NewRequest/Services/PartMatchSearchService.cs:69
```
note: the two wrappers are the PERF-003 decision points; the wrapper stays wherever a before-and-after measurement cannot be taken.

## Code pins

```csharp MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs:349-355 hl=355
        // Left exactly as it was on purpose. This guard is meant to ask whether the request's job is still there,
        // but it is handed the work centre twice, so it only establishes that the work centre is a non-blank value
        // equal to itself — `ValidateActiveJobsForWorkCenter` never consults the store. Handing it the real job id
        // instead was tried on 2026-10-16 and reverted: it turns a job read that failed, or a work centre with no
        // active job, into a blocked submission, which would refuse work the floor can raise today. Fixing it
        // properly means resolving the work centre's active jobs here and comparing, which is its own change.
        var jobValidation = NewRequestFlowRules.ValidateCurrentJobState(_state.WorkCenter, _state.WorkCenter);
```
pin 355: MOD-001 replaces this call with a read of the current job and an explicit comparison against `_state.ActiveSetupJobId`, refusing only on a proven difference.

```csharp sketch MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs hl=3
var visualTask = TryReadAsync(
    shape, request, cancellationToken);
var floorTask = _floor.FindPartMatchesAsync(normalized, cancellationToken);
await Task.WhenAll(visualTask, floorTask);
var visual = await visualTask;
var floor = await floorTask;
```
pin 3: both reads start before either is awaited, so the step completes after the slower one; a null Visual answer and a failed floor answer still report unavailable.

```csharp sketch MTM_Waitlist.Waitlist.View/Services/WaitlistRequestService.cs hl=1
var activeMatch = await TryReadActiveMatchAsync(draft, cancellationToken);
if (activeMatch is not null)
{
    return WaitlistRequestSubmitResult.DuplicateWarning(activeMatch);
}
```
pin 1: the in-memory check at line 1198 stays ahead of this; a failed or timed-out read returns null and the submission continues.

## States

```states Navigation load, and what a person is shown while it runs
Navigating: The frame is asked for a page. (start)
Loading: The page exists and its load is awaited.
Ready: The load finished and the data is on screen. (final)
LoadFailed: The load threw; the screen stays usable and the failure is logged. (final)
Navigating -> Loading: page instance resolved from the container
Loading -> Ready: OnNavigatedToAsync completes
Loading -> LoadFailed: load throws
LoadFailed -> Loading: retry from the screen
grid:
Navigating | Loading | Ready
.          | .       | LoadFailed
```
note: today navigation reports complete before the load runs; MOD-003 moves the completion to after the load, and MOD-002 changes how the page instance is obtained rather than what the operator sees.

## Screens

```screen shell Both NavigationView shells
title: Shell
row:
  list: navigation pane (changed) (1)
  text: page content frame
```
1: **Pane width.** Removing `PaneDisplayMode="Left"` lets the pane follow the window width. At compact width it collapses to the icon rail, so the longest navigation label is reached through the flyout rather than clipped.

## Constitution Check

Gate run against `.specify/memory/constitution.md` before Phase 0, re-checked after Phase 1 design.

| Principle | Assessment | Evidence |
| --- | --- | --- |
| I. Spec-First, Verified Delivery (NON-NEGOTIABLE) | PASS | Every phase names the requirement it satisfies and the test or measurement that proves it. The eight-step verification plan is Phase 11. |
| II. Live Data Integrity, internal stores never mocked | PASS | No mock or demo path is added. `RetiredSymbolAuditTests` stays green. The duplicate read goes to the live store, and a failed read is treated as no match rather than as a substitute answer. |
| III. Stored-Procedure-First Database Discipline | PASS | The one new read is a procedure with `create.sql` and `rollback.sql` in the same change, no dynamic SQL, no new privilege. Every schema artifact keeps its rollback, and the four regenerated aggregates stay without one by documented rule. |
| IV. MCP-First, Grounded Decisions (NON-NEGOTIABLE) | PASS with a recorded limitation | This plan was grounded in the repository itself and in the audit register. The MCP documentation lookups the principle expects were not available in this run, so every design decision is cited to a file read in this run and no decision rests on an unverified library claim. The dependency decision (FR-049) rests on the register's own inventory. |
| V. WinUI 3 Platform Conformance | PASS | Type-ramp styles and theme brushes replace numeric sizes and the literal colour. The 0/4/8/12/16/24 scale is applied. No explicit `<Page>` item is added, and the library-hosted views stay where they are. |
| VI. Evidence-Based Verification Gates | PASS | Each proposal carries a named proof. The three gates that could otherwise be claimed rather than proved are pinned as gates: scratch-database proof (DB-002), before-and-after measurement (PERF-003), statement accounting (SEC-001). |
| VII. Readable, End-User-Facing Delivery | PASS | Two places where the application told the operator something untrue are corrected, and one wizard is brought to a single language standard. Nothing adds a screen or a state. |
| Additional constraint: Security and secrets | PASS | No statement gains a path where a request-supplied value becomes statement text, and the existing quoting helper stays on every statement that remains in code. |
| Additional constraint: External integration and cache boundaries | PASS | The live-then-cached rule is unchanged. A reachable but empty Visual answer remains a real answer. |
| Additional constraint: Documentation and extensibility | PASS | Two instruction files are corrected to state the library-hosted exception, and the wireframe surface is removed under a recorded evidence base. |

No violation is necessary, so there is no Complexity Tracking table.

Re-checked after Phase 1 design: `data-model.md` adds no table and no column, the new procedure contract adds no dynamic SQL and no privilege, the rename tool is a script rather than a project so no project reference is added, and the repacked procedures keep their existing bodies. The gate still passes with no violation.

## Phase 0 research

Written to `research.md` before the design documents. It records the decisions this plan depends on, each with its alternative: how `NavigationService` obtains a page from the container, how the duplication-check procedure is shaped, how the rename tool classifies a reference, how the statement account is held, whether historical specifications are rewritten by the rename, and what the type-ramp substitution target is. Two register facts are recorded there as findings rather than decisions: the existing job rule does not compare anything, and the 24-file conformance set enumerates 22 paths.

## Phase 1 design

`data-model.md` carries the three entities this feature introduces (an active-request match, a deployment exclusion entry, a rename reference) plus the two artifacts whose shape it changes (a table artifact's name, a stored-procedure artifact's folder). `contracts/` carries the new procedure's contract and the rename tool's report format, because both are consumed by something outside the code that writes them.

## Implementation ordering

The eleven phases below are the source register's section 14, in its order, with its dependencies and gates. Each step keeps the register's step id so a phase can be traced to the register line by line. A step is not closed until its completion line is true.

### Phase 1: Safety and hygiene (no behaviour change)

| Step | Work | Proposals | Completion | Gate |
| --- | --- | --- | --- | --- |
| 1.1 | Remove the duplicated documentation summary on the die-data member | DEV-002 | builds; one summary visible | none |
| 1.2 | Delete `IGenericRequestStepData.ReadPartsAsync`, its implementation and both test doubles | MOD-004 | solution builds; generic request tests green | none |
| 1.3 | Rename the four private static fields to `s_camelCase` | DEV-005 | builds; no stale reference; no file outside the four changed | none |
| 1.4 | Repack the two loose receiving procedures into `create.sql` and `rollback.sql` folders | DB-003 | both carry a rollback that restores the schema | store write: operator runs `Database/DeployDatabase.cmd` |
| 1.5 | Add `sp_waitlist_request_active_match_get` with its rollback and deploy it | DB-001 (schema half) | procedure exists; rollback restores the schema | store write: operator runs the deployment wizard, which backs up first |

Phase 1 closes only when steps 1.4 and 1.5 have been deployed on a store the operator chose. Nothing in this phase changes application behaviour.

### Phase 2: Dependencies

| Step | Work | Proposals | Completion | Gate |
| --- | --- | --- | --- | --- |
| 2.1 | Pin `DevWinUI` 11.2.0 in `Directory.Packages.props`, restore, build, open each of the three dialogs once | DEP-001 | clean build; three dialogs open and close; no other package version moved | revert the pin if a dialog cannot handle a second dialog open |

### Phase 3: Performance

| Step | Work | Proposals | Completion | Gate |
| --- | --- | --- | --- | --- |
| 3.1 | Replace the per-work-center override read with one `GetOverridesByScopeAsync("work_center")` read, mapping each work center and keeping `ImageLocationDefaults.WorkCenterDefaultPath` | PERF-001 | one override read per page load; pictures unchanged on hit, on miss and on failure | none |
| 3.2 | Start the Visual read and the floor read together in the part data layer and complete after the slower | PERF-002 | part step returns after the slower read; either read failing reports unavailable; an empty live Visual answer counts as an answer | none |
| 3.3 | Measure the `Task.Run` wrappers, then remove them only where a before-and-after measurement exists | PERF-003 | a measurement recorded per path; the wrapper kept where a stall shows, or where no measurement can be taken | **GATE**: an unmeasured path closes as "measurement outstanding", never as done, and the wrapper stays |

### Phase 4: Correctness

| Step | Work | Proposals | Completion | Gate |
| --- | --- | --- | --- | --- |
| 4.1 | Read the work center's current active job at submit time and compare it with the captured job; refuse only on a proven difference, allow on a failed or empty read | MOD-001 | a changed job blocks with the existing message; an unreadable or empty store does not | reuse `ValidateCurrentJobState` as the shape check; the comparison is new |
| 4.2 | Call the duplicate procedure from `SubmitAsync` ahead of the insert, keeping the in-memory check as the fast path | DB-001 (client half) | a duplicate raised by another client is refused with the existing duplicate result; a failed read does not block | depends on step 1.5 having been deployed |

### Phase 5: Navigation and async

| Step | Work | Proposals | Completion | Gate |
| --- | --- | --- | --- | --- |
| 5.1 | Resolve every library-hosted page from the container inside `NavigationService`; register the 10 generic request pages and the dunnage page; delete `GenericRequestPageServices`, its `Configure` call and the 11 parameterless constructors | MOD-002 | every screen navigates; full suite green, including `PageActivationAuditTests` and `ShellHostingAuditTests` | **GATE**: own commit, never interleaved with 5.2 |
| 5.2 | Add `OnNavigatedToAsync` with a default implementation, await it in `NavigationService`, convert the six New Request view models | MOD-003 | no `async void` navigation in the two workflows; a load failure leaves the screen usable | **GATE**: own commit; suite green before 5.3 |
| 5.3 | Convert the five remaining non-handler members, rename `TryFlushLogStore` to `TryFlushLogStoreAsync` at `:620`, `:689`, `:784` | MOD-005 | no non-handler `async void` remains; the suffix is on the renamed member at all call sites | **DEPENDS ON 5.2**: nothing to implement until the awaited member exists |

### Phase 6: Localization

| Step | Work | Proposals | Completion | Gate |
| --- | --- | --- | --- | --- |
| 6.1 | Add `x:Uid` and resource entries to the four pages and move code-built text behind the resource mechanism | UX-001 | no literal English left in either workflow; layout, wording and behaviour unchanged | none |
| 6.2 | Add the two-workflow localization guardrail test | DEV-001 | the test passes on the fixed tree and fails when one literal is reintroduced | prove the failure once, then remove the probe |

### Phase 7: AI environment

| Step | Work | Proposals | Completion | Gate |
| --- | --- | --- | --- | --- |
| 7.1 | State the library-hosted exception in `.github/copilot-instructions.md` and `AGENTS.md` | AI-002 | both files describe the exception; no view instruction tells an agent to move a correct page | none |
| 7.2 | Remove the wireframe install entry, the three hook entries and the three prompt hooks, and the six agent files and six skill folders | AI-001 | no wireframe hook or agent remains loaded | permitted only because no wireframes are planned |
| 7.3 | Write one finding per silent extension recording intent and a recommendation | AI-003 | four findings exist; no extension is removed | report only |

### Phase 8: Convention conformance (the two workflows)

| Step | Work | Proposals | Completion | Gate |
| --- | --- | --- | --- | --- |
| 8.1 | Snap every margin, padding and spacing value to 0/4/8/12/16/24 | DEV-003 | no off-scale value remains in the in-scope files | own commit |
| 8.2 | Replace every numeric `FontSize` with the type-ramp style that carries that size | DEV-003 | no numeric `FontSize` remains in those files | own commit |
| 8.3 | Replace `#FF000000` at `Module_Waitlist/Controls/WaitlistLineCardView.xaml:108` with the theme brush that means it | DEV-003 | no literal colour remains in those files; both tooltip dictionaries byte-for-byte unchanged | own commit |
| 8.4 | Move the accept-or-refuse rule out of `GenericRequestPartPage.xaml.cs` into its view model, and move the line-card and status-flyout logic to the view models that own the state | DEV-004 | behaviour unchanged for exact match, contains-only match, no match and failed read; the 11 one-statement handlers untouched and the reason recorded | **MAY NOT START BEFORE 8.1 to 8.3**: same files |
| 8.5 | Split the eight splittable multi-type files; record the `GenericRequestStepResult` pair as the accepted exception | DEV-006 | one public type per file, or the recorded exception present | own commit |
| 8.6 | Remove `PaneDisplayMode="Left"` in both shells and drive both at compact and expanded width | UX-002 | the pane follows the window width; both shells render | own commit |

8.1 to 8.3 are one proposal and land as three commits in that order, so a visual regression is attributable to one of them.

### Phase 9: Database normalization

| Step | Work | Proposals | Completion | Gate |
| --- | --- | --- | --- | --- |
| 9.1 | Build the rename tool: enumerate every reference to each table across SQL artifacts, C#, scripts, docs and specs, and report every reference it can change and every one it cannot classify | DB-002 (prerequisite) | a dry run on the current tree reports a complete reference set with nothing unclassified | **GATE**: the rename cannot begin while any reference is unclassified |
| 9.2 | Prove the tool on a scratch database: rename, deploy, run the full suite, compare, restore | DB-002 (prerequisite) | the scratch store deploys and reads identically after the rename | **GATE**: mandatory before 9.3 |
| 9.3 | Rename the 37 tables and the object catalog, mirror procedures, seeds, scripts and documents | DB-002 | no stale reference; suite green; deployment tool reports no drift | **GATE**: last of everything, every write through `Database/DeployDatabase.cmd`, no hand rename |

### Phase 10: Deployment-tool SQL

| Step | Work | Proposals | Completion | Gate |
| --- | --- | --- | --- | --- |
| 10.1 | Classify each of the 17 statements as moved or justified, and widen the audit test's account so each statement is named | SEC-001 | every statement accounted for; `InlineSqlAuditTests` passes | **GATE**: the criterion is every statement accounted for, never zero statements in code |
| 10.2 | Move the statements whose shape allows it, one statement per commit | SEC-001 | the tool still backs up, diffs and deploys on a scratch database | each move keeps its exclusion-list entry accurate, or the audit fails |

### Phase 11: Verification

| Step | Work | Completion |
| --- | --- | --- |
| 11.1 | Full solution build and full test suite, including all 18 architecture guardrail tests | green |
| 11.2 | Drive both workflows once in the running application at two window widths | every screen renders and submits or refuses as specified |
| 11.3 | Re-run the package audit over all 17 projects | no vulnerable or deprecated package; only the intended version moved |
| 11.4 | Re-run the convention export and diff against the baseline | every taken rule's in-scope count is zero; the remaining counts match the recorded backlog |

## Proposal to phase map

Every proposal appears once. "Phase" is the phase that delivers it, and each phase names the plan step where the work lands.

| Proposal | Requirements | Phase | Step | Priority |
| --- | --- | --- | --- | --- |
| DEV-002 | FR-018 | 1 safety and hygiene | 1.1 | low |
| MOD-004 | FR-033 | 1 safety and hygiene | 1.2 | low |
| DEV-005 | FR-017 | 1 safety and hygiene | 1.3 | medium |
| DB-003 | FR-019, FR-020 | 1 safety and hygiene | 1.4 | high |
| DB-001 | FR-003, FR-004, FR-005, FR-006 | 1 (schema half) and 4 (client half) | 1.5, 4.2 | medium |
| DEP-001 | FR-049 | 2 dependencies | 2.1 | low |
| PERF-001 | FR-007, FR-008 | 3 performance | 3.1 | high |
| PERF-002 | FR-009 | 3 performance | 3.2 | medium |
| PERF-003 | FR-010, FR-011 | 3 performance | 3.3 | low |
| MOD-001 | FR-001, FR-002 | 4 correctness | 4.1 | medium |
| MOD-002 | FR-029 | 5 navigation and async | 5.1 | medium |
| MOD-003 | FR-030, FR-031, FR-032 | 5 navigation and async | 5.2 | medium |
| MOD-005 | FR-034, FR-035, FR-036 | 5 navigation and async | 5.3 | medium |
| UX-001 | FR-037, FR-038, FR-039 | 6 localization | 6.1 | medium |
| DEV-001 | FR-040 | 6 localization | 6.2 | medium |
| AI-002 | FR-047 | 7 AI environment | 7.1 | medium |
| AI-001 | FR-046 | 7 AI environment | 7.2 | low |
| AI-003 | FR-048 | 7 AI environment | 7.3 | low |
| DEV-003 | FR-041, FR-042, FR-043, FR-044 | 8 convention conformance | 8.1, 8.2, 8.3 | medium |
| DEV-004 | FR-012, FR-013, FR-014, FR-015 | 8 convention conformance | 8.4 | high |
| DEV-006 | FR-016 | 8 convention conformance | 8.5 | high |
| UX-002 | FR-045 | 8 convention conformance | 8.6 | medium |
| DB-002 | FR-021, FR-022, FR-023, FR-024, FR-025 | 9 database normalization | 9.1, 9.2, 9.3 | high |
| SEC-001 | FR-026, FR-027, FR-028 | 10 deployment-tool SQL | 10.1, 10.2 | high |

Coverage: 24 of 24 proposals placed, and 49 of 49 requirements reached through them (FR-001 to FR-049, each mapped to exactly one proposal). Phase 11 verifies all of them and delivers no proposal of its own.

## Hard gates, restated as ordered work

1. **DB-002**: the tool exists and its dry run reports nothing unclassified (9.1) before it is proved on a scratch database (9.2), and the rename lands last of everything (9.3). No hand rename and no find-and-replace.
2. **PERF-003**: measurement-gated. A path with a before-and-after measurement may lose its wrapper; a path showing a stall keeps it; a path that cannot be measured keeps the wrapper and closes as "measurement outstanding".
3. **SEC-001**: the criterion is that every statement is accounted for, never that the count of statements in code reaches zero.
4. **MOD-005 depends on MOD-003**: the awaited member must exist first. **DEV-004 follows DEV-003**: same files. **MOD-002 and MOD-003 are separate changes, never interleaved**, each with the suite green before the next begins.

## Out of scope

Nothing in the source register's section 18.1 backlog is planned, and no item below is touched:

- The repository-wide convention remainder: 161 spacing findings, 65 font-size findings, 2 real colour findings outside these workflows, 41 thin-code-behind findings, 73 one-public-type findings, 32 static-field findings, and the 4 regenerated aggregate scripts.
- The 11 one-statement click-forwarding handlers inside the two workflows: they stay as click-forwarding glue and the change records why (FR-015).
- Adding rollback siblings to the four `All*.sql` aggregates (FR-020).
- Changing `Styles/TooltipDeveloper.xaml` or `Styles/TooltipStandard.xaml`, and their 11 colour findings, which stay recorded as false positives (FR-044).
- The three guard-report rules the export restates and that owner decision D-4 already governs: `RESW key` format, public type matches file name, private field casing.
- Every other workflow: the waitlist board, setup, settings and startup.
- Reintroducing a code-graph or indexed-exploration MCP server, any demo or mock mode, inline SQL, or moving the generic request views into the app.
- The four investigated extensions are reported only, never removed (FR-048).
- Supply-chain security recommendations, which the audit could not produce.

## Verification plan

1. Full solution build and full test suite, including all 18 guardrails. The four named in the spec (`RetiredSymbolAuditTests`, `PageActivationAuditTests`, `ShellHostingAuditTests`, `InlineSqlAuditTests`) are the ones this change is most likely to break.
2. Focused tests: the job guard against a changed job, an unchanged job and an unreadable provider; the duplicate check with a duplicate present, absent and unreadable; one batched picture read per screen load; the part step reporting unavailable when either read fails; the moved part rule against its four cases; the localization guardrail failing on a deliberate literal.
3. Both workflows driven end to end at two window widths, with every screen rendering and submitting or refusing as specified.
4. The package audit diffed against the baseline, so only `DevWinUI` moved.
5. The convention export re-run and diffed, so every taken rule's in-scope count is zero and the remainder matches the backlog.
6. The rename dry-run report reviewed, then a scratch database renamed, deployed, tested, compared and restored, before any real artifact is renamed.
7. A backup, a diff and a deploy against a scratch database after each deployment-tool statement moves or is justified.
8. A final pass confirming no rejected, deferred or unasked change was implemented.

## Risks and mitigations

| Risk | Mitigation |
| --- | --- |
| The rename is the least recoverable item, and the plant host keeps no binary logs | Tool first, scratch proof second, real rename last, and every write through the deployment command that copies to `{database}_backup` before its first statement |
| MOD-002 changes the navigation path every screen uses | One commit, container-resolved pages, and the two navigation guardrails plus the full suite green before anything else starts |
| DEV-003 and DEV-004 both rewrite the same XAML and code-behind | DEV-003 lands first as three mechanical commits, then DEV-004, so a visual regression is attributable |
| The five remaining non-handler `async void` members span four projects | MOD-005 lands after MOD-003 and is verified by the export, which measures 0 remaining |
| Historical specifications name old table names | The tool classifies each hit as a reference or as prose, and the audit of its report confirms every call before the rename runs |
| Removing the wireframe hooks touches the machinery this planning session used | Removal lands in Phase 7, after planning is recorded, and is reversible by restoring the deleted files |
