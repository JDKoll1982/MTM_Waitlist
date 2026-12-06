# Dependency and Modernization for the Generic Work Center and New Request Workflows

**Source**: Dependency_Assessment/2026-11-29-generic-workflows-full/DEPENDENCY_AND_MODERNIZATION_SPECIFICATION.md

## Overview

A read-only modernization audit of the two request workflows in this application ended in an approval register of 24 proposals, every one approved by the application owner. This feature realizes all 24. It modernizes the dependency, corrects two places where the application tells the operator something untrue, reduces waiting on the two hottest screens, brings four screens up to the localization standard the rest of the wizard already meets, moves one business rule where a test can reach it, closes the database artifact and deployment tool gaps the convention export surfaced, and corrects the AI instruction file so an agent is not told to move views that are correct where they are.

Nothing here adds a workflow, a screen or a state. The user-visible outcomes are: a request that is refused only when it should be, a duplicate caught no matter which workstation raised the first one, screens that answer sooner, one language standard across a single wizard, and a repository whose own rules hold inside the two workflows it cares most about.

## User Scenarios & Testing

### User Story 1 - The submit decision is true (Priority: P1)

**Proposals**: MOD-001, DB-001

An operator fills a New Request draft from a work center's current job, then submits. The submit step checks that the work center's job is still the job the draft was filled from, and refuses with the existing message only when the two are provably different. In the same act, the application asks the store whether an active request already exists for the same building, work center, item and input value, so a duplicate raised a minute ago at another workstation is refused rather than accepted twice.

**Why this priority**: The current guard compares the work center with itself and cannot fail, while its message claims a check nobody performed. The current duplicate check reads a dictionary that never sees another workstation. Both are false assurances on the one action that creates plant work.

**Independent Test**: Submit three drafts against a controlled store: one whose work center job has changed, one whose availability read fails, and one that duplicates an active request created by a second client. The first is refused, the second is accepted, the third is refused with the existing duplicate result.

**Acceptance Scenarios**:

1. **Given** a draft filled from job A and a work center now running job B, **When** the operator submits, **Then** submission is refused with the existing message naming the job difference.
2. **Given** a draft and an availability read that fails or returns no job, **When** the operator submits, **Then** submission is allowed and the operator sees no new failure state.
3. **Given** an active request for the same building, work center, item and input value raised by a different client, **When** the operator submits the same values, **Then** submission is refused with the existing duplicate result.
4. **Given** a duplicate read that fails, **When** the operator submits a legitimate request, **Then** the request is accepted.

### User Story 2 - The two hottest screens answer sooner (Priority: P1)

**Proposals**: PERF-001, PERF-002, PERF-003

The work-center screen of the New Request wizard draws its pictures from one batched lookup instead of one lookup per work center. The generic part step starts its two independent reads together and returns when the slower has answered, instead of waiting for the sum of both. Where an already-asynchronous read is wrapped in a thread-pool hop, the wrapper is removed only on a path where a measurement shows it is safe, and stays where a measurement shows a stall.

**Why this priority**: The work-center screen is the first screen of the wizard and pays one round trip per work center before it can draw. The part step is the generic workflow's busiest step and pays two waits where one would do. Both are pure latency the operator feels on every request.

**Independent Test**: Load the work-center screen with several configured work centers and count picture lookups for that one load; time a part-step load and compare elapsed against the slower of its two reads.

**Acceptance Scenarios**:

1. **Given** five configured work centers, **When** the work-center screen loads, **Then** one batched picture lookup is issued for the whole screen.
2. **Given** a work center with no configured picture, **When** the screen loads, **Then** the existing default picture is shown.
3. **Given** a part step whose Visual read takes longer than its floor read, **When** the step loads, **Then** it completes in about the Visual read's time, not the sum.
4. **Given** either read failing to answer, **When** the part step loads, **Then** the step reports unavailable.
5. **Given** a reachable Visual system that returns no rows, **When** the part step loads, **Then** the empty answer is treated as an answer, not a failure.

### User Story 3 - The part rule is governed by a test (Priority: P1)

**Proposals**: DEV-004

The rule that a typed part number is accepted only when a source names exactly that number, and refused otherwise, currently lives in a page code-behind that the test project cannot reach. The rule moves to a place the tests can call. The page keeps event wiring only. The behaviour is identical before and after: the same typed numbers are accepted, the same ones are refused.

**Why this priority**: This is a real business rule deciding whether the floor may proceed with a part. It is also the only rule in the two workflows that its own text admits no test covers. A rule nobody can test is a rule that can regress silently.

**Independent Test**: Exercise the moved rule with an exact match, a contains-only match, no match, and a failed read, and compare every outcome with the page's behaviour before the change.

**Acceptance Scenarios**:

1. **Given** a typed part number that a source names exactly, **When** the operator confirms it, **Then** it is accepted.
2. **Given** a typed part number that a source names only as a substring, **When** the operator confirms it, **Then** it is refused.
3. **Given** a typed part number that no source names, **When** the operator confirms it, **Then** it is refused.
4. **Given** a source read that fails, **When** the operator confirms a typed part number, **Then** the outcome matches today's behaviour for a failed read.

### User Story 4 - Source files inside the two workflows follow the repository's own rules (Priority: P1)

**Proposals**: DEV-002, DEV-005, DEV-006

Files in the two workflows that declare several public types are split to one type per file, named after the type, with one pair recorded as an accepted exception where splitting would force a rename. Four private static fields take the repository's `s_camelCase` form. One member that carries a duplicated documentation summary keeps a single accurate summary.

