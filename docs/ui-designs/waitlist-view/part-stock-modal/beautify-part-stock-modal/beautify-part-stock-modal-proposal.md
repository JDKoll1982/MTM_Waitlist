# QOL Refactor — Before and After Design

Workflow: `waitlist-view` · Screen: part stock modal · Refactor: `beautify-part-stock-modal`

Proposed by: John Koll · Date: 2026-12-15 · Design record: `beautify-part-stock-modal-design.json`

## A. Current State

Clicking the part-number link on a waitlist card opens the **Part stock** windowed dialog
(`Module_Waitlist/Controls/WaitlistLineCardView.xaml.cs` → `Services/PartStockWindow.cs` →
`Module_Waitlist/Views/PartStockDialog.xaml`). The dialog shows one part's inventory locations and
total on hand, answering from the WIP Application when the floor holds stock and otherwise from Infor
Visual (live or saved copy), through `MTM_Waitlist.Waitlist.View/Services/PartStockService.cs` and
`MTM_Waitlist.Waitlist.View/ViewModels/PartStockDialogViewModel.cs`.

Today the body is one plain vertical stack: a large part number with an accent source badge, a small
source note for a saved copy, a bare loading line, a two-column list of locations with no row grouping,
then the total as the last row of the same list. The dialog has no section surfaces, so the list, the
total, and the provenance note compete for attention; the total is easy to miss at the bottom of the
scroll area, and the loading, empty, and unavailable states are loose text.

![BEFORE — current implementation](pngs/beautify-part-stock-modal-before.png)

The BEFORE image is a **reconstruction** from `Module_Waitlist/Views/PartStockDialog.xaml`,
`Module_Waitlist/Views/PartStockDialog.xaml.cs`, `Services/PartStockWindow.cs`, and
`MTM_Waitlist.Waitlist.View/ViewModels/PartStockDialogViewModel.cs`. The running application was not
started for a capture; the reconstruction banner says so.

## B. Proposed Improvement

The dialog keeps its host, size, Close button, data, wording, bindings and state logic, and changes only
how the body is arranged:

- The part number, stock icon and source badge become one clear header row.
- A saved-copy note (or any future source note) becomes a tinted note strip with an information glyph.
- **Total on hand** becomes a summary card above the location list, using the existing label and value.
- Locations sit in a bordered card with a clearer column header, row dividers, a small location glyph
  and right-aligned quantities that align with the column header.
- Loading, empty and unavailable states use the same centered section-card treatment, so the dialog
  never looks unfinished or empty while it is answering.

No new fields, commands, services, stored procedures or wording are introduced. The existing
`PartStockDialogViewModel` properties (`PartNumber`, `HasAnswer`, `SourceText`, `SourceNoteText`,
`HasSourceNote`, `IsLoading`, `LoadingText`, `HasLocations`, `Locations`, `HasTotal`, `TotalLabelText`,
`TotalText`, `HasEmptyText`, `EmptyText`) continue to drive every state.

![AFTER — proposed QOL improvement](pngs/beautify-part-stock-modal-after.png)

States rendered for the AFTER mockup: `default` (WIP App with two locations), `state-loading`,
`state-empty` (no stock), `state-error` (unavailable), and `state-cached` (Infor Visual saved copy).

## C. Visual Comparison

![BEFORE and AFTER, side by side](beautify-part-stock-modal-comparison.png)

1. The part header groups the stock icon, part number and source pill in one clear row.
2. Total on hand becomes a summary card above the location list instead of a final row.
3. Locations sit in a bordered card with a clearer column header, row dividers and location icons.
4. Loading, empty and unavailable states use the same card treatment instead of loose text.

## D. Expected User Benefits

- The total quantity is visible at a glance instead of being found at the bottom of the location list.
- Each inventory location reads as its own row, making the list faster to scan and compare.
- A saved-copy answer is more noticeable because the source note is a distinct strip.
- Loading, no-stock, total-only and unavailable answers remain recognizable as the same dialog surface.

## E. Implementation Impact

| Area | What changes |
| --- | --- |
| XAML | `Module_Waitlist/Views/PartStockDialog.xaml` — re-layout the existing controls into header, note, summary, locations and state cards; preserve all existing `x:Name` and automation id values |
| View model | unchanged — `PartStockDialogViewModel` already exposes every value and visibility flag the new layout needs |
| Commands | unchanged — no command or workflow change; the host Close path is untouched |
| Services | unchanged — `PartStockService`, `IPartStockService`, WIP and Visual reads are unchanged |
| Resources | unchanged — no new strings; all wording comes from existing `PartStock_Dialog.*` keys |
| Dialog host / sizing | unchanged — `PartStockDialog.xaml.cs` still uses `DialogSizing`, and `WindowedDialogHost` still opens the same window with the same Close button |
| Navigation | unchanged — still opened from the waitlist card part-number link |
| Regression risk | layout-only; verify existing automation ids and all dialog states after implementation |

## Traceability

`waitlist-view` is not mapped in `docs/diagrams/tools/manifest.json`; the flow source is recorded in the
design record and cites `Module_Waitlist/Controls/WaitlistLineCardView.xaml.cs`,
`Services/PartStockWindow.cs`, `Module_Waitlist/Views/PartStockDialog.xaml`,
`MTM_Waitlist.Waitlist.View/ViewModels/PartStockDialogViewModel.cs`, and
`MTM_Waitlist.Waitlist.View/Services/PartStockService.cs`.

## Approval

Design rendered from the mockups in `mockups/` and approved on 2026-12-15 by John Koll. The approval hash
covers the mockup sources and shared design assets; any change to them invalidates the approval and
requires re-rendering and re-approval.

## Implementation Verification

Implemented in `Module_Waitlist/Views/PartStockDialog.xaml` on 2026-12-15 against the approved AFTER.
Existing bindings, `x:Name` and automation id values, `DialogSizing` sizing and the Close path are
preserved; no view-model, service, navigation or resource change was needed.

Validation: `dotnet build MTM_Waitlist.sln` succeeded with 0 errors; `MTM_Waitlist.Tests` passed 3,255
tests with 68 skipped and 0 failed; the design verifier and UI-design tool tests are clean.

Deviations from the mockup: the mockup uses Unicode stand-ins for the WinUI `FontIcon` glyphs
(`&#xE7B8;` for the stock icon, `&#xE707;` for each location, `&#xE946;` for notes and empty states),
the mockup's waitlist shell background is illustrative context, and the window header/Close button are
drawn by `WindowedDialogHost`. No live runtime capture was taken because the application was not
running and requires interactive sign-in and live stores; the implemented XAML was checked against the
approved layout statically.
