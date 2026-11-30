# Phase 0 Research: Dependency and Modernization for the Generic Work Center and New Request Workflows

**Feature**: `specs/026-dependency-modernization-apply`

Every entry below is a choice this plan had to make that the spec leaves open, or a repository fact that changes how a requirement can be met. Each entry states the decision, why, and what else was considered. Decisions are cited to files read in this run.

## Findings that change how a requirement is met

### F-1. The existing job rule does not compare anything, so FR-001 needs new code beside it

`NewRequestFlowRules.ValidateCurrentJobState(selectedWorkCenter, activeSetupJobId)` at `MTM_Waitlist.Waitlist.NewRequest/Services/NewRequestFlowRules.cs:88` rejects a blank work center, rejects the two literal "No active job" placeholders, rejects a blank job id, then delegates to `ValidateActiveJobsForWorkCenter(workCenter, new[] { jobId })` at `:112`. That second method only trims, de-duplicates and counts: it fails on zero jobs and on more than one job, and it never reads a store and never compares an id with another id.

So handing it the real captured job would validate the captured job's shape, not whether it still matches. FR-001's comparison has to be written beside the rule: read the current availability, then refuse only when the captured job and the current job are both non-blank and differ. The register's instruction to reuse the rule as-is (`section 7`: "Reuse as-is; no signature change required") is satisfied, and the comparison is the extra step the register's own `6.1` mechanism line implies.

### F-2. The conformance set is labelled "24 files" but enumerates 22 paths

Section 6.13 and FR-041 to FR-044 say "the 24 named XAML files". The register's section 7 enumeration is 3 files under `Module_Waitlist/Controls`, the 13 `Module_Waitlist/Views/NewRequest*.xaml` pages and 6 of the `MTM_Waitlist.GenericRequest/Views/*.xaml` pages, which is 22 paths. This run confirms 13 NewRequest pages, 3 control XAML files and 10 generic-request view XAML files on disk.

The plan treats the enumeration as authoritative and the re-run convention export as the proof. If the export reports a finding in a generic-request view outside the six it previously reported, that file joins the set: the rule is "every file the export reports a finding for, inside the two workflows", and the count in the label is not the scope.

### F-3. Every store write is an interactive wizard, so three phases stop for an operator

`Database/DeployDatabase.cmd` builds `MTM_Database_Deployment`, then `start ""` opens the tool's wizard. The backup happens inside the tool, before its first statement, not in the command script. That means no unattended run can write a store: steps 1.4, 1.5, 9.2, 9.3 and the Phase 10 verification each end with an operator running the wizard. The plan states this rather than pretending a script closed the step.

### F-4. The inline-SQL account is per file today, and six files carry statement text

`MTM_Waitlist.Tests/Module_Mock/InlineSqlAuditTests.cs` exempts a file, not a statement: `s_schemaToolAllowlist` holds six entries (`Model_TableSnapshot.cs`, `Service_DeploymentEngine.cs`, `AppliedSeedLedger.cs`, `DatabaseBackup.cs`, `Service_MySqlGateway.cs`, `Service_SchemaComparer.cs`), each with a reason, and a second test fails when an entry no longer describes a file that still carries statement text. The spec's 17 statements are the three files the register names: `AppliedSeedLedger.cs` (3), `DatabaseBackup.cs` (13), `Service_MySqlGateway.cs` (2).

This run counts statement markers per file and finds 4 in `AppliedSeedLedger.cs`, 19 in `DatabaseBackup.cs` and 4 in `Service_MySqlGateway.cs` (several statements span two interpolated lines), plus 2 in `Model_TableSnapshot.cs`, 2 in `Service_DeploymentEngine.cs` and 11 in `Service_SchemaComparer.cs`. The register's 17 is therefore a statement count for its three files, not a marker count, and the other three files are already accounted for by an entry with a reason.

### F-5. The pages are already registered as types, but not as resolvable instances

`Services/DependencyInjection/ServiceRegistrationExtensions.cs` maps every route with `pageService.Configure<TViewModel, TPage>()` from line 69, and separately registers page types with `AddTransient<...Page>()` from line 193. The 13 New Request pages and `WaitlistViewDetailPage` are registered as transient. The ten `MTM_Waitlist.GenericRequest` pages and `Module_GenericRequest/Views/GenericRequestDunnagePage` are not, which is exactly why they need `GenericRequestPageServices`. MOD-002 therefore starts from a container that already knows how to build every app page and gains the eleven library pages.

## Decisions

### D-1. How `NavigationService` obtains a page instance from the container (MOD-002)