**Why this priority**: The repository already writes these rules down, and the owner chose deliberately to drain them inside these two workflows rather than leave them in a grandfathering backlog. The one-public-type rule is high priority in the register.

**Independent Test**: Read each file in scope and count the public types it declares; read the four named fields and check their casing; read the die-data member's summaries.

**Acceptance Scenarios**:

1. **Given** a file in the two workflows that declares two public types, **When** the split is complete, **Then** each type has its own file named after it.
2. **Given** the generic and non-generic pair sharing a name, **When** the split is complete, **Then** the pair is either renamed apart or recorded as an accepted exception in the same change.
3. **Given** the four named private static fields, **When** the rename is complete, **Then** each follows `s_camelCase` and no file outside those four has changed.
4. **Given** the die-data member that carries two summaries, **When** the change lands, **Then** it carries one summary describing what the member does.

### User Story 5 - Database artifacts are reversible (Priority: P1)

**Proposals**: DB-003

Two receiving procedures currently sit as loose single files beside newer procedures that use a folder with a create script and a rollback script. The two loose ones are repacked into the same convention, each with a rollback that restores the schema.

**Why this priority**: Without a rollback, a bad deployment of either procedure has no written way back, and the plant host keeps no binary logs to fall back on. The register rates this high.

**Independent Test**: Deploy both procedures, then run their rollbacks, and confirm the schema returns to its prior state.

**Acceptance Scenarios**:

1. **Given** either receiving procedure, **When** the artifact is inspected, **Then** it sits in a folder holding a create script and a rollback script.
2. **Given** a deployment of either procedure, **When** its rollback runs, **Then** the schema is restored.
3. **Given** the four regenerated aggregate scripts, **When** the change lands, **Then** none of them has gained a rollback sibling.

### User Story 6 - Table names read correctly, applied by a proven tool (Priority: P1)

**Proposals**: DB-002

Thirty-seven tables carry names that are not plural, spread across 76 artifact rows, the deployment tool's object catalogue, the mirror procedures, the seed ledgers, scripts and documents. They are renamed to plural snake_case by a purpose-built tool that first enumerates every reference it can find and reports every one it cannot classify. The tool is proved on a scratch database before any store is touched. The real rename lands last of everything and only through the repository's deployment command, which copies the database to a backup before its first statement.

**Why this priority**: The register rates this high and calls it the highest-risk item in the audit. The owner approved it with an explicit condition: build the tool and test it before touching a store. A half-applied rename is the least recoverable outcome available here.

**Independent Test**: Run the tool's dry run against the current tree and confirm the report is complete with nothing unclassified; rename a scratch database, deploy it, run the full suite, compare, restore; then rename the real artifacts and confirm no stale reference remains and the deployment tool reports no drift.

**Acceptance Scenarios**:

1. **Given** the rename tool, **When** it runs in dry-run mode against the current tree, **Then** it reports every reference it will change and every one it cannot, with nothing left unclassified.
2. **Given** a dry-run report with an unclassified reference, **When** the rename is considered, **Then** the rename does not begin and the report is the outcome.
3. **Given** a scratch database, **When** it is renamed, deployed, tested and compared, **Then** it deploys and reads identically to before the rename.
4. **Given** a completed rename, **When** the solution is searched for the old names, **Then** no stale reference remains and the deployment tool reports no drift.

### User Story 7 - The deployment tool's SQL is accounted for (Priority: P1)

**Proposals**: SEC-001

Seventeen SQL statements are written in C# inside the tool that backs up, diffs and deploys the plant schema. Each one is either moved behind a reviewed artifact where its shape allows, or recorded in the audit test's exclusion list with a written reason. The criterion is that every statement is accounted for, not that the count in code reaches zero.

**Why this priority**: The register rates this high. The tool is the one that protects the plant host, so the change must not weaken it, and a silent skip would be worse than the statements themselves.

**Independent Test**: Walk all seventeen statements and confirm each is either an artifact or an exclusion-list entry with a reason, then confirm the inline-SQL audit test passes and that backup, diff and deploy still work on a scratch database.

**Acceptance Scenarios**:

1. **Given** a statement that its shape allows to move, **When** the change lands, **Then** it lives behind a reviewed artifact.
2. **Given** a statement that cannot leave C#, **When** the change lands, **Then** the exclusion list carries it with a written reason.
3. **Given** the completed change, **When** the inline-SQL audit test runs, **Then** it passes for all seventeen accounted statements.
4. **Given** a statement that stays in code, **When** it is inspected, **Then** it still uses the existing quoting and escaping helper.

### User Story 8 - One object graph, and navigation that waits for data (Priority: P2)

**Proposals**: MOD-002, MOD-003, MOD-004, MOD-005

Screens hosted in a library are constructed by the dependency-injection container instead of reaching through a static locator, and no library holds a static service provider afterwards. Navigation offers an awaitable load that the navigation service waits for before it reports the navigation complete, so a screen's data exists when the screen is ready. A contract member that always answers "unavailable" and has no caller is deleted. The remaining un-awaited members outside the two workflows are converted, and the member that awaits asynchronous flow without the `Async` suffix is renamed.

**Why this priority**: These are correctness and maintainability items the register rates medium. They are prerequisites for each other, so they are told as one story but land as separate changes.

