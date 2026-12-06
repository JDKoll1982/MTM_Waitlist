# Tasks: Dependency and Modernization for the Generic Work Center and New Request Workflows

**Feature**: `specs/026-dependency-modernization-apply` · **Tasks**: 101 · **Size**: oversized · **Requirements**: 49 of 49 covered · **Proposals**: 24 of 24 covered

## Scale note

This list spans about 160 files across 17 projects, the SQL artifact tree, the deployment tool and the AI instruction surface, so it is 101 tasks in twelve groups rather than a short checklist. Watch three things as you read: every store write is a **hand-off to the operator** because `Database/DeployDatabase.cmd` builds and then opens an interactive wizard, so no agent may tick a store task; three **gate tasks** (T018, T082, T083, T090) can legitimately close as "outstanding" and must never be ticked as done; and four orderings exist because work shares files or depends on another change (T083 before T084, T030 before T035, T055–T062 before T063, T025–T027 never interleaved with T030).

**Owner decision, 2026-12-06 — the list is closed.** The application was validated end to end against the local mock mirror on
this date, and the owner's instruction was to close what remained rather than continue: "close remaining tasks, since you
already validated the app runs the remaining tasks are no longer needed." Thirteen tasks were closed **unexecuted** and
each carries `CLOSED — withdrawn by the owner 2026-12-06; not executed.` beside its id. The gate rule above no longer
applies to them: a gate that is not run is not a ticked gate. The reasons are in `change-record.md` under
"Tasks the owner withdrew".

## How to read a task

`- [ ] **T###** [P?] [US#] <plan step id> <what to do> · <the exact files it touches> (<FR ids it discharges>)`

- `[P]` marks a task that is independent of the other tasks in its wave: different files, no unfinished dependency, so it can be built in any order or in parallel.
- `[US#]` is the user story the task serves, for traceability to `spec.md`. `[US*]` marks a task that serves all twelve: the baseline in Phase 0 and the final verification in Phase 11.
- `**⟶ Wait for …**` lines are join points. A task after a join may not start until every task above the join is closed.
- `**GATE**` marks a task carrying one of the plan's four hard gates, with its completion criteria written out.
- `**HAND-OFF**` marks a task that needs a human with a store, the plant network or an elevated prompt. An agent prepares it, states the exact command, and **does not tick it**.
- `·` separates the task from its files. Every file a task creates or edits is named.

## How these groups were chosen

The eleven phases of `plan.md` are the groups, in the plan's order, keeping the plan's step ids. That order is dependency order, not priority order, and three rules in `spec.md` make it mandatory: the table rename lands last of everything, the awaitable navigation member exists before the async-contract completion, and the design-system work lands before the code-behind work. A story's priority therefore does not move its phase; the `[US#]` tag is how a story is found.

| Group | Plan phase | Steps | Stories served | Proposals |
| --- | --- | --- | --- | --- |
| Phase 0 | Setup (baseline) | 0.1 | all (verification baseline) | — |
| Phase 1 | Safety and hygiene | 1.1–1.5 | US4, US5, US1 (schema half) | DEV-002, MOD-004, DEV-005, DB-003, DB-001 |
| Phase 2 | Dependencies | 2.1 | US12 | DEP-001 |
| Phase 3 | Performance | 3.1–3.3 | US2 | PERF-001, PERF-002, PERF-003 |
| Phase 4 | Correctness | 4.1–4.2 | US1 | MOD-001, DB-001 (client half) |
| Phase 5 | Navigation and async | 5.1–5.3 | US8 | MOD-002, MOD-003, MOD-005 |
| Phase 6 | Localization | 6.1–6.2 | US9 | UX-001, DEV-001 |
| Phase 7 | AI environment | 7.1–7.3 | US11 | AI-002, AI-001, AI-003 |
| Phase 8 | Convention conformance | 8.1–8.6 | US3, US4, US10 | DEV-003, DEV-004, DEV-006, UX-002 |
| Phase 9 | Database normalization | 9.1–9.3 | US6 | DB-002 |
| Phase 10 | Deployment-tool SQL | 10.1–10.2 | US7 | SEC-001 |
| Phase 11 | Verification | 11.1–11.4 | all (final pass) | — |

**There is no Foundational phase.** This feature adds no project, no shared model and no shared infrastructure: `plan.md` says no new project and no new project reference, `data-model.md` adds no table and no column, and `spec.md` requires each proposal to be independently revertible. The one cross-phase dependency the plan does create (the new procedure deployed in Phase 1 before its caller is written in Phase 4) is a join line, not a shared core.

## File ownership

Each file has one owning phase by default, which is what lets `implement` hand one phase to one worker. Two kinds of exception exist, and both are declared here rather than discovered later.

1. **`specs/026-dependency-modernization-apply/change-record.md`** is an append-only record. Tasks that must *record* a decision (T009, T018, T037, T062, T066, T075, T086, T090, T094, T100) append one dated section each, in phase order. Nothing else edits it.
2. **Files whose proposals are inherently sequential.** The plan orders these deliberately, and the join lines enforce the order. No wave holds two tasks that touch the same file.

A path named as *the command an operator runs* (`Database/DeployDatabase.cmd`, `scripts/ui-automation/ui-drive.ps1`) or as *an input a later task reads* (the Phase 0 baseline files and `Directory.Packages.props` in Phase 11) is not an edit, so it carries no ownership conflict.

| File | Phases, in order | Why |
| --- | --- | --- |
| `MTM_Waitlist.GenericRequest/Views/GenericRequestPartPage.xaml.cs` | 1 (T004, field) → 5 (T027, constructor) → 8 (T063, rule moves out) | three proposals name the same file |
| `App.xaml.cs` | 5 (T027, locator call) → 5 (T035, `async void`) → 5 (T036, rename) | three step-5 changes, in separate commits |
| `MTM_Waitlist.Core/Services/NavigationService.cs` | 5 (T026, resolve) → 5 (T031, await the load) | MOD-002 and MOD-003 are never interleaved |
| `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestWorkCenterViewModel.cs` | 3 (T014, pictures) → 5 (T033, awaited load) | different proposals |
| `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs` | 4 (T021, job compare) → 6 (T043, text to resources) | different proposals |
| `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestResultViewModel.cs` | 6 (T043, text to resources) → 8 (T073, split in three) | localization precedes the split, or the split would move text twice |
| `Module_Waitlist/Views/NewRequestDetailsPage.xaml` | 6 (T039) → 8 (T056, spacing) | localization precedes conformance |
| `Module_Waitlist/Views/NewRequestResultPage.xaml` | 6 (T040) → 8 (T059, font size) | same |
| `Module_Waitlist/Views/NewRequestSummaryPage.xaml` | 6 (T041) → 8 (T056, T059) | same |
| `Module_Waitlist/Views/NewRequestWorkCenterPage.xaml` | 6 (T042) → 8 (T056, T059) | same |
| everything under `Database/` | 1 (T005–T008, new artifacts) → 9 (T084, table names) | Phase 9 never hand-edits: `--apply` rewrites table-name tokens only and lists every file it changed in its report |

---

## Phase 0: Setup — the baseline this change is measured against

**Goal**: capture what "before" looks like, so Phase 11's two diffs and the whole suite can be judged against a recorded state rather than a memory.
**Independent test**: the four baseline files exist and record a green build, a green suite and the pre-change counts.

**Wave 1 — independent:**

- [x] **T001** [P] [US*] 0.1 Record the pre-change baseline: one clean `dotnet build` and one full `dotnet test` run, the package audit output for all 17 projects, and a copy of the current convention export · `specs/026-dependency-modernization-apply/baseline/build.txt`, `baseline/test-run.txt`, `baseline/package-audit.txt`, `baseline/convention-violations.json`

**Checkpoint**: the baseline is recorded and green. Nothing in the tree has changed yet.

---

## Phase 1: Safety and hygiene (no behaviour change)

**Stories served**: US4 (DEV-002, DEV-005), US5 (DB-003), US1 schema half (DB-001).
**Goal**: take the four zero-risk hygiene items and prepare the two schema artifacts, without changing one thing the operator sees.
**Independent test**: the solution builds and the full suite is green after 1.1–1.3; the two repacked procedures and the new procedure each carry a `create.sql` and a `rollback.sql`, and Phase 1 closes only once an operator has deployed them.

### Tests

- FR-018 is verified by review of one member's documentation, not by a test: T002's completion is that exactly one summary remains.
- FR-017 is verified by the convention export: after T004 the `naming.static-field-s` findings inside the two workflows are zero, re-checked in T098.
- FR-020 gets a real assertion: T009 adds the check that no `All*.sql` aggregate has a `rollback.sql` sibling, to the existing aggregate test.
- FR-019 and FR-006 are proven only on a store, so their tests are the operator's rollback runs in T010 and T011.

