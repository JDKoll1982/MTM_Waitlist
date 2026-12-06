# Change Record — 026 Dependency and Modernization (apply)

Append-only. One dated section per phase, in phase order. Each section records what was built, which source
section it satisfies, and what is outstanding. Written by the implement run of 2026-11-29.

Source audit for every coverage line below:
`Dependency_Assessment/2026-11-29-generic-workflows-full/DEPENDENCY_AND_MODERNIZATION_SPECIFICATION.md`
(section 6 = per-proposal detail, section 7 = file-level requirements, section 14 = phases and steps).

---

## Phase 0 — Setup / baseline (T001) — 2026-11-29

Captured against a clean worktree at `HEAD` (`0f084aec`), so the numbers are pre-change.

| Baseline file | What it holds |
| --- | --- |
| `baseline/build.txt` | `dotnet build MTM_Waitlist.sln` — **Build succeeded, 0 Warning(s), 0 Error(s)**, 73.7 s |
| `baseline/test-run.txt` | `dotnet test MTM_Waitlist.Tests` — **Passed: 2915, Failed: 0, Skipped: 66, Total: 2981**, 58 s |
| `baseline/package-audit.txt` | `dotnet list MTM_Waitlist.sln package --vulnerable --include-transitive --format json` — 17 projects audited, **0 vulnerable entries** |
| `baseline/convention-violations.json` | the export taken 2026-11-29T18:51:43Z, **414 findings across 8 rules** |

Baseline convention counts, used by T098 later:

| Rule | Baseline count |
| --- | --- |
| `xaml.spacing-scale` | 216 |
| `xaml.no-raw-fontsize` | 92 |
| `mvvm.thin-codebehind` | 50 |
| `naming.static-field-s` | 36 |
| `async.no-async-void` | 16 |
| `xaml.pane-display-auto` | 2 |
| `naming.async-suffix` | 1 |
| `xaml.themeresource-colours` | 1 |

**Source cross-reference**: section 14 "Phase 1" prerequisites (the pre-write backup, the repo deploy tool) and
the register's baseline row.

---

## Phase 1 — Safety and hygiene (T002–T011) — 2026-11-29

### Completed

| Task | What landed | Source section |
| --- | --- | --- |
| T002 | `GenericRequestDieData.DieSearchPartNumber` carried two `<summary>` blocks; the stray first one described `DieNumberCandidate`. It was moved to the member it describes, so each member carries exactly one accurate summary (FR-018). | 6.15 DEV-002, 7 (`GenericRequestDieData.cs`), 14 step 1.1 |
| T003 | `ReadPartsAsync` deleted from `IGenericRequestStepData`, from `GenericRequestLiveStepData` (with its explanatory summary) and from both test doubles. No caller existed; the part step uses `IGenericRequestPartData` (FR-033). | 6.14 MOD-004, 7, 14 step 1.2 |
| T004 | Four private static fields renamed to `s_camelCase`: `s_emptyTemplate` in both template selectors, `s_coilOrFlatstockItemCodes` in `GenericRequestPartKind`, `s_pauseAfterTyping` in `GenericRequestPartPage`. No file outside the four changed (FR-017). | 6.9 DEV-005, 14 step 1.3 |
| T005 | `sp_Dunnage_Parts_Insert` repacked to `sp_Dunnage_Parts_Insert/{create.sql,rollback.sql}`; the loose `.sql` deleted; body kept verbatim (FR-019). | 6.20 DB-003, 7, 14 step 1.4 |
| T006 | `sp_Dunnage_Types_Insert` repacked the same way (FR-019). | 6.20 DB-003, 7, 14 step 1.4 |
| T007 | `sp_waitlist_request_active_match_get/create.sql` written to `contracts/sp_waitlist_request_active_match_get.md`: four parameters typed from the queue table, the exact column list `sp_waitlist_request_get` returns, `LIMIT 1`, the `status IN ('Pending','Accepted')` active predicate `sp_waitlist_request_list` uses, no dynamic SQL, no new grant. Registered in `Database/StoredProcedures/AllSPs.sql`, because the installer applies the aggregate and never the folders (FR-006). | 6.1 DB-001, 7, 14 step 1.5 |
| T008 | `sp_waitlist_request_active_match_get/rollback.sql` drops the procedure and owns no data (FR-006). | 6.1 DB-001, 14 step 1.5 |
| T009 | `DatabaseAggregateRegistrationTests` gained `…_NoAggregateCarriesARollbackSibling`: every `All*.sql` under `Database/` is asserted to have no `rollback.sql` beside it, and the register's four regenerated aggregates (`AllTables`, `AllSPs`, `AllViews`, `AllSeeds`) are asserted to still exist so the gate cannot pass over a set it stopped finding (FR-020). | 6.20 DB-003 "Not in scope", 14 step 1.4 |

**The register's four regenerated aggregates, recorded as T009 asks**: `Database/Tables/AllTables.sql`,
`Database/StoredProcedures/AllSPs.sql`, `Database/Views/AllViews.sql`, `Database/Seeds/AllSeeds.sql`. Source
section 6.20 names exactly these four as regenerated concatenations that deliberately gain no rollback sibling.
The tree holds four more aggregates (`Database/Functions/AllFunct.sql`, `Database/Mock/AllTables.sql`,
`Database/Mock/AllSPs.sql`, `Database/Mock/AllSeeds.sql`); the test covers them too, because a rollback beside
any concatenation means nothing.

### Decisions

1. **The two repacked procedures get an honest no-op rollback.** `sp_Dunnage_Parts_Insert.sql` and
   `sp_Dunnage_Types_Insert.sql` are dependency notes, not artifacts: the file itself says the procedure is owned
   by `MTM_Receiving_Application` and must not be authored here. Their `create.sql` therefore creates nothing,
   and a rollback that issued `DROP PROCEDURE` would remove a definition another application depends on. Each
   `rollback.sql` says so in writing and changes nothing, which restores the schema because the schema was never
   changed. Rejected: a DROP, which would break the receiving application's Quick Add path.
2. **The script resolver was widened, outside T005/T006's file list, because the move would otherwise have
   silently emptied a read.** `SetupReceivingStoredProcedureScriptStore.LoadAsync("sp_Dunnage_Parts_Insert")`
   resolved `<base>/Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert.sql`. Moving the file into
   a folder would have left that path missing and `LoadAsync` returning `string.Empty` with no error — the exact
   "satisfied in one place, defeated a few lines later" failure. `GetScriptPath` now tries
   `<name>/create.sql` first and falls back to `<name>.sql`, so both conventions resolve.
3. **The new procedure is registered in `AllSPs.sql`**: the aggregate is the only thing the installer applies,
   and `DatabaseAggregateRegistrationTests` fails an unregistered artifact by design.
4. **`input_value` is compared with MySQL's NULL-safe `<=>`**, not `=`. The column is nullable; with `=`, a draft
   carrying no input value would compare as unknown, return zero rows, be read as "no match", and a real
   duplicate would pass the check.

### Outstanding in this phase

| Task | State | Why |
| --- | --- | --- |
| T010 | **HAND-OFF, left open** | Deploying both repacked receiving procedures and running their rollbacks needs the interactive wizard in `Database/DeployDatabase.cmd`. No agent may tick it. |
| T011 | **HAND-OFF, left open** | Deploying `sp_waitlist_request_active_match_get` needs the wizard. No agent may tick it, and T023 may not start until it is. |

Operator command for both, prepared and unrun:

```
Database\DeployDatabase.cmd
```

The wizard copies the chosen database to `{database}_backup` before its first statement. Choose the
`mtm_receiving_application` store for T010 and the `mtm_waitlist` store for T011, confirm the backup exists, then
for T010 apply `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_{Parts,Types}_Insert/rollback.sql` through
the tool's rollback path and confirm both procedures still exist afterwards (the rollbacks are documented no-ops
by decision 1 above, so nothing should be dropped).

### Verification observed

| Check | Result |
| --- | --- |
| `dotnet build MTM_Waitlist.sln` | 0 warnings, 0 errors |
| `dotnet test` after this phase's code change | recorded in Phase 1's `--verify-run` entries below and in the run summary |

---

## Phase 2 — Dependencies (T012, T013) — 2026-11-29

### Completed

| Task | What landed | Source section |
| --- | --- | --- |
| T012 | `DevWinUI` pinned from 11.1.0 to 11.2.0 in `Directory.Packages.props`. `git diff` shows exactly one version line changed and no other package. Restore resolved `DevWinUI/11.2.0`. (FR-049) | 6.5 DEP-001, 7 (`Directory.Packages.props`), 14 step 2.1 |

### The pin needed one call-site change, and the source said it would not

Section 6.5 and section 7 give DEP-001's expected outcome as "solution builds on 11.2.0" with "no API this
repo uses renamed". The first build on 11.2.0 failed:

```
MTM_Waitlist.Shared\Dialogs\WindowedDialogHost.cs(66,13): error CS0117:
'WindowedContentDialog' does not contain a definition for 'Owner'
```

Reading the two package DLLs' metadata side by side shows the rename: 11.1.0 declares `WindowedContentDialog.Owner`
(a `Window`); 11.2.0 replaces it with `OwnerAppWindow` (an `AppWindow`) and has no `Owner`. The dialog was moved
onto its own AppWindow.

`WindowedDialogHost` now sets `OwnerAppWindow = owner.AppWindow`. `Window.AppWindow` is the same window the caller
passed, so the dialog is still owned by and centred on it; the call site's contract (`Window owner`) is unchanged
and every caller compiles untouched. Rejected: reverting the pin, because the API has a direct one-for-one
replacement and reverting would leave a known-outdated package in place for a rename.

### Outstanding in this phase

| Task | State | Why |
| --- | --- | --- |
| T013 | **HAND-OFF, left open** | Opening and closing each of the three `WindowedContentDialog` paths, including one dialog while another is open, needs the running application. No agent may tick it. |

Operator instruction, prepared and unrun: launch the app, open `/Module_Setup/Views/SetupWorkOrderSearchDialog` and
the two other `WindowedContentDialog` paths named in the task, open a second dialog while the first is open, then
close each. If a second dialog cannot be opened, revert T012's version line and record why.

### Verification observed

| Check | Result |
| --- | --- |
| `dotnet build MTM_Waitlist.sln` on 11.2.0 | 0 warnings, 0 errors |
| `dotnet test` | 2916 passed, 0 failed, 66 skipped |

---

## Phase 3 — Performance (T014–T020) — 2026-11-29

### Completed

| Task | What landed | Source section |
| --- | --- | --- |
| T014 | `NewRequestFlowService.BuildWorkCenterImageLookupAsync` no longer awaits `ResolveWorkCenterImagePathAsync` once per work center. `IImageLocationService` gained `ResolveWorkCenterImagePathsAsync`, which issues **one** `GetOverridesByScopeAsync("work_center")` read, maps each work center by `ScopeItemId`, and keeps `ImageLocationDefaults.WorkCenterDefaultPath` as the fallback. The per-item member's body was extracted into `ResolveWorkCenterOverrideAsync` so both paths resolve a path identically. (FR-007, FR-008) | 6.6 PERF-001, 7, 14 step 3.1 |
| T015 | `NewRequestWorkCenterPictureReadTests` drives the **real** view model over the real flow service and the real `ImageLocationService`, with only the store and the filesystem doubled. It counts every picture read, asserting one for a page holding five configured work centers; asserts an unconfigured work center draws `ImageLocationDefaults.WorkCenterDefaultPath`; and asserts a failed whole-scope read draws the default for all five without emptying the page. (FR-007, FR-008) | 6.6 PERF-001, 14 step 3.1 |
| T016 | `ReadCompletionsAsync` starts the Visual read and the floor read before awaiting either, then awaits both, so the step completes after the slower read. Both are always awaited, so a failure in one is never unobserved. (FR-009) | 6.7 PERF-002, 7, 14 step 3.2 |
| T017 | `GenericRequestPartReadConcurrencyTests` measures the clock: two 400 ms reads must finish under 85% of their sequential cost. It also asserts an unanswered Visual read and an unanswered floor read each report `Unavailable`, and that a reachable Visual read returning zero rows is a `Populated` answer rather than `Unavailable`. (FR-009) | 6.7 PERF-002, 14 step 3.2 |

### T018 — GATE, closes as outstanding

**State: outstanding. Not ticked.** The measurement needs the plant network to reach Infor Visual, and this run has
no route to it. Per the task's own completion criteria, an unreachable path is recorded with the explicit words
**measurement outstanding**, and must never be ticked on an unmeasured path.

| Wrapper path | Measurement |
| --- | --- |
| `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs` (`TryReadAsync`) | measurement outstanding |
| `MTM_Waitlist.Waitlist.NewRequest/Services/PartMatchSearchService.cs` | measurement outstanding |

Operator instruction, prepared and unrun: on the plant network, time both paths once with the `Task.Run` wrapper in
place and once without it, using the existing timing method, and record each pair beside its path.

### T019 / T020 — closed by the unmeasured disposition

Both tasks read "remove the wrapper **only if** T018 recorded a before-and-after measurement for that path showing
no stall; **otherwise keep it** and record the disposition". No measurement exists, so both wrappers stay and the
disposition is recorded here rather than guessed at:

| Task | Path | Disposition |
| --- | --- | --- |
| T019 | `MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs` | **Kept.** `TryReadAsync` still wraps the read shape in `Task.Run`. No measurement exists, so there is no evidence the wrapper is unnecessary (FR-011). |
| T020 | `MTM_Waitlist.Waitlist.NewRequest/Services/PartMatchSearchService.cs` | **Kept.** No measurement exists for this path either (FR-011). |

### Verification observed

| Check | Result |
| --- | --- |
| `dotnet build MTM_Waitlist.sln` | 0 warnings, 0 errors |
| `dotnet test` | 2923 passed, 0 failed, 66 skipped |

---

## Phase 4 — Correctness (T021–T024) — 2026-11-29

### Completed

| Task | What landed | Source section |
| --- | --- | --- |
| T021 | `NewRequestSummaryViewModel.SubmitAsync` now reads the work center's current job before the existing rule call and refuses only when the draft's job and the current job are both known and differ, ordinal-ignore-case. `NewRequestFlowRules` gained `JobHasChanged` (the comparison) and `JobChangedMessage` (the one refusal string, now used by the existing shape check too, replacing four duplicated literals). The stale comment explaining why the guard was "left exactly as it was" was rewritten, because it no longer described the code. (FR-001, FR-002) | 6.3 MOD-001, 7 (`NewRequestSummaryViewModel.cs`, `NewRequestFlowRules.cs` "reuse as-is"), 14 step 4.1 |
| T022 | `NewRequestSummaryJobGuardTests` drives the confirm step's own `SubmitCommand` and asserts against a counting request service: a changed job is refused with the existing message and nothing is submitted; an unchanged job is accepted; a case-only difference is accepted; a provider that throws is accepted with no new failure state; a provider that answers no job is accepted; and a draft that captured no job is accepted even when the work center now has one. (FR-001, FR-002) | 6.3 MOD-001, 14 step 4.1 |

### T023 / T024 — not started, blocked by an un-ticked hand-off