**Independent Test**: Navigate to every screen and confirm each is constructed by the container and still behaves; navigate to a screen whose load fails and confirm the application stays usable; confirm no library holds a static service provider and no non-handler un-awaited member remains.

**Acceptance Scenarios**:

1. **Given** a library-hosted screen, **When** it is navigated to, **Then** its instance comes from the container with its view model supplied.
2. **Given** a screen whose load is slow, **When** navigation completes, **Then** the data is already present.
3. **Given** a screen whose load throws, **When** navigation completes, **Then** the screen remains usable and the process does not terminate.
4. **Given** the deleted contract member, **When** the solution is searched, **Then** nothing references it and the module outside this change still compiles.
5. **Given** a non-handler member that awaited asynchronous flow, **When** the contract is finished, **Then** no non-handler un-awaited member remains and the renamed member carries the suffix at all its call sites.

### User Story 9 - One wizard, one language standard (Priority: P2)

**Proposals**: UX-001, DEV-001

Four New Request screens carry English text directly in their markup and several view models build English in code. All of it moves to the resource mechanism the other nine screens already use. An automated guardrail then fails when a new literal text element arrives without a resource identifier in either workflow.

**Why this priority**: The register rates the gap medium. The reason it matters is that one wizard showing two standards tells the operator the application was assembled rather than designed.

**Independent Test**: Inspect every text-bearing element in the two workflows for a resource identifier, confirm every identifier resolves in a shipped resource file, and reintroduce one literal to watch the guardrail fail.

**Acceptance Scenarios**:

1. **Given** a text-bearing element in either workflow, **When** it is inspected, **Then** it carries a resource identifier.
2. **Given** a resource identifier used in either workflow, **When** resources are resolved, **Then** it resolves in a shipped resource file.
3. **Given** text built in a New Request view model, **When** the change lands, **Then** it resolves through the resource mechanism.
4. **Given** one literal text element without a resource identifier, **When** the guardrail runs, **Then** it fails.
5. **Given** the four localized pages, **When** they are compared with before, **Then** layout, wording and behaviour are unchanged and only the source of the text differs.

### User Story 10 - Both workflows follow the design system (Priority: P2)

**Proposals**: DEV-003, UX-002

Every margin, padding and spacing value in the 24 named XAML files sits on the 0/4/8/12/16/24 scale. Every numeric font size becomes the type-ramp style that carries that size. The one literal colour becomes the theme brush that means it. Neither shell pins the navigation pane's display mode, so the pane adapts to window width. The two tooltip resource dictionaries are not touched.

**Why this priority**: The register rates the conformance item and the pane item medium. Taking the pane item is itself the owner's choice against the audit's recommendation, and the conformance item deliberately stops at the two workflows.

**Independent Test**: Re-run the convention export and confirm zero findings for these rules inside the 24 files, and unchanged findings in the two tooltip dictionaries; open both shells at compact and expanded width.

**Acceptance Scenarios**:

1. **Given** any of the 24 named files, **When** spacing values are read, **Then** every one sits on the 0/4/8/12/16/24 scale.
2. **Given** any of those files, **When** font sizes are read, **Then** no numeric size remains and each carries a type-ramp style.
3. **Given** those files, **When** colours are read, **Then** no literal colour remains and the theme brush is used.
4. **Given** the two tooltip resource dictionaries, **When** the change lands, **Then** they are byte-for-byte unchanged.
5. **Given** either shell at a compact width and at an expanded width, **When** it renders, **Then** the pane follows the window width and the shell renders.

### User Story 11 - The AI environment tells the truth and loads what it uses (Priority: P2)

**Proposals**: AI-001, AI-002, AI-003

The wireframe extension's hooks and its agent and skill files are removed, because no wireframe folder exists under any specification and UI design here runs elsewhere. The instruction files that state where XAML views live come to state the documented exception for library-hosted views. The four extensions that show no evidence of use each get a written finding recording whether they are intended for future use, with a recommendation.

**Why this priority**: The instruction correction is rated medium because an agent acting on it would move correct code. The other two are low. The correct instruction is what keeps every later session from undoing work.

**Independent Test**: List the loaded agents and hooks and confirm no wireframe surface remains; read both instruction files and confirm the exception is stated; read the four findings.

**Acceptance Scenarios**:

1. **Given** the AI surface after the change, **When** hooks and agents are listed, **Then** no wireframe hook or agent is loaded.
2. **Given** either instruction file, **When** the view-placement rule is read, **Then** it states that library-hosted views are the documented exception.
3. **Given** each of the four extensions that show no use, **When** the findings are read, **Then** a written finding records whether it is intended for future use and recommends an action.
4. **Given** a finding recommending removal, **When** the change lands, **Then** no extension has been removed under this item.

### User Story 12 - Dependencies are current (Priority: P3)

**Proposals**: DEP-001

One package is out of date. It is pinned forward by a single version edit, the solution is restored and built, and the three dialog paths that use it are opened and closed once.

**Why this priority**: The register rates it low. It is the only outdated package, no vulnerable or deprecated package exists, and it introduces no new dependency.

**Independent Test**: Read the central version file, run the package audit, build the solution, and open and close each of the three dialogs.

**Acceptance Scenarios**:

1. **Given** the central version file, **When** it is read, **Then** the package is pinned at its target version and no other package changed.
2. **Given** the solution, **When** it is built and the package audit runs, **Then** the build is clean and no vulnerable or deprecated package is reported for any of the 17 projects.
3. **Given** the running application, **When** each of the three dialogs opens and closes, **Then** none throws.