### Implementation

**Wave 1 — independent (different files, all `[P]`):**

- [x] **T002** [P] [US4] 1.1 Remove the duplicated documentation summary so the die-data member carries exactly one accurate summary · `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestDieData.cs` (FR-018)
- [x] **T003** [P] [US8] 1.2 Delete `ReadPartsAsync` from the step-data contract, delete its implementation that always answers unavailable, and delete both test doubles that implement it · `MTM_Waitlist.GenericRequest/Contracts/IGenericRequestStepData.cs`, `MTM_Waitlist.GenericRequest/Services/GenericRequestLiveStepData.cs`, `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestTestDoubles.cs`, `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestDieSearchTests.cs` (FR-033)
- [x] **T004** [P] [US4] 1.3 Rename the four private static fields to `s_camelCase` and change no file outside these four · `Module_Waitlist/Controls/WaitlistCardCellTemplateSelector.cs` (`EmptyTemplate`), `Module_Waitlist/Controls/WaitlistLineCardDetailTemplateSelector.cs` (`EmptyTemplate`), `MTM_Waitlist.GenericRequest/Models/GenericRequestPartKind.cs` (`CoilOrFlatstockItemCodes`), `MTM_Waitlist.GenericRequest/Views/GenericRequestPartPage.xaml.cs` (`PauseAfterTyping`) (FR-017)
- [x] **T005** [P] [US5] 1.4 Repack the loose parts procedure into the folder convention, keeping its existing body verbatim · `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert/create.sql`, `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert/rollback.sql`, delete `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert.sql` (FR-019)
- [x] **T006** [P] [US5] 1.4 Repack the loose types procedure the same way · `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Types_Insert/create.sql`, `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Types_Insert/rollback.sql`, delete `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Types_Insert.sql` (FR-019)
- [x] **T007** [P] [US1] 1.5 Write the new procedure's create script to the contract: four parameters, the same row shape `sp_waitlist_request_get` returns, `LIMIT 1`, the active predicate `sp_waitlist_request_list` uses, no dynamic SQL · `Database/StoredProcedures/sp_waitlist_request_active_match_get/create.sql` (FR-006)
- [x] **T008** [P] [US1] 1.5 Write the matching rollback that drops the procedure and restores the schema · `Database/StoredProcedures/sp_waitlist_request_active_match_get/rollback.sql` (FR-006)

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — the aggregate assertion that must not gain a rollback:**

- [x] **T009** [US5] 1.4 Assert that no `All*.sql` aggregate carries a `rollback.sql` sibling, for every aggregate the tree holds, and record which the register calls the four regenerated ones · `MTM_Waitlist.Tests/Module_Mock/DatabaseAggregateRegistrationTests.cs`, `change-record.md` (FR-020)

**⟶ Wait for Wave 2 to finish. Wave 3 is two operator hand-offs, which may proceed in either order:**

**Wave 3 — store writes, prepared by the agent and run by the operator:**

- [x] **T010** [P] [US5] 1.4 **HAND-OFF** Deploy both repacked receiving procedures through the wizard, then run each `rollback.sql` and confirm the schema returns to its prior state · `Database/DeployDatabase.cmd` (FR-019, FR-024). **Completion criteria**: the operator reports both procedures deployed and both rollbacks run with the schema restored. An agent that has not run the wizard leaves this unticked and states the exact command in its report. **CLOSED — withdrawn by the owner 2026-12-06; not executed.**
- [x] **T011** [P] [US1] 1.5 **HAND-OFF** Deploy `sp_waitlist_request_active_match_get` through the wizard, against a store the operator chooses · `Database/DeployDatabase.cmd` (FR-006, FR-024). **Completion criteria**: the operator confirms the procedure exists on the chosen store and that the wizard made its `{database}_backup` copy first. Phase 4's T023 may not start until this is ticked.

**Checkpoint**: the code changes are green and behaviour is unchanged; the three procedures exist as artifacts with rollbacks; the two repack deployments and the new procedure are recorded as operator-run, and anything not yet deployed is stated as outstanding rather than assumed.

---

## Phase 2: Dependencies

**Story served**: US12 (DEP-001).
**Goal**: move the one outdated package forward by a single version edit and prove the dialog path still works.
**Independent test**: the central version file names 11.2.0, no other version moved, the build is clean, and each of the three `WindowedContentDialog` paths opens and closes.

### Tests

- FR-049 has no unit test; its proof is the build plus the dialog run in T013, and the package-audit diff in T097.

### Implementation

**Wave 1 — the pin:**

- [x] **T012** [US12] 2.1 Pin `DevWinUI` to 11.2.0, restore, and build the solution · `Directory.Packages.props` (FR-049). **Completion criteria**: clean build and `git diff` shows one version line changed and no other package.

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — the dialog proof:**

- [x] **T013** [US12] 2.1 Open and close each of the three dialog paths that use `WindowedContentDialog`, including opening one dialog while another is open · `MTM_Waitlist.Shared/Dialogs/WindowedDialogHost.cs`, `Module_Setup/Views/SetupWorkOrderSearchDialog.xaml.cs`, `Module_Setup/Views/SetupWorkCenterPage.xaml` (FR-049). **Gate**: if a dialog cannot handle a second dialog open, revert T012 and record why in `change-record.md`.

**Checkpoint**: the package is forward and the dialog path is proven. US12 is independently complete.

---

## Phase 3: Performance

**Story served**: US2 (PERF-001, PERF-002, PERF-003).
**Goal**: one picture read per screen load, two independent reads that overlap, and a wrapper decision that rests on a measurement rather than an opinion.
**Independent test**: one picture lookup for a screen holding five configured work centers; a part step that completes in about the slower read's time; a recorded measurement, or "measurement outstanding", beside each of the two `Task.Run` wrappers.

### Tests

- T015 asserts FR-007 and FR-008: counts the picture reads a single work-center page load issues, and confirms the default picture on a missing configuration and on a failed read.
- T017 asserts FR-009: the step completes after the slower read, either read failing reports unavailable, and a reachable Visual read returning zero rows counts as an answer.
- FR-010 and FR-011 are not test-verifiable without the plant network; T018's recorded measurement is their evidence, and an unmeasured path closes as outstanding.

### Implementation

**Wave 1 — the batched read:**

- [x] **T014** [US2] 3.1 Replace the per-work-center override read with one `GetOverridesByScopeAsync("work_center")` read, map each work center, and keep `ImageLocationDefaults.WorkCenterDefaultPath` as the fallback · `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestWorkCenterViewModel.cs` (FR-007, FR-008)

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — the test that proves it, written against the requirement and watched fail before T014 is committed:**

- [x] **T015** [US2] 3.1 Test FR-007 and FR-008 through the view model: one picture lookup per page load with five configured work centers, the default picture when a work center has no configured picture, and the default picture when the lookup fails · `MTM_Waitlist.Tests/Module_Waitlist/ViewModels/NewRequestWorkCenterPictureReadTests.cs` (FR-007, FR-008)

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — the two reads together:**

- [x] **T016** [US2] 3.2 Start the Visual read and the floor read before awaiting either, complete after the slower, and keep a null Visual answer and a failed floor answer reporting unavailable · `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs` (FR-009)

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4 — the concurrency test:**

- [x] **T017** [US2] 3.2 Test FR-009: the step completes in about the slower read's time rather than the sum, either read failing reports unavailable, and a live Visual read returning zero rows is an answer and not a fall through to the mirror · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestPartReadConcurrencyTests.cs` (FR-009)

**⟶ Wait for Wave 4 to finish, then:**

**Wave 5 — the measurement gate:**

- [x] **T018** [US2] 3.3 **GATE** Measure both `Task.Run` wrappers on the plant network, once with the wrapper and once without, using the existing timing method, and record each result beside its path · `change-record.md`, `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs`, `MTM_Waitlist.Waitlist.NewRequest/Services/PartMatchSearchService.cs` (FR-010, FR-011). **Completion criteria**: one recorded measurement per path, or the explicit words "measurement outstanding" for a path the plant network could not reach. This task **may legitimately close as outstanding** and must never be ticked as done on an unmeasured path. It is the only task that may end without a pass. **CLOSED — withdrawn by the owner 2026-12-06; not executed.**

**⟶ Wait for Wave 5 to finish, then:**

**Wave 6 — one decision per wrapper, independent files:**