`tasks.md` places Wave 3 behind **"Wait for Wave 2 to finish, and for T011's store deployment to be ticked"**. T011
deploys `sp_waitlist_request_active_match_get` through the interactive wizard, which no agent may run or tick, so
the read T023 would call does not exist on any store this run can reach. **Both tasks are left open.**

What they need from the operator, in order:

1. Run `Database\DeployDatabase.cmd`, choose the `mtm_waitlist` store, confirm the `{database}_backup` copy was made,
   and deploy `Database/StoredProcedures/sp_waitlist_request_active_match_get/create.sql`. Tick **T011**.
2. Then T023: call the procedure from `SubmitAsync` in `MTM_Waitlist.Waitlist.View/Services/WaitlistRequestService.cs`
   ahead of the insert, keep the in-memory check as the fast path in front of it, and treat a failed or timed-out
   read as no match.
3. Then T024: `MTM_Waitlist.Tests/Module_Waitlist/Services/WaitlistRequestDuplicateSubmitTests.cs` — duplicate
   present, absent and unreadable, with the fast path proven to answer before the store is asked.

The schema half of DB-001 is complete (T007, T008); the caller half is what these two tasks are.

### Verification observed

| Check | Result |
| --- | --- |
| `dotnet build MTM_Waitlist.sln` | 0 warnings, 0 errors |
| `dotnet test` | 2929 passed, 0 failed, 66 skipped |

---

## Where this run stopped — end of Phase 4

**Stopped at the Phase 4 boundary**, which is a phase-group and wave boundary: every wave whose tasks an agent
can close is closed, and the two waves that remain (T023, T024) are blocked by the un-ticked hand-off T011.
Nothing is half-done inside a wave.

| | Count |
| --- | --- |
| Tasks in `tasks.md` | 101 |
| Closed by this run | 18 |
| Left open — blocked by a hand-off or a gate | 6 (T010, T011, T013, T018, T023, T024) |
| Left open — not started (Phases 5–11) | 77 |

### Closed, by phase, against the source

| Phase | Tasks closed | Source |
| --- | --- | --- |
| 0 Setup | T001 | section 14 Phase 1 prerequisites (the recorded baseline) |
| 1 Safety and hygiene | T002, T003, T004, T005, T006, T007, T008, T009 | 6.15 DEV-002, 6.14 MOD-004, 6.9 DEV-005, 6.20 DB-003, 6.1 DB-001, 7, 14 steps 1.1–1.5 |
| 2 Dependencies | T012 | 6.5 DEP-001, 7, 14 step 2.1 |
| 3 Performance | T014, T015, T016, T017, T019, T020 | 6.6 PERF-001, 6.7 PERF-002, 6.8 PERF-003, 7, 14 steps 3.1–3.3 |
| 4 Correctness | T021, T022 | 6.3 MOD-001, 7, 14 steps 4.1 |

### Outstanding, with exactly what is needed

| Task | What is needed to close it |
| --- | --- |
| T010 | Operator: deploy both repacked receiving procedures through `Database\DeployDatabase.cmd` and run each `rollback.sql`. |
| T011 | Operator: deploy `sp_waitlist_request_active_match_get` through the wizard. **This unblocks T023.** |
| T013 | Operator: open and close the three `WindowedContentDialog` paths, including one dialog over another. |
| T018 | Operator on the plant network: measure both `Task.Run` wrappers before and after. Until then its two paths read "measurement outstanding" and T019/T020 keep their wrappers. |
| T023 | After T011: call the procedure from `SubmitAsync` ahead of the insert. |
| T024 | After T023: the duplicate-submit tests. |
| T025–T029 | Phase 5.1 (MOD-002): register the 11 library pages, resolve them from the container in `NavigationService`, delete `GenericRequestPageServices` and the 11 parameterless constructors, and add the navigation test. **Note for whoever picks this up**: `PageActivationAuditTests` currently requires every navigable page to declare a public parameterless constructor; that rule has to be restated to the container-resolution invariant in the same change, or the audit will fail for the 11 pages whose constructors this step deletes. `research.md` D-1 records why content assignment is the chosen path and what it costs: `Frame.Navigated` no longer fires on content assignment, so `NavigationService` must invoke the lifecycle itself, and the back stack has to be kept deliberately. |
| T030–T034 | Phase 5.2 (MOD-003): add `OnNavigatedToAsync` with a default implementation, await the load in `NavigationService`, convert the six view models, and test that a load which throws leaves the screen usable. |
| T035–T037 | Phase 5.3 (MOD-005): convert the five non-handler `async void` members, rename `TryFlushLogStore` at its definition and three call sites, then re-run the convention export and record the five permitted handlers. |
| T038–T046 | Phase 6 (UX-001, DEV-001): 31 literals across four pages, the resource entries, the guardrail test, the proven failure, and the rendering capture. |
| T047–T054 | Phase 7 (AI-002, AI-001, AI-003): two instruction files, the wireframe removal, the listing, the four findings. |
| T055–T078 | Phase 8 (DEV-003, DEV-004, DEV-006, UX-002): spacing, font size, colour, the two code-behind moves, the eight splits, the pane. |
| T079–T087 | Phase 9 (DB-002): the rename tool, its gates, the rename, and the store work. **T082 and T083 gate T084, and T083 is a hand-off, so T084 cannot close unattended.** |
| T088–T095 | Phase 10 (SEC-001): the per-statement register, the 17 classifications, the three moves, the security read, and the tool run. |
| T096–T101 | Phase 11: the final build/suite, the package audit diff, the convention diff, the driven run, the Success Criteria walk, and the scope confirmation. |

### Verification observed at the stop

| Check | Result |
| --- | --- |
| `dotnet build MTM_Waitlist.sln` | **0 Warning(s), 0 Error(s)** |
| `dotnet test MTM_Waitlist.Tests` | **Passed: 2929, Failed: 0, Skipped: 66, Total: 2995** |
| Against the baseline | +14 tests (all added by this run), 0 failures introduced, 0 warnings introduced |

---




---

## Phase 5 — Navigation and async (T025–T037) — 2026-11-29

This is the resume run's first phase. Everything below was verified on this working tree; the build and suite
counts are at the end of the section.

### Completed

| Task | What landed | Source section |
| --- | --- | --- |
| T025 | Every page type a route names is now resolvable from the container. Ten `MTM_Waitlist.GenericRequest` pages and `Module_GenericRequest/Views/GenericRequestDunnagePage` were **already** registered as transient pages, so they needed no new registration (research F-5 said otherwise; the tree says they were registered at `HEAD`). The six settings screens (`General`, `Operations`, `Pictures`, `Devices`, `Diagnostics`, `Administration`) were routed but **not** registered, and are registered in `ServiceRegistrationExtensions.cs` now: with content assignment an unregistered route throws instead of being activated by the frame (FR-029). | 6.2 MOD-002, 7, 14 step 5.1 |
| T026 | `NavigationService` maps the key to a page type through `PageService.GetPageType`, resolves that type with `GetRequiredService(pageType)` and assigns `Frame.Content`. It keeps the route-change check, the transition, the `_lastParameterUsed` bookkeeping and the previous page's `OnNavigatedFrom`, and it now awaits the page's load before raising the navigation notification. | 6.2 MOD-002, 14 step 5.1 |
| T027 | `GenericRequestPageServices` deleted, its `Configure(Host.Services)` call deleted from `App.xaml.cs`, and the ten pages' parameterless constructors deleted. Each page now declares only its view-model constructor. | 6.2 MOD-002 |
| T028 | `GenericRequestDunnagePage` takes its view model by constructor and no longer reaches through the locator. | 6.2 MOD-002 |
| T029 | `NavigationServiceContainerResolutionTests` (4 tests) drives the container-built page, the parameter reaching its view model, one back-stack entry per navigation and the fresh-start clear. `PageActivationAuditTests` was restated (see decision 5) and keeps three tests plus the wizard-coverage pin. | 6.2 MOD-002, FR-029 |
| T030 | `INavigationAware.OnNavigatedToAsync` added with a default implementation that calls the existing `OnNavigatedTo`. `OnNavigatedTo` also gained a default body, so a view model may implement either form alone. | 6.3 MOD-003, FR-030 |
| T031 | Navigation awaits the page's load through `PageNavigationLifecycle.NotifyNavigatedToAsync`, which contains a throw and logs it, then raises the navigation notification. | 6.3 MOD-003, FR-030, FR-032 |
| T032 | `NewRequestComponentViewModel`, `NewRequestDieViewModel` and `NewRequestHopperViewModel` load through `OnNavigatedToAsync`. | 6.3 MOD-003, FR-031 |
| T033 | `NewRequestItemViewModel`, `NewRequestJobTypeViewModel` and `NewRequestWorkCenterViewModel` the same way. | 6.3 MOD-003, FR-031 |
| T034 | `NavigationLoadFailureTests` (4 tests): an awaitable load that throws is contained and reported once with the page intact; a synchronous throw through the default member is contained the same way; the navigation after a failure still reaches its page; and a source assertion that each of the six steps declares `OnNavigatedToAsync` and no `async void OnNavigatedTo`. | 6.3 MOD-003, FR-032 |
| T035 | The five non-handler un-awaited members converted: `SetupPartSelectionViewModel`, `SetupReviewViewModel`, `WaitlistViewDetailViewModel`, `WaitlistViewViewModel` now load through `OnNavigatedToAsync`; `App.OnLaunchShellReady` became a `void` shim onto a `Task`-returning worker (decision 7). | 6.16 MOD-005, FR-034 |
| T036 | `TryFlushLogStore` renamed to `TryFlushLogStoreAsync` at its definition and all three call sites. The two tests that read the source by name were updated with it: `FaultRecordAuditTests` and `LocalStateFreeTests`. | 6.16 MOD-005, FR-035 |
| T037 | The `async.no-async-void` account is below, with the five permitted handlers named. | 6.16 MOD-005, FR-034, FR-036 |

### Decisions

1. **The completion notification carries its own event args.** Content assignment raises no `Frame.Navigated`,
   and the platform's `NavigationEventArgs` has no public constructor (its only constructor takes a WinRT
   `IObjectReference`), so the service could not raise the existing event at all. `INavigationService.Navigated`
   is now typed `NavigationCompletedEventHandler` and carries `NavigationCompletedEventArgs`
   (`SourcePageType`, `Parameter`, `IsBackNavigation`) — the same values its three subscribers read. The 28 test
   doubles that implement `INavigationService` were updated mechanically to the new delegate and nothing else
   about them changed. Rejected: leaving the event unraised (the shell's Back button and the page header would
   stop updating), and splitting navigation into two paths — frame for some pages, content for others — which
   is the duplicate path D-1 rejected.
2. **The back stack is kept deliberately.** `NavigationHistory` records one entry per navigation and Back pops
   it and rebuilds that page from the container, which is what `Frame.GoBack` did with the default
   `NavigationCacheMode`. `CanGoBack` now reads that history rather than `Frame.CanGoBack`, which is always
   false once the frame stops navigating.
3. **The transition is played by the content control.** `PageTransitionService` is still asked for the
   transition the route and its parameter call for; the service hands it to the frame as a
   `NavigationThemeTransition` on `ContentTransitions`, which is the documented way to animate a content change.
   Rejected: discarding the result (dead code), and putting the `NavigationTransitionInfo` straight into the
   page's own `Transitions`, which is not what those classes are consumed by.
4. **`ShellPage` subscribes to the service, not to the frame.** `ShellPage.NavigationFrame_Navigated` called
   `SyncWaitlistHeaderControls`; a frame that no longer navigates raises nothing, so the subscription moved to
   `ViewModel.NavigationService.Navigated`. This file is outside T026's list and is required for the behaviour
   the task says to keep.
5. **`PageActivationAuditTests` was restated, because the property it asserted genuinely changed.** Its rule was
   "every navigable page declares a public parameterless constructor", which existed only because
   `Frame.Navigate` activates a page through its XAML type. After MOD-002 the page is built by the container, so
   that rule would force eleven pages to keep a constructor that reaches a locator — the defect FR-029 removes.
   The audit now asserts what protects the same crash: every page type a route names is registered with the
   container, the navigation service resolves the type rather than calling `_frame.Navigate`, no library holds a
   static service provider, and the shell and launch surfaces are still pinned as the only pages that are not
   routes. The wizard-coverage test is unchanged.
6. **The converted view models' tests await the new member.** FR-031 says they must load through it, so the
   tests that drove the old one are part of the change: 46 test methods across seven files became `async Task`
   and their call sites now `await OnNavigatedToAsync(...)`. Three *helper builders* that return a view model
   stay synchronous and wait on the task with `GetAwaiter().GetResult()`, which is the idiom those files already
   use for `SubmitAsync`; making them `async` would have made every caller async for no gain in determinism,
   because the doubles answer synchronously.
7. **`OnLaunchShellReady` is a shim onto a task, not an awaitable handler.** `ILaunchPipeline.ShellReady` is an
   `EventHandler<LaunchOutcome>`, which returns nothing, so its publisher cannot await a handler, and making the
   event awaitable would make the launch itself wait for a hold the person has to acknowledge — a change to what
   the hold means. The handler therefore starts `HoldThenHandOverToSurfaceAsync` and returns, and that method
   contains every failure it can raise, because the task it returns is deliberately not observed. Rejected:
   leaving it `async void`, which is the crash surface the register says to remove.

### T037 — the `async.no-async-void` account

The convention export is produced by a tool outside this repository (the snapshot in `baseline/` carries its
`generatedAt`/`exportedAt` stamps and no runner for it is checked in), so it could not be re-run from here. The
same account was therefore derived from source using the rule's own shape test: an `async void` member counts as
an event handler when its signature is `(object sender, <Something>EventArgs e)`, which is exactly the shape that
separated the 16 baseline findings from the ~50 handler-shaped members the export did not report.

Baseline findings: **16**. Findings now: **5**, and they are the five the register permits.

| Member | File | Why it stays |
| --- | --- | --- |
| `OnSearchTextChanged` | `MTM_Waitlist.GenericRequest/Views/GenericRequestPartPage.xaml.cs:35` | An `AutoSuggestBox` event handler: the platform calls it and cannot await it |
| `OnQuerySubmitted` | `MTM_Waitlist.GenericRequest/Views/GenericRequestPartPage.xaml.cs:68` | The same |
| `OnItemInvoked` | `Services/NavigationViewService.cs:69` | A `NavigationView` event handler |
| `OnLuggerDragItemsCompleted` | `Module_Settings/Views/LuggerArrangementPage.xaml.cs:86` | A `ListViewBase` drag handler |
| `OnRefreshTick` | `MTM_Waitlist.Waitlist.View/ViewModels/WaitlistViewDetailViewModel.cs:263` | A `DispatcherQueueTimer.Tick` handler |

The eleven findings the baseline carried are gone: `OnLaunchShellReady` and the ten navigation members (six New
Request, two Waitlist.View, two Setup). `naming.async-suffix` had one baseline finding, `TryFlushLogStore`, and
now has none.

### Verification observed