## Edge Cases

- The availability read succeeds but returns no job. Submission is allowed, because an unreadable or empty store must not refuse work the floor can raise today.
- The duplicate read times out at submit. The request proceeds. The operator is shown no new failure mode.
- Two operators submit the same values from different workstations within the same second. Both go through the store check; whichever the store reports second is refused.
- A work center's picture configuration is deleted while the work-center screen is loading. The default picture is drawn, exactly as today.
- The Visual system is reachable and returns zero rows. That is an answer, and the part step does not fall through to the mirror.
- The Visual system is unreachable and the mirror holds no cached row. The step reports unavailable.
- The floor read fails while the Visual read answers. The step reports unavailable, because either read failing to answer is a failure to answer.
- Navigation targets a screen whose view model the container cannot construct. The navigation fails visibly rather than leaving an empty frame.
- The same screen is navigated to twice in quick succession. The second load does not corrupt the first.
- A resource identifier is present in markup but the resource file lacks the key. The guardrail fails.
- The same resource identifier exists in both resource files with different text. The guardrail's resolution rule decides, and the finding is recorded.
- The rename tool meets a table name inside a string literal, a comment or a document. It reports the reference and classifies it rather than rewriting it blindly.
- The rename tool meets a reference it cannot classify. The rename stops there and the report is the outcome.
- A table name is also an ordinary English word in prose. The tool reports it as prose rather than as a reference, and the audit of the report confirms the call.
- A deployment is interrupted part-way through a rename. Recovery is from the backup the deployment command made before its first statement.
- A dialog is opened while another dialog is open. The target version must handle it; if it does not, the pin is reverted.
- A shell is driven at a width too narrow for its longest navigation label. The pane adapts and the label does not clip silently.
- A file to be split holds two types that reference each other. The pair is renamed apart or recorded as an accepted exception.
- A renamed static field would collide with an existing member name. The collision is resolved before the rename lands.

## Requirements

### Functional Requirements

**Submit decision**

- **FR-001**: At submit time the system MUST read the work center's current active job and compare it with the job the draft was filled from, and MUST refuse submission only when the two are proven different, using the existing refusal message.
- **FR-002**: When the active-job read fails or returns no job, the system MUST allow submission, and the operator MUST see no new failure state.
- **FR-003**: Before inserting a request, the system MUST ask the store whether an active request already exists for the same building, work center, item and input value, and MUST refuse with the existing duplicate result when one is found.
- **FR-004**: The existing in-memory duplicate check MUST be kept as a fast path ahead of the store check.
- **FR-005**: A failed duplicate read MUST be treated as no match and MUST NOT block, delay beyond its timeout, or otherwise alter the submission.
- **FR-006**: The store-side duplicate read MUST ship as a stored procedure with both `create.sql` and `rollback.sql` in the same change, MUST add no new privilege, and MUST use no dynamic SQL.

**Response time**

- **FR-007**: The work-center screen MUST resolve every work center's picture from one batched read per page load rather than one read per work center.
- **FR-008**: A work center with no configured picture, or a picture lookup that fails, MUST still draw the existing default picture.
- **FR-009**: The generic part step MUST start its Visual read and its floor read together and MUST complete once the slower of the two has answered, rather than after the sum; it MUST report unavailable when either read fails to answer, and an empty live Visual answer MUST count as an answer.
- **FR-010**: Where an already-asynchronous Visual read is currently started inside a thread-pool wrapper, the wrapper MUST be removed only for a path where a before-and-after measurement is recorded, and a path where a measurement shows a UI stall MUST keep the wrapper with that measurement recorded.
- **FR-011**: Where the plant Visual system cannot be reached to measure, the affected path MUST close as "measurement outstanding" rather than as done, and the wrapper MUST stay.

**Business rule placement**

- **FR-012**: The part screen's accept-or-refuse decision on a typed part number MUST be reachable from the view-model test project.
- **FR-013**: The accept-or-refuse behaviour MUST be unchanged: every input accepted before the change MUST be accepted after it, and every input refused before MUST still be refused.
- **FR-014**: The code-behind of the part screen, the line-card view and the status flyout MUST retain event wiring only.
- **FR-015**: The eleven single-statement click-forwarding handlers flagged by the convention export MUST be left unchanged, and the change MUST record why.

**Source file rules inside the two workflows**

- **FR-016**: Each file in the two workflows that declares more than one public type MUST be split to one public type per file named after the type, except that the generic and non-generic `GenericRequestStepResult` pair MAY instead be recorded as an accepted exception in the same change.
- **FR-017**: The four named private static fields MUST be renamed to the repository's `s_camelCase` form, and no file outside those four MUST change.
- **FR-018**: The member that carries a duplicated documentation summary MUST carry exactly one accurate summary.

**Database artifacts**

- **FR-019**: Each of the two receiving procedures that currently sit as a single file MUST be repacked into the folder convention with a `create.sql` and a `rollback.sql`, and the rollback MUST restore the schema.
- **FR-020**: The four regenerated aggregate scripts MUST NOT gain a rollback sibling.

**Table naming**