**Decision**: `NavigationService` takes an `IServiceProvider`, maps the page key to a page type through the existing `PageService.GetPageType`, resolves that type with `GetRequiredService(pageType)`, and shows it by assigning `Frame.Content`. It keeps the existing route-change check, the transition service call, the `_lastParameterUsed` bookkeeping and the previous page's `OnNavigatedFrom`, and it invokes `OnNavigatedTo` (or, after MOD-003, awaits `OnNavigatedToAsync`) on the resolved page's view model itself, because `Frame.Navigated` no longer fires for content assignment.

**Rationale**: `Frame.Navigate(pageType, ...)` activates a page through its XAML type and cannot pass a constructor argument. That is the whole reason the static locator exists, and it is documented in `GenericRequestPageServices.cs` and pinned by `PageActivationAuditTests`. Resolving the instance first and assigning content is the only path that gives a page its view model by constructor without a second locator.

**Alternatives considered**:
- Keep `Frame.Navigate` and give each library page a parameterless constructor that calls the host. Rejected: that is today's defect, and it leaves two paths to the same object.
- Give the library its own service provider. Rejected: the library cannot reference the app, and a second provider is the duplicate path in another form.
- Wrap every resolved page in a parameterless host page. Rejected: an extra layer for every screen, and the host page would have to forward navigation events anyway.
- Keep `Frame.Navigate` for pages that need no constructor argument and use content assignment only for library pages. Rejected: two navigation paths where one will do, and the two behave differently under the back stack.

**Consequence to verify**: a page must appear on the frame's back stack through one path only. The plan's step 5.1 pins this with `PageActivationAuditTests` and `ShellHostingAuditTests`, and the implement step adds a navigation test that a resolved page receives its parameter.

### D-2. How the store-side duplicate read is shaped (DB-001)

**Decision**: `sp_waitlist_request_active_match_get(p_building, p_work_center, p_item, p_input_value)` returns the same row shape as `sp_waitlist_request_get` for at most one active match, filtered on the four parameters plus the active condition, with `LIMIT 1` and no dynamic SQL. The caller reads zero rows as "no match", one row as "duplicate", and any failure or timeout as "no match". No grant is added: it reads the same queue table the existing request reads already read.

**Rationale**: `sp_waitlist_request_get` (`Database/StoredProcedures/sp_waitlist_request_get/create.sql`) already returns the full queue row for one request and is the shape the caller's duplicate result needs, so a matching read can hand `WaitlistRequestSubmitResult.DuplicateWarning` the same entity the in-memory path hands it. A procedure that returned only a public id would force a second read or a second shape.

**Alternatives considered**:
- Extend `sp_waitlist_request_list` with predicates. Rejected: the board's read carries 17 columns and a retention window, and a second caller would inherit both.
- A unique index on the queue. Rejected: a resolved request must be raisable again, so the uniqueness holds only while a request is active and cannot be expressed as an index.
- A scalar count. Rejected: it cannot answer "which request", and the existing duplicate result carries the request.
- Rely on the in-memory check. Rejected: it never sees another workstation.

**Criterion for "active"**: the same predicate `sp_waitlist_request_list` uses for its open-only rule, so one row cannot be active to the duplicate check and closed to the board.

### D-3. How the submit-time job comparison is expressed (MOD-001)

**Decision**: `NewRequestSummaryViewModel.SubmitAsync` reads `IRequestJobPartAvailabilityProvider.GetAvailabilityAsync(_state.WorkCenter)` before the existing rule call, compares `availability.WorkOrder` with `_state.ActiveSetupJobId` ordinal-ignore-case, and refuses with the existing message only when both are non-blank and differ. A `None` result, an exception, or a blank `WorkOrder` falls through to the existing call and the submission continues.

**Rationale**: the captured job is already on the flow state (`NewRequestFlowState.cs:176` sets `ActiveSetupJobId` from the draft-time availability), so the comparison has a reference point without new state. Allowing on an unreadable read is what the spec requires and what the 2026-10-16 revert established.

**Alternatives considered**: keep the self-comparison (nothing improves); remove the guard (loses the intent); call `IActiveJobItemResolverService` directly (the composition root is the only place permitted to see both `MTM_Waitlist.Setup` and the Settings snapshot, so the view model must not).

### D-4. How the two part reads are run together (PERF-002)

**Decision**: start both reads as tasks, `await Task.WhenAll`, then read both results. A null Visual answer or a failed floor answer keeps the existing `Unavailable` outcome, and a live Visual answer with zero rows stays an answer because the read returns an empty list rather than null.

**Rationale**: `ReadCompletionsAsync` at `GenericRequestPartData.cs:76` awaits `TryReadAsync` at `:87` and then the floor read at `:93`. Starting both first is the smallest change that removes the sum, and the existing null-means-unavailable convention already distinguishes "did not answer" from "answered empty", so no new state is needed.

