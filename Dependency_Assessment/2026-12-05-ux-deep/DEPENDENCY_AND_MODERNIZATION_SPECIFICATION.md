# Usability and Accessibility Modernization — Specification

**Workspace**: MTM_Waitlist (`JDKoll1982/MTM_Waitlist`)
**Feature input for**: `/speckit.specify`
**Created**: 5 December 2026
**Audit run**: `2026-12-05-ux-deep` (areas: `ux`; depth: deep; cadence: batch)
**Report**: `Dependency_Update_and_Modernization_Report.pdf`, same folder
**Report version**: 1.0

---

## 1. Overview

### Objectives

1. Make every state the application needs the person to notice perceivable without relying on colour alone, and
   without relying on a text change that assistive technology never announces.
2. Make the screens usable at the window size the plant floor actually runs, rather than at a development monitor's
   size.
3. Make the three multi-step flows behave the same way, so a person's place in a task is always visible and leaving a
   task is always possible.

### Scope

In scope: the user-interface behaviour of the WinUI 3 operator application and the shared controls it hosts — what a
person can see, hear, reach with a keyboard, and understand. Ten usability findings were raised; seven are approved
and are the implementation scope of this specification. Three await a decision and are recorded here but excluded
from scope.

Out of scope: dependency health, security, performance, architecture, tests, database, documentation and
localization. Those areas were not researched in this run and no finding about them appears in this document.

### How this document is to be used

It is input to `/speckit.specify`. It records what exists, what must change, what must not change, and how each
change is proven. It prescribes outcomes, not internals: where it names a file it is identifying the surface that
behaves wrongly, not dictating the mechanism.

---

## 2. Workspace Context

| Item | Value |
| --- | --- |
| Repository | `JDKoll1982/MTM_Waitlist` |
| Projects | 17 — the WinUI 3 application (`MTM_Waitlist.csproj`, the composition root), 13 `MTM_Waitlist.*` class libraries, the test project, the mock service console and the database deployment tool |
| Framework | .NET 10, `net10.0-windows10.0.19041.0` |
| UI framework | WinUI 3 (Windows App SDK), single host-managed window |
| XAML files | 94 (excluding build output) |
| Inventoried surfaces | 54 pages, 9 dialogs, 4 windows |
| Package management | Central versions in `Directory.Packages.props`; no `PackageReference` carries a version |
| Window minimum | 900 × 500 effective pixels (`MainWindow.xaml:9-10`) |
| Navigation | `NavigationService` / `NavigationViewService` / `PageService` by view-model full name; shell in `Module_Core/Views/ShellPage.xaml` |
| Theme | Light, dark and system, through `ThemeSelectorService` |
| Localization | `Strings/en-us/Resources.resw` with `"Key".GetLocalized()` and `x:Uid` in 33 XAML files |

### What already works and must survive

These are the reason the specification is narrow. None of them may be regressed by any approved change:

* **Accessible naming is near-complete.** 173 `AutomationProperties.Name` occurrences across 54 XAML files; only one
  icon-only button in the application lacks a name (addressed by UX-009).
* **The waitlist is already filtered, sorted and live.** A building scope, a "my work centres" toggle in the shell
  header, a remembered sort order, and a reload when the store changes.
* **Dialogs were standardized** in an earlier completed feature: one shared set of message kinds, owner-centred
  windows, and a fixed action order.
* **The wizard pages use the Windows type scale** (`SetupPageTitleStyle` derives from `TitleTextBlockStyle`), and the
  settings pages use the toolkit settings card.
* **The shell deliberately has one navigation display mode and no breakpoint thresholds.** A pane that grows when the
  window crosses a width takes that width out of the page. Do not reintroduce display modes.
* **A page fills the window.** A content-width audit test forbids a page-level width cap, a non-stretch root, and a
  page-level horizontal scroller. No approved change here may reintroduce any of them.
* **Long card titles scroll rather than truncate**, through the shared one-line scrolling control.

---

## 3. Dependency Inventory

No dependency was reviewed in this run: the agreed scope was `ux` only. The inventory below is context for
compatibility only, not a subject of any proposal.