- **FR-021**: A rename tool MUST exist that enumerates every reference to each table across SQL artifacts, C# source, scripts, documents and specifications, and reports every reference it can change and every one it cannot classify.
- **FR-022**: The rename tool MUST be proved on a scratch database, by renaming, deploying, running the full test suite, comparing and restoring, before any store is touched, and the rename MUST NOT begin while the dry-run report leaves any reference unclassified.
- **FR-023**: The 37 non-plural table names MUST be renamed to plural snake_case across the artifact tree, the deployment tool's object catalogue, the mirror procedures, the seed ledgers and every script and document that names them.
- **FR-024**: Every table rename MUST reach a store only through `Database/DeployDatabase.cmd`, which copies the database to `{database}_backup` before its first statement.
- **FR-025**: After the rename, no reference to an old table name MUST remain anywhere in the solution, and the deployment tool MUST report no drift.

**Deployment tool SQL**

- **FR-026**: Each of the 17 SQL statements written in the deployment tool MUST be either moved behind a reviewed artifact where its shape allows, or recorded as a justified entry in the audit test's exclusion list with a written reason.
- **FR-027**: Success for this requirement MUST be that every statement is accounted for, and MUST NOT be defined as the count of statements in code reaching zero.
- **FR-028**: A statement that stays in code MUST keep its existing quoting and escaping helper, and MUST NOT gain a path where a request-supplied value becomes statement text.

**Object graph and navigation**

- **FR-029**: Every screen hosted in a library MUST be constructed by the dependency-injection container, and no library MUST hold a static service provider after the change.
- **FR-030**: Navigation MUST offer an awaitable load that the navigation service waits for before it reports the navigation complete.
- **FR-031**: The six New Request view models MUST load through the awaitable member instead of an un-awaited navigation method.
- **FR-032**: A load failure during navigation MUST leave the screen usable rather than terminating the process.
- **FR-033**: The step-data contract member that always answers "unavailable" and has no caller MUST be deleted, together with its implementation and its test doubles.
- **FR-034**: The remaining non-handler un-awaited members outside the two workflows MUST be converted to the awaitable form.
- **FR-035**: The member that awaits asynchronous flow without the `Async` suffix MUST be renamed at all its call sites.
- **FR-036**: The five genuine event handlers that the rule permits MUST be left unchanged.

  **Owner agreement recorded 2026-12-06.** The shipped code converted `GenericRequestPartPage`'s handlers from
  `async void` to `void` with `_ =` forwarding, which this requirement says must not happen. The owner reviewed the
  conversion and agreed to keep it, and closed the reconciliation task (T102) on that basis: the forwarding form is
  the accepted shape for these handlers in this feature, so the code and this requirement now say the same thing.
  The rule itself stands for every other file — the five handlers the rule permits are still left unchanged
  everywhere they were not part of this conversion.

**Localization**

- **FR-037**: Every text-bearing element in the two workflows MUST carry a resource identifier.
- **FR-038**: Every resource identifier used in either workflow MUST resolve in a shipped resource file.
- **FR-039**: Text currently built in code in the New Request view models MUST resolve through the resource mechanism.
- **FR-040**: An automated guardrail MUST fail when a literal text element arrives without a resource identifier in either workflow.

**Design system**

- **FR-041**: Every margin, padding and spacing value in the 24 named XAML files MUST sit on the 0/4/8/12/16/24 scale.
- **FR-042**: Every numeric font size in those files MUST be replaced by the type-ramp style that carries that size.
- **FR-043**: The one literal colour in those files MUST be replaced by the theme brush that means it.
- **FR-044**: `Styles/TooltipDeveloper.xaml` and `Styles/TooltipStandard.xaml` MUST NOT be changed, and their colour findings MUST stay recorded as false positives.
- **FR-045**: Neither shell MUST pin the navigation pane display mode, so the pane adapts to window width.

**AI environment**

- **FR-046**: The wireframe extension's hook entries and its agent and skill files MUST be removed, unless wireframes are planned for this release.
- **FR-047**: `.github/copilot-instructions.md` and `AGENTS.md` MUST state the documented exception for library-hosted views, so an agent is not told to move views that are correct where they are.
- **FR-048**: Each of `assess`, `harness`, `optimize` and `spectest` MUST have a written finding recording whether it is intended for future use, with a recommendation.

**Dependencies**

- **FR-049**: `DevWinUI` MUST be pinned to 11.2.0 in `Directory.Packages.props`.

## Proposal Coverage

Every proposal in the source register's section 19 appears once. Priority is the register's own rating.