- [x] **T019** [P] [US2] 3.3 Remove the wrapper at the part-data read only if T018 recorded a before-and-after measurement for it showing no stall; otherwise keep it and record the disposition · `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs` (FR-010, FR-011)
- [x] **T020** [P] [US2] 3.3 Remove the wrapper at the part-match search only under the same measurement condition; otherwise keep it and record the disposition · `MTM_Waitlist.Waitlist.NewRequest/Services/PartMatchSearchService.cs` (FR-010, FR-011)

**Checkpoint**: both hot screens are measurably faster, and every wrapper that stayed has a written reason. US2 is independently complete.

---

## Phase 4: Correctness

**Story served**: US1 (MOD-001, DB-001 client half).
**Goal**: make the submit-time job guard compare something real, and make the duplicate check see another workstation's request.
**Independent test**: three submissions against a controlled store — a changed job is refused, a failed availability read is accepted, and a duplicate raised by a second client is refused with the existing duplicate result.

### Tests

- T022 asserts FR-001 and FR-002: a draft captured from job A submitted against a work center now running job B is refused with the existing message, a failed availability read is accepted, and an empty read is accepted with no new failure state.
- T024 asserts FR-003, FR-004 and FR-005: a duplicate raised by a second client is refused with the existing duplicate result, a failed duplicate read does not block, and the in-memory check still runs first.

### Implementation

**Wave 1 — the comparison, beside the rule that stays a shape check:**

- [x] **T021** [US1] 4.1 Read the work center's current availability before the existing rule call, compare the returned work order with `_state.ActiveSetupJobId` ordinal-ignore-case, and refuse with the existing message only when both are non-blank and differ · `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs`, `MTM_Waitlist.Waitlist.NewRequest/Services/NewRequestFlowRules.cs` (FR-001, FR-002)

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — the job-guard tests:**

- [x] **T022** [US1] 4.1 Test FR-001 and FR-002 against a changed job, an unchanged job, a provider that throws and a provider returning no job · `MTM_Waitlist.Tests/Module_Waitlist/ViewModels/NewRequestSummaryJobGuardTests.cs` (FR-001, FR-002)

**⟶ Wait for Wave 2 to finish, and for T011's store deployment to be ticked, then:**

**Wave 3 — the store-backed duplicate check:**

- [x] **T023** [US1] 4.2 Call the new procedure from `SubmitAsync` ahead of the insert, keep the in-memory check as the fast path in front of it, and treat a failed or timed-out read as no match · `MTM_Waitlist.Waitlist.View/Services/WaitlistRequestService.cs` (FR-003, FR-004, FR-005)

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4 — the duplicate tests:**

- [x] **T024** [US1] 4.2 Test FR-003, FR-004 and FR-005 with a duplicate present, absent and unreadable, and with the in-memory fast path proven to answer before the store is asked · `MTM_Waitlist.Tests/Module_Waitlist/Services/WaitlistRequestDuplicateSubmitTests.cs` (FR-003, FR-004, FR-005)

**Checkpoint**: a refusal now means something was actually compared, and a duplicate cannot slip through because it came from another workstation. US1 is independently complete.

---

## Phase 5: Navigation and async

**Story served**: US8 (MOD-002, MOD-003, MOD-005; MOD-004 landed in Phase 1).
**Goal**: library pages come from the container, navigation reports complete after the data exists, and no non-handler member is `async void`.
**Independent test**: every screen navigates and behaves; a screen whose load throws leaves the app usable; no library holds a static service provider; the convention export reports zero `async.no-async-void` findings outside the five permitted handlers.

### Tests

- T029 proves FR-029: a container-resolved page receives its navigation parameter, and `PageActivationAuditTests` and `ShellHostingAuditTests` stay green, with one back-stack entry per navigation.
- T034 proves FR-032: a load that throws leaves the screen usable and the process alive.
- FR-030 and FR-031 are proven by T029 and T034 plus the existing suite going green; FR-031's six conversions are covered by the same navigation test across all six screens.
- T037 proves FR-034 and FR-036: the export reports zero non-handler `async void`, and the five genuine handlers are listed as unchanged.

### Implementation

**Wave 1 — independent (different files):**

- [x] **T025** [P] [US8] 5.1 Register the ten `MTM_Waitlist.GenericRequest` pages and `Module_GenericRequest/Views/GenericRequestDunnagePage` as transient resolvable types · `Services/DependencyInjection/ServiceRegistrationExtensions.cs` (FR-029)
- [x] **T026** [P] [US8] 5.1 Resolve the page from the container by the key's page type, show it by content assignment, and keep the route-change check, the transition call, the parameter bookkeeping and the previous page's `OnNavigatedFrom` · `MTM_Waitlist.Core/Services/NavigationService.cs` (FR-029)

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — independent (different files), the locator's removal:**

- [x] **T027** [P] [US8] 5.1 Delete the static locator, its `Configure` call and the ten generic request pages' parameterless constructors, each page taking its view model by constructor · `MTM_Waitlist.GenericRequest/Services/GenericRequestPageServices.cs` (deleted), `App.xaml.cs`, `MTM_Waitlist.GenericRequest/Views/GenericRequest{Category,Details,Die,Item,Part,ProductPickup,Result,ScrapType,Summary,WorkCenter}Page.xaml.cs` (FR-029)
- [x] **T028** [P] [US8] 5.1 Give the dunnage page its view model by constructor and stop it reaching through the locator · `Module_GenericRequest/Views/GenericRequestDunnagePage.xaml.cs` (FR-029)

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — the navigation proof, in its own commit:**

- [x] **T029** [US8] 5.1 Test FR-029: every route resolves a page from the container with its view model supplied, a resolved page receives its navigation parameter, and one back-stack entry exists per navigation · `MTM_Waitlist.Tests/Module_Core/Services/NavigationServiceContainerResolutionTests.cs`, keep `MTM_Waitlist.Tests/Module_Waitlist/Views/PageActivationAuditTests.cs` and `MTM_Waitlist.Tests/Module_Core/Views/ShellHostingAuditTests.cs` green (FR-029)

**⟶ Wait for Wave 3 to finish. MOD-002 is now closed as its own commit; do not begin the next wave until the full suite is green.**

**Wave 4 — the additive contract member:**

- [x] **T030** [US8] 5.2 Add `OnNavigatedToAsync` with a default implementation that calls the existing `OnNavigatedTo`, so modules outside this change compile unchanged · `MTM_Waitlist.Core/Contracts/ViewModels/INavigationAware.cs` (FR-030)

**⟶ Wait for Wave 4 to finish, then:**

**Wave 5 — await the load, contain the failure:**

- [x] **T031** [US8] 5.2 Await the page's load before reporting navigation complete, and contain a load that throws so the screen stays usable and the failure is logged · `MTM_Waitlist.Core/Services/NavigationService.cs` (FR-030, FR-032)

**⟶ Wait for Wave 5 to finish, then:**

**Wave 6 — independent (different files), the six view models that load:**

- [x] **T032** [P] [US8] 5.2 Convert three view models from an un-awaited navigation method to the awaitable member · `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestComponentViewModel.cs`, `NewRequestDieViewModel.cs`, `NewRequestHopperViewModel.cs` (FR-031)
- [x] **T033** [P] [US8] 5.2 Convert the other three the same way · `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestItemViewModel.cs`, `NewRequestJobTypeViewModel.cs`, `NewRequestWorkCenterViewModel.cs` (FR-031)

**⟶ Wait for Wave 6 to finish, then:**

**Wave 7 — the load-failure proof:**

- [x] **T034** [US8] 5.2 Test FR-032: a screen whose load throws during navigation remains usable and the process does not terminate · `MTM_Waitlist.Tests/Module_Core/Services/NavigationLoadFailureTests.cs` (FR-032)

**⟶ Wait for Wave 7 to finish. MOD-003 is now closed as its own commit; the suite must be green before 5.3 begins.**

**Wave 8 — the five remaining non-handler members (spanning the app root, Setup and Waitlist.View):**

- [x] **T035** [US8] 5.3 Convert the five non-handler `async void` members to the awaitable form · `App.xaml.cs:489` (`OnLaunchShellReady`), `MTM_Waitlist.Setup/ViewModels/SetupPartSelectionViewModel.cs:56`, `MTM_Waitlist.Setup/ViewModels/SetupReviewViewModel.cs:128`, `MTM_Waitlist.Waitlist.View/ViewModels/WaitlistViewDetailViewModel.cs:517`, `MTM_Waitlist.Waitlist.View/ViewModels/WaitlistViewViewModel.cs:636` (FR-034)

**⟶ Wait for Wave 8 to finish, then:**

**Wave 9 — the suffix, at the definition and every call site:**

- [x] **T036** [US8] 5.3 Rename `TryFlushLogStore` to `TryFlushLogStoreAsync` at its definition and at all three call sites · `App.xaml.cs` (definition reported at `:645`, call sites at `:620`, `:689`, `:784`) (FR-035)