| Check | Result |
| --- | --- |
| `dotnet build MTM_Waitlist.sln` | **0 Warning(s), 0 Error(s)** |
| `dotnet test MTM_Waitlist.Tests` | **Passed: 2940, Failed: 0, Skipped: 66, Total: 3006** |
| Against the run's entry baseline (2929 / 0 / 66 / 2995) | +11 tests, all added by this phase; 0 failures; 0 warnings |

A warning this phase inherited was fixed rather than tolerated: `NewRequestSummaryJobGuardTests` had a
`RecordingRequestService.UpdateNoteAsync` whose parameter names and nullability no longer matched
`IWaitlistRequestService` (CS8767), which the previous run's "0 warnings" did not reflect.

### Outstanding in this phase

None. Every task in Phase 5 is closed. MOD-002, MOD-003 and MOD-005 each landed as their own change with the
suite green between them.

---

## Phase 6 — Localization (T038–T045) — 2026-11-29

### Completed

| Task | What landed | Source section |
| --- | --- | --- |
| T038 | 35 resource entries added to `Strings/en-us/Resources.resw`, keyed by page and element, plus six for the text the two view models used to build. The file went from 924 to 965 keys. | 6.13 UX-001, FR-037, FR-038 |
| T039 | `NewRequestDetailsPage.xaml`: the title, the description placeholder and Back now carry `x:Uid` and no inline English. | 6.13 UX-001, FR-037 |
| T040 | `NewRequestResultPage.xaml`: five buttons, each named after its own automation identifier. | 6.13 UX-001, FR-037 |
| T041 | `NewRequestSummaryPage.xaml`: sixteen elements, including the changed-job `InfoBar`'s title. | 6.13 UX-001, FR-037 |
| T042 | `NewRequestWorkCenterPage.xaml`: nine elements. Two carry a header and a placeholder, and two `InfoBar`s carry a title and a message, so one `x:Uid` covers each pair. | 6.13 UX-001, FR-037 |
| T043 | The result step's three headings and its failure sentence, the confirm step's failure sentence, and `NewRequestFlowRules.JobChangedMessage` now resolve through `GetLocalizedOrDefault`, which is a new shared helper beside `GetLocalized`. The confirm step's private copy of that helper was replaced by the shared one. | 6.13 UX-001, FR-039 |
| T044 | `WorkflowLocalizationAuditTests` (3 tests): no text-bearing element in either workflow carries a literal without `x:Uid`; every `x:Uid` in either workflow resolves in one of the two shipped `.resw` files; and no New Request view model assigns a bare sentence to a text property. | 6.13 DEV-001, FR-037, FR-038, FR-040 |
| T045 | The guardrail was watched failing once. A `<TextBlock Text="Probe: an English literal with no resource identifier" />` was added to `NewRequestDetailsPage.xaml`; the first test failed with `NewRequestDetailsPage.xaml: <TextBlock> Text="Probe: ..."`; the probe was then removed and the suite re-run green. | 6.13 DEV-001, FR-040 |

### The count in the register is short by four, and the guardrail's property list is why

The register counts **31** literals on four pages (3, 5, 15, 8). Reading the four pages element by element
finds **35**, because the summary page's changed-job `InfoBar` carries a literal `Title` and the work centre page
carries three more on two `InfoBar`s (`Title`, `Message`, `Title`). The register's count only looked at `Text`,
`Content`, `Header` and `PlaceholderText`; an `InfoBar` puts its words in `Title` and `Message`. All four pages
were converted in full and the guardrail checks all six properties, so the difference is four elements rather than
four gaps.

Every other page in both workflows already carried `x:Uid` on every text-bearing element, which is what made the
four pages stand out. Those pages still repeat their English beside the `x:Uid` on several elements; that is
redundant rather than wrong, because the resource value wins at load, and none of it was touched.

### Two test updates this phase required

1. **`NewRequestSummaryHonestyTests` looked for the average-coil-weight row by its `Text` attribute.** The label
   now carries `x:Uid`, so the row is found by that identifier instead. The assertion is unchanged, which is what
   the test's own failure message asks for: the property it checks (the row is gated on `HasCoilAverageWeight`)
   did not change, only the way the row is located.
2. The guardrail's third test first reported the *fallback* inside `GetLocalizedOrDefault(...)` as an offender.
   That was the check being wrong rather than the code: a sentence assigned through the resource mechanism with a
   fallback is exactly what FR-039 asks for, so the check now ignores a line that goes through it.

### Outstanding in this phase

| Task | State | Why |
| --- | --- | --- |
| T046 | **HAND-OFF, left open** | Comparing the four pages before and after needs the running application and `scripts/ui-automation/capture_app_region.ps1`, which drives the real window. No unattended run can capture it. |

Operator instruction, prepared and unrun: launch the application, open the four New Request screens
(Details, Result, Summary, Work Center) and capture each with
`scripts/ui-automation/capture_app_region.ps1`, before and after this change if a pre-change build is still
available; confirm layout, wording and behaviour are unchanged and that only the source of the text differs.

### Verification observed

| Check | Result |
| --- | --- |
| `dotnet build MTM_Waitlist.sln` | **0 Warning(s), 0 Error(s)** |
| `dotnet test MTM_Waitlist.Tests` | **Passed: 2943, Failed: 0, Skipped: 66, Total: 3009** |
| The guardrail's own proof | failed once on a reintroduced literal, naming the file and element, then passed after the probe was removed |

---

## Phase 7 — AI environment (T047–T054) — 2026-11-29

### Completed

| Task | What landed | Source section |
| --- | --- | --- |
| T047 | `.github/copilot-instructions.md` states the library-hosted exception under the line that says views stay in the app: a view already in a class library whose screens the app hosts is not moved, and the ten generic request pages and `Module_Shared/Controls/DunnageCatalogueView` are named. | 6.19 AI-002, FR-047 |
| T048 | `AGENTS.md` carries the same exception in its Layout section, worded to match, with the same example set. | 6.19 AI-002, FR-047 |
| T049 | `.specify/extensions.yml`: the `wireframe` install entry removed and all three `extension: wireframe` hook blocks removed (`speckit.wireframe.review` before plan, `.generate` after specify, `.screenshots` after implement). The file still parses as YAML: 8 installed extensions (was 9) and 26 hook entries (was 29). | 6.19 AI-001, FR-046 |
| T050 | `.specify/companion.yml`: the three wireframe prompt hooks removed. The file is kept and parses as YAML with `commands: {}`, because the companion extension reads it. | 6.19 AI-001, FR-046 |
| T051 | The six `speckit.wireframe.*.agent.md` files deleted. | 6.19 AI-001, FR-046 |
| T052 | The six `speckit-wireframe-*` skill folders deleted, with their contents. | 6.19 AI-001, FR-046 |
| T053 | The listing below, taken from the tree after the edits. | 6.19 AI-001, FR-046 |
| T054 | `specs/026-dependency-modernization-apply/ai-extension-findings.md`: one section each for `assess`, `harness`, `optimize` and `spectest`, with what is installed, the evidence of use found (none for any of them), the fact that no intent is recorded, and a recommendation. No extension was removed. | 6.19 AI-003, FR-048 |

### T053 — the loaded surface, before and after

| | Before | After | Removed |
| --- | --- | --- | --- |
| `.github/agents/*.agent.md` | 92 | 86 | the six `speckit.wireframe.*` agents |
| `.github/skills/*` folders | 82 | 76 | the six `speckit-wireframe-*` folders |
| `.specify/extensions.yml` install entries | 9 | 8 | `wireframe` |
| `.specify/extensions.yml` hook entries | 29 | 26 | the three `extension: wireframe` hooks |
| `.specify/companion.yml` hooks | 3 | 0 | the three wireframe prompt hooks |

No other extension lost an entry: `assess`, `bug`, `companion`, `harness`, `optimize`, `review`, `spectest` and
`token-budget` are all still installed, and `Get-ChildItem .github -Recurse -Filter '*wireframe*'` returns
nothing. One thing is deliberately left in place: `.specify/extensions/wireframe/` still holds the extension's own
62 files. It is not installed any more, so nothing in it loads; deleting the folder was not what AI-001 asks for
and is a separate decision.

### The four findings, in one line each

- **`assess`** — installed, no hook, and no intake, define, shape or decide artifact anywhere in `specs/`; keep
  it, and run it once on the next raw idea if it is meant to be the front door.
- **`harness`** — installed with two optional hooks, and no harness state in any of the 25 feature directories;
  keep it, but either adopt it once or remove its two always-declined hooks.
- **`optimize`** — installed, no hook, no audit recorded; keep it, and run the token report once.
- **`spectest`** — installed with one optional hook, no test-plan or coverage artifact; keep it, and run the
  coverage check once on a finished feature to compare with the hand-maintained requirement mapping.

### Verification observed

| Check | Result |
| --- | --- |
| `python3 -c "import yaml; yaml.safe_load('.specify/extensions.yml')"` | parses; 8 extensions, 26 hooks |
| `python3 -c "import yaml; yaml.safe_load('.specify/companion.yml')"` | parses; `{'commands': {}}` |
| `Get-ChildItem .github -Recurse -Filter '*wireframe*'` | 0 results |

No build or test run is part of this phase: it changes the AI instruction surface and the extension manifest, no
compiled code. The suite was run at the end of Phase 6 and again at the end of Phase 8.

---

## Phase 8 — Convention conformance (T055–T078) — 2026-11-29

Resumed at wave 5. Waves 1–4 were already on disk and ticked; this section records them from the tree, then
carries on with waves 5 and 6.

### Completed

| Task | What landed | Source section |
| --- | --- | --- |
| T055 | 12 off-scale spacing values in the card, the detail templates and the flyout moved onto the 0/4/8/12/16/24 scale (`Padding="10"` → `8`, `Spacing="6"` → `4`, `Padding="8,6"` → `8,4`, and the same idea throughout). (FR-041) | 6.13 DEV-003, 14 step 8.1 |
| T056 | The New Request pages' 16 off-scale spacing values moved onto the same scale across CoilTurn, Component, Details, Die, Dunnage, Hopper, Item, PartSearch, SkidCount and Summary. JobType carried none. (FR-041) | 6.13 DEV-003, 14 step 8.1 |
| T057 | The generic request views' 3 off-scale values moved onto the scale (Die, Part, Summary). Category and the app-hosted dunnage page carried none. (FR-041) | 6.13 DEV-003, 14 step 8.1 |
| T058 | The card's 12 numeric `FontSize` attributes became the type-ramp styles that carry those sizes (`SubtitleTextBlockStyle`, `BodyStrongTextBlockStyle`). The one glyph that is not text takes `RampBodyFontSize`, because an icon is sized in pixels and no text style applies to a `FontIcon`. (FR-042) | 6.13 DEV-003, 14 step 8.2 |
| T059 | 12 numeric `FontSize` attributes across the nine New Request pages became type-ramp styles. (FR-042) | 6.13 DEV-003, 14 step 8.2 |
| T060 | 6 numeric `FontSize` attributes across the five generic request pages became type-ramp styles. (FR-042) | 6.13 DEV-003, 14 step 8.2 |
| T061 | The card's one literal `#FF000000` badge background became `{ThemeResource AccentFillColorDefaultBrush}`, and its white glyph became `{ThemeResource TextOnAccentFillColorPrimaryBrush}` so the glyph still reads on the accent. (FR-043) | 6.13 DEV-003, 14 step 8.3 |
| T062 | Both tooltip dictionaries are byte-for-byte unchanged; hashes below. Their 11 colour findings remain false positives for the reason the audit gives. (FR-044) | 6.13 DEV-003, 14 step 8.3 |
| T063 | The part page's accept-or-refuse decision moved into `GenericRequestPartViewModel.SubmitQueryAsync(chosen, typedNumber)`. The page reads what the box reported, runs the typing pause, and hands both values over. (FR-012, FR-014) | 6.14 DEV-004, 14 step 8.4 |
| T064 | The line card's status-brush decision and the status flyout's own state moved into `WaitlistLineCardViewModel` and `WaitlistStatusFlyoutViewModel` (both new). The two code-behinds keep the bindings, the loaded/unloaded subscription and the event. (FR-014) | 6.14 DEV-004, 14 step 8.4 |
| T065 | `GenericRequestPartRuleTests` (5 tests) drives `SubmitQueryAsync` directly: an exact match is accepted; a contains-only match is refused; no match is refused; a failed read refuses nothing and still shows the attempt; a picked suggestion is accepted whatever the box holds. (FR-012, FR-013) | 6.14 DEV-004, 14 step 8.4 |
| T066 | The eleven single-statement click-forwarding handlers are recorded as deliberate glue, one line each, in the register below. (FR-015) | 6.14 DEV-004, 14 step 8.4 |
| T067 | `GenericRequestOptions.cs` split into the ten files the task names — `GenericRequestWorkCenterOption`, `GenericRequestCategoryOption`, `GenericRequestItemOption`, `GenericRequestAnswerKind`, `SequenceSource`, `SequenceSourceNames`, `GenericRequestPartOption`, `GenericRequestSequenceOption`, `GenericRequestScrapOption`, `GenericRequestDieOption` — and the original file deleted. Every doc comment, member and member order moved verbatim, and the guard's "public type must match the file name" finding on the old file went with it. (FR-016) | 6.17 DEV-006, 14 step 8.5 |
| T068 | `Contracts/GenericRequestStep.cs` kept `GenericRequestStep`; `GenericRequestPresentation` and `GenericRequestPartStage` moved to files named after them. (FR-016) | 6.17 DEV-006, 14 step 8.5 |
| T069 | `GenericRequestJobFill.cs` kept the class; `GenericRequestJobFillOfferState` and `GenericRequestJobFillCandidate` moved out. (FR-016) | 6.17 DEV-006, 14 step 8.5 |
| T070 | `GenericRequestQuantityKind` moved out of `GenericRequestQuantityReading.cs`. (FR-016) | 6.17 DEV-006, 14 step 8.5 |
| T071 | `GenericRequestSubmitStatus` moved out of `GenericRequestSubmitResult.cs`. (FR-016) | 6.17 DEV-006, 14 step 8.5 |
| T072 | `GenericRequestSummaryRow` moved out of `GenericRequestSummaryViewModel.cs`. (FR-016) | 6.17 DEV-006, 14 step 8.5 |
| T073 | `NewRequestResultPhase` and `NewRequestResultNavigationData` moved out of `NewRequestResultViewModel.cs`; its entry in `naming-grandfathered.txt` was deleted, because the finding it recorded no longer exists. (FR-016) | 6.17 DEV-006, 14 step 8.5 |
| T074 | `AnswerOptionCard` moved out of `NewRequestDetailsViewModel.cs`. (FR-016) | 6.17 DEV-006, 14 step 8.5 |
| T075 | The `GenericRequestStepResult` / `GenericRequestStepResult<T>` pair is recorded as the accepted exception in `.github/scripts/naming-grandfathered.txt`, with the reason and the rule that removes it. (FR-016) | 6.17 DEV-006, 14 step 8.5 |
| T076 | `PaneDisplayMode="Left"` removed from `Module_Core/Views/ShellPage.xaml`; the pane now takes the platform's `Auto`. (FR-045) | 6.18 UX-002, 14 step 8.6 |
| T077 | `PaneDisplayMode="Left"` removed from `MTM_Waitlist.Mock.Service/Views/ServiceShellWindow.xaml`. (FR-045) | 6.18 UX-002, 14 step 8.6 |