| Proposal ID | Requirement(s) that cover it | Priority | Notes |
| --- | --- | --- | --- |
| DEP-001 | FR-049 | low | Only outdated package. Same dependencies as 11.1.0, so the existing Windows SDK pin stays valid. Release is one day old at audit time, so build and open each dialog. |
| MOD-001 | FR-001, FR-002 | medium | Today the work center is compared with itself and the guard cannot fail. Allow on unreadable is deliberate: blocking on an unreadable store was the reason an earlier fix was reverted. |
| MOD-002 | FR-029 | medium | Two locator paths today, one DI path after. Shared navigation path, so it lands alone with the full suite green. |
| MOD-003 | FR-030, FR-031, FR-032 | medium | Contract change is additive with a default implementation, so other modules compile unchanged. |
| MOD-004 | FR-033 | low | No caller, always answers unavailable. Deleting is preferred to implementing, which would create a second path to the same answer. |
| PERF-001 | FR-007, FR-008 | high | One picture read per work center on the first wizard screen. Default picture on miss and on failure is preserved. |
| PERF-002 | FR-009 | medium | Two independent reads currently summed. An empty live Visual answer stays a real answer. |
| PERF-003 | FR-010, FR-011 | low | Measurement-gated. Infor Visual was unreachable at audit time, so the measurement happens on the plant network, and an unmeasured path closes as outstanding. |
| UX-001 | FR-037, FR-038, FR-039 | medium | 31 literal strings across four pages plus English built in code. Layout, wording and behaviour unchanged. |
| DEV-001 | FR-040 | medium | Reuses the settings markup test's approach, extended to both workflows. |
| DEV-002 | FR-018 | low | Two stacked summaries on one member make the tooltip and IntelliSense show the wrong description. |
| DB-001 | FR-003, FR-004, FR-005, FR-006 | medium | Procedure and caller ship together with the rollback. A read failure must not block legitimate work. |
| AI-001 | FR-046 | low | Seven commands and four hook entries, with no wireframe folder in any of the 25 specs. |
| AI-002 | FR-047 | medium | Ten library-hosted pages plus one control contradict the blanket rule. The code is right and the instruction is incomplete. |
| AI-003 | FR-048 | low | Report only. Absence of artifacts is not proof of intent, so every conclusion may be "keep". |
| DEV-003 | FR-041, FR-042, FR-043, FR-044 | medium | Scope boundary: the 24 named files only. The 11 colour findings in the two tooltip dictionaries are false positives and stay. The two real colour findings outside these workflows stay backlog. |
| DEV-004 | FR-012, FR-013, FR-014, FR-015 | high | The rule moves, it does not change. Existing behaviour is the acceptance test. The 11 one-statement handlers stay as click-forwarding glue. |
| DEV-005 | FR-017 | medium | Four fields in files the audit already opens. The other 32 findings stay grandfathered. |
| MOD-005 | FR-034, FR-035, FR-036 | medium | Depends on MOD-003 for the awaited member. The five permitted event handlers stay. |
| DEV-006 | FR-016 | high | Approved against the audit's recommendation. D-4 grandfathers the rule and the guard reports 48 findings on it. The remaining 73 stay backlog. |
| UX-002 | FR-045 | medium | Approved against the audit's recommendation. The rule is not in this repository's own ruleset and a fixed rail is a design choice. Both shells change. |
| DB-002 | FR-021, FR-022, FR-023, FR-024, FR-025 | high | Approved with the owner's condition: the rename tool exists and is proved on a scratch database before any store is touched. 76 rows, 37 tables, one table with 95 references. Lands last of everything. |
| DB-003 | FR-019, FR-020 | high | The two loose procedures gain folders and rollbacks. The four regenerated aggregates deliberately do not. |
| SEC-001 | FR-026, FR-027, FR-028 | high | Approved against the audit's recommendation to keep the documented exclusion. The criterion is every statement accounted for, not zero statements in code. |

Coverage: 24 of 24 proposals traced. No proposal is deferred, rejected or unaddressed.

## Key Entities

- **Request** *(existing)*: a unit of plant work raised from either workflow. Key attributes: building, work center, item, input value, status, public identifier. It is the thing the duplicate check protects and the thing a retained-active state determines.
- **Work Center** *(existing)*: the area whose current active job a draft is validated against, and whose picture the wizard draws. Key attributes: identifier, current active job, configured picture.
- **Active Request Match** *(new read result)*: a zero-or-one answer from the store naming an existing active request for a given building, work center, item and input value. It is a read only; it creates nothing.
- **Picture Configuration** *(existing)*: per-scope picture overrides, read in batch for the work-center screen. Key attributes: scope, work center, picture path.
- **Table Artifact** *(existing)*: a named table definition in the database artifact tree, carrying a create script and a rollback script. Its name is what this feature changes.
- **Stored Procedure Artifact** *(existing)*: a named procedure in the artifact tree, carrying a create script and a rollback script.
- **Deployment Exclusion Entry** *(new record)*: a written justification for one SQL statement that stays in the deployment tool's code, held where the inline-SQL audit test reads it.
- **Convention Finding** *(existing)*: one row of the convention export, carrying a rule, a file, a line and a baseline. It is the measurement this feature reduces inside the two workflows and leaves elsewhere.
- **AI Surface Item** *(existing)*: an installed instruction file, agent, skill, hook or extension. Each removal under this feature carries its own evidence.

## Success Criteria

### Measurable Outcomes