| Dependency (declared centrally) | Role | Change proposed |
| --- | --- | --- |
| `Microsoft.WindowsAppSDK` / WinUI 3 | Application UI framework | None |
| `CommunityToolkit.Mvvm` | `ObservableRecipient`, `[ObservableProperty]`, `[RelayCommand]` | None |
| `CommunityToolkit.WinUI.Controls.SettingsControls` | Settings cards and expanders | None |
| `DevWinUI` | One-line scrolling text control, window helpers | None |
| `WindowsSdkPackageVersion` pin (`Directory.Build.props`) | Supplies the runtime `DevWinUI` is compiled against | None |

No package is added, removed or upgraded by this specification. Every approved change is achievable with the
framework and packages already referenced.

---

## 4. Approved Dependency Updates

None. No dependency update is proposed by this run.

---

## 5. Existing Custom Functionality

Every approved proposal replaces or completes a hand-built mechanism. The current implementation is listed so the
planner can see exactly what is being changed.

| Ref | Path | Current behaviour | Limitation | Reason to modernize | Current decision |
| --- | --- | --- | --- | --- | --- |
| UX-001 | `Module_Startup/Views/SignInPage.xaml:241-256` | A failed sign-in is a `Border` with a critical background colour containing one sentence | Appears silently: no live-region announcement, focus does not move | The one moment the application needs the person to act is communicated only visually | Approved |
| UX-001 | `Module_Mock/Views/ReadStatusIndicator.xaml:19-29` | An information bar states that cached data is in use, with the age of the data | `IsTabStop="False"`, no live-region announcement | An operator can act on stale data without being told it is stale | Approved |
| UX-001 | Page-family unavailable bars (for example `WaitlistViewPage.xaml:143-160`) | A store-unavailable bar with a Retry action | Appears silently to assistive technology | The screen has stopped being able to work; the person is not told | Approved |
| UX-002 | `ViewModels/ShellViewModel.cs:462-514` | Header title and step strip published for Setup and New Request only; everything else hides progress and clears the title | The generic request flow shows a blank header for its whole length | Three flows, three behaviours | Approved |
| UX-003 | `Module_Core/Views/ShellPage.xaml:31-200`, `:498-519` | Six or seven steps at a fixed 120 px in a horizontally scrolling band; current step differs by fill colour only | 720–840 px of strip against roughly 528 px of page at the supported minimum; nothing scrolls the current step into view | The person's place in the task can be invisible | Approved |
| UX-004 | `Styles/Thickness.xaml:28`, applied at `ShellPage.xaml:721` | One fixed 56 px side inset on the page host | Consumes 112 of roughly 640 px of content width at the supported minimum | More than a fifth of the usable width goes to empty margin on the screen the plant uses | Approved |
| UX-005 | 12 sites in 10 files, for example `NewRequestPartSearchPage.xaml:98` | The chosen tile is marked by a 2 px accent border only | Not perceivable without colour vision | A wrong part, work centre or die can be sent to the floor on the strength of an unperceived choice | Approved |
| UX-006 | `Module_Settings/Views/ImageOverrideEditorControl.xaml.cs:73` | Per-row Reset applies immediately, while "Reset all" at `:69` asks first | Inconsistent, and destructive without a prompt | Contradicts the shared destructive-confirmation rule | Pending |
| UX-007 | The ten `NewRequest*` step pages | Back and Continue only; no Cancel | Leaving a mistaken request costs one Back per step | The busiest flow has no exit | Approved |
| UX-008 | `NewRequestPartSearchPage.xaml:42`, `:116-121` | Search field is not focused on arrival; search runs from a button; no Enter accelerator anywhere in the repository | Two gestures where a scanner needs one | The picker screens are driven by a keyboard that is really a barcode scanner | Pending |
| UX-009 | `Module_Shared/Controls/ClickToEnlargeImageView.xaml:92-104` | Close button has an automation id but no accessible name | Announced as "Button" | The only unnamed icon-only button in the application | Approved |
| UX-010 | `Module_Waitlist/Views/WaitlistViewPage.xaml` | No text search; filter by building and work centres, and a remembered sort, exist | Nothing narrows the queue to one request by part, job or person | A card is at least 136 px tall, so a screenful is four or five requests | Pending |

### Classifications