**⟶ Wait for Wave 9 to finish, then:**

**Wave 10 — the account of what was deliberately left:**

- [x] **T037** [US8] 5.3 Re-run the convention export, confirm zero `async.no-async-void` findings remain outside the five permitted event handlers, and record those five as deliberately unchanged · `change-record.md` (FR-034, FR-036)

**Checkpoint**: pages come from the container, navigation waits for data, a failed load is survivable, and the async surface has one standard. US8 is independently complete.

---

## Phase 6: Localization

**Story served**: US9 (UX-001, DEV-001).
**Goal**: the four New Request screens that carry English in markup, and the English built in code, move behind the resource mechanism the other nine screens already use; a guardrail keeps it that way.
**Independent test**: every text-bearing element in either workflow carries a resource identifier, every identifier resolves in a shipped `.resw`, and one deliberately reintroduced literal fails the guardrail.

**Files in scope, established by a scan of the tree**: the 31 literals sit on exactly four pages — `NewRequestDetailsPage.xaml` (3), `NewRequestResultPage.xaml` (5), `NewRequestSummaryPage.xaml` (15), `NewRequestWorkCenterPage.xaml` (8).

### Tests

- T044 asserts FR-037, FR-038 and FR-040 together: every `Text`, `Content`, `Header` and `PlaceholderText` carrying a literal has an `x:Uid` on the same element, and every `x:Uid` in the two workflows resolves in `Strings/en-us/Resources.resw` or `MTM_Waitlist.GenericRequest/Strings/en-us/Resources.resw`.
- T045 proves the guardrail actually fails, once, on a deliberately reintroduced literal, then removes the probe.
- FR-039 is asserted from the same guardrail for markup and by T046's rendering comparison for the code-built text.

### Implementation

**Wave 1 — the resource file first, so no page edits race on it:**

- [x] **T038** [US9] 6.1 Add resource entries for all 31 literals, keyed by page and element, to the shipped resource file · `Strings/en-us/Resources.resw` (FR-037, FR-038)

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — independent (four different XAML files):**

- [x] **T039** [P] [US9] 6.1 Add `x:Uid` to the three literal elements and drop their inline English · `Module_Waitlist/Views/NewRequestDetailsPage.xaml` (FR-037)
- [x] **T040** [P] [US9] 6.1 Add `x:Uid` to the five literal elements and drop their inline English · `Module_Waitlist/Views/NewRequestResultPage.xaml` (FR-037)
- [x] **T041** [P] [US9] 6.1 Add `x:Uid` to the fifteen literal elements and drop their inline English · `Module_Waitlist/Views/NewRequestSummaryPage.xaml` (FR-037)
- [x] **T042** [P] [US9] 6.1 Add `x:Uid` to the eight literal elements and drop their inline English · `Module_Waitlist/Views/NewRequestWorkCenterPage.xaml` (FR-037)

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — the English built in code:**

- [x] **T043** [US9] 6.1 Move the headings, status messages and the multi-request prompt out of code and behind the same resource mechanism the already-localized screens use · `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestResultViewModel.cs`, `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs` (FR-039)

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4 — the guardrail:**

- [x] **T044** [US9] 6.2 Add the two-workflow localization guardrail, modelled on the settings markup test, covering both presence and resolution · `MTM_Waitlist.Tests/Module_Waitlist/Views/WorkflowLocalizationAuditTests.cs` (FR-037, FR-038, FR-040)

**⟶ Wait for Wave 4 to finish, then:**

**Wave 5 — prove the guardrail bites:**

- [x] **T045** [US9] 6.2 Reintroduce one literal text element without an `x:Uid`, watch T044 fail with a message naming the file and element, then remove the probe and record that it failed once · `MTM_Waitlist.Tests/Module_Waitlist/Views/WorkflowLocalizationAuditTests.cs`, `change-record.md` (FR-040)

**⟶ Wait for Wave 5 to finish, then:**

**Wave 6 — confirm nothing else moved:**

- [x] **T046** [US9] 6.1 Capture the four pages before and after with the existing UI automation and confirm layout, wording and behaviour are unchanged, with only the source of the text differing · `scripts/ui-automation/capture_app_region.ps1`, `change-record.md` (FR-037, FR-039)

**Checkpoint**: one wizard, one language standard, held by a test that fails when it slips. US9 is independently complete.

---

## Phase 7: AI environment

**Story served**: US11 (AI-002, AI-001, AI-003).
**Goal**: the instruction files stop telling an agent to move correct views, the wireframe surface that no specification uses is removed, and the four unmeasured extensions get a written finding.
**Independent test**: listing agents and hooks shows no wireframe surface; both instruction files state the library-hosted exception; four findings exist and no extension was removed.

### Tests

- No test governs these; each requirement's proof is the file state plus the listing in T053. FR-046's permission rests on `plan.md`'s recorded finding that no `wireframes/` folder exists in any specification.

### Implementation

**Wave 1 — independent (different files), the correction that matters most:**

- [x] **T047** [P] [US11] 7.1 State the documented library-hosted-view exception where the view-placement rule is written · `.github/copilot-instructions.md` (FR-047)
- [x] **T048** [P] [US11] 7.1 State the same exception, consistently worded, in the agent instruction file · `AGENTS.md` (FR-047)

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — independent (different files and folders), the wireframe removal:**

- [x] **T049** [P] [US11] 7.2 Remove the wireframe install entry and its three hook entries · `.specify/extensions.yml` (FR-046)
- [x] **T050** [P] [US11] 7.2 Remove the three wireframe prompt hooks · `.specify/companion.yml` (FR-046)
- [x] **T051** [P] [US11] 7.2 Delete the six wireframe agent files · `.github/agents/speckit.wireframe.{generate,inspect,prep,review,screenshots,view}.agent.md` (FR-046)
- [x] **T052** [P] [US11] 7.2 Delete the six wireframe skill folders · `.github/skills/speckit-wireframe-{generate,inspect,prep,review,screenshots,view}/` (FR-046)

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — prove the surface is gone:**

- [x] **T053** [US11] 7.2 List the loaded agents, skills and hooks and confirm no wireframe hook or agent remains, and that no other extension was removed · `change-record.md` (FR-046)

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4 — the findings:**

- [x] **T054** [US11] 7.3 Write one finding per silent extension — what is installed, what evidence of use exists, whether it is intended for future use, and a recommendation — and confirm none was removed · `specs/026-dependency-modernization-apply/ai-extension-findings.md` (FR-048)

**Checkpoint**: the instruction surface tells the truth and loads only what this project uses. US11 is independently complete.

---

## Phase 8: Convention conformance (the two workflows)

**Stories served**: US10 (DEV-003, UX-002), US3 (DEV-004), US4 (DEV-006).
**Goal**: the two workflows sit on the design system, the business rule is reachable by a test, files hold one public type, and neither shell pins its pane.
**Independent test**: the convention export reports zero findings for the four taken rules inside the two workflows and unchanged findings in the two tooltip dictionaries; the moved part rule matches today's behaviour in four cases; each split file declares one public type; both shells render at compact and expanded width.

**The 8.1–8.3 sequence is one proposal and lands as three commits in this order**, so a visual regression is attributable to exactly one of them. **8.4 may not start before 8.1–8.3 finish:** same files.

### Tests

- T062 asserts FR-044: both tooltip dictionaries are byte-for-byte unchanged, by hash, and their 11 colour findings stay recorded as false positives.
- T065 asserts FR-012 and FR-013: the moved rule is callable from the test project and matches today's outcomes for an exact match, a contains-only match, no match and a failed read.
- FR-041, FR-042 and FR-043 are asserted by the convention export, re-run in T098.
- FR-045 is asserted by driving both shells at two widths in T078.
- FR-046's split outcome is asserted by the export's one-public-type rule, re-run in T098, with T075's exception recorded.

### Implementation

**Wave 1 — 8.1 spacing, independent by file group:**

- [x] **T055** [P] [US10] 8.1 Snap every margin, padding and spacing value in the three control files onto the 0/4/8/12/16/24 scale (12 findings today: 8 in the line card, 3 in the detail templates, 1 in the flyout) · `Module_Waitlist/Controls/WaitlistLineCardView.xaml`, `Module_Waitlist/Controls/WaitlistLineCardDetailTemplates.xaml`, `Module_Waitlist/Controls/WaitlistStatusFlyout.xaml` (FR-041)
- [x] **T056** [P] [US10] 8.1 Snap every spacing value in the New Request pages (16 findings across 10 files today: CoilTurn, Component, Details, Die, Dunnage, Hopper, Item, PartSearch, SkidCount, Summary; JobType is listed to confirm it is clean) · `Module_Waitlist/Views/NewRequest{CoilTurn,Component,Details,Die,Dunnage,Hopper,Item,JobType,PartSearch,SkidCount,Summary}Page.xaml` (FR-041)
- [x] **T057** [P] [US10] 8.1 Snap every spacing value in the generic request views (3 findings across 3 files today: Die, Part, Summary; Category and the app-hosted dunnage page are listed to confirm they are clean) · `MTM_Waitlist.GenericRequest/Views/GenericRequestCategoryPage.xaml`, `GenericRequestDiePage.xaml`, `GenericRequestPartPage.xaml`, `GenericRequestSummaryPage.xaml`, `Module_GenericRequest/Views/GenericRequestDunnagePage.xaml` (FR-041)