- **SC-001**: A submission after the work center's job changed is refused with the existing message; a submission while the availability read fails is accepted. Both hold in one test run.
- **SC-002**: A duplicate raised by a second client is refused, and a failed duplicate read never blocks a submission. Both hold in one test run.
- **SC-003**: One work-center screen load issues one picture lookup for all work centers, down from one per work center.
- **SC-004**: The generic part step completes in about the slower of its two reads rather than their sum, measured with the existing timing test's method.
- **SC-005**: Zero un-awaited navigation loads remain in the two workflows, and zero non-handler un-awaited members remain in the solution.
- **SC-006**: Zero literal text elements without a resource identifier remain in either workflow, and 100 percent of identifiers resolve in a shipped resource file.
- **SC-007**: The localization guardrail fails when a literal is deliberately reintroduced, proved once and then removed.
- **SC-008**: Zero off-scale spacing values, numeric font sizes and literal colours remain in the 24 named files, and the two tooltip dictionaries are unchanged.
- **SC-009**: The part screen's accept-or-refuse outcomes match today's for all four cases: exact match, contains-only match, no match, failed read.
- **SC-010**: Every file in scope declares one public type, with the recorded exception present if the shared-name pair was not renamed.
- **SC-011**: The four static fields follow `s_camelCase`, and nothing outside their four files changed.
- **SC-012**: The die-data member carries one documentation summary.
- **SC-013**: Both receiving procedures carry a rollback that restores the schema, and the four aggregates still carry none.
- **SC-014**: The rename dry run accounts for every reference before any store is written, with zero unclassified.
- **SC-015**: A scratch database deploys and reads identically after the rename.
- **SC-016**: Zero stale references to the old table names remain, and the deployment tool reports no drift.
- **SC-017**: All 17 deployment-tool statements are accounted for, moved or justified, and the inline-SQL audit test passes.
- **SC-018**: The package is pinned at its target version, no other package changed, no vulnerable or deprecated package is reported for any of the 17 projects, and the three dialogs open and close.
- **SC-019**: Where FR-046's removal applies, no wireframe hook or agent remains loaded, and both instruction files state the view-placement exception. Wireframes are planned for this release (owner decision, 2026-12-05), so the removal half does not arise and the six wireframe agents stay.
- **SC-020**: A written finding exists for each of the four unmeasured extensions.
- **SC-021**: The full build is green and the full test suite passes, including all 18 architecture guardrail tests.
- **SC-022**: Nothing outside the 24 approved proposals changed behaviour.
- **SC-023**: A re-run of the convention export reports zero findings for every rule taken here, and the remaining counts match the recorded backlog.
- **SC-024**: Both shells render at a compact width and at an expanded width, with the pane following the window width.

### Verification tooling note (amended 2026-12-04)

The csharp-xaml-graph extension that produced `baseline/convention-violations.json` was updated after this
specification was written. The installed build is 0.8.2, and its generated AI resources were regenerated in this
repository on 2026-12-04 — the two skills, three instruction files and two hook files, plus the two prompt files the
extension installs beside them.

**SC-023 cannot be evidenced with this build.** The same headless command that wrote the baseline
(`node out/query.js <repo> --conventions`) returns no violations for any category, any rule and any named file,
while `--summary` and `--inspect` see all 895 C# files and 94 XAML files. An export of zero is not proof that the
findings are gone, so SC-023 stays outstanding and is evidenced until then only by the repository's own naming
guard. Re-running the export is the one step that closes it.

## Non-goals

- Every other workflow. The waitlist board, the setup module, the settings module and the startup flow were not researched and carry no proposal here.
- Reintroducing a code-graph or indexed-exploration MCP server, retired by owner decision.
- Any demo or mock mode.
- Adding inline SQL, or any bypass of the stored-procedure rule.
- Moving the generic request views into the app. The library placement is a documented decision; only the instruction that says otherwise is corrected.
- Removing the four extensions that show no evidence of use. They are investigated and reported only.
- Supply-chain security recommendations that could not be produced, because the tool could not run.
- The repository-wide convention backlog: 161 spacing findings, 65 font-size findings, 13 colour findings of which 11 are false positives and 2 are real, 41 thin-code-behind findings, 73 one-public-type findings, 32 static-field findings, and the four aggregate scripts.
- The 11 one-statement click-forwarding handlers inside the two workflows.
- Adding rollback siblings to the four regenerated aggregate scripts.
- Changing `Styles/TooltipDeveloper.xaml` or `Styles/TooltipStandard.xaml`.
- The three guard-report rules that the export restates and that owner decision D-4 already governs.

## Change-level rules

- No demo or mock mode may be reintroduced. Every data operation stays on a stored procedure, and every schema artifact ships `create.sql` with `rollback.sql`.
- No new project reference. The target framework, the Windows App SDK version and the Windows SDK package pin stay as they are; only the one package version in FR-049 changes.
- Views stay where they already live. The generic request pages remain in their library.
- Internal stores are read and written live. Only the external Visual reads may fall back to the mirror, and only on a settled unreachable verdict. A reachable but empty Visual answer is a real answer.
- One convention rule per change: the design-system work, the code-behind work, the static-field work, the one-public-type work and the async-contract work each land as their own commit, so a rule can be reviewed and reverted alone.
- Page construction through the container and the awaitable navigation load are separate changes, never interleaved, each with the full test suite green before the next begins.
- The awaitable navigation member is additive with a default implementation, so modules outside this change compile unchanged.
- The four localized pages keep their layout, wording and behaviour; only where the text comes from changes.
- The async-contract completion follows the awaitable navigation load, because it has nothing to implement until that member exists.
- The design-system work lands before the code-behind work, because both edit the same files and a visual regression must be attributable to one of them.
- The table rename lands last of everything.
- The table rename must not begin until its tool exists and has been proved on a scratch database. No hand rename, and no find-and-replace across the tree.
- Every write to a plant-host store goes through `Database/DeployDatabase.cmd`, which copies the database to `{database}_backup` before its first statement. The plant host keeps no binary logs.
- The `Task.Run` removal is measurement-gated. Where a measurement cannot be taken, the wrapper stays and the item closes as outstanding, not done.
- The deployment tool's SQL criterion is "every statement accounted for", never "count reaches zero".
- Each proposal is independently revertible. No proposal's rollback depends on another proposal's rollback.
- The design-system work, the pane change and the code-behind move alter how a value is expressed or where a rule lives, never what the screen does.

## Verification plan