| Ref | Classification |
| --- | --- |
| UX-001 | ADD (platform capability) |
| UX-002 | COMPLETE (existing mechanism extended to a third flow) |
| UX-003 | MODERNIZE |
| UX-004 | MODERNIZE |
| UX-005 | ADD (non-colour signal alongside the existing one) |
| UX-006 | CONSOLIDATE |
| UX-007 | ADD |
| UX-008 | ADD |
| UX-009 | COMPLETE |
| UX-010 | ADD |

---

## 6. Approved Replacements

Only UX-001, UX-002, UX-003, UX-004, UX-005, UX-007 and UX-009 are in scope.

### UX-001 — Announce refusals and data-state changes

* **Existing solution**: three visual-only status surfaces (sign-in refusal, cached-data notice, store-unavailable
  bar).
* **Replacement**: each surface is a live region, so text that appears is announced by the platform accessibility
  layer; the shell's status notice remains a notice rather than a control but is reachable by keyboard.
* **Package or API**: the platform's live-region support on the text element
  (`AutomationProperties.LiveSetting`), documented in Microsoft's accessibility guidance.
* **Version**: shipped with the framework already referenced.
* **Alternatives considered**: (1) moving focus to the message — rejected, it removes the cursor from a PIN box
  mid-entry and Microsoft's guidance prefers a live region for a status string; (2) raising the sign-in refusal as a
  standard message dialog — rejected, a modal interruption for a mistyped PIN is disproportionate; (3) doing nothing —
  rejected, the application is unusable in these states for a screen-reader user.
* **Comparison**: live region — no new dependency, works with any screen reader, no flow change, small effort. Focus
  move — changes entry flow, larger regression risk. Dialog — heavier interaction.
* **Benefit**: accessibility (the difference between usable and not), stability (fewer repeat attempts, fewer
  decisions on stale data).
* **Risk**: an assertive announcement can interrupt speech; only the sign-in refusal warrants assertive.
* **Compatibility**: a XAML property on existing controls; no framework change.
* **Dependencies**: none.
* **Effort**: small.
* **Approval**: APPROVED.

### UX-002 — Header title and step progress on the generic request flow

* **Existing solution**: the shell publishes a title and a step strip for two flows and clears both for the generic
  request pages.
* **Replacement**: the generic flow publishes the same title and progress, from the step list its own flow rules
  already define.
* **Package or API**: existing `ShellViewModel` publishing path and `HeaderStep` model.
* **Alternatives considered**: (1) a step strip inside each generic page — rejected, duplicates the header three ways;
  (2) a static per-page title only — rejected, it leaves the person without progress; (3) doing nothing — rejected,
  the flow is the only one with no orientation.
* **Benefit**: orientation, learnability, consistency.
* **Risk**: the generic flow has optional steps; a fixed step list would misreport progress. The list must follow the
  path actually taken.
* **Compatibility**: no new dependency; the shell's existing publishing contract is extended.
* **Dependencies**: UX-003 (the settled strip design).
* **Effort**: small to medium.
* **Approval**: APPROVED.

### UX-003 — The whole step list visible, and the current step identifiable without colour

* **Existing solution**: fixed-width step templates inside a horizontally scrolling band.
* **Replacement**: the strip sizes itself to the width available so every step is visible without scrolling at the
  supported minimum, and the current step carries a signal other than fill colour.
* **Owner amendment (recorded verbatim)**: *"Approved but not scroll, it should be visible."* Scrolling the current
  step into view is explicitly not the accepted fix.
* **Alternatives considered**: (1) scroll the current step into view — rejected by the owner; (2) keep 120 px and
  shrink the text — rejected, unreadable at 180 percent; (3) reduce the strip to "Step 3 of 7 — Part" at narrow widths
  — viable fallback if the full row cannot be made legible; (4) show every step but wrap to two rows — viable, changes
  the header height.
* **Benefit**: orientation at the size the plant runs; accessibility; fewer abandoned wizards.
* **Risk**: about 75 px per step at the minimum; the label question ("Dunnage & Scrap") must be answered before the
  code. Layout must stay on the 4-px grid and use theme brushes only.