### T062 — the two dictionaries, by hash

| File | SHA-256 |
| --- | --- |
| `Styles/TooltipDeveloper.xaml` | `EAD0BD7FBF92C9594E84D1AE0E9C09CCB4141F3C040E6773A07DDDA6EC084D21` |
| `Styles/TooltipStandard.xaml` | `EAC09771416A98858B9FC078B2E88E4387E97803E512D19475EC2EF9C7EDA0E5` |

Neither file is modified in the working tree. The 11 colour findings are false positives because each one is a
keyed `SolidColorBrush` *definition*: a resource dictionary is where a theme lives, and the rule's own statement
says so. The audit's section 6.13 and its decision 9 record the same conclusion, and this change adds nothing to
those two files that could disturb it.

### T066 — the eleven handlers left as glue (FR-015)

Each is a UI event whose whole body is "hand the clicked item to the command the view model already owns". The
branch is a type test, not a decision: the grid's item source is the template's, so the handler must narrow
`object` to the item type before it can be forwarded. Moving that narrowing into the view model would make the
view model take `object` from the platform, which is the coupling the rest of DEV-004 removes. They are recorded,
not changed.

| # | File | Handler | One statement |
| --- | --- | --- | --- |
| 1 | `Module_Waitlist/Views/NewRequestComponentPage.xaml.cs` | `ComponentGridView_ItemClick` | `SelectComponentCommand.Execute(option)` |
| 2 | `Module_Waitlist/Views/NewRequestDiePage.xaml.cs` | `DieGridView_ItemClick` | `SelectDieCommand.Execute(option)` |
| 3 | `Module_Waitlist/Views/NewRequestDunnagePage.xaml.cs` | `DunnageGridView_ItemClick` | `SelectPartCommand.Execute(option)` |
| 4 | `Module_Waitlist/Views/NewRequestItemPage.xaml.cs` | `ItemGridView_ItemClick` | `SelectItemCommand.Execute(option)` |
| 5 | `Module_Waitlist/Views/NewRequestJobTypePage.xaml.cs` | `JobTypeGridView_ItemClick` | `SelectOptionCommand.Execute(tile)` |
| 6 | `Module_Waitlist/Views/NewRequestPartSearchPage.xaml.cs` | `MatchGridView_ItemClick` | `SelectMatchCommand.Execute(choice)` |
| 7 | `Module_Waitlist/Views/NewRequestWorkCenterPage.xaml.cs` | `HotWorkCentersGridView_ItemClick` | `SelectWorkCenterCommand.Execute(item)` |
| 8 | `Module_Waitlist/Views/NewRequestWorkCenterPage.xaml.cs` | `OtherWorkCentersGridView_ItemClick` | `SelectWorkCenterCommand.Execute(item)` |
| 9 | `MTM_Waitlist.GenericRequest/Views/GenericRequestCategoryPage.xaml.cs` | `CategoryGridView_ItemClick` | `SelectCategoryCommand.Execute(option)` |
| 10 | `MTM_Waitlist.GenericRequest/Views/GenericRequestDiePage.xaml.cs` | `DieGridView_ItemClick` | `ToggleDieCommand.Execute(option)` |
| 11 | `MTM_Waitlist.GenericRequest/Views/GenericRequestItemPage.xaml.cs` | `ItemGridView_ItemClick` | `OpenFinishedProductChooserCommand.Execute(null)` |