1. Build the whole solution and run the full test suite, including all 18 architecture guardrail tests.
2. Prove the new and changed behaviour with focused tests: the submit guard against a changed job, an unchanged job and an unreadable provider; the duplicate check with a duplicate present, absent and unreadable; one batched picture lookup per screen load; the part step unavailable when either read fails; the moved part rule against its four cases; the localization guardrail failing on a deliberate literal.
3. Drive both workflows end to end in the running application at two window widths, confirming every screen renders and submits or refuses as specified.
4. Run the package audit for vulnerable, deprecated and outdated packages, and diff the result against the baseline so only the intended version moved.
5. Re-run the convention export and diff it against the baseline. Every taken rule's in-scope count reaches zero, and the remaining counts match the recorded backlog.
6. For the rename, review the tool's dry-run report, rename and deploy a scratch database, run the full suite, compare, and restore. Only then rename the real artifacts and confirm the deployment tool reports no drift.
7. For the deployment tool's SQL, run a backup, a diff and a deploy against a scratch database after each statement moves or is justified.
8. Confirm no rejected, deferred or unasked change was implemented.

## Assumptions

- Priority mapping: the register's high rating becomes P1, medium becomes P2, low becomes P3. A story carrying proposals of mixed rating takes its highest-rated proposal's priority, and the per-proposal rating stays in the coverage table.
- The source document's section 19 register is the authority for what was approved. No further owner decision is needed to proceed.
- Fail-open on an unreadable store is intended, not a compromise, for both the submit guard and the duplicate check.
- "In scope" for the convention work means the 24 named XAML files and the named code files, not the repository.
- The two real colour findings outside these workflows stay backlog, and the 11 findings inside the two tooltip dictionaries stay recorded as false positives.
- The table set is 37 tables across 76 artifact rows, as audited. If the dry run finds a different set, the tool's report governs and the difference is recorded rather than forced to match.
- **Wireframes are planned for this release** (owner decision, 2026-12-05). FR-046 makes its removal obligation conditional on the opposite — "unless wireframes are planned for this release" — so the obligation does not arise: the wireframe extension's hook entries, agents and skills stay, and the six agents restored in `3b36509f` are the planned tooling rather than an unrequested change. SC-019 is read the same way, because its removal half is the same condition.
- The four unmeasured extensions may each conclude "keep". Removal would be a separate change with its own approval.
- Where the audit states a behaviour must not change, today's behaviour is the specification, and a test that captures today's behaviour is the proof.
- No performance claim in this feature is a number. Every timing acceptance is stated as a method to be run on the plant network.

## Verbatim Constraints

These literals must match exactly.

- Package and version: `DevWinUI`, 11.2.0, pinned in `Directory.Packages.props`.
- Dialog surface exercised: `WindowedContentDialog`.
- New stored procedure: `sp_waitlist_request_active_match_get`, with parameters `p_building`, `p_work_center`, `p_item`, `p_input_value`.
- Existing procedures it sits beside: `sp_waitlist_request_insert`, `sp_waitlist_request_list`, `sp_waitlist_request_get`.
- Picture read being batched: `sp_config_images_locations_get`, with scope value `work_center`.
- Artifact convention: `create.sql`, `rollback.sql`.
- Deployment command: `Database/DeployDatabase.cmd`, backup name `{database}_backup`.
- Loose procedures to repack: `sp_Dunnage_Parts_Insert`, `sp_Dunnage_Types_Insert`.
- Tables named by the rename: `waitlist_requests_queue`, `config_settings_history`, `visual_part_matches_result`. Mirror tables follow `visual_<shape>_result` and `visual_<shape>_result_stage`.
- Deployment tool files holding statements: `AppliedSeedLedger.cs`, `DatabaseBackup.cs`, `Service_MySqlGateway.cs`, in project `MTM_Database_Deployment.Core`.
- Exclusion list owner: `InlineSqlAuditTests`.
- Deleted contract member: `IGenericRequestStepData.ReadPartsAsync`.
- Deleted locator: `GenericRequestPageServices`.
- Navigation contract and members: `INavigationAware`, `OnNavigatedTo`, `OnNavigatedToAsync`.
- Renamed member: `TryFlushLogStore` becomes `TryFlushLogStoreAsync`, at call sites `:620`, `:689`, `:784`.
- Fields taking `s_camelCase`: the two `EmptyTemplate` declarations, `CoilOrFlatstockItemCodes`, `PauseAfterTyping`, becoming `s_emptyTemplate`, `s_coilOrFlatstockItemCodes`, `s_pauseAfterTyping`.
- Accepted-exception candidate: the generic and non-generic `GenericRequestStepResult`.
- Pane attribute to remove: `PaneDisplayMode="Left"`, leaving the default `Auto`.
- Literal colour to replace: `#FF000000`.
- Spacing scale: `0/4/8/12/16/24`.
- Resource mechanism: `x:Uid`, `GetLocalized()`, `Strings/en-us/Resources.resw`, `MTM_Waitlist.GenericRequest/Strings/en-us/Resources.resw`.
- Untouched resource dictionaries: `Styles/TooltipDeveloper.xaml`, `Styles/TooltipStandard.xaml`.
- Instruction files: `.github/copilot-instructions.md`, `AGENTS.md`.
- Wireframe surface: `.specify/extensions.yml` hook entries, and the `speckit.wireframe.*` agent and skill files.
- Extensions to investigate: `assess`, `harness`, `optimize`, `spectest`.
- Guardrails that must stay green: `RetiredSymbolAuditTests`, `PageActivationAuditTests`, `ShellHostingAuditTests`, `InlineSqlAuditTests`.