* **Compatibility**: markup only; the step state stays the existing model.
* **Dependencies**: UX-004 (the strip sizes against the width the gutter change releases).
* **Effort**: medium.
* **Approval**: APPROVED.

### UX-004 — Responsive shell gutter

* **Existing solution**: one fixed 56 px side inset on the page host.
* **Replacement**: 24 or 32 px at small window widths, 56 px above the threshold.
* **Alternatives considered**: (1) keep 56 everywhere — rejected, it wastes a fifth of the width where it matters most;
  (2) narrow the navigation pane instead — rejected, the pane width is a recorded decision that keeps the page width
  tied to the window; (3) remove the inset entirely — rejected, the page would touch the window edge.
* **Benefit**: about 64 px more page width at the minimum size (roughly 12 percent) on every page.
* **Risk**: a threshold that changes the gutter can produce a visible jump while dragging; choose a threshold clear of
  the sizes in use.
* **Compatibility**: must not introduce a page-level width cap, a non-stretch root or a page scroller — the
  content-width audit test forbids all three and this change needs none of them.
* **Dependencies**: none. Must land before UX-003.
* **Effort**: small.
* **Approval**: APPROVED.

### UX-005 — Mark the chosen tile with more than an outline

* **Existing solution**: a 2 px accent-coloured border, in twelve places across ten files.
* **Replacement**: the same outline plus a non-colour signal — an icon glyph from the font already in use, or a short
  caption in an existing style — applied through the shared card template and the page templates.
* **Alternatives considered**: (1) a thicker outline — rejected, still colour-only; (2) a filled background — rejected,
  conflicts with the card surface and with the picture-backed cards; (3) relying on the accent colour as brand —
  rejected, brand is not a selection signal.
* **Benefit**: error prevention on the highest-consequence choices in the application; accessibility.
* **Risk**: a glyph must not displace text inside a fixed 150 px card.
* **Compatibility**: markup and one shared style; no dependency.
* **Dependencies**: none.
* **Effort**: small.
* **Approval**: APPROVED.

### UX-007 — One way out of the wizard

* **Existing solution**: Cancel on the first step and on the result page only.
* **Replacement**: one Cancel action on every New Request step, returning to the waitlist, asking first when anything
  has been entered.
* **Alternatives considered**: (1) leave Back as the only exit — rejected, one interaction per step; (2) a Cancel with
  no guard — rejected, it discards entered work; (3) a global keyboard shortcut only — rejected, undiscoverable.
* **Benefit**: data-entry efficiency; fewer half-finished requests.
* **Risk**: the guard is the entire value; it must name what would be lost.
* **Compatibility**: uses the shared confirmation already present; no dependency.
* **Dependencies**: none.
* **Effort**: medium.
* **Approval**: APPROVED.

### UX-009 — Name the picture overlay's close button

* **Existing solution**: an icon-only close button with an automation id and no accessible name.
* **Replacement**: the button carries an accessible name that states its action.
* **Alternatives considered**: (1) add a visible label — rejected, the overlay is deliberately chromeless; (2) leave it
  to Escape — rejected, an undiscoverable exit is not an accessible one.
* **Benefit**: accessibility.
* **Risk**: none.
* **Compatibility**: one attribute.
* **Dependencies**: none.
* **Effort**: trivial.
* **Approval**: APPROVED.

---

## 7. File-Level Change Requirements

Mandatory unless marked optional. Every row names its owning proposal.

