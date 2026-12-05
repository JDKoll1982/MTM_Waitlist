# Recommendation schema and evaluation lenses

Two things live here: the fields every recommendation must carry, and the checklists to apply
when deciding whether it survives Phase 4.

## Required fields

Fill all of them. An unanswerable field is recorded as "unverified" or "none claimed" — never
silently dropped, because a blank field reads as a claim that there is nothing to say.

| # | Field |
| --- | --- |
| 1 | Unique recommendation id |
| 2 | Existing file path |
| 3 | Existing control or implementation |
| 4 | Proposed DevWinUI control or feature |
| 5 | Current implementation explained |
| 6 | Proposed implementation explained |
| 7 | Why the change is beneficial |
| 8 | Expected visual improvement |
| 9 | Expected performance impact (or "none claimed") |
| 10 | Accessibility improvement (or "none claimed") |
| 11 | Maintainability improvement |
| 12 | Required packages and dependencies |
| 13 | Required XAML changes |
| 14 | Required C# changes |
| 15 | Potential breaking changes |
| 16 | Risk level — low / medium / high |
| 17 | Estimated implementation complexity |
| 18 | Expected testing requirements |
| 19 | Official documentation reference |
| 20 | Priority — P0 / P1 / P2 / P3 |

Every finding also carries its evidence: `path:line` plus a short quote, or a count across files
for a repeated pattern. A recommendation without evidence is a guess.

## Priority classes

- **P0 — Critical.** Compatibility, accessibility, or a serious usability or UI defect.
- **P1 — High.** A significant application-wide improvement.
- **P2 — Medium.** A meaningful improvement to an individual screen or a repeated component.
- **P3 — Optional.** Decorative enhancements, animations, minor visual improvements. Report these
  only when the owner has chosen an expressive visual appetite.

Avoid recommending a change simply because a DevWinUI feature exists. Every item solves an
identifiable problem or gives a demonstrable improvement, and the item says which.

## Risk levels

- **Low** — isolated and reversible; one page or one control; no package change.
- **Medium** — touches shared styles, resources, or navigation used by several pages.
- **High** — package or WASDK/TFM movement, shell or navigation rewrite, or AOT/trimming exposure.

## Evaluation lenses

### 1. Visual quality

Windows 11 appearance; Fluent consistency; spacing; typography; iconography; clear visual
hierarchy; consistent borders and corner radii; appropriate transparency and effects; light and
dark theme parity.

### 2. Performance

Whether the component:

- reduces XAML complexity or visual-tree depth, or adds to them;
- virtualizes where the existing control did;
- reduces duplicated rendering logic;
- introduces GPU or composition cost;
- creates animations that are unnecessary for the task;
- adds event handlers or allocations;
- affects startup time.

Do not assume a toolkit control is faster than the native one. Claim a performance effect only
when it was measured or is derivable from the implementation.

### 3. Accessibility and usability

Keyboard navigation; focus visibility and order; screen-reader name and role; `AutomationProperties`;
high-contrast rendering; touch target size; tooltips; validation feedback; error presentation;
appropriate control semantics.

Check the toolkit control's own automation support in its source or docs — do not assume a third
party control is accessible because its native equivalent is.

### 4. Architecture and maintainability

MVVM compatibility; the existing command architecture; data binding; reusability; separation of
concerns; duplication removed; dependency management; testability; long-term maintenance; the
project's existing naming and resource conventions.

### 5. Localization

`x:Uid`, string resources and resource qualifiers still resolve after the change. No English
literal is introduced into XAML that was previously localized.

### 6. Risk

Which breaking changes between the installed and the target version touch this codebase; the
dependency and migration work implied; whether an upgrade is a prerequisite; and the regression
testing the change needs before it can be called done.