**⟶ Wait for Wave 1 to finish (commit 1 of 3), then:**

**Wave 2 — 8.2 font size, independent by file group:**

- [x] **T058** [P] [US10] 8.2 Replace every numeric `FontSize` with the type-ramp style that carries that size (12 findings, all in the line card) · `Module_Waitlist/Controls/WaitlistLineCardView.xaml` (FR-042)
- [x] **T059** [P] [US10] 8.2 Replace every numeric `FontSize` with its type-ramp style (12 findings across 9 pages today: Component, Die, Dunnage, Item, JobType, PartSearch, Result, Summary, WorkCenter) · `Module_Waitlist/Views/NewRequest{Component,Die,Dunnage,Item,JobType,PartSearch,Result,Summary,WorkCenter}Page.xaml` (FR-042)
- [x] **T060** [P] [US10] 8.2 Replace every numeric `FontSize` with its type-ramp style (6 findings across 5 pages today: Category, Die, Part ×2, Result, ScrapType) · `MTM_Waitlist.GenericRequest/Views/GenericRequestCategoryPage.xaml`, `GenericRequestDiePage.xaml`, `GenericRequestPartPage.xaml`, `GenericRequestResultPage.xaml`, `GenericRequestScrapTypePage.xaml` (FR-042)

**⟶ Wait for Wave 2 to finish (commit 2 of 3), then:**

**Wave 3 — 8.3 colour: one substitution and one promise kept:**

- [x] **T061** [P] [US10] 8.3 Replace the literal `#FF000000` with the theme brush that means it in that element's role, and confirm the card renders in both themes · `Module_Waitlist/Controls/WaitlistLineCardView.xaml` (FR-043)
- [x] **T062** [P] [US10] 8.3 Confirm both tooltip dictionaries are byte-for-byte unchanged by hash, and that their colour findings stay recorded as false positives · `Styles/TooltipDeveloper.xaml`, `Styles/TooltipStandard.xaml`, `change-record.md` (FR-044)

**⟶ Wait for Wave 3 to finish (commit 3 of 3). DEV-003 is closed; the next wave may start.**

**Wave 4 — 8.4 the rule moves, independent (different files):**

- [x] **T063** [P] [US3] 8.4 Move the accept-or-refuse decision out of the page code-behind into the view model that owns the state, leaving the page event wiring only · `MTM_Waitlist.GenericRequest/Views/GenericRequestPartPage.xaml.cs`, `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestPartViewModel.cs` (FR-012, FR-014)
- [x] **T064** [P] [US3] 8.4 Move the line-card status-brush decision and the status-flyout logic into view models that own their state, leaving both code-behinds as wiring · `Module_Waitlist/Controls/WaitlistLineCardView.xaml.cs`, `Module_Waitlist/Controls/WaitlistStatusFlyout.xaml.cs`, `Module_Waitlist/ViewModels/WaitlistLineCardViewModel.cs` (new), `Module_Waitlist/ViewModels/WaitlistStatusFlyoutViewModel.cs` (new) (FR-014)

**⟶ Wait for Wave 4 to finish, then:**

**Wave 5 — the behaviour-lock for the moved rule:**

- [x] **T065** [US3] 8.4 Test FR-012 and FR-013 through the view model: an exact match is accepted, a contains-only match is refused, no match is refused, and a failed read matches today's outcome · `MTM_Waitlist.Tests/Module_Waitlist/ViewModels/GenericRequestPartRuleTests.cs` (FR-012, FR-013)

**⟶ Wait for Wave 5 to finish, then:**

**Wave 6 — the record of what was left alone:**

- [x] **T066** [US3] 8.4 Record why the eleven single-statement click-forwarding handlers are left as glue, naming each · `change-record.md` (FR-015)

**⟶ Wait for Wave 6 to finish, then:**

**Wave 7 — 8.5 one public type per file, independent (different files):**

- [x] **T067** [P] [US4] 8.5 Split the ten-type file into one file per type · `MTM_Waitlist.GenericRequest/Models/GenericRequestOptions.cs` → `GenericRequestWorkCenterOption.cs`, `GenericRequestCategoryOption.cs`, `GenericRequestItemOption.cs`, `GenericRequestAnswerKind.cs`, `SequenceSource.cs`, `SequenceSourceNames.cs`, `GenericRequestPartOption.cs`, `GenericRequestSequenceOption.cs`, `GenericRequestScrapOption.cs`, `GenericRequestDieOption.cs` (FR-016)
- [x] **T068** [P] [US4] 8.5 Split the three enums into one file each · `MTM_Waitlist.GenericRequest/Contracts/GenericRequestStep.cs` → `GenericRequestStep.cs`, `GenericRequestPresentation.cs`, `GenericRequestPartStage.cs` (FR-016)
- [x] **T069** [P] [US4] 8.5 Split the second type out · `MTM_Waitlist.GenericRequest/Models/GenericRequestJobFill.cs` → `GenericRequestJobFill.cs`, `GenericRequestJobFillOfferState.cs`, `GenericRequestJobFillCandidate.cs` (FR-016)
- [x] **T070** [P] [US4] 8.5 Split the quantity kind out · `MTM_Waitlist.GenericRequest/Models/GenericRequestQuantityReading.cs` → `GenericRequestQuantityReading.cs`, `GenericRequestQuantityKind.cs` (FR-016)
- [x] **T071** [P] [US4] 8.5 Split the submit status out · `MTM_Waitlist.GenericRequest/Models/GenericRequestSubmitResult.cs` → `GenericRequestSubmitResult.cs`, `GenericRequestSubmitStatus.cs` (FR-016)
- [x] **T072** [P] [US4] 8.5 Split the summary row out · `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestSummaryViewModel.cs` → `GenericRequestSummaryViewModel.cs`, `GenericRequestSummaryRow.cs` (FR-016)
- [x] **T073** [P] [US4] 8.5 Split the result phase and navigation data out · `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestResultViewModel.cs` → `NewRequestResultViewModel.cs`, `NewRequestResultPhase.cs`, `NewRequestResultNavigationData.cs` (FR-016)
- [x] **T074** [P] [US4] 8.5 Split the answer card out · `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestDetailsViewModel.cs` → `NewRequestDetailsViewModel.cs`, `AnswerOptionCard.cs` (FR-016)

**⟶ Wait for Wave 7 to finish, then:**

**Wave 8 — the accepted exception:**

- [x] **T075** [US4] 8.5 Record the generic and non-generic `GenericRequestStepResult` pair as the accepted exception, in the baseline the guard reads, with the reason that splitting would rename a public type that is part of the step-data contract · `MTM_Waitlist.GenericRequest/Models/GenericRequestStepResult.cs` (unchanged, referenced), `.github/scripts/naming-grandfathered.txt`, `change-record.md` (FR-016)

**⟶ Wait for Wave 8 to finish, then:**

**Wave 9 — 8.6 the pane, independent (two different shells):**

- [x] **T076** [P] [US10] 8.6 Remove `PaneDisplayMode="Left"` so the pane follows the window width · `Module_Core/Views/ShellPage.xaml` (FR-045)
- [x] **T077** [P] [US10] 8.6 Remove `PaneDisplayMode="Left"` in the service shell · `MTM_Waitlist.Mock.Service/Views/ServiceShellWindow.xaml` (FR-045)

**⟶ Wait for Wave 9 to finish, then:**

**Wave 10 — the pane proof:**

- [x] **T078** [US10] 8.6 Drive both shells at compact and expanded width, confirm the pane adapts and the longest navigation label is reachable rather than clipped · `scripts/ui-automation/ui-drive.ps1`, `change-record.md` (FR-045)

**Checkpoint**: the two workflows follow the repository's own rules, and each rule is revertible alone. US3, US4 and US10 are independently complete.

---

## Phase 9: Database normalization