| # | Path | Existing implementation | Required modification | Owning proposal | Mandatory | Expected outcome | Approval |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | `Module_Startup/Views/SignInPage.xaml` | Critical-coloured message strip, silent | The refusal is announced when it appears | UX-001 | Yes | A screen reader speaks the refusal on a failed sign-in | UX-001 |
| 2 | `Module_Mock/Views/ReadStatusIndicator.xaml` | Warning bar, `IsTabStop="False"`, silent | The notice is announced politely when it appears and is reachable by keyboard without becoming a control | UX-001 | Yes | An operator is told when cached data is in use, including by a screen reader | UX-001 |
| 3 | Page-family unavailable bars, e.g. `Module_Waitlist/Views/WaitlistViewPage.xaml`, `MTM_Waitlist.GenericRequest/Controls/GenericRequestStepFrame.xaml` | Unavailable bar with Retry, silent | Announced when it appears; the Retry remains the action | UX-001 | Yes | No screen can become unusable without saying so | UX-001 |
| 4 | `ViewModels/ShellViewModel.cs` | Two flows publish header progress; a third falls through to a blank header | The generic request flow publishes title and progress like the other two | UX-002 | Yes | Every generic request page shows where the person is | UX-002 |
| 5 | `Module_Core/Views/ShellPage.xaml` | Fixed 120 px step templates in a scrolling band; colour-only current step; fixed 56 px inset | Steps size to the available width with the whole list visible; current step marked without colour; the inset follows the window width | UX-003, UX-004 | Yes | All steps visible and the current one identifiable in grey-scale at 900 px wide | UX-003 / UX-004 |
| 6 | `Styles/Thickness.xaml` | Single `NavigationViewPageContentMargin` of 56 on each side | A small-window variant on the shared spacing scale | UX-004 | Yes | The page gains about 64 px at the minimum window | UX-004 |
| 7 | `Module_Waitlist/Views/NewRequestPartSearchPage.xaml` | Accent outline only on the chosen part | Outline plus a non-colour signal | UX-005 | Yes | The chosen part is identifiable without colour | UX-005 |
| 8 | `Module_Waitlist/Views/NewRequestWorkCenterPage.xaml` | Accent outline only, two places | As row 7 | UX-005 | Yes | As row 7 | UX-005 |
| 9 | `Module_Waitlist/Views/NewRequestDiePage.xaml`, `NewRequestDunnagePage.xaml`, `NewRequestJobTypePage.xaml`, `NewRequestComponentPage.xaml` | Accent outline only | As row 7 | UX-005 | Yes | As row 7 | UX-005 |
| 10 | `Module_Setup/Views/SetupWorkCenterPage.xaml` | Accent outline only, two places | As row 7 | UX-005 | Yes | As row 7 | UX-005 |
| 11 | `MTM_Waitlist.GenericRequest/Views/GenericRequestCategoryPage.xaml`, `GenericRequestDiePage.xaml` | Accent outline only | As row 7 | UX-005 | Yes | As row 7 | UX-005 |
| 12 | `Styles/PartPictureCardTemplate.xaml` | Accent outline only on the shared card | As row 7, so every consumer inherits it | UX-005 | Yes | As row 7 | UX-005 |
| 13 | The ten `NewRequest*` step pages and their view models | Back and Continue only | One Cancel action, guarded when anything has been entered | UX-007 | Yes | A mistaken request can be abandoned in one action from any step | UX-007 |
| 14 | `Module_Shared/Controls/ClickToEnlargeImageView.xaml` | Close button unnamed | Accessible name added | UX-009 | Yes | The close action is announced | UX-009 |
| 15 | `Strings/en-us/Resources.resw` | Existing key set | Keys for any new visible text (step label, cancel caption, discard question, selection caption if used) | UX-003, UX-005, UX-007 | Yes | No visible sentence is a literal | UX-003 / UX-005 / UX-007 |

Optional, recorded but not required: a markup test that pins the non-colour selection marker, so a later change cannot
silently return the application to a colour-only signal.

---

## 8. Cross-Project Changes

| Change | Shared component | Projects | Note |
| --- | --- | --- | --- |
| Shell header and page host | `Module_Core/Views/ShellPage.xaml`, `ViewModels/ShellViewModel.cs` | Application | Reaches every page; two proposals touch the same templates and should not be planned in parallel |
| Shared spacing resource | `Styles/Thickness.xaml` | Application | A second value on the existing scale; nothing else reads it differently |
| Shared selection marker | `Styles/PartPictureCardTemplate.xaml` | Application | Consumers inherit by resource reference |
| Shared picture control | `Module_Shared/Controls/ClickToEnlargeImageView.xaml` | `MTM_Waitlist.Shared` consumers | One attribute |
| Shared message set | The existing `MTM_Waitlist.Shared` dialog entry point | Application, Startup, Mock service | UX-007 uses it; no change to it |
| Live-region treatment | Each affected page/control | Application, Startup, Mock | No shared class is introduced; the property is per surface |

No project is added, removed or re-referenced.

---

## 9. AI Development Environment

Not assessed in this run. The AI development environment — instructions, agents, prompts, skills, MCP servers,
extensions, retrieval, navigation, context and permission requirements — was outside the agreed scope.

**Installed**: unchanged by this run (no configuration was read for judgement and none was modified).
**Proposed**: nothing.

---

## 10. Security Requirements

Not assessed in this run. No vulnerability, package trust, licensing or credential finding is made or implied.

Two constraints do apply to the approved work: no change may add a control that can reveal a secret value, and no
change may move a stored credential or connection setting. None of the approved proposals touches either.

---

## 11. Performance Requirements

Not assessed in this run; no performance claim is made.

The approved work must not regress perceived responsiveness. Specifically: UX-002 must not add a store read to page
navigation; UX-003 and UX-004 are layout-only; UX-007's guard must not block the UI thread; UX-005 must not add work
inside an item template beyond a static glyph.

---

## 12. UX and Maintainability Requirements

### UX requirements (in scope)

* **UX-R1**: Every state the application needs a person to act on is perceivable without colour vision and is
  announced by assistive technology when it appears.
* **UX-R2**: Every multi-step flow shows its name and the person's place in it.
* **UX-R3**: Every step of every flow is visible without horizontal scrolling at the smallest supported window.
* **UX-R4**: Every multi-step flow can be left in one action from any step, with a guard when work would be lost.
* **UX-R5**: Every control a person can operate carries an accessible name.

### Maintainability requirements

* One selection marker, not twelve variants.
* One Cancel action, not ten code-behind handlers.
* The step strip is defined once and consumed by all three flows.
* No new abstraction is introduced for a single call site.

### Explicitly protected behaviour (must not change)

| Behaviour | Why it must survive |
| --- | --- |
| The waitlist shows no row-selection highlight | Deliberate: selection exists only so Shift-click can enlarge a picture; the colours were removed on purpose |
| A page fills the window; no width cap | Enforced by a test; a cap made the page narrower than its window |
| Long card titles scroll rather than truncate | The shared one-line scrolling control exists for exactly this |
| One navigation display mode, no width thresholds | A pane that grows takes width from the page |
| The waitlist reloads when the store changes | Removing it would make the queue stale |

---

## 13. Architecture and Compatibility Requirements

* **A1**: No XAML view is added to a class library that does not own the flow.
* **A2**: No explicit `<Page>` item is added to a project file (SDK default globs already include them).
* **A3**: Any view model, XAML and dependency-injection registration change lands in one pass; no class is orphaned.
* **A4**: The shell's existing publishing contract for header text and steps is extended, not replaced.
* **A5**: The content-width audit test keeps passing unchanged.
* **A6**: The application still builds and runs on the current framework and package set; no dependency is added.
* **A7**: All new visible text is resource-backed.

---

## 14. Implementation Plan

Phases are ordered so each builds on a settled predecessor. Only approved work appears.

### Phase 1 — Perception (no flow change)

| Step | Proposals | Objective | Changes | Prerequisites | Completion criteria |
| --- | --- | --- | --- | --- | --- |
| 1.1 | UX-009 | Name the overlay close button | Row 14 of section 7 | None | The build's accessibility tests pass; the name is present |
| 1.2 | UX-005 | Non-colour selection marker | Rows 7–12 | None | All twelve sites show the marker in light, dark and high contrast |
| 1.3 | UX-001 | Live-region announcements | Rows 1–3 | None | Narrator speaks a refused sign-in, a forced cached read and an unavailable bar |

### Phase 2 — Width at the plant floor

| Step | Proposals | Objective | Changes | Prerequisites | Completion criteria |
| --- | --- | --- | --- | --- | --- |
| 2.1 | UX-004 | Responsive inset | Rows 5 (inset part), 6 | None (before 2.2) | At 900 px wide the page column grows by about 64 px; at 1280 unchanged; content-width test passes |
| 2.2 | UX-003 | Strip fits and current step is not colour-only | Row 5 (strip part), 15 (step label if shortened) | 2.1 | All six or seven steps visible with no horizontal scrolling at 900 px; current step identifiable in grey-scale |

### Phase 3 — Flow

