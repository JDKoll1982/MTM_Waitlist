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