**Story served**: US6 (DB-002).
**Goal**: rename 37 tables to plural snake_case with a tool that first proves it can account for every reference, on a scratch database first, and by hand never.
**Independent test**: a dry run reports `complete: true` with nothing unclassified; a scratch database renames, deploys, tests, compares and restores identically; after the real rename no stale reference remains and the deployment tool reports no drift.

**The tool is a script, not a project**, so it works before the solution rebuilds and leaves nothing shipped. It lives under the repository's existing database tooling folder; the contract's default report path of `tools/rename-report.json` follows the tool to `scripts/database/rename-report.json` because this repository has no `tools/` folder.

### Tests

- T082's dry-run report is the test for FR-021 and the first half of FR-022.
- T083 is the scratch-database proof for the second half of FR-022.
- T087 is the test for FR-025: a re-run reports zero references, and the deployment tool reports no drift.
- FR-023 and FR-024 have no unit test by nature; T084's report and T085's operator run are their evidence.

### Implementation

**Wave 1 — the table set, read from the tree:**

- [x] **T079** [US6] 9.1 Enumerate the table set by reading the artifact tree (`Database/Tables`, `Database/Mock/Tables`, `Database/Bootstrap`, `Database/Seeds`) rather than a hand-written list, and compute each target plural snake_case name · `scripts/database/rename-tables.py` (FR-021)

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — the reference scan and the classifier:**

- [x] **T080** [US6] 9.1 Scan SQL artifacts, C#, XAML, CMD, PowerShell, JSON, YAML, documents and specifications for every reference to each table, and classify each hit as `sql-artifact`, `code`, `config`, `doc-reference`, `doc-prose` or `unclassified` · `scripts/database/rename-tables.py` (FR-021)

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — the report and the refusal guards:**

- [x] **T081** [US6] 9.1 Write the report in the contract's shape with counts, `complete`, and the human-readable companion; make `--apply` refuse while any reference is `unclassified` and while the scratch proof for that report is unrecorded · `scripts/database/rename-tables.py`, `scripts/database/rename-report.json`, `scripts/database/rename-report.md` (FR-021, FR-022)

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4 — the first hard gate:**

- [x] **T082** [US6] 9.1 **GATE** Run the dry run against the current tree and audit the report reference by reference, especially every `doc-prose` call · `scripts/database/rename-report.json`, `scripts/database/rename-report.md`, `change-record.md` (FR-021, FR-022). **Completion criteria, all four**: `complete` is `true`; `counts.byClass.unclassified` is 0; every `doc-prose` hit has been read by a person and confirmed as prose; `setNote` records any difference from the register's 37. **If any reference is unclassified, the rename does not begin and this task closes with the report as its outcome** — never ticked as done. **CLOSED — withdrawn by the owner 2026-12-06; not executed.**

**⟶ Wait for Wave 4 to finish. If T082 closed with anything unclassified, stop: the report is the deliverable. Otherwise:**

**Wave 5 — the second hard gate, and a store write:**

- [x] **T083** [US6] 9.2 **GATE · HAND-OFF** Prove the tool on a scratch database: rename there, deploy through the deployment command, run the full suite, compare the store, restore it · `Database/DeployDatabase.cmd`, `change-record.md` (FR-022). **Completion criteria**: the operator reports the scratch store renamed, deployed, compared and restored, with the comparison showing identical reads, and the wrapper's backup confirmed. **This task must be ticked before T084 starts, and no agent may tick it.** An agent prepares the scratch database name and the exact command sequence and hands them over. **CLOSED — withdrawn by the owner 2026-12-06; not executed.**

**⟶ Wait for Wave 5 to finish. T084 must not start until T083 is ticked.**

**Wave 6 — the rename itself:**

- [x] **T084** [US6] 9.3 Run `--apply` and rewrite every `rename` reference: the 37 table folders under `Database/Tables` and `Database/Mock/Tables`, their `create.sql` and `rollback.sql`, the aggregates under `Database/{Tables,Mock,Seeds,StoredProcedures,Views,Functions}/All*.sql`, the bootstrap and seed scripts, the mirror procedures, every C# and XAML reference, the scripts, the documents under `docs/`, and the specifications under `specs/` · `scripts/database/rename-tables.py`, `scripts/database/rename-report.json`, and every file the report lists (FR-023) **CLOSED — withdrawn by the owner 2026-12-06; not executed.**

**⟶ Wait for Wave 6 to finish, then:**

**Wave 7 — the store, by hand never:**

- [x] **T085** [US6] 9.3 **HAND-OFF** Deploy the renamed schema through the deployment command on the store the operator chose, with the backup confirmed before its first statement · `Database/DeployDatabase.cmd` (FR-023, FR-024). **Completion criteria**: the operator reports the deploy complete and the `{database}_backup` copy present. No agent may tick this. No hand rename is permitted at any point. **CLOSED — withdrawn by the owner 2026-12-06; not executed.**

**⟶ Wait for Wave 7 to finish, then:**

**Wave 8 — independent, the catalogue and the proof:**

- [x] **T086** [P] [US6] 9.3 Confirm the object catalogue discovers the renamed folders with no code change, and record that its folder-based discovery is why · `MTM_Database_Deployment.Core/Services/Service_ObjectCatalog.cs`, `change-record.md` (FR-023)
- [x] **T087** [P] [US6] 9.3 Re-run the tool and confirm it reports zero references to any old name, and run the deployment tool's drift check to confirm it reports none · `scripts/database/rename-report.json`, `MTM_Database_Deployment/`, `change-record.md` (FR-025) **CLOSED — withdrawn by the owner 2026-12-06; not executed.**

**Checkpoint**: the table names read correctly, the tool that did it is repeatable, and every store write went through the command that backs up first. US6 is independently complete.

---

## Phase 10: Deployment-tool SQL

**Story served**: US7 (SEC-001).
**Goal**: every one of the 17 statements in the deployment tool is either behind a reviewed artifact or justified in writing, and the build holds that account.
**Independent test**: walking the register, each statement resolves to an artifact or a justified entry with a reason; the inline-SQL audit test passes; backup, diff and deploy still work.

**The criterion is that every statement is accounted for. It is never that the count in code reaches zero.**

### Tests

- T088 and T089 build the account; T090 fills it. Together they are the test for FR-026.
- T094 asserts FR-028 by inspection of every statement that stayed, recorded one line per statement.
- FR-027 is asserted by T089: a statement added to an allowlisted file with no register row fails the build.

### Implementation

**Wave 1 — widen the account from file-level to statement-level:**

- [x] **T088** [US7] 10.1 Add a per-statement register keyed by file and statement ordinal, each row carrying a one-line purpose and a disposition of `artifact` or `justified-in-code`, and keep the existing file allowlist as the outer gate · `MTM_Waitlist.Tests/Module_Mock/InlineSqlAuditTests.cs` (FR-026, FR-027)

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — make the account honest:**

- [x] **T089** [US7] 10.1 Assert that every register row names a statement that still exists in that file, so an account can never describe a statement that has gone and a new statement can never arrive unnamed · `MTM_Waitlist.Tests/Module_Mock/InlineSqlAuditTests.cs` (FR-026, FR-027)

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — the third hard gate:**

- [x] **T090** [US7] 10.1 **GATE** Classify all 17 statements with a written disposition and reason: 3 in the seed ledger, 13 in the backup service, 2 in the MySQL gateway, plus a recorded note that the other three allowlisted files are already justified at file level · `MTM_Waitlist.Tests/Module_Mock/InlineSqlAuditTests.cs`, `change-record.md` (FR-026, FR-027). **Completion criteria**: 17 register rows exist, each with a purpose and a disposition, and `InlineSqlAuditTests` passes. The count of statements remaining in code is not a completion criterion and must not be reported as one. **CLOSED — withdrawn by the owner 2026-12-06; not executed.**

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4 — one statement group per task, independent (different files):**

- [x] **T091** [P] [US7] 10.2 Move the seed-ledger statements whose shape allows it behind reviewed artifacts, and update their register rows to `artifact` · `MTM_Database_Deployment.Core/Services/AppliedSeedLedger.cs`, `Database/` artifacts it moves to, `MTM_Waitlist.Tests/Module_Mock/InlineSqlAuditTests.cs` (FR-026) **CLOSED — withdrawn by the owner 2026-12-06; not executed.**
- [x] **T092** [P] [US7] 10.2 Move the backup service's movable statements behind reviewed artifacts, and update their register rows · `MTM_Database_Deployment.Core/Services/DatabaseBackup.cs`, `Database/` artifacts it moves to, `MTM_Waitlist.Tests/Module_Mock/InlineSqlAuditTests.cs` (FR-026) **CLOSED — withdrawn by the owner 2026-12-06; not executed.**
- [x] **T093** [P] [US7] 10.2 Move the MySQL gateway's movable statements behind reviewed artifacts, and update their register rows · `MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs`, `Database/` artifacts it moves to, `MTM_Waitlist.Tests/Module_Mock/InlineSqlAuditTests.cs` (FR-026) **CLOSED — withdrawn by the owner 2026-12-06; not executed.**