| Step | Proposals | Objective | Changes | Prerequisites | Completion criteria |
| --- | --- | --- | --- | --- | --- |
| 3.1 | UX-002 | Generic flow header and progress | Row 4, 15 | 2.2 | Every generic request page shows the flow name and the current step |
| 3.2 | UX-007 | One way out of the wizard | Rows 13, 15 | None (may run beside 3.1) | Cancel present on every New Request step; the guard names what would be lost |

### Phase dependencies in one line

`UX-004 → UX-003 → UX-002`; `UX-001`, `UX-005`, `UX-009` independent of everything; `UX-007` independent of the
header work but shares the shared message set.

---

## 15. Testing and Verification Strategy

| Kind | Method | Applies to |
| --- | --- | --- |
| Build | `dotnet build MTM_Waitlist.sln` | All |
| Existing guardrails | `dotnet test MTM_Waitlist.Tests/MTM_Waitlist.Tests.csproj` — accessibility surface, shell hosting, content width, dialog contract tests | All |
| Window sizes | Resize to 900, 1067 and 1280 px wide at 100, 150 and 180 percent scaling | UX-003, UX-004 |
| Themes | Light, dark, high contrast | UX-003, UX-005 |
| Assistive technology | Narrator over a refused sign-in, a forced cached read and an unavailable screen | UX-001, UX-009 |
| Driven walk-through | The repository's UI Automation scripts | UX-002, UX-003, UX-007 |
| Behavioural regression | The same request raised before and after, with the same answers | UX-002, UX-007 |
| Markup test (optional) | Assert the non-colour marker exists on the shared card template | UX-005 |

Nothing is validated by reading a diff. Layout claims are proven by resizing the running window; accessibility claims
by running a screen reader.

---

## 16. Acceptance Criteria

Checkable items only.

1. A failed sign-in is announced by Narrator without the person moving focus.
2. A cached-data notice is announced when it appears and does not interrupt mid-sentence.
3. Every store-unavailable screen announces itself and its Retry is reachable by keyboard alone.
4. Every generic request page shows the flow's title and the person's current step.
5. At 900 px window width all steps of both other flows are visible with no horizontal scrolling.
6. The current step is distinguishable with the display in grey-scale.
7. At 900 px window width the page's content column is at least 60 px wider than before the change.
8. At 1280 px window width the page gutters measure what they do today.
9. Every one of the twelve tile sites shows a non-colour selection signal.
10. The chosen tile is identifiable in light, dark and high contrast.
11. Every New Request step offers Cancel; cancelling after entering something asks first and names what is lost.
12. Cancelling a request with nothing entered returns to the waitlist without a prompt.
13. The picture overlay's close button is announced with its purpose.
14. No new visible sentence is a literal; every new string resolves from the resource file.
15. `dotnet build` succeeds and every existing audit test passes.
16. The page-level content-width rules still hold: no width cap, no page-level horizontal scroller.
17. No package reference is added or changed.
18. No rejected, deferred or pending proposal (UX-006, UX-008, UX-010) is implemented as part of this work.

---

## 17. Risks and Constraints

| Risk | Effect | Mitigation |
| --- | --- | --- |
| Compressed step labels become unreadable | The step strip loses the value it was added for | Decide between a shorter label set, two-line labels and a compact "3 of 7 — Part" fallback before coding |
| Gutter threshold produces a visible jump | The UI appears to flicker while a window is dragged | One switch at a threshold clear of the sizes in use; verify by dragging |
| Cancel becomes the most dangerous control on screen | A half-finished request is lost | The guard names what would be lost; no prompt when nothing is entered |
| An assertive announcement interrupts | Poor experience for screen-reader users | Assertive only for the sign-in refusal |
| Layout measured statically, not on a running screen | Arithmetic may not match reality | Every layout claim is proven by resize at the stated sizes |
| Two proposals edit the shell header | Merge conflict, or a second pass over the same templates | Plan UX-002 after UX-003 |
| The generic flow's optional steps | Progress can lie | The step list follows the path taken |

---

## 18. Out of Scope

* **Rejected proposals**: none.
* **Deferred proposals**: none.
* **Awaiting decision, not in scope**: UX-006, UX-008, UX-010. Each appears in the register with its decision token
  and must not be implemented until answered.