**Alternatives considered**: `Task.WhenAll` over unstarted async methods (they would still start together, but the intent is less legible and an early throw would hide a started read); a `Task.WhenAny` race (wrong: the step must complete after the slower read, not the faster); parallelising inside the Visual layer (the two reads are in different systems and must stay independent).

### D-5. Where the `Task.Run` wrapper stays and how the measurement is taken (PERF-003)

**Decision**: each wrapped path is measured with the existing timing method (`GenericRequestPartSearchTimingTests`'s approach: elapsed time around the load, on the plant network, once with the wrapper and once without), and the result is recorded beside the path. The wrapper is removed only where the measured UI stall does not appear. A path that cannot be measured from the plant network keeps its wrapper and closes as "measurement outstanding" in the change record.

**Rationale**: there are two wrappers, at `GenericRequestPartData.cs:389` and `PartMatchSearchService.cs:69`, and both sit around an already-asynchronous read. Their cost is a thread-pool hop per keystroke-driven read; their benefit is that a synchronous first-chunk continuation cannot block the UI thread. That trade is only settled by measurement, which the register states plainly.

**Alternatives considered**: remove both (the audit could not reach Infor Visual, so the claim would be untested); keep both (the phase-3 completion line would be false); add `ConfigureAwait(false)` (already present inside the reads).

### D-6. How "every statement accounted for" is held (SEC-001)

**Decision**: widen the audit test's account from file-level entries to a per-statement register. The test keeps `s_schemaToolAllowlist` as the file gate and gains a second table keyed by `file` and statement ordinal, each row carrying a one-line purpose and a disposition (`artifact` or `justified-in-code`). A test asserts every entry names a statement that still exists, and the existing accuracy test keeps every file entry honest. The 17 statements in the three register files are enumerated as 17 rows. The other three allowlisted files keep their file entry and their statement rows are recorded as already-justified.

**Rationale**: FR-027 forbids defining success as a count reaching zero, and FR-026 requires a justified entry per statement. A file-level exemption cannot express "this one moved and that one could not", and it cannot fail when a statement is added to an exempted file. The repository already has the pattern for the second half: `Audit_InlineSqlAuditTests_EverySchemaToolAllowlistEntryIsStillAccurate`.

**Alternatives considered**: keep the file-level list and annotate it in a document (nothing fails when a statement is added); move all 17 and empty the list (not possible: `information_schema` reads and `INSERT ... SELECT *` across a discovered table list cannot become procedures without the tool first knowing the schema it exists to discover, which the register states); leave the audit untouched and record the account in prose (the build would not hold it).

### D-7. How the rename tool classifies a reference, and whether historical specifications are rewritten (DB-002)

**Decision**: the tool classifies every hit into one of five classes: `sql-artifact` (a `create.sql`, `rollback.sql`, bootstrap, seed or aggregate script), `code` (C#, XAML, CMD or PowerShell source), `config` (JSON or YAML that names a table), `doc-reference` (a document or specification that names a table in backticks, in a SQL fence or in a table-cell that describes schema), and `doc-prose` (a table name used as ordinary English inside a sentence). The first four classes are renamed. `doc-prose` is reported and left alone. An unclassifiable hit stops the run and becomes the report.

**Rationale**: FR-025 says no reference to an old name may remain, and the spec's edge case says the tool reports an ordinary-word use as prose rather than as a reference. Those two only hold together with an explicit class list and a human audit of the report, which FR-022 already requires before the rename may begin. `waitlist_requests_queue` alone appears in 46 files across seven areas, including 25 under `specs/`, so a blind rewrite would damage the historical record, and a blind skip would leave a reference behind.

**Alternatives considered**: rewrite everything including prose (a table name is an ordinary word in some sentences, and a rename would corrupt them); rewrite only SQL and C# (FR-025 would fail in scripts and documents); skip specifications entirely (FR-025 would fail, because a specification that carries a SQL snippet is a reference); hand-rename (the owner's condition forbids it).

**Table folders**: `Database/Tables` folders carry a numeric prefix and the table name (`01_core_users_profiles`), so a rename touches the folder name, the `create.sql` and `rollback.sql` text, the `AllTables.sql` aggregate, the seeds, and every document that names the table.

### D-8. What the rename tool is written as, and where it lives (DB-002)

**Decision**: a Python script under the repository's tooling folder beside the existing convention-export scripts, with a `--dry-run` mode that writes a report and a `--apply` mode that refuses unless the dry-run report is complete. It enumerates the table set by reading the artifact tree, not by trusting the register's count of 37.

**Rationale**: the tool runs before `MTM_Database_Deployment` can be rebuilt against renamed artifacts, so it must not depend on the solution building. A script also leaves no artifact in the shipped app and can be deleted after the rename without a project-file edit. The spec's assumption already says the dry run governs if it finds a different set, and this run's own count is close but not identical to 37 (39 folders under `Database/Tables`, 24 under `Database/Mock/Tables`, with a name-shape heuristic that is not the tool's rule).

**Alternatives considered**: a console project (adds a project, a build dependency and a shipped artifact, and the spec forbids a new project reference); a PowerShell script (equally viable, but the repository's existing export scripts are Python and the classification logic is easier to test there); a one-off manual pass (forbidden by the owner's condition).

### D-9. What the type-ramp substitution target is (DEV-003)

**Decision**: WinUI's built-in type ramp (`CaptionTextBlockStyle`, `BodyTextBlockStyle`, `BodyStrongTextBlockStyle`, `SubtitleTextBlockStyle`, `TitleTextBlockStyle`), chosen per element by the size it currently carries. The repository defines only `PageTitleStyle` and `BodyTextStyle` in `Styles/TextBlock.xaml`, and no XAML in the two workflows currently uses a built-in type-ramp style.

**Rationale**: the rule asks for "the type-ramp style that carries that size", which is the platform's ramp. Adding local styles that duplicate the ramp would create a second vocabulary, and the repository already treats the theme as the place a value lives.

**Alternatives considered**: add a full local ramp to `Styles/TextBlock.xaml` (a new vocabulary for a mechanical substitution, and it grows a file the register does not name); keep numeric sizes and change nothing (contradicts FR-042).

**Colour**: `#FF000000` at `Module_Waitlist/Controls/WaitlistLineCardView.xaml:108` becomes the theme brush that means opaque black text or fill in the element's role. The implement step picks the brush from the element's purpose, because the register names the literal but not the role. A wrong-by-role choice is a visible regression, so the substitution is verified by driving the card at both themes.

### D-10. How the localization guardrail reads the workflows (DEV-001)

**Decision**: a text-based audit test over the XAML files of both workflows, modelled on `SettingsPageMarkupTests`: assert that every `Text`, `Content`, `Header` and `PlaceholderText` attribute carrying a literal value has an `x:Uid` on the same element, and that every `x:Uid` resolves in a shipped `.resw` (either `Strings/en-us/Resources.resw` or `MTM_Waitlist.GenericRequest/Strings/en-us/Resources.resw`).

**Rationale**: the existing settings test already establishes the reading, the resolution rule and the failure message, so the new guardrail reuses a shape the project has accepted. A compiled-markup approach would need the app to build, which the audit test project already does, but it cannot distinguish "no `x:Uid`" from "resolved from a fallback".

**Alternatives considered**: rely on review (that is what let 31 literals accumulate); assert only resolution and not presence (misses the failure the register describes).

### D-11. How the `GenericRequestStepResult` accepted exception is recorded (DEV-006)

**Decision**: record it in one place the build can read, beside the split work, as an entry in the convention-export baseline that names the file, the two types and the reason (splitting would force a rename of a public type whose name is part of the step-data contract). The eight other files are split.

**Rationale**: FR-016 permits either a rename or a recorded exception, and the exception has to survive review, so it belongs where the guard that reports the finding reads its baseline rather than in a comment.

**Alternatives considered**: rename the non-generic form (touches every caller for no behavioural gain and risks a public-surface change); leave all nine files (FR-016 requires the split for the other eight).

### D-12. Where the AI-003 findings are written (AI-003)

**Decision**: one document under the feature directory, `ai-extension-findings.md`, with one section per extension (`assess`, `harness`, `optimize`, `spectest`) recording what is installed, what evidence of use exists, whether it is intended for future use, and a recommendation. The document is the change's record; no extension is disabled or removed.

**Rationale**: FR-048 asks for a written finding with a recommendation, and the spec's assumption allows every conclusion to be "keep". Keeping the findings with the change makes them reviewable beside the removal that AI-001 does make.

**Alternatives considered**: a comment in `.specify/extensions.yml` (invisible to a reader looking for findings, and entangled with the file AI-001 edits); a section in `plan.md` (mixes a post-implementation finding into the design).

## What this run could not verify

- Infor Visual reachability, so PERF-003's measurement is the implement step's to take. The plan carries it as a gate rather than a claim.
- Whether `DevWinUI` 11.2.0 opens the three dialogs, including a dialog opened while another is open. Step 2.1 reverts the pin if not.
- The exact table set the rename will touch, because the tool's dry run is the authority and this run's counts only bound it.