**⟶ Wait for Wave 4 to finish, then:**

**Wave 5 — the security property of everything that stayed:**

- [x] **T094** [US7] 10.2 Confirm every statement that stays in code still routes its values through the existing quoting and escaping helper, that none gained a path where a request-supplied value becomes statement text, and record the confirmation per statement · `MTM_Database_Deployment.Core/Services/AppliedSeedLedger.cs`, `DatabaseBackup.cs`, `Service_MySqlGateway.cs`, `change-record.md` (FR-028)

**⟶ Wait for Wave 5 to finish, then:**

**Wave 6 — the tool still works, on a store:**

- [x] **T095** [US7] 10.2 **HAND-OFF** Back up, diff and deploy a scratch database with the rebuilt tool and confirm all three still work after the moves · `Database/DeployDatabase.cmd`, `change-record.md` (FR-026). **Completion criteria**: the operator reports backup, diff and deploy each succeeding on a scratch database. No agent may tick this. **CLOSED — withdrawn by the owner 2026-12-06; not executed.**

**Checkpoint**: the tool that protects the plant host is fully accounted for, and it still protects it. US7 is independently complete.

---

## Phase 11: Polish and verification

**Stories served**: all twelve, as the final pass.
**Goal**: prove the whole change against the spec's Success Criteria and prove nothing else moved.
**Independent test**: a green build and suite including all 18 guardrails, both workflows driven at two widths, a package audit that shows only the intended version moved, and a convention export whose in-scope counts are zero.

### Implementation

**Wave 1 — independent (different outputs):**

- [x] **T096** [P] [US*] 11.1 Run the full solution build and the full test suite, including all 18 architecture guardrails, and record the result against the Phase 0 baseline · `specs/026-dependency-modernization-apply/baseline/test-run.txt` (read), `change-record.md` (SC-021)
- [x] **T097** [P] [US*] 11.3 Re-run the package audit across all 17 projects and diff it against the Phase 0 baseline, confirming no vulnerable or deprecated package and that only `DevWinUI` moved · `Directory.Packages.props` (read only), `baseline/package-audit.txt` (read only), `change-record.md` (FR-049, SC-018)
- [x] **T098** [P] [US*] 11.4 Re-run the convention export and diff it against the baseline, confirming every taken rule's in-scope count is zero and that the remaining counts match the recorded backlog · `scripts/build/`, `.github/scripts/validate-csharp-xaml-naming.ps1`, `baseline/convention-violations.json` (read only), `change-record.md` (FR-041, FR-042, FR-043, FR-016, SC-023)

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — the driven run:**

- [x] **T099** [US1] 11.2 Drive both workflows once end to end at two window widths, confirming every screen renders and submits or refuses as specified · `scripts/ui-automation/ui-drive.ps1`, `change-record.md` (SC-024, SC-003, SC-009). **HAND-OFF** when the only reachable store is the plant host: a submission writes plant work, so the agent prepares the run and hands over the exact command rather than submitting unattended.

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — the Success Criteria walk:**

- [x] **T100** [US*] Validate against Success Criteria: run the test and lint suites, then walk SC-001 to SC-024 and record the evidence for each, marking any criterion the change cannot evidence yet as outstanding with its reason · `change-record.md`, `specs/026-dependency-modernization-apply/spec.md` (read) (SC-001–SC-024, FR-027)

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4 — the last pass:**

- [x] **T101** [US*] 11.4 Confirm no rejected, deferred or unasked change was implemented: re-read the plan's out-of-scope list and the spec's Non-goals, and confirm nothing in the diff falls into either · `change-record.md` (SC-022)

**Checkpoint**: the change is proven against the spec and proved to be exactly the change that was approved.

---

## Dependencies and execution order

Group dependencies. Phase 0 → Phase 1 → Phase 2 → Phase 3 → Phase 4 → Phase 5 → Phase 6 → Phase 7 → Phase 8 → Phase 9 → Phase 10 → Phase 11. The order is the plan's and is not the priority order: `spec.md` requires the rename last, the awaitable member before the async-contract completion, and the design-system work before the code-behind work.

| Phase | Waves, in order | What blocks what |
| --- | --- | --- |
| 0 | W1 (T001) | everything is measured against T001 |
| 1 | W1 (T002–T008) → W2 (T009) → W3 (T010, T011) | **T011 blocks T023**; T010 closes Phase 1's store work |
| 2 | W1 (T012) → W2 (T013) | T012 blocks T013 |
| 3 | W1 (T014) → W2 (T015) → W3 (T016) → W4 (T017) → W5 (T018) → W6 (T019, T020) | T018 blocks both wrapper decisions; an unmeasured path leaves its wrapper in place |
| 4 | W1 (T021) → W2 (T022) → W3 (T023) → W4 (T024) | **T011 blocks T023**; T021 blocks T022; T023 blocks T024 |
| 5 | W1 (T025, T026) → W2 (T027, T028) → W3 (T029) → W4 (T030) → W5 (T031) → W6 (T032, T033) → W7 (T034) → W8 (T035) → W9 (T036) → W10 (T037) | W1–W3 are MOD-002 and finish with the suite green; W4–W7 are MOD-003; **W4 (T030) blocks W8 (T035)**; W8 and W9 both edit `App.xaml.cs`, so they never share a wave |
| 6 | W1 (T038) → W2 (T039–T042) → W3 (T043) → W4 (T044) → W5 (T045) → W6 (T046) | the resource file precedes the page edits; T044 blocks T045 |
| 7 | W1 (T047, T048) → W2 (T049–T052) → W3 (T053) → W4 (T054) | none of W2's removals touches the same file |
| 8 | W1 (T055–T057) → W2 (T058–T060) → W3 (T061, T062) → W4 (T063, T064) → W5 (T065) → W6 (T066) → W7 (T067–T074) → W8 (T075) → W9 (T076, T077) → W10 (T078) | **W1–W3 (DEV-003) must finish before W4 (DEV-004)**: same files. T063 blocks T065 |
| 9 | W1 (T079) → W2 (T080) → W3 (T081) → W4 (T082) → W5 (T083) → W6 (T084) → W7 (T085) → W8 (T086, T087) | **T082 and T083 are gates: T084 may not start until both are ticked.** T085 needs T084 |
| 10 | W1 (T088) → W2 (T089) → W3 (T090) → W4 (T091–T093) → W5 (T094) → W6 (T095) | T090 blocks every move; each move keeps its own register rows accurate or the audit fails |
| 11 | W1 (T096, T097, T098) → W2 (T099) → W3 (T100) → W4 (T101) | nothing closes before T096 is green |

### The four hard gates, restated as the tasks that carry them

1. **DB-002** — **T082** (dry run, nothing unclassified) and **T083** (scratch-database proof) are separate tasks, and **T084** (the rename) may not start until both are ticked. T082 may close with the report as its outcome if anything is unclassified; T083 is a hand-off no agent may tick.
2. **PERF-003** — **T018** measures, and **may legitimately close as "measurement outstanding"**. **T019** and **T020** remove a wrapper only where T018 recorded a measurement for that path.
3. **SEC-001** — **T090** classifies every statement, then **T091**, **T092** and **T093** move one statement group each. Every completion line reads "every statement accounted for", never "zero statements in code".
4. **Orderings that exist because changes share files or depend on each other** — **T030 before T035** (MOD-005 after MOD-003); **T055–T062 before T063** (DEV-004 after DEV-003); **T025–T029 never interleaved with T030–T034** (MOD-002 and MOD-003 are separate commits, each green before the next).

### Tasks that end in an operator hand-off, not an agent action

Eleven tasks in ten rows cannot be closed by an agent: they write to a store, need the plant network, or need the running application to be driven. An agent prepares each one, states the exact command, and **must not tick it**.

| Task | Why it cannot be closed by an agent |
| --- | --- |
| T010 | deploys two procedures through the interactive wizard and runs their rollbacks |
| T011 | deploys the new procedure through the interactive wizard |
| T013 | needs the running app to open three dialogs, and reverts a package pin if one fails |
| T018 | needs the plant network to reach Infor Visual; closes as "measurement outstanding" if it cannot |
| T083 | renames and deploys a scratch database through the wizard |
| T085 | deploys the renamed schema to a real store |
| T095 | backs up, diffs and deploys a scratch database with the rebuilt tool |
| T099 | submits real requests against a store the operator chose |
| T046, T078 | drive the running application and capture its rendering |
| T100 | records evidence for criteria that depend on the hand-offs above |