* **Areas not researched in this run**: dependency health, security, performance, architecture, tests, database,
  documentation, localization, AI tooling. Nothing about them is a requirement here.
* **Behaviours deliberately preserved**: see section 12. A change that "fixes" the hidden row selection, the
  window-filling page, the scrolling card titles or the single navigation display mode is out of scope and wrong.

---

## 19. User Decisions and Approval Register

| Proposal ID | Proposed Change | Category | Priority | Decision | Notes |
| --- | --- | --- | --- | --- | --- |
| UX-001 | Announce refusals and data-state changes to assistive technology | user experience | high | APPROVED | Sign-in refusal, cached-data notice, every unavailable bar |
| UX-002 | Title and step progress on the generic request flow | user experience | medium | APPROVED | After UX-003 |
| UX-003 | Fit the whole step list and mark the current step without colour | user experience | high | APPROVED | Owner amended the recommendation: the whole list must be visible; scrolling the current step into view is not accepted |
| UX-004 | Responsive shell gutter at small window widths | user experience | high | APPROVED | Must land before UX-003 |
| UX-005 | Mark the chosen tile with more than an outline | user experience | high | APPROVED | Twelve sites across ten files |
| UX-006 | Confirm a single-row image reset | user experience | medium | PENDING_USER_DECISION | Asked in batch 3; not answered |
| UX-007 | One Cancel action across the New Request steps | user experience | medium | APPROVED | Guarded when anything has been entered |
| UX-008 | Focus the first field and accept Enter on the picker steps | user experience | medium | PENDING_USER_DECISION | Asked in batch 3; not answered |
| UX-009 | Name the picture overlay's close button | user experience | low | APPROVED | One attribute |
| UX-010 | Search the waitlist by part, job or person | user experience | medium | PENDING_USER_DECISION | Asked in batch 3; not answered; benefit depends on an unmeasured queue length |

Counts: 7 approved, 3 pending, 0 rejected, 0 deferred, 0 keep-current, 0 more-research-required.

---

## 20. Decisions Required

| Open question | Why it is open | What answering it unlocks |
| --- | --- | --- |
| UX-006 — confirm a single-row image reset? | Not answered in this run | A one-line consistency fix, or an explicit acceptance of the current behaviour |
| UX-008 — focus and Enter on the picker steps? | Not answered in this run | A change to how the busiest screen is driven; needs to be a deliberate choice |
| UX-010 — add a waitlist search? | Not answered; the benefit depends on queue length, which was not measured | A measured queue length would also settle whether the work is worth scheduling |

No other decision is outstanding for the approved work.

---

## 21. Research References

### Platform documentation (checked 5 December 2026)

* Keyboard accelerators, including that an accelerator is global unless scoped —
  <https://learn.microsoft.com/en-us/windows/apps/design/input/keyboard-accelerators>
* Windows keyboard guidance: Enter activates the default button, Escape cancels —
  <https://learn.microsoft.com/en-us/windows/apps/design/style/keyboard>
* Basic accessibility information, including live regions for status and error text —
  <https://learn.microsoft.com/en-us/windows/apps/design/accessibility/basic-accessibility-information>
* InfoBar guidance — <https://learn.microsoft.com/en-us/windows/apps/design/controls/infobar>

### Repository evidence

* `MainWindow.xaml` — supported window minimum.
* `Module_Core/Views/ShellPage.xaml` — pane width, page inset, step templates, step band.
* `Styles/Thickness.xaml` — the page inset value.
* `ViewModels/ShellViewModel.cs` — which flows publish header progress.
* `Module_Startup/Views/SignInPage.xaml`, `Module_Mock/Views/ReadStatusIndicator.xaml` — silent status surfaces.
* `Module_Settings/Views/ImageOverrideEditorControl.xaml.cs` — guarded and unguarded reset.
* `Module_Shared/Controls/ClickToEnlargeImageView.xaml` — unnamed close button.
* `MTM_Waitlist.Tests/Module_Core/Views/PageContentWidthAuditTests.cs` — the enforced page-width rules.
* `.github/instructions/winui3-adoption.instructions.md`,
  `.github/instructions/winui3-scaling-routing.instructions.md` — the repository's own layout rules.