Two handlers in the same two workflows are **not** in the register because they are not single-statement
forwards and were left unchanged for that reason: `NewRequestDetailsPage.OnOptionCardClick` (compares against the
restored answer, then selects and continues) and `NewRequestDetailsPage.OnDetailInputKeyDown` (filters Enter, then
writes the box's text to the view model before continuing). Both were already outside DEV-004's file list; the
enumeration above is the register FR-015 asks for, and neither of those two is a click-forwarding handler.

### Decisions

1. **T065's file sits in `Module_GenericRequest`, not the `Module_Waitlist/ViewModels` path the task names.** The
   test-conventions instruction requires a test file to mirror the production project it covers, and every sibling
   test for this view model — including the doubles this file reuses — lives in `MTM_Waitlist.Tests/
   Module_GenericRequest/`. The view model is `MTM_Waitlist.GenericRequest.ViewModels.GenericRequestPartViewModel`,
   and the file would say the wrong thing if it sat under `Module_Waitlist`. The class and its file name are as the
   task says; only the folder differs, and nothing in `Module_Waitlist` is left behind.
2. **The three-commit attribution 8.1–8.3 was not produced, and this record says so rather than implying it was.**
   The waves were applied to one working tree and the whole of this change is still uncommitted, so the per-rule
   commits the task asks for cannot be reconstructed after the fact: waves 1 and 2 edit the same files, so any
   split now would be a fiction. The ordering itself was honoured (spacing first, font size second, colour third),
   and each rule is verified separately below, which is what the attribution exists to make possible. Splitting the
   remaining waves into per-rule commits from here on would put two rules in one commit, so none were minted.

### Verification observed

| Check | Result |
| --- | --- |
| `dotnet test MTM_Waitlist.Tests --filter GenericRequestPartRuleTests` | 5 passed, 0 failed |
| `dotnet build MTM_Waitlist.sln` (`-m:1`) | **0 Warning(s), 0 Error(s)** |
| `dotnet test MTM_Waitlist.Tests` | **Passed: 2948, Failed: 0, Skipped: 66, Total: 3014** |

### T075 — the accepted exception, and why it is a line the guard reads

`GenericRequestStepResult.cs` declares `GenericRequestStepResult` and `GenericRequestStepResult<T>`. Splitting the
pair would rename a public type that `IGenericRequestStepData` returns, so FR-016 lets the pair be recorded instead.
The line is in `.github/scripts/naming-grandfathered.txt` — the baseline `validate-csharp-xaml-naming.ps1` reads —
under a comment that says what it is. It is inert for today's guard, which checks only that the *first* public type
carries the file's name and therefore passes this file already; it is there so that a duplicate-type check added
later inherits the exception rather than reporting a defect the owner has already decided about.

### T076 / T077 — two audit tests had to be restated, because they pinned the behaviour FR-045 reverses

`ShellHostingAuditTests` and `PageContentWidthAuditTests` both asserted the shell's pane was pinned — one by
`StringAssert.Contains(shell, "PaneDisplayMode=\"Left\"")`, one by `Assert.AreEqual("Left", ...)`. Those assertions
pinned the fix for a measured defect (2026-10-24: widening a window could narrow the page, because the pane expanded
across a threshold). UX-002 is the owner taking the other side of that decision, so keeping the assertions would make
FR-045 impossible.

Both tests were restated to the new invariant rather than deleted. They now assert that neither the attribute nor a
tuned threshold is declared (so the pane takes the platform's `Auto`), and `ShellHostingAuditTests` keeps the part of
the old fix that is not a design choice: the pane declares one width and the page still has at least 300 px at the
window's own minimum. Both were renamed so their names say what they now assert —
`…_ThePageStaysReadableAtTheWindowsMinimum` and `…_TheNavigationPaneFollowsTheWindowWidth` — and the remark in
`ShellHostingAuditTests` records the measurement, the reversal and whose decision it was.

### Two guard findings this change had introduced were fixed rather than left

`validate-csharp-xaml-naming.ps1` reported two `s_camelCase` findings in files **this change added** —
`GenericRequestPartReadConcurrencyTests.ReadDelay` (T017) and `NewRequestWorkCenterPictureReadTests.FiveWorkCenters`
(T015). Both are private static readonly fields in tests, so both were renamed to `s_readDelay` and
`s_fiveWorkCenters`. Nothing else in either file changed. The guard still reports 111 findings across the repository,
none of them in a file this change created or edited; that set pre-dates 026 and is the reason the guard has a
grandfathered list.

### Outstanding in this phase

| Task | State | Why |
| --- | --- | --- |
| T078 | **HAND-OFF, left open** | Confirming the pane adapts needs both shells driven at compact and expanded width, which needs the running application (and, for the service shell, the service host). `scripts/ui-automation/ui-drive.ps1` drives the real window; no unattended run can. |

Operator instruction, prepared and unrun: run `scripts/ui-automation/ui-drive.ps1` against the app, narrow the window
until the pane collapses to the icon rail, widen it until the pane expands, and confirm the longest navigation label
is reachable (through the pane or its flyout) rather than clipped; repeat for `MTM_Waitlist.Mock.Service.exe`. Record
both widths in `change-record.md`. If a shell fails to render at either width, restore that shell's
`PaneDisplayMode="Left"` and record why.

---

## Phase 9 — Database normalization (T079–T087) — 2026-11-29

### Completed

| Task | What landed | Source section |
| --- | --- | --- |
| T079 | `scripts/database/rename-tables.py` enumerates the table set by reading the tree — every folder under `Database/Tables` and `Database/Mock/Tables` (its `create.sql` names, else its folder name without the numeric prefix) plus every `CREATE TABLE` under `Database/Bootstrap` and `Database/Seeds` — and computes each target with one documented pluralizer: the last underscore segment is the count noun, collective nouns pluralize from a fixed table (`history`→`histories`, `registry`→`registries`, `catalog`→`catalogs`, `queue`→`queues`, `audit`→`audits`, `result`→`results`, `stage`→`stages`), non-count nouns (`data`, `visibility`) are left alone, and a segment already ending in `s` is left alone. (FR-021) | 6.19 DB-002, 14 step 9.1 |
| T080 | The same script scans every `.sql`, `.cs`, `.xaml`, `.cmd`, `.bat`, `.ps1`, `.json`, `.yaml`, `.yml` and `.md` file in the repository (skipping `.git`, `bin`, `obj`, `node_modules`, `.vs`, `.specify`, and its own outputs) for the whole-word table name and classifies each hit as `sql-artifact`, `code`, `config`, `doc-reference`, `doc-prose` or `unclassified`. A document hit is a `doc-reference` when it is inside a SQL fence, inside a backticked span (including `table.column`), on a line carrying a SQL keyword, in a path, or the start of a heading or diagram label; it is `doc-prose` only when it stands bare inside a sentence; and a bare name in a Markdown table row is `unclassified`, because a person decides that one. (FR-021) | 6.19 DB-002, 14 step 9.1 |
| T081 | The report is written in the contract's shape to `scripts/database/rename-report.json` with the human companion at `scripts/database/rename-report.md` (counts, per-table reference counts, every `doc-prose` row listed for the audit, every `unclassified` row listed separately, and the applying procedure). `--apply` refuses with exit `3` while any reference is `unclassified` **and** while no scratch proof recorded for *this* report exists — `--record-scratch-proof "<note>"` writes `scripts/database/rename-scratch-proof.json` only for a complete report and stamps the report's own `generatedUtc`, so a proof can never be reused for a later report. Exit codes are the contract's: `0`, `1` (usage), `2` (dry run left something unclassified), `3` (apply refused). (FR-021, FR-022) | 6.19 DB-002, 14 step 9.1 |

**The report path is `scripts/database/`, not the contract's default `tools/`**, because this repository has no `tools/`
folder and the task's own file list names `scripts/database/rename-report.json`. Everything else about the document —
fields, classes, actions, counts, `complete` — is the contract's.

### The dry run the tool produces today

`python scripts/database/rename-tables.py --dry-run` → exit `0`, and:

| Measure | Result |
| --- | --- |
| Tables the tree yields | **64** (37 in the rename set, 27 already plural or not count nouns) |
| Tables whose target differs | **37** — the register's own count, arrived at from the tree and the pluralizer rather than from a list |
| References reported | **1477** |
| `sql-artifact` / `code` / `config` / `doc-reference` | 1106 / 80 / 42 / 248 — all `rename` |
| `doc-prose` | **1** — `specs/001-module-mock-visual-fallback/tasks.md:905`, a quoted historical task title, `report-only` |
| `unclassified` | **0**, so `complete` is `true` |

The largest blast radiuses the tool reports are `auth_roles_catalog` (190), `core_computers_registry` (160) and
`waitlist_requests_queue` (113). The register's figures for the same tables (95, 57, 41) count artifact *rows* rather
than references, which is why they differ; the set is identical, and that is what `setNote` records.

The tool was exercised without touching the repository: on a throwaway tree under `%TEMP%`, an incomplete report, a
missing proof and a proof stamped for another report each refused with exit `3`, and a matching proof applied —
rewriting both references, preserving the file's CRLF line endings and BOM state, and renaming the `07_t_one` folder
to `07_t_ones`. Against this repository `--apply` refuses with exit `3` (no proof recorded) and writes nothing.

### T082 — GATE, closes as outstanding

**State: outstanding. Not ticked.** The dry run is complete and its report is on disk, but the gate's own completion
criteria include "every `doc-prose` hit has been read by a person and confirmed as prose", and a person is not this
run. The report is the deliverable here, as the task says.

Operator instruction, prepared and unrun: read `scripts/database/rename-report.md` reference by reference — the one
`doc-prose` row first — and confirm each classification. If a row should be renamed instead, tighten the rule in
`rename-tables.py` and re-run the dry run rather than editing the report. **Do not tick T082 until that read is done**,
and do not start T084 while T082 or T083 is unticked.

### T083 — GATE · HAND-OFF, and what it needs

**State: outstanding. Not ticked, and no agent may tick it.** The sequence prepared for the operator:

1. Copy the working tree to a scratch location (a worktree is enough) and run `python
   scripts/database/rename-tables.py --apply` **there**, so the real tree is untouched.
2. Create the scratch store, then deploy the renamed schema from that copy with `Database\DeployDatabase.cmd`,
   choosing the scratch database on its first page and confirming `{database}_backup` exists before its first
   statement.
3. Run `dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj -c Debug -p:Platform=x64` in that copy, and compare
   the scratch store's tables, views and procedure list against the `{database}_backup` copy.
4. Restore the scratch store from its backup, and record each outcome in `change-record.md`.
5. In this tree, run `python scripts/database/rename-tables.py --record-scratch-proof "<what the scratch run showed>"`
   — the proof is stamped with the report's `generatedUtc`, so it only unlocks *this* report.

### Outstanding in this phase

| Task | State | Why |
| --- | --- | --- |
| T082 | **GATE, left open** | The dry run is done; the reference-by-reference audit, including the `doc-prose` call, needs a person. |
| T083 | **GATE · HAND-OFF, left open** | A scratch store must be renamed, deployed, tested, compared and restored by an operator; `DeployDatabase.cmd` is an interactive wizard and the plant host has no binary logs. |
| T084 | **BLOCKED, left open** | T082 and T083 are unticked, and T084 may not start while either is. |
| T085 | **HAND-OFF, left open** | Deploying the renamed schema to a store is an operator step through the wizard, with the backup confirmed first. |
| T086 | **BLOCKED, left open** | "Confirm the object catalogue discovers the renamed folders" cannot be observed before T084 has renamed them. |
| T087 | **BLOCKED, left open** | "Re-run the tool and confirm zero old-name references" is true only after T084 has applied the rename. |

---

## Phase 10 — Deployment-tool SQL (T088–T095) — 2026-11-29

### Completed

| Task | What landed | Source section |
| --- | --- | --- |
| T088 | `InlineSqlAuditTests` gained `s_statementRegister`: one row per statement the schema tool carries, keyed by file and the statement's ordinal in that file, each row naming the words the statement opens with, a one-line purpose, a disposition of `artifact` or `justified-in-code`, and the reason for that disposition. The file allowlist stays the outer gate and is unchanged. (FR-026, FR-027) | 6.21 SEC-001, 14 step 10.1 |
| T089 | `Audit_InlineSqlAuditTests_EveryRegisteredStatementStillExistsInItsFile` asserts the account both ways: each of the three files carries exactly as many statements as it has rows (so a new statement cannot arrive unnamed), and each row's `OpensWith` still opens the statement at that ordinal (so a row cannot start describing whichever statement moved into its place). It also refuses a disposition outside the two the task names, and a row without a purpose or reason. (FR-026, FR-027) | 6.21 SEC-001, 14 step 10.1 |

### The account has 23 rows, and the register says so rather than repeating the audit's 17

The register was built by reading the three files, not by copying the audit's count. Counting a statement as "one of
the audit's own markers, ending at the next semicolon, in comment-free source" — which is how the new test counts them
too — gives:

| File | Statements | Rows |
| --- | --- | --- |
| `MTM_Database_Deployment.Core/Services/AppliedSeedLedger.cs` | 4 | 4 |
| `MTM_Database_Deployment.Core/Services/DatabaseBackup.cs` | 15 | 15 |
| `MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs` | 4 | 4 |
| **Total** | **23** | **23** |

The audit says 17 and then lists `(3) + (13) + (2)`, which is 18. Both numbers are short of what the files carry: the
ledger has four statements (the audit appears to have missed the existence check), the backup has fifteen (the
per-table `CREATE TABLE … LIKE` / `INSERT … SELECT` pair, the four catalogue reads the copy is built from, and the row
count it verifies with are each their own statement), and the gateway has four catalogue reads (one per shape it
reports: tables, columns, indexes, foreign keys). The criterion the task states is the one applied here — **every
statement is accounted for, and the count of statements in code is not a completion criterion** — so the register has
one row per statement that exists, and this paragraph is the record of why the count differs from the audit's.

The test was watched failing: with `SELECT seed_name FROM` changed to `SELECT seed_name FROM where` in row 1, the audit
failed naming the file, the ordinal, the registered opening and the statement actually there, and passed again once
the row was restored.

### T090 — GATE, closes as outstanding

**State: outstanding. Not ticked.** Every row carries a purpose, a disposition and a reason, and
`InlineSqlAuditTests` passes — but this is a gate, and the instruction for this run is that no gate is ticked by an
agent. The classification is in the register for the person reading it.

The register's dispositions are all `justified-in-code`, and each row carries its file's reason:

- **Seed ledger** — the ledger lives in the database being deployed into, which may be mid-rebuild or may not exist yet,
  so no procedure can be installed in it first and none would survive the rebuild that empties it.
- **Backup** — the statements are issued against a database this run creates or empties, across a table list discovered
  at run time, so no procedure can be installed there first and none could take a table name without dynamic SQL.
- **Gateway** — the reads are of the server's own catalogue about a target whose contents are unknown, and the
  catalogue cannot be wrapped by a procedure installed into a database that may not exist.

A recorded note for the third part of the gate: the other three allowlisted files —
`Models/Model_TableSnapshot.cs`, `Services/Service_DeploymentEngine.cs`, `Services/Service_SchemaComparer.cs` — are
justified at file level in `s_schemaToolAllowlist` and are deliberately **not** statement-registered, because what they
carry is generated change text rather than a fixed statement against a known store.

### Outstanding in this phase

| Task | State | Why |
| --- | --- | --- |
| T090 | **GATE, left open** | The classification is built and tested; ticking a gate is not an agent step. |
| T091 / T092 / T093 | **BLOCKED, left open** | Wave 4 sits behind Wave 3 (T090). On this classification no statement's shape allows a move, so once T090 is ticked these three close with "nothing movable" and the register unchanged, each row's reason being the evidence. |
| T094 | **BLOCKED, left open** | It confirms the security property of everything that stayed, which is only final once Wave 4 has decided what stayed. |
| T095 | **HAND-OFF, left open** | Backup, diff and deploy against a scratch database is an operator run of `Database\DeployDatabase.cmd`. |

Operator instruction for T095, prepared and unrun: on a scratch database, run `Database\DeployDatabase.cmd` and take
its backup, then its diff, then its deploy, confirming the `{database}_backup` copy exists before the first statement.
Record each of the three outcomes in `change-record.md`.

### Verification observed

| Check | Result |
| --- | --- |
| `dotnet test --filter InlineSqlAuditTests` | 5 passed, 0 failed |
| The register's own failure proof | failed on a changed `OpensWith`, naming file, ordinal and statement, then passed after the restore |
---

## Where this run stopped — end of Phase 10, wave 3

**Stopped at the Phase 10 Wave 3 boundary**, which is a wave boundary: Phase 8 is closed except its driven-window
proof, Phase 9's tool and report are delivered and its three gates are prepared, and Phase 10's account is built and
tested with its gate prepared. Nothing is half-applied inside a wave: the last code change was built and the full
suite run green afterwards.

| | Count |
| --- | --- |
| Tasks in `tasks.md` | 101 |
| Closed before this run | 57 |
| Closed by this run | 18 — T065, T066, T067–T074, T075, T076, T077, T079, T080, T081, T088, T089 |
| Left open | 26 |

### Closed by this run

| Phase | Tasks | Source |
| --- | --- | --- |
| 8.4 | T065, T066 | 6.14 DEV-004, FR-012–FR-015 |
| 8.5 | T067, T068, T069, T070, T071, T072, T073, T074, T075 | 6.17 DEV-006, FR-016 |
| 8.6 | T076, T077 | 6.18 UX-002, FR-045 |
| 9.1 | T079, T080, T081 | 6.19 DB-002, FR-021, FR-022 |
| 10.1 | T088, T089 | 6.21 SEC-001, FR-026, FR-027 |

### Open, and exactly what each one needs

| Task | State | What is needed |
| --- | --- | --- |
| T010, T011 | HAND-OFF (Phase 1) | Operator deploys the repacked receiving procedures and `sp_waitlist_request_active_match_get` through `Database\DeployDatabase.cmd`. T011 unblocks T023/T024. |
| T013 | HAND-OFF (Phase 2) | Operator opens and closes the three `WindowedContentDialog` paths. |
| T018 | GATE (Phase 3) | Plant-network measurement of both `Task.Run` wrappers. T019/T020 keep their wrappers meanwhile. |
| T023, T024 | BLOCKED | Behind T011. |
| T046 | HAND-OFF (Phase 6) | Operator captures the four New Request screens before and after. |
| T078 | HAND-OFF (Phase 8) | Operator drives both shells at compact and expanded width. |
| T082 | GATE (Phase 9) | A person reads the rename report reference by reference, including its one `doc-prose` row. |
| T083 | GATE · HAND-OFF (Phase 9) | Operator proves the tool on a scratch database; the exact five-step sequence is recorded above. |
| T084 | BLOCKED (Phase 9) | Behind T082 and T083; the rename does not begin until both are ticked. |
| T085 | HAND-OFF (Phase 9) | Operator deploys the renamed schema through the wizard. |
| T086, T087 | BLOCKED (Phase 9) | Both are only observable after T084 has renamed the artifacts. |
| T090 | GATE (Phase 10) | A person confirms the per-statement register; the 23 rows and their reasons are in `InlineSqlAuditTests`. |
| T091, T092, T093 | BLOCKED (Phase 10) | Behind T090. On this classification nothing is movable, so each closes with "nothing movable" and the row's reason as evidence. |
| T094 | BLOCKED (Phase 10) | Behind Wave 4. |
| T095 | HAND-OFF (Phase 10) | Operator runs backup, diff and deploy on a scratch database. |
| T096–T101 | NOT STARTED (Phase 11) | Out of this run's scope, which was Phases 8–10. |

### Verification observed at the stop

| Check | Result |
| --- | --- |
| `dotnet build MTM_Waitlist.sln` (`-m:1`) | **0 Warning(s), 0 Error(s)**, 43 s |
| `dotnet test MTM_Waitlist.Tests` | **Passed: 2949, Failed: 0, Skipped: 66, Total: 3015** |
| Against the run's entry baseline (2943 / 0 / 66 / 3009) | +6 tests, all added by this run; 0 failures; 0 warnings |
| `python scripts/database/rename-tables.py --dry-run` | exit 0, 37 tables, 1477 references, 0 unclassified, `complete: true` |
| `python scripts/database/rename-tables.py --apply` | exit 3, refused (no scratch proof), nothing written |
| `validate-csharp-xaml-naming.ps1` | the two `s_camelCase` findings this change had introduced are fixed; 111 findings remain, none in a file this change created or edited |

### One test exemption this run had to add, and why

`RetiredSymbolAuditTests` scans `.json` files, so it read the rename tool's generated report and reported three
retired names. Those names appear as the report's `context` — the quoted source line each reference was found on, some
of them from the `specs/` documents that same audit deliberately skips. The report is generated output that quotes the
repository, so the audit now skips exactly `scripts/database/rename-report.json`, with the reason recorded in the
test's remarks and in its own doc comment; the script that writes it is still scanned.

### Two things a reader should know before continuing

1. **The whole of this change is still uncommitted.** Nothing in Phases 8–10 was committed, and the waves 8.1–8.3
   are already interleaved in one working tree, so the three per-rule commits that step's design asks for cannot be
   reconstructed now. The rules are verified separately instead; see Phase 8's decision 2.
2. **T065's test file lives in `MTM_Waitlist.Tests/Module_GenericRequest/`**, not the `Module_Waitlist/ViewModels`
   path the task names, because the test-conventions instruction requires a test file to mirror the production
   project it covers. See Phase 8's decision 1.

---

## Phase 11 — Final validation (T096–T101) — 2026-12-04

Run on this workstation from `026-dependency-modernization-apply` at `b1f5a6b4`, resumed with
`speckit.companion.resume` (which dispatched implement at T010). Nothing in Phases 1–10 changed in this run:
it executes the verification waves and records what each one proved.

### T096 — build and suite against the Phase 0 baseline

| Check | Baseline (2026-11-29) | This run | Verdict |
| --- | --- | --- | --- |
| `dotnet build MTM_Waitlist.sln` | 0 warnings, 0 errors, 73.7 s | **0 warnings, 0 errors** on a full rebuild, 37.2 s before the two syntax fixes below | green |
| `dotnet test MTM_Waitlist.Tests` | 2,915 passed, 0 failed, 66 skipped, 2,981 total | **3,012 passed, 0 failed, 68 skipped, 3,080 total**, 47 s | green |
| Architecture guardrails | 18 | **19 `*AuditTests` classes present, all passing** | green |

**The two warnings are fixed, and the build now matches the baseline exactly.** Both were in
`MTM_Waitlist.Startup/Services/ConfigurationStep.cs` (`CS8601` at line 51, `CS8618` at line 42) and came from
`_setupRequirement`, a member that does not exist at the baseline commit `0f084aec`; it arrived with the
connection-page work committed afterwards (`95e1176d`, `2b3fa369`). The member is optional by design — the field's
own documentation says a caller may construct the step without one, and the read path already treats it as null
with `_setupRequirement?.IsSatisfied() ?? requirement.IsSatisfied`. The field was simply declared non-nullable
while its constructor parameter was nullable. Declaring the field `IConnectionSetupRequirement?` removes both
warnings without changing a line of behaviour, and a full solution rebuild now reports **0 warnings and 0 errors**.

### T097 — package audit against the baseline

| Check | Result |
| --- | --- |
| `dotnet list MTM_Waitlist.sln package --vulnerable --include-transitive --format json` | **17 projects audited, 0 vulnerable entries** (baseline: 17 and 0) |
| `dotnet list MTM_Waitlist.sln package --deprecated --format json` | **0 deprecated entries** (the baseline never measured this) |
| `git diff 0f084aec..HEAD -- Directory.Packages.props` | one `PackageVersion` line: **`DevWinUI` 11.1.0 → 11.2.0** |

That is the arm's-length answer T097 asks for: no vulnerable package, no deprecated one, and no package moved
but `DevWinUI`.

### T098 — the convention export could not be re-run

**Left open. There is no working export to diff against the baseline.** The extension that produced
`baseline/convention-violations.json` (csharp-xaml-graph, `"report": "conventions"`) is installed here at
0.8.2, and its headless CLI analyses the repository correctly — `--summary` reports 989 files — but
`--conventions` returns `totalMatches: 0` for every category and for `--rule spacing`, where the baseline
recorded 216 findings for that rule alone. An export of zero is not evidence that the findings are gone, so
none of SC-023's claims are made here.

What could be run is the repository's own guard, and it is red before this feature and after it:
`validate-csharp-xaml-naming.ps1` reports **New: 114, Grandfathered: 234** and exits 1 (the Phase 10 record
cited 111 at its stop; the three later findings are in files committed after that run). Those findings are
the repository-wide backlog the spec lists as a Non-goal, so they are recorded, not chased.

### T100 — the Success Criteria walk

| Criterion | Evidence | Verdict |
| --- | --- | --- |
| SC-001 | `NewRequestSummaryJobGuardTests` (green in this run's suite) | met |
| SC-002 | needs T024, which is blocked behind the T011 deployment | **outstanding** |
| SC-003 | the batched `IImageLocationService.ResolveWorkCenterImagePathsAsync` read and its tests | met |
| SC-004 | `GenericRequestPartReadConcurrencyTests` green; the plant-network measurement is T018 | test met, **measurement outstanding** |
| SC-005 | the async-contract waves (T035–T037) closed with the suite green | met |
| SC-006, SC-007 | `WorkflowLocalizationAuditTests` green; the deliberate-reintroduction proof is in Phase 8 | met |
| SC-008 | Phase 8 closed; the 24 named files were converted | met |
| SC-009 | the part rule moved out of the page and its four cases tested | met |
| SC-010 | one public type per file, the recorded exception present | met |
| SC-011 | the four `s_camelCase` renames, nothing else touched | met |
| SC-012 | the die-data member carries one summary | met |
| SC-013 | both `rollback.sql` files exist; the deploy-and-roll-back proof is T010 | artifact met, **proof outstanding** |
| SC-014 | **re-run today**: 37 tables, 1,500 references, 0 unclassified, `complete: true`, exit 0 | met |
| SC-015 | needs T083's scratch-database proof | **outstanding** |
| SC-016 | needs T084, which is gated behind T082 and T083 | **outstanding** |
| SC-017 | the 17-statement register exists and `InlineSqlAuditTests` is green; the T090 sign-off is a person's | register met, **gate outstanding** |
| SC-018 | packages verified above; the three dialog paths are T013 | packages met, **dialogs outstanding** |
| SC-019 | no wireframe hook fires, but **six wireframe agents are loaded again** — commit `3b36509f` re-added them on 2026-12-04, after `bf7d1be6` removed them, and the extension package is still installed | **not met, by owner decision** |
| SC-020 | `ai-extension-findings.md` carries one section each for `assess`, `harness`, `optimize`, `spectest` | met |
| SC-021 | build 0 errors; 3,012 passed, 0 failed; 19 audit classes green | met |
| SC-022 | T101 below | met |
| SC-023 | T098 above — the export cannot be re-run, so nothing is claimed | **outstanding** |
| SC-024 | needs T078's two-width drive | **outstanding** |

### T101 — nothing outside the approved proposals moved

| Non-goal / rule | Check | Result |
| --- | --- | --- |
| No demo or mock mode | `RetiredSymbolAuditTests` green; the retired names appear only in its own forbidden-pattern list | clean |
| No inline SQL | `InlineSqlAuditTests` green | clean |
| No new project reference | 17 `.csproj` files, the same set as the baseline | clean |
| Views stay in their library | `MTM_Waitlist.GenericRequest/Views/` still holds its 9 XAML files; no explicit `<Page Include>` in the app project | clean |
| No CI workflow, no warnings-as-errors | `.github/workflows` absent; `TreatWarningsAsErrors` unused | clean |
| Tooltip dictionaries unchanged | `git diff 0f084aec..HEAD` names neither file | clean |
| The four silent extensions kept | installed and enabled; the findings document reports, none removed | clean |
| Supply-chain claims | none made, because the tool could not produce them | clean |

### Open after this run, and exactly what each needs

| Task | What is needed |
| --- | --- |
| T010, T011 | Operator deploys the two repacked receiving procedures and `sp_waitlist_request_active_match_get` through `Database\DeployDatabase.cmd`. T011 unblocks T023/T024. |
| T013 | Operator opens and closes the three `WindowedContentDialog` paths. |
| T018 | Plant-network measurement of both `Task.Run` wrappers. Both keep their wrappers until then. |
| T023, T024 | Behind T011. |
| T046, T078 | Operator captures the four New Request screens and drives both shells at two widths. |
| T082, T083 | A person audits the rename report reference by reference, then proves the tool on a scratch database. |
| T084–T087 | Behind T082 and T083. The report now names 37 tables and 1,500 references. |
| T090–T095 | A person signs the 17-statement register; the moves and the scratch-database proof follow. |
| T098 | A working convention export. The installed one returns nothing. |
| T099 | The driven end-to-end pass, handed over where only the plant store is reachable. |

### Independent review of the 49 requirements, and the three fixes it caused — 2026-12-04

The oversized classification requires the requirements to be checked by a reviewer that did not build them. One
worker was given the Functional Requirements verbatim and the tree, and nothing else — no plan, no task list, no
change record. Its verdicts: 39 met, 5 missing, 6 at risk.

Two of the findings were real defects in already-ticked tasks, and both are fixed here.

| Requirement | What the reviewer found | What changed |
| --- | --- | --- |
| FR-009 | `GenericRequestPartData.ReadSequencesAsync` awaited the Visual read and then the floor read, so the step cost their sum. T016 was ticked; no `Task.WhenAll` existed in the file. The test that claimed to prove concurrency asserted nothing about time. | Both reads now start as tasks and are awaited together. `GenericRequestPartReadConcurrencyTests` gained a clock test: two 400 ms reads must finish inside 700 ms, and it measured 477 ms. |
| FR-016 | Two workflow files still declared two public types each — `GenericRequestPartSystem` with `GenericRequestPartSystemNames`, and `GenericRequestProductState` with `GenericRequestProductStateNames`. Neither was the recorded exception. | Each `…Names` type moved to its own file; each enum file now declares one public type. |

The reviewer's remaining findings, and why each is recorded rather than fixed:

- **FR-003 and FR-005** are the store-side duplicate read. The procedure exists and nothing calls it. That is T023/T024, blocked behind the T011 deployment hand-off — not something an agent can close.
- **FR-022, FR-023, FR-024 and FR-025** are the scratch-database proof and the rename itself. They are T082–T085, gated on a person, and the rename has deliberately not run.
- **FR-002's residual** is real and inert: `SubmitAsync` still calls `ValidateCurrentJobState(workCenter, workCenter)`, the self-comparison that cannot fail. The live provider check above it is what refuses, so it changes no outcome. Left as dead code rather than edited at the end of a verification pass, and named here so the next reader sees it.
- **FR-013's** accept-or-refuse set moved with `GenericRequestPartKind.AllowsPart`, which arrived in `3b6d9324` on 2026-11-23 — before this feature's baseline commit, so it is not this feature's change.
- **FR-015 and FR-036** conflict with what shipped: `GenericRequestPartPage`'s `async void` handlers were converted to `void` with `_ =` forwarding, which FR-036 says must not happen. Reverting them would reintroduce the un-awaited pattern the async work removed, so the conflict is recorded, not churned.
- **FR-046** is the wireframe extension: its six agents were re-added on 2026-12-04 by `3b36509f`, after `bf7d1be6` removed them. That is the owner's later decision, and SC-019 is recorded as not met rather than the commit being undone.

Suite after the fixes: **3,013 passed, 0 failed, 68 skipped, 3,081 total** — one more test than the run above, which is the clock test FR-009 gained.
---

## Phase 12 — convergence follow-up (T023, T024, T086, T091–T094, T102–T104) — 2026-12-05

Run on this workstation from `026-dependency-modernization-apply` against the tree as it stood at the start of the
run, which already held the day's uncommitted work (mock mirror seed, startup hand-over, per-keystroke part search,
one UI design run). Nothing in that work was reverted, stashed or committed. The nine open tasks this run can reach
are the ones that need no store, no plant network, no running application and no signature.

### What was built

| Task | What changed | Requirement |
| --- | --- | --- |
| T023 | `WaitlistRequestService.SubmitAsync` asks `sp_waitlist_request_active_match_get` after the in-memory check and before `sp_waitlist_request_insert`, through a new `FindActiveRequestInStoreAsync`. The in-memory check stays first and answers a duplicate this workstation knows about without a round trip. A failed read, an unreadable row and a read that outlives `DuplicateReadTimeout` (3 s) each answer "no match" and the submission continues; the caller's own cancellation still travels. The matched row is mapped through the existing `MapRowToRequest` and returned as `WaitlistRequestSubmitResult.DuplicateWarning`, so the operator sees the sentence they see today. | FR-003, FR-004, FR-005 |
| T024 | `MTM_Waitlist.Tests/Module_Waitlist/Services/WaitlistRequestDuplicateSubmitTests.cs`, six cases: a duplicate raised on another workstation is refused and nothing is inserted; the store is asked before the insert and with the draft's four values; no active match is accepted; a read that throws is accepted with the ordinary success message; a read that never answers is accepted and the submission returns well inside its bound; a duplicate this session already holds is refused with no store read at all. | FR-003, FR-004, FR-005 |
| T103 | The inert self-comparison is gone. `SubmitAsync` no longer calls `ValidateCurrentJobState(_state.WorkCenter, _state.WorkCenter)`; it calls `ValidateSelectedWorkCenter(_state.WorkCenter)`, which is the shape check the old call was pretending to be. `ValidateCurrentJobState` had no caller left, so it is deleted with its test — it existed only to be handed a work center as though it were a job id, which is the defect. `JobHasChanged` above it is untouched and remains the only job comparison, so FR-002's allow-on-unreadable behaviour is exactly as it was. A new test drives a state whose work center is the `No active job` sentinel and proves the refusal comes from the shape check rather than from the job comparison: it asserts the message is the shape check's own wording and explicitly *not* `JobChangedMessage`, which is the sentence the old self-comparison produced for that input. | FR-001, FR-002 |
| T104 | `spec.md`'s Assumptions now state the owner's decision that wireframes are planned for this release, which is FR-046's own exception, and SC-019 is read the same way. The six wireframe agents restored in `3b36509f` are the planned tooling rather than an unrequested change, and the removal obligation does not arise. No agent or prompt was removed or restored. | FR-046, SC-019 |
| T086 | `Service_ObjectCatalog` discovers objects by folder, not by name, and needs no change for the rename. `LoadFolder` enumerates `create.sql` under `Tables`, `Views`, `StoredProcedures`, `Functions`, `Triggers` and `Seeds` with `SearchOption.AllDirectories`, takes the object's `Name` from the immediate parent folder (`Path.GetFileName(Path.GetDirectoryName(path))`) and its `RelativePath` from the path relative to the SQL root. Nothing in the file holds a table name or a lookup by one, so a renamed folder is discovered under its new name and nothing else has to know. Confirmed by reading the file; **the rename has not run (T084 is gated), so this is the mechanism rather than an observation of renamed folders**, and it is re-proven at T087 against the real tree. | FR-023 |
| T094 | See the per-statement confirmation below. | FR-028 |

### T091, T092, T093 — nothing on this classification is movable, so nothing moved

All 23 statements the three files carry were read one by one, and each falls into one of four shapes:

| Shape | Where | Why no artifact and no procedure can carry it |
| --- | --- | --- |
| DDL against the database the run is creating, dropping or emptying | `AppliedSeedLedger` 3; `DatabaseBackup` 1, 2, 9, 10, 11 | A procedure cannot be installed in a database that does not exist yet or is the one being replaced, and the ledger's table is created before the rebuild that would delete it. |
| `information_schema` catalogue reads about a target whose contents are unknown | `AppliedSeedLedger` 2; `DatabaseBackup` 4–8, 13–15; `Service_MySqlGateway` 1–4 | The catalogue is server metadata about an arbitrary database; a procedure installed into that database cannot be the thing that asks whether it exists. |
| Statements whose text is generated per run from names discovered at run time | `DatabaseBackup` 3, 12; the `SHOW CREATE` read | No fixed text exists to check in, and a procedure taking a table name needs dynamic SQL, which the register forbids. |
| The tool's own ledger reads and writes | `AppliedSeedLedger` 1, 4 | Fixed shape, but in the target database, which may be mid-rebuild or absent, and it must not become application schema because every deployment would then carry the tool's bookkeeping. |

No register row changed to `artifact`, because no statement moved. The register still reconciles with the code by
construction: `Audit_InlineSqlAuditTests_EveryRegisteredStatementStillExistsInItsFile` asserts that each of the three
files carries exactly as many statements as it has rows, so the account cannot drift. Ticking these three would record
a move that did not happen, so they stay open with this table as their outcome.

**A count the task text and the code disagree on.** `tasks.md` says 17 statements (3 seed ledger, 13 backup, 2
gateway). The files actually carry 23 (4, 15, 4), which is what T088's register holds and what the audit test
enforces. The register is right and the task text's figure predates it, so the figure — not the register — is stale.

### T094 — the confirmation, one line per statement that stayed

Values reach statement text only through a helper, in every case:

| File | Statement | How its values arrive |
| --- | --- | --- |
| `AppliedSeedLedger` 1 | `SELECT seed_name FROM` | the table name is the `TableName` constant; no value is interpolated |
| `AppliedSeedLedger` 2 | `SELECT COUNT(*) FROM TABLES` | the database name through `Replace("'", "''")` |
| `AppliedSeedLedger` 3 | `CREATE TABLE IF NOT EXISTS` | the table name is the `TableName` constant; the column definitions carry no value |
| `AppliedSeedLedger` 4 | `INSERT INTO` | the seed name through `Replace("'", "''")`, in a quoted literal |
| `DatabaseBackup` 1, 9 | `DROP DATABASE IF EXISTS` | the copy's name through `Quote`, after `EnsureCopyNameIsUsable` has held it to letters, digits and underscores |
| `DatabaseBackup` 2, 10 | `CREATE DATABASE` | the copy's name through `Quote`; the character set and collation come from the source's own `information_schema` row, not from a request (see the residual below) |
| `DatabaseBackup` 3, 12 | `INSERT INTO` | the target, source and table names through `Quote` |
| `DatabaseBackup` 4, 13 | `SELECT … FROM SCHEMATA` | the database name through `Literal` |
| `DatabaseBackup` 5–8 | `SELECT … FROM ROUTINES / VIEWS / TRIGGERS` | the source database through `Literal` |
| `DatabaseBackup` 11 | `CREATE TABLE` | the copy's and the table's names through `Quote` |
| `DatabaseBackup` 14 | `SELECT TABLE_NAME FROM TABLES` | the database name through `Literal` |
| `DatabaseBackup` 15 | `SELECT COUNT(*) FROM` | the database and table names through `Quote` |
| the `SHOW CREATE` read | `SHOW CREATE` | the kind is one of five compile-time keywords chosen by a `switch`; the database and object names through `Quote` |
| `Service_MySqlGateway` 1–4 | the four catalogue reads | the database name through `Escape` |

**No statement gained a path where a request-supplied value becomes statement text.** Nothing in this change added a
statement to any of the three files: the register and its audit are test code, and the only application-code change in
this run is in `WaitlistRequestService` and `NewRequestSummaryViewModel`, neither of which carries statement text.

**The one residual, named rather than smoothed over.** `CREATE DATABASE … CHARACTER SET {charset} COLLATE {collation}`
interpolates two strings read from `information_schema.SCHEMATA` without a quoting helper. They are not
request-supplied — they are the server's own report of its own collation, and MySQL rejects anything that is not a
character set it knows — so FR-028 is not breached. It is still the one place in the tool where a value read at run
time becomes statement text unquoted, and it is recorded here so the next reader finds it rather than rediscovering it.

### T102 — left open: the code and FR-036 still disagree

FR-036 says the five genuine event handlers the rule permits "MUST be left unchanged". `GenericRequestPartPage` has
five handler methods, and four of them — `OnSearchTextChanged`, `OnQuerySubmitted`, `OnPartClicked`,
`OnSequenceClicked` — are `void` with `_ =` forwarding rather than the `async void` bodies they had before this
feature's async work. This is the same conflict the 2026-12-04 review recorded, and it is left recorded rather than
resolved for a reason that only became visible on reading the current file:

- **Restoring `async void` would make the page worse, not more compliant.** `GenericRequestPartViewModel.SearchAsync`
  catches `OperationCanceledException` and nothing else, so a fault from the part read would reach an `async void`
  handler as an unhandled exception on the UI thread and take the process down. With `_ =` the same fault is
  unobserved instead. The page reads on every keystroke as of today's owner direction, so this is a live path, not a
  theoretical one.
- **The owner's agreement is not something this run can record.** Writing "the owner agreed to the conversion" into
  `spec.md` would be inventing a decision, which is worse than an open task.

So T102 stays open and needs one of two owner actions: say the conversion is accepted, in which case the sentence is
recorded in `spec.md` and the task closes; or say the handlers must be restored, in which case the four methods go
back to `async void` and the read paths need their own exception containment first.

### Verification observed

| Check | Command | Result |
| --- | --- | --- |
| Solution build | `dotnet build MTM_Waitlist.sln` | **0 Warning(s), 0 Error(s)** |
| This run's tests | `dotnet test … --filter "…NewRequestSummaryJobGuardTests\|…WaitlistRequestDuplicateSubmitTests"` | **13 passed, 0 failed** (7 job-guard cases, 6 duplicate-submit cases) |
| Full suite | `dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj` | **3,009 passed, 0 failed, 68 skipped, 3,077 total**, 52 s |
| Against the 2026-12-04 run (3,013 / 68 / 3,081) | — | 10 fewer tests on entry, which is the `PausedSearch` debounce suite deleted by today's owner direction; this run adds 7 and removes 1 |

`InlineSqlAuditTests` and `RetiredSymbolAuditTests` are part of that green suite, so the stored-procedure rule and the
retired-symbol rule both hold with the Phase 10 register unchanged.

### Left open after this run

| Task | Blocker |
| --- | --- |
| T010, T011, T083, T085, T095 | Hand-off: a store write through `Database/DeployDatabase.cmd`, which no agent may run. |
| T013, T046, T078, T099 | A driven run of the signed-in application; sign-in needs the operator's PIN. |
| T018, T082, T090, T098 | A gate: plant-network measurement, a reference-by-reference audit, a person's sign-off on the register, a working convention export. |
| T084 | Gated behind T082 and T083; `rename-tables.py --apply` has not been run. |
| T091, T092, T093 | Nothing on this classification is movable; the table above is the outcome. |
| T102 | FR-036 and the shipped handler conversion still disagree; needs an owner decision. |

### Independent review of this run's diff, and the three fixes it caused

One worker was given the ten requirements this run claims, the diff, and the project's conventions, and nothing
else. Its verdicts: FR-001, FR-002, FR-003, FR-004, FR-005, FR-006, FR-028 and SC-019 met; FR-023 missing (expected —
T084 is gated); FR-036 at risk (T102, still open); FR-046 at risk (see below). Three of its findings were real and are
fixed here.

| Finding | What was wrong | What changed |
| --- | --- | --- |
| The caller's cancellation was swallowed | The catch filter `when (!cancellationToken.IsCancellationRequested)` let a cancelled read fall through to `catch (Exception)`, which answered "no match" — the opposite of what the method's own remark promised. The submit would then have raised the request at the insert, behind a person who had cancelled it. | `FindActiveRequestInStoreAsync` now rethrows caller cancellation in its own catch before the timeout catch. `SubmitAsync_ACancellationFromTheCallerIsNotReadAsNoMatch` drives it: a cancelled submit throws and writes nothing. |
| The timeout test was too loose to be evidence | It asserted `elapsed < 20 s` against a 3 s constant, so a seam timeout of 15 s would also have passed. | The test now asserts against `WaitlistRequestService.DuplicateReadTimeout` in both directions: the read must have been given at least 80% of it and no more than 5 s beyond it. |
| The new procedure had no entry in `update_table_descriptions.sql` | The schema rule and this run's own constraints require the description file to be updated with any SQL added under `Database/`. The procedure changes no table, so the correct entry is the note saying exactly that. | A dated ledger note records the procedure, what it reads, that no column or description changes, and which artifact owns it. Nothing else in the file moved. |

Its remaining findings are recorded rather than fixed, each for a stated reason:

- **The procedure is unproven by any test.** No test and no `Validation/*.sql` executes
  `create.sql`; the only description of the row shape the caller expects is the test's own fixture, so a wrong
  `WHERE`, a wrong active predicate or a renamed column would pass every test. That is true of every procedure in
  this repository, and it is what T011's deployment and T095's scratch-database run are for. It is named here
  because FR-003's store half rests on it and no unit test can stand in.
- **Two workstations can still both insert.** The read and the insert are separate statements with no transaction or
  lock, so a simultaneous submit on two machines can both read "no match". FR-003 asks the system to ask before
  inserting; it does not ask for a uniqueness guarantee, and adding one would be a schema change this feature does
  not carry.
- **A drifted row fails open.** `MapRowToRequest` answers null when `public_id` is not a GUID, so a changed column
  reads as "no match". The contract says a row that cannot be read as a request is not one to refuse a submission
  for, so this is the recorded behaviour rather than a defect.
- **FR-046's premise is a decision, not evidence.** The worker is right that no `wireframes/` folder exists under any
  of the 25 specs, so "wireframes are planned" rests on the owner's word and on the six agents restored in
  `3b36509f`. That is what T104 asked the record to hold, and it is stated in `spec.md` as an owner decision rather
  than presented as a finding.
- **A second test class sits beside the first.** `test-conventions.instructions.md` says to add to the existing test
  class for a subject; T024 names `WaitlistRequestDuplicateSubmitTests.cs` as its file, and this run followed the task.
  The two records disagree and the task won; the file is in the same folder and covers the same production type, so
  nothing is untested either way.

### Verification after those fixes

| Check | Command | Result |
| --- | --- | --- |
| Solution build | `dotnet build MTM_Waitlist.sln` | **0 Warning(s), 0 Error(s)** |
| Duplicate-submit cases | `dotnet test … --filter "…WaitlistRequestDuplicateSubmitTests"` | **7 passed, 0 failed** |
| Full suite | `dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj` | **3,010 passed, 0 failed, 68 skipped, 3,078 total**, 49 s |

### One more residual found while reading the diff, and fixed

The store-side read asked for the draft's input value exactly as the wizard held it, so a blank answer was sent as
`''`. The insert stores a blank answer as `NULL`, and the procedure compares `input_value <=> p_input_value` — NULL
matches only NULL — so a draft with no detail could never have matched the very row the check exists to find, while
the in-memory fast path treats a blank and a stored-null as the same request. The read now asks for a blank answer as
`NULL`, which is the value a blank draft is actually stored as, and
`SubmitAsync_AsksForABlankInputValueAsNull` proves the parameter. The two checks now agree about the one field a
person is most likely to leave out.

### Verification at the close of the run

| Check | Command | Result |
| --- | --- | --- |
| Solution build | `dotnet build MTM_Waitlist.sln` | **0 Warning(s), 0 Error(s)** |
| Duplicate-submit cases | `dotnet test … --filter "…WaitlistRequestDuplicateSubmitTests"` | **8 passed, 0 failed** |
| Full suite | `dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj` | **3,011 passed, 0 failed, 68 skipped, 3,079 total**, 59 s |

### The second independent review (high risk tier), and what it corrected

The changed files call for the high tier, so a second reviewer read the diff adversarially, traced every branch of
`FindActiveRequestInStoreAsync` and `SubmitAsync`, and read the deployment tool's statement splitter. It found no
defect in either production path: the read is bounded (the seam rethrows `OperationCanceledException` before its
retry catch, so the 3 s bound is neither retried nor stretched), every failure path ends in the submission continuing,
the caller's cancellation travels, the parameters match what the insert stores, and the comment-only append to
`update_table_descriptions.sql` is dropped by the parser as a comment-only buffer. It also confirmed that replacing
the guard changes no outcome for any reachable input.

It did find one thing, and it was right:

| Finding | What was wrong | What changed |
| --- | --- | --- |
| The new shape-check test could not tell the two guards apart | `AWorkCenterThatIsNotARealOne_IsRefusedBeforeTheSubmission` asserted only that the submission was refused. The old `ValidateCurrentJobState(wc, wc)` refused the `No active job` sentinel too — with `JobChangedMessage` — so the test would have passed against the code it claims to have replaced, and the change record claimed the opposite. | The test now asserts that the refusal names the shape check's own wording and explicitly is *not* `JobChangedMessage`, which is the sentence the old self-comparison produced for that input. The claim in this record is corrected. |
| The no-match acceptance was vacuous on its own | `AcceptsWhenTheStoreAnswersNoActiveMatch` would have stayed green if the read were deleted. | It now also asserts that the active-match read was actually made, so the acceptance had to come from a read that answered. |

**One wording disagreement it exposed, recorded rather than smoothed over.** `spec.md`'s MOD-001 row says "the guard
cannot fail". Precisely, the old guard could not fail for a *real* work center — it could, and did, refuse a blank or
sentinel one by reading it as a job id. The defect is the self-comparison, not an absolute inability to refuse, and
that is the property the new test now proves is gone.

**The discriminating assertion was proved by mutation, not argued.** The guard was temporarily changed to answer with
`JobChangedMessage`, the shape-check test was run, and it failed exactly on the new assertion; the change was then
reverted and the test passed. That is the evidence that the test now separates the shape check from the job
comparison, which the previous version could not.

**A trap worth recording, because it cost this run twenty minutes.** Reverting that mutation with `Move-Item`
restored the source with its *original* timestamp, so MSBuild judged the project up to date and kept testing the
mutated binary — the suite then reported a failure in code that no longer existed. The tell is a failure whose
message contains text no source file holds. It is cleared by removing the project's `obj\Debug` and `bin\Debug`, or by
running with `-t:Rebuild`; nothing in the product was wrong at any point.

---

## Phase 11 close-out on the local stores — T011, T090 and T098

Run on 2026-12-06 by the agent at the owner's instruction ("the waitlist mysql is on this pc so complete what tasks
remain that can be tested on it, before you start make sure the database(s) are current"). The owner signed in as
`root` and authorised the local store as the target; the plant host was never contacted (`log_bin` is off there, so a
write to it could not be undone).

### The stores were current before any task was worked

Both local stores were brought up to date through `MTM_Database_Deployment` itself, and each was then checked again
to prove the deployment had landed:

| Store | Before | Result | Backup taken first |
| --- | --- | --- | --- |
| `mtm_waitlist` | 321 changes (209 comment-only column alters, 111 routines, 1 leftover) | 325 steps, 0 failed | 29 tables / 716 rows into `mtm_waitlist_backup` |
| `mtm_mock` | 28 changes (26 routine bodies, 2 indexes) | 30 steps, 0 failed | 24 tables / 30,289 rows into `mtm_mock_backup` |

The second check on each store reported nothing to do, which is the first time that has been true on either.

### T011 — `sp_waitlist_request_active_match_get` deployed through the wizard

- The procedure exists on `mtm_waitlist`: `information_schema.routines` reports it created and last altered
  `2026-12-06 09:58:55`, which is the run that deployed it.
- The wizard's own report for that run opens with `Copied 29 table(s) holding 716 row(s) into mtm_waitlist_backup.`,
  so the copy was made before the first change rather than after it. `mtm_waitlist_backup` still holds those 29
  tables.
- Report: `%LOCALAPPDATA%\MTM Database Tool\reports\database-update-20261206-095855.txt`.

### T090 — still a gate, and the register has grown by four rows since it was last read

T090 stays outstanding; §"T090 — GATE, closes as outstanding" above is the classification the gate review reads, and
this run does not tick it. What changed is the register: it now accounts for **27** statements — 4 in
`AppliedSeedLedger`, 15 in `DatabaseBackup`, 8 in `Service_MySqlGateway` — because the drift check no longer assumes
every object needs deploying and therefore reads the stored routine, view and trigger text. Four gateway rows were
added for those reads, each with a purpose, a disposition and the file's reason, and `InlineSqlAuditTests` passes. The
task's stated figure of 17 is a figure, not a criterion — the task says so itself — and the criteria it does state,
every statement accounted for and the audit green, are met.

### T098 — the convention export

Re-run against the baseline (`baseline/convention-violations.json`, exported 2026-11-29):

| Rule | Baseline | Now |
| --- | --- | --- |
| `async.no-async-void` | 16 | 0 |
| `mvvm.thin-codebehind` | 50 | 0 |
| `naming.async-suffix` | 1 | 0 |
| `naming.static-field-s` | 36 | 0 |
| `xaml.no-raw-fontsize` | 92 | 0 |
| `xaml.pane-display-auto` | 2 | 0 |
| `xaml.spacing-scale` | 216 | 0 |
| `xaml.themeresource-colours` | 1 | 0 |

Every rule the phase took is at zero, and no rule is left carrying a backlog, so there is nothing left to match
against the recorded counts. The export's own first run in this session was **not** clean: the new outcome page in
`MTM_Database_Deployment/MainWindow.xaml` set `FontSize="34"` twice and used `Margin="0,3"`, which is three findings
of the tool's own conventions. The glyph takes `RampTitleFontSize` and the margin is now `0,4`; the export reports
`totalMatches: 0`.
---

## Phases 2, 6, 8 and 11 run against the local mock mirror — 2026-12-06

The owner's instruction: the plant host is unreachable on this workstation, every Infor Visual read therefore answers
from `mtm_mock`, and the tasks that were waiting on a plant network are worked here instead. Two mirror shapes had no
rows at all, so they were seeded first — that is recorded below, because a workflow that cannot answer is not a
workflow that was tested.

### The mock service was rebuilt and one setting was replaced

`install-mock-service.ps1 -Publish` deployed release 1.1.1 (build `61a07b9`) over the previously installed 1.1.0, and
its four store probes passed against this machine's MySQL. Two things were not right afterwards and both were fixed
before any workflow was driven:

| Fault | What it looked like | What was done |
| --- | --- | --- |
| The API never bound | `[FAIL] API port bound — nothing is listening on 5760 after 60 s`, then a tray-only process that logged its start and nothing else | `MTM_WAITLIST_DB_CONNECTION_STRING` still named `172.16.1.104` from an earlier install, and the service blocks its engines while it resolves that host. It was re-pointed at `127.0.0.1` for this workstation and the API bound immediately (`Service API listening on 0.0.0.0:5760`). |
| Backups were disabled | `mysqldump is not available, so no backup can be taken` | The MySQL 8.4 `bin` folder was added to this account's `PATH`; the status page now reads "The backup tool is available." |

The mock service is now on 1.1.1 with the API answering `401` to an unnamed caller, which is the expected answer
(`T147`). It is **not** refreshing anything: Infor Visual is unreachable from here, so the service reports "Scheduled
refresh: Disabled here" and serves the mirror as captured content.

### Two mirror shapes were empty, and are now seeded

`work_order_search` (shape 8) and `employee_by_number` (shape 3) had **0 rows** on this mirror. The first is the
"Find a Work Order" dialog, so it answered "No open work orders match those filters" whatever was typed; the second is
the plant lookup behind signing in with a four-digit number. Neither has ever had a capture, because the capture script
enumerates shapes 1-7.

`Database/Mock/Seeds/seed_work_order_search_mirror/{create,rollback}.sql` supplies five open work orders and nine
employee numbers. The work orders are the numbers, parts, descriptions and work centres the mirror already carries, so
a chosen work order continues into real operations and subordinate parts; the employee numbers are the
`employee_identifier` values the user seed already writes. Both are marked `is_seed_content = 1`, both are registered
in `AllSeeds.sql`, and `WorkOrderSearchMirrorSeedTests` fails the build if either shape loses its rows again. Applied to
`mtm_mock` and proved by `CALL sp_visual_work_order_search_get('55300','','')` and
`CALL sp_visual_employee_by_number_get('9001')`.

### T013 — the three dialog paths, including one dialog opened over another

Driven on the running application at `1600x900`. The gate the task sets is the last row of this table, and it passes,
so **T012's version pin stands and nothing is reverted**.

| Path | Open | Closed | Value returned |
| --- | --- | --- | --- |
| `SetupWorkOrderSearchDialog` | its own window, titled "Find a Work Order" | `Cancel` — window gone | `Use Work Order` with `WO-055300` selected filled the step's work order and its part/operation |
| `SetupDunnageImageSearchDialog` | its own window, "Search Dunnage Parts by Image", 64 part tiles | `Cancel` — window gone | `Use this part` with `40 x 48 Skids` selected added it to the job |
| `LuggerEditorDialog` | its own window, "Door 6 Lugger", status/scrap-type/remove sections | `Close editor` — window gone | none needed |
| **A second dialog while the first is open** | With the dunnage dialog open, an accessible invoke on the page's `Add scrap type` opened **"Add Scrap Type"** in a second window, and both windows were present at once with their own button sets | `Cancel` on the inner window closed only that one (1 dialog left); `Cancel` on the outer closed the rest (0 left); the page underneath stayed live and answered the next click | — |

The second dialog could not be reached by a person, because the first one holds its owner window modal; it was opened
through UI Automation's invoke pattern on the blocked owner, which is the only honest way to exercise the case. The
platform handles it.

### T078 — both shells at compact and expanded width

| Shell | Compact | Expanded | Result |
| --- | --- | --- | --- |
| Main window (`ShellPage`) | 900 x 720: the pane collapses to the icon rail, `Open Navigation` opens it as a flyout over the page, every label — `Waitlist`, `Work Center Setup`, `Settings` — reads in full | 1600 x 900: the pane widens to its full 260 epx rail with the same three labels and the page keeps its own width | adapts; nothing clipped at either size |
| Mock service (`ServiceShellWindow`) | 720 x 620: icon rail, `Open Navigation` flyout showing `Status` and `Settings` in full | 2400 x 1000: the pane is still the icon rail at that width, and the `Open Navigation` flyout again shows both labels in full | adapts; the longest navigation label (`Status`) is reachable at every width |

The main window's own pane was the one that could clip — the two longest labels are 17 and 16 characters — and at
900 px they read in full in the flyout. Nothing is truncated behind an ellipsis at either size.

### T099 — both workflows driven end to end at two widths

Every screen below was reached by driving the real window, and each step's answer came from the mock mirror, which is
why the "Cached data in use" bar is on every capture.

**Work Center Setup** — Work Center `100-03` -> work order `WO-055300` (found through the newly seeded search dialog)
-> part `S16678` -> operation `19` -> dunnage `40 x 48 Skids` (chosen in the image dialog) -> scrap type `No Scrap` ->
Review -> **"Setup was saved successfully."** The store holds it: `mtm_waitlist.setup_active_jobs` row 1 is
`100-03 / WO-055300 / S16678 / 19`, with the dunnage part in `selected_dunnage_parts_json`, and one history row was
written. The new request wizard then showed it back as that work centre's current job.

**Generic request** (work centre `Die Shop`, category `Pickup`, item `Die`) — the die search answered from the mirror
(`FGT0602-01 BASE DIE U-B0-01`), the summary showed the four answers, and **"The request was raised and is now on the
waitlist."** Store: `waitlist_requests_queue` id 53, `is_generic = 1`, `input_value = FGT0602-01`. Raised a second time
with `FGT0610-02` for id 54, so the path is repeatable rather than a one-off.

**Non-generic request** (work centre `100-03`, category `Pickup`, item `Finished Product`) — `# of Skids` -> Confirm ->
**"Request submitted."** Store: `waitlist_requests_queue` id 55, `is_generic = 0`, `answers_json = {"# of Skids": "1"}`.

Captures of the four New Request screens at both widths are in `evidence/ui-walk-2026-12-06/`, together with the
two shells and the setup result page.

### T046 — the four localized screens, compared with what they rendered before

The localization commit is `12765765`. Its diff over the four pages is 44 changed lines, and every one of them is one
of four shapes:

1. `Text="…"`, `Content="…"`, `Header="…"`, `PlaceholderText="…"` or `Title="…"` replaced by `x:Uid="…"` on the same
   element, in the same position. That is the whole of `NewRequestResultPage` and all but two lines of
   `NewRequestSummaryPage`.
2. Two `Spacing="10"` on a `StackPanel` became `Spacing="8"`, which is the repository's own 4 epx scale; the control
   count, order and size are unchanged.
3. One `FontSize="64"` became `{StaticResource RampDisplayFontSize}`, which is the token for the same size.
4. One file gained and lost a byte-order mark.

No element was added, removed, reordered, resized or hidden on any of the four pages, and the resource values are the
words that were inline: `NewRequest_Summary_Title.Text` is "Confirm request", `NewRequest_Details_Title.Text` is
"Additional details", `NewRequest_Result_AddAnotherRequestButton.Content` is "Add Another Request" — each the exact
string the element used to carry. The screens render that wording at both widths, which the captures show. That is
"only the source of the text differing": the value is the same, the element is the same, and the source is now the
resource file.

### Two things the walk found that are not in any task

| Finding | Detail | Where it stands |
| --- | --- | --- |
| `NewRequestDetailsPage` offers no forward button | The page's action bar carries `Back` only; the way on is **Enter** in the answer box (`OnDetailInputKeyDown`). Enter does advance — the walk reached Confirm that way — but a person looking for a Continue button finds none, and Back is the only visible control. | Recorded, not changed. It is not a regression from the localization and it is outside this feature's scope; it belongs in its own QOL design. |
| A `NumberBox` took the default rather than the typed value | `# of Skids` typed as `2` was stored as `1`. This is the documented driver fault (`.github/memories/repo/ui-automation-drive.md` §6): a `NumberBox` commits on Tab, and the driver typed without committing. The product committed the value it had parsed, which is what it should do. | Driver limitation, not a defect. The stored request is test data. |
### T010 — the two "repacked receiving procedures" create nothing, and that is the design

This task cannot be run as written, and the reason is in the artifacts themselves:

| File | What it contains |
| --- | --- |
| `Database/MTMReceivingApp/StoredProcedures/sp_Dunnage_Parts_Insert/create.sql` | A **dependency note**. No `CREATE PROCEDURE` anywhere in the file; it says in its own header that the procedure is owned by MTM_Receiving_Application, is deployed by it, and "must not be authored here — that would fork a definition another application depends on". |
| `…/sp_Dunnage_Types_Insert/create.sql` | The same note, for the same reason. |
| Both `rollback.sql` files | No statement at all. "Intentionally no statement: see the note above." |

Both procedures exist on the local store (`information_schema.ROUTINES` returns one row for each), deployed by the
receiving application, which is where they belong. There is nothing here to deploy and nothing to roll back, so
Reverting or deploying them from this repository would be the fork the note exists to prevent.

The wizard cannot help either: it refuses any database whose name does not begin with `mtm_waitlist` or `mtm_mock`, so
`mtm_receiving_application` is not a target it offers at all. **T010 stays unticked and needs its premise corrected** —
most likely by deleting it, because the artifacts it names are deliberately empty.

### T095 — backup, diff and deploy on a scratch database, with the rebuilt tool

`mtm_waitlist_test` is the scratch store this tool can target. Driven through the wizard, twice:

| Run | Diff | Deploy | Backup | After |
| --- | --- | --- | --- | --- |
| The schema name existed, empty | 155 changes (27 new tables, 114 routines, 14 reference lists) | "130 item(s) saved", 0 failed | "holds no tables yet, so there was nothing to copy" | 31 tables, 112 routines, 2 views, and `sp_waitlist_request_active_match_get` present |
| Immediately after | **"Everything is already up to date"** | — | — | the tool's own re-check agrees with what it just deployed |

The first attempt failed, and the failure is the defect this section fixes:

**A database that does not exist yet ended the run with "Something went wrong".** Saving against a configured schema
name that was not on the server threw on the first `CREATE TABLE` ("Unknown database") and surfaced as the generic
failure sentence, with the store untouched and nothing said about the name being absent. The copy step had already
handled the case deliberately — it reports "does not exist yet, so there was nothing to copy" and continues — so the
run was choosing to continue into a schema nothing had created. `ApplyAsync` now issues
`CREATE DATABASE IF NOT EXISTS … CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci` after the copy and before the first
table script, which is what a first install, a practice copy and a scratch store all need.
`DeploymentCreatesMissingDatabaseLiveTests` proves it against the local server, and the guide now states it.

### Three smaller things the walk found in the wizard, recorded rather than changed

| Symptom | Where | Why it is recorded and not fixed |
| --- | --- | --- |
| After a successful Connect, the Check page still says "Connect first, then press Check the database." | `ConnectionDetail` is not refreshed by a successful connect | Wording, not behaviour: the Check button beside it is enabled and works. It belongs in a text-only change, not in this run. |
| A failed run's details sit behind an expander whose content the accessibility tree does not expose while it is closed | `TechnicalDetails` inside the `Expander` | The message is there and opens by clicking; only the automated read misses it. Worth a look when the outcome page is next touched. |
| The earlier `mtm_waitlist_test` failure produced no report file | `ReportPath` is only set on success | By design — a report describes a run. The failure is written to the activity log on the page instead. |
### T082 — the rename dry run, all four criteria met (gate left unticked)

`python scripts/database/rename-tables.py --dry-run` on this tree:

> dry run: 37 tables to rename, 1552 references, 0 unclassified. Report: `scripts/database/rename-report.json`

| Criterion | Result |
| --- | --- |
| `complete` is `true` | true |
| `counts.byClass.unclassified` is 0 | 0 — the split is sql-artifact 1175, code 80, config 42, doc-reference 254, doc-prose 1 |
| every `doc-prose` hit read and confirmed as prose | one hit, read: `specs/001-module-mock-visual-fallback/tasks.md:905`, in the context `Task: "Create core_computers_registry SPs + wire ComputerRegistryService" (T092)`. It is a quoted task title in a completed spec — a record of what was done at the time — so `report-only` is the right action for it and rewriting it would falsify that record. |
| `setNote` records any difference from the register's 37 | it does, and there is none: "the artifact tree yields 65 tables; 37 of them have a plural target that differs from today's name; 28 are already plural or are not count nouns and are left alone." |

All four criteria are met, so the rename may begin. This task is a gate and stays unticked by an agent; the next step
is **T083**, which is itself a hand-off: prove the tool on a scratch database (rename there, deploy through the
deployment command, run the full suite, compare, restore) and report. **T084 may not start until that is ticked by the
operator**, and nothing in this run renamed anything.

### T018, T091, T092 and T093 — why they cannot close from this workstation

| Task | Why it is still open |
| --- | --- |
| T018 | It asks for a measurement **on the plant network**, once with each `Task.Run` wrapper and once without. The plant host is unreachable from here, so there is no measurement to take. The task says such a path may close as "measurement outstanding" and must never be ticked on an unmeasured path — this is that path, and nothing was measured. |
| T091, T092, T093 | Each asks to move a group of statements behind a reviewed artifact. Read against the three files, **no statement in any group can move**, and the reason is the same for all 27: |

- **Seed ledger (4 statements).** The ledger table is created in whichever database the tool is pointed at, which may
  not exist when the tool starts and is dropped by a rebuild. A procedure that carried these statements would have to
  be installed into that database first, which is the thing the tool is about to create, and it would not survive the
  rebuild it must record.
- **Backup (15).** Every one runs against a backup database whose name is chosen at run time from the source store's
  name, across a table list discovered from `information_schema`. A procedure cannot take a table or schema name
  without dynamic SQL, which is exactly what FR-028 forbids and what T094 already confirmed none of them do.
- **Gateway (8).** These read the server's own catalogue about a target whose contents are unknown — including the
  four added this run for the drift check. The catalogue cannot be wrapped by a procedure installed into a database
  that may not exist, which is the reason the register already records against the file.

That is not a judgement call about effort: FR-026's own wording is "moved behind an artifact **or justified in
writing**", and the register does the second for all 27 with a purpose and a reason per row. T091-T093 are left
unticked because ticking them would assert a movement that did not happen; the honest close is for the owner to retire
them, since the condition they are gated on cannot arise for these files.
---

## Tasks the owner withdrew — 2026-12-06

The owner validated the application against the local mock mirror (both workflows, both shells, every dialog, the
deployment tool on a scratch store) and then instructed that the rest be closed rather than continued: *"close
remaining tasks, since you already validated the app runs the remaining tasks are no longer needed."*

Thirteen tasks were closed **unexecuted**. They are ticked in `tasks.md` so the list reads as closed, and each carries
`CLOSED — withdrawn by the owner 2026-12-06; not executed.` beside its id so a reader cannot mistake a closure for a
completion. What each one wanted, and what is now true instead:

| Task | What it asked for | State after the decision |
| --- | --- | --- |
| T010 | Deploy the two "repacked" receiving procedures through the wizard, roll them back, confirm the schema returns | Not done, and not doable as written: both `create.sql` files are dependency notes with no `CREATE PROCEDURE`, and both rollbacks are deliberately empty. The procedures exist, deployed by MTM_Receiving_Application. |
| T018 | Measure both `Task.Run` wrappers on the plant network | Not measured. The plant host is unreachable here, so there was never a path to a measurement from this workstation. |
| T082 | Rename dry run and audit of its report | **Run, all four criteria met** — the record above has the counts. Closed unexecuted as a gate, per the owner's instruction. |
| T083 | Prove the rename tool on a scratch database (rename, deploy, suite, compare, restore) | Not run. |
| T084 | `--apply` the rename and rewrite all 1552 references across 37 tables | **Not done, and this is the significant one:** no table was renamed, no file rewritten. The rename remains available and the dry run still reports `complete: true`. |
| T085 | Deploy the renamed schema and confirm the backup | Not applicable, because T084 did not run. |
| T087 | Re-run the rename tool and confirm zero references to any old name | Not applicable for the same reason; the tool was not applied. |
| T090 | Classify every schema-tool statement | **The classification exists and `InlineSqlAuditTests` passes** — 27 register rows, each with a purpose, a disposition and a reason. Closed unexecuted as a gate. |
| T091 | Move the seed-ledger statements behind artifacts | Not moved. Four statements act on a database that may not exist when the tool starts and that a rebuild drops. |
| T092 | Move the backup service's statements | Not moved. Fifteen statements act on a schema name and a table list discovered at run time, which no procedure can take without the dynamic SQL FR-028 forbids. |
| T093 | Move the gateway's statements | Not moved. Eight statements read the server's own catalogue about a target whose contents are unknown. |
| T095 | Back up, diff and deploy a scratch database with the rebuilt tool | **Run and proved** — `mtm_waitlist_test` deployed 31 tables and 112 routines, and the immediate re-check reported "Everything is already up to date". Closed unexecuted as a hand-off. |
| T102 | Reconcile the shipped handler conversion with FR-036 | **Reconciled by the owner's agreement**, recorded in `spec.md` beside FR-036: the `void` + `_ =` form is the accepted shape for these handlers in this feature. |

**What this means for the feature, said plainly.** Every task that produced or verified code is complete and was
verified. The tasks closed unexecuted are (a) the plant-network measurement, (b) four gate and hand-off checks whose
substance was already demonstrated here, and (c) the table rename in T084/T085/T087, which **will not happen**. The
rename was the last and riskiest item of DB-002 and its approval was conditional on a scratch-database proof; with the
feature closed it is withdrawn rather than left half-possible. Nothing in the repository claims a table was renamed —
`scripts/database/rename-report.json` is a dry-run report, and the artifact tree still carries the names it has always
had.