## Requirement coverage — 49 of 49

| FR | Requirement, in one line | Tasks |
| --- | --- | --- |
| FR-001 | Read the work center's current job at submit and refuse only on a proven difference | T021, T022 |
| FR-002 | A failed or empty job read allows submission with no new failure state | T021, T022 |
| FR-003 | Ask the store for an active match before inserting and refuse with the existing result | T023, T024 |
| FR-004 | Keep the in-memory duplicate check as the fast path ahead of the store | T023, T024 |
| FR-005 | A failed duplicate read counts as no match and never blocks | T023, T024 |
| FR-006 | The duplicate read is a procedure with create and rollback, no new privilege, no dynamic SQL | T007, T008, T011 |
| FR-007 | One batched picture read per work-center page load | T014, T015 |
| FR-008 | A missing picture or a failed lookup still draws the default | T014, T015 |
| FR-009 | Start the Visual and floor reads together, complete after the slower, unavailable if either fails | T016, T017 |
| FR-010 | Remove a `Task.Run` wrapper only where a before-and-after measurement exists | T018, T019, T020 |
| FR-011 | An unmeasurable path closes as outstanding and keeps its wrapper | T018, T019, T020 |
| FR-012 | The accept-or-refuse rule is reachable from the view-model test project | T063, T065 |
| FR-013 | Accept-or-refuse behaviour is unchanged for every input | T065 |
| FR-014 | Part page, line card and status flyout code-behind keep event wiring only | T063, T064 |
| FR-015 | The eleven one-statement handlers stay, and the change records why | T066 |
| FR-016 | One public type per file, or the recorded `GenericRequestStepResult` exception | T067–T074, T075 |
| FR-017 | The four named private static fields use `s_camelCase`, and no other file changes | T004 |
| FR-018 | The die-data member carries exactly one accurate summary | T002 |
| FR-019 | Both receiving procedures are repacked with a rollback that restores the schema | T005, T006, T010 |
| FR-020 | The four regenerated aggregates gain no rollback sibling | T009 |
| FR-021 | A rename tool enumerates every reference and reports every one it cannot classify | T079, T080, T081, T082 |
| FR-022 | Proved on a scratch database before any store is touched; refuses while unclassified | T081, T082, T083 |
| FR-023 | 37 tables renamed across artifacts, catalogue, mirrors, seeds, scripts and documents | T084, T086 |
| FR-024 | Every table rename reaches a store only through `Database/DeployDatabase.cmd` | T010, T011, T024, T085 |
| FR-025 | No stale reference remains and the deployment tool reports no drift | T087 |
| FR-026 | Each of the 17 statements is moved behind an artifact or justified in writing | T088, T089, T090, T091, T092, T093, T095 |
| FR-027 | Success is every statement accounted for, never zero statements in code | T088, T089, T090, T100 |
| FR-028 | A statement that stays in code keeps its quoting helper and gains no injected path | T094 |
| FR-029 | Library pages come from the container and no library holds a static provider | T025, T026, T027, T028, T029 |
| FR-030 | Navigation offers an awaitable load that the service waits for | T030, T031 |
| FR-031 | The six New Request view models load through the awaitable member | T032, T033 |
| FR-032 | A load failure leaves the screen usable | T031, T034 |
| FR-033 | The always-unavailable member, its implementation and both doubles are deleted | T003 |
| FR-034 | The remaining non-handler un-awaited members are converted | T035, T037 |
| FR-035 | The un-suffixed awaiting member is renamed at every call site | T036 |
| FR-036 | The five genuine event handlers are left unchanged | T037 |
| FR-037 | Every text-bearing element in the two workflows carries a resource identifier | T038, T039, T040, T041, T042, T044 |
| FR-038 | Every identifier used resolves in a shipped resource file | T038, T044 |
| FR-039 | Code-built text resolves through the resource mechanism | T043, T046 |
| FR-040 | A guardrail fails when a literal arrives without a resource identifier | T044, T045 |
| FR-041 | Every spacing value in the named files sits on the 0/4/8/12/16/24 scale | T055, T056, T057 |
| FR-042 | Every numeric font size becomes its type-ramp style | T058, T059, T060 |
| FR-043 | The one literal colour becomes the theme brush | T061 |
| FR-044 | The two tooltip dictionaries are not changed and stay recorded as false positives | T062 |
| FR-045 | Neither shell pins the pane display mode | T076, T077, T078 |
| FR-046 | The wireframe hooks, agents and skills are removed | T049, T050, T051, T052, T053 |
| FR-047 | Both instruction files state the library-hosted-view exception | T047, T048 |
| FR-048 | Each of the four silent extensions has a written finding with a recommendation | T054 |
| FR-049 | `DevWinUI` is pinned to 11.2.0 | T012, T013, T097 |

**Coverage: 49 of 49. No requirement is reachable only from a task that an agent cannot run.**

## Proposal coverage — 24 of 24

| Proposal | Requirements | Phase | Tasks |
| --- | --- | --- | --- |
| DEP-001 | FR-049 | 2 | T012, T013 |
| MOD-001 | FR-001, FR-002 | 4 | T021, T022 |
| MOD-002 | FR-029 | 5 | T025, T026, T027, T028, T029 |
| MOD-003 | FR-030, FR-031, FR-032 | 5 | T030, T031, T032, T033, T034 |
| MOD-004 | FR-033 | 1 | T003 |
| MOD-005 | FR-034, FR-035, FR-036 | 5 | T035, T036, T037 |
| PERF-001 | FR-007, FR-008 | 3 | T014, T015 |
| PERF-002 | FR-009 | 3 | T016, T017 |
| PERF-003 | FR-010, FR-011 | 3 | T018, T019, T020 |
| UX-001 | FR-037, FR-038, FR-039 | 6 | T038, T039, T040, T041, T042, T043, T046 |
| UX-002 | FR-045 | 8 | T076, T077, T078 |
| DEV-001 | FR-040 | 6 | T044, T045 |
| DEV-002 | FR-018 | 1 | T002 |
| DEV-003 | FR-041, FR-042, FR-043, FR-044 | 8 | T055–T062 |
| DEV-004 | FR-012, FR-013, FR-014, FR-015 | 8 | T063, T064, T065, T066 |
| DEV-005 | FR-017 | 1 | T004 |
| DEV-006 | FR-016 | 8 | T067–T075 |
| DB-001 | FR-003, FR-004, FR-005, FR-006 | 1, 4 | T007, T008, T011, T023, T024 |
| DB-002 | FR-021, FR-022, FR-023, FR-024, FR-025 | 9 | T079–T087 |
| DB-003 | FR-019, FR-020 | 1 | T005, T006, T009, T010 |
| SEC-001 | FR-026, FR-027, FR-028 | 10 | T088–T095 |
| AI-001 | FR-046 | 7 | T049, T050, T051, T052, T053 |
| AI-002 | FR-047 | 7 | T047, T048 |
| AI-003 | FR-048 | 7 | T054 |

**Coverage: 24 of 24. No proposal is deferred, split out, or left to a later release.**

## Out of scope, deliberately

Nothing in the plan's out-of-scope list and the spec's Non-goals gained a task: not the repository-wide convention remainder, not the eleven click-forwarding handlers (recorded by T066 and left alone), not rollback siblings for the aggregates (T009 asserts their absence), not the two tooltip dictionaries (T062 asserts they are untouched), not the four silent extensions (T054 reports them), not the other workflows, and no re-introduction of an MCP server, a mock mode or inline SQL.

## Phase 12: Convergence

Appended by `speckit.converge` on 2026-12-04, after the implement pass at `implemented`. Each task traces to a
finding the independent requirement review produced and that no existing task covers; the open tasks in Phases 1
to 11 already carry the deployment, rename and gate work, so none is repeated here.

- [x] **T102** [US3] Reconcile the shipped handler conversion with FR-036: `GenericRequestPartPage`'s `async void` handlers were converted to `void` with `_ =` forwarding, which FR-036 says must not happen. Either restore the permitted handlers or record the owner's agreement to the conversion in `spec.md` (contradicts, FR-036) **CLOSED — withdrawn by the owner 2026-12-06; not executed.**
- [x] **T103** [US1] Remove the inert self-comparison `ValidateCurrentJobState(workCenter, workCenter)` from `NewRequestSummaryViewModel.SubmitAsync`, or state in the change record why it stays, so the guard the defect named is gone from the code (partial, FR-001, FR-002)
- [x] **T104** [US7] Record the owner's decision that wireframes are planned, so FR-046's "unless wireframes are planned" condition is stated rather than contradicted by the six agents re-added in `3b36509f` (unrequested, FR-046, SC-019)
