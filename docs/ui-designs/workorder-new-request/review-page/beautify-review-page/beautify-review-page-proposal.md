# QOL Refactor — Before and After Design

Workflow: `workorder-new-request` · Screen: review page · Refactor: `beautify-review-page`

Proposed by: John Koll · Date: 2026-12-15 · Design record: `beautify-review-page-design.json`

## A. Current State

The work-order New Request review step (`Module_Waitlist/Views/NewRequestSummaryPage.xaml`) shows the confirmation as two full-width cards stacked in one column. **Request summary** draws its Work Center, Category and Item values as flat label/value rows, then shows the part thumbnail and part number. **Print Production Label** draws a single flat status line from `AigaLabelPresentation.ReadyMessage` and one Print Label button.

When the connected operation has no next operation or next resource, the status line still prints the words "Next operation" and "Next resource" with no values after them. The page also stretches both cards across the whole window while the content stays in the top-left corner, leaving a large empty area to the right.

![BEFORE — current implementation](pngs/beautify-review-page-before.png)

The BEFORE image is a **reconstruction** from `Module_Waitlist/Views/NewRequestSummaryPage.xaml`, `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs`, and `MTM_Waitlist.Core/Helpers/AigaLabelPresentation.cs`. The application was not started for a capture; the reconstruction banner says so.

## B. Proposed Improvement

The page keeps the same header, data, commands, automation ids and wording, and changes the presentation:

- The summary becomes a responsive two-column review layout on wide and medium windows. At narrow widths the cards stack and the Print Production Label card comes first so the actionable label state stays visible.
- The Request summary card presents Work Center, Category and Item as three compact fact tiles, and lifts the part thumbnail and part number into a highlighted part strip below a divider.
- The Print Production Label card becomes a structured panel: it names the label type as a clear headline and shows Work Order and Operation (Sequence) as labeled facts.
- **Next Operation** and **Next Resource ID** appear only when the resolution carries a value; when either is null or blank its row is removed instead of printing an empty label. When values are present they are shown in the same fact grid.
- Checking, finished and unavailable states use a note strip in the same card, with the existing status wording and the Print Label button disabled when printing is not available.

![AFTER — proposed QOL improvement](pngs/beautify-review-page-after.png)

States rendered for the AFTER mockup: `default` (In Process Part Label, S22919 operation 29 with no next step), `state-with-next` (In Process Part Label with Next Operation 29 and Next Resource ID 100-1823), `state-success` (Finished Part Label), `state-error` (no connected operation), and `state-loading` (checking Visual).

## C. Visual Comparison

![BEFORE and AFTER, side by side](beautify-review-page-comparison.png)

1. Summary facts become compact tiles and the part block sits in a highlighted strip.
2. The Print Production Label card becomes a structured panel with the label name shown as a clear headline.
3. Work order and operation are labeled; Next Operation and Next Resource ID appear only when they carry a value.

## D. Expected User Benefits

- The two things the operator must check before submitting — what was requested and which label will print — are visible side by side instead of stacked far apart.
- The part and label details are easier to scan because values are grouped and labeled rather than buried in one line.
- Empty "Next operation" and "Next resource" fragments no longer appear when the operation has no next step.
- When a next operation or resource exists, its value is visible on the review page before the label is printed.

## E. Implementation Impact

| Area | What changes |
| --- | --- |
| XAML | `Module_Waitlist/Views/NewRequestSummaryPage.xaml` — responsive two-column Grid with VisualStateManager/AdaptiveTrigger; summary fact tiles and part strip; structured Print Production Label card; note strip for checking/error; existing automation ids preserved |
| View model | `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs` — add observable projections for label work order, operation, next operation, next resource and their visibility flags; keep `LabelStatusText` and existing commands |
| Shared presentation | `MTM_Waitlist.Core/Helpers/AigaLabelPresentation.cs` — compose the status line from its non-empty parts so empty next-step segments are omitted; reuse for the generic review page |
| Resources | `Strings/en-us/Resources.resw` — reuse existing `NewRequest_Summary_*`, `AigaLabel_Prompt_*` and `AigaLabel_Status_*` wording; add only any conditional status segment keys needed by `ReadyMessage` |
| Commands / services | unchanged — `PrintLabelCommand`, `IAigaLabelService`, Visual reads, validation and submit flow are untouched |
| Navigation | unchanged — still the summary step of the work-order New Request wizard |
| Regression risk | layout and projection-only change; verify automation ids, narrow-width stacking and each label state after implementation |

## Traceability

`workorder-new-request` has no built diagram specification in this checkout, so the flow source is recorded in the design record: `Module_Waitlist/Views/NewRequestSummaryPage.xaml`, `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs`, `MTM_Waitlist.Core/Helpers/AigaLabelPresentation.cs`, `MTM_Waitlist.Core/Models/AigaLabelModels.cs`, and `Services/AigaLabelService.cs`.

| Workflow | Sheet | Node | Code file | Requirement |
| --- | --- | --- | --- | --- |
| `workorder-new-request` | not mapped | — | `Module_Waitlist/Views/NewRequestSummaryPage.xaml` | Owner request: beautify the work-order review page |
| `workorder-new-request` | not mapped | — | `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs` | Owner request: show next operation and next resource values unless null |
| `workorder-new-request` | not mapped | — | `MTM_Waitlist.Core/Helpers/AigaLabelPresentation.cs` | Existing label status wording and conditional composition |
| `workorder-new-request` | not mapped | — | `Services/AigaLabelService.cs` | Existing AIGA label resolution and print entry point |

## Approval

Design rendered from the mockups in `mockups/` and approved on 2026-12-15 by John Koll. The approval hash covers the mockup sources and shared design assets; any change to them invalidates the approval and requires re-rendering and re-approval.

## Implementation Verification

Implemented in `Module_Waitlist/Views/NewRequestSummaryPage.xaml` and `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestSummaryViewModel.cs` on 2026-12-15 against the approved AFTER. The responsive grid switches at 1120 px: wide windows show Request summary (with the coil card below when present) beside Print Production Label; narrow windows stack the label card first. Next Operation and Next Resource ID rows are bound to visibility flags computed from the resolution and collapse when blank. Checking and unavailable messages use the existing status wording in the note strip; `AigaLabelPresentation.ReadyMessage` now composes only the non-empty status segments for the generic review page as well.

Validation: `dotnet build MTM_Waitlist.sln` succeeded with 0 errors; `MTM_Waitlist.Tests` passed 3,260 tests with 68 skipped and 0 failed; the design verifier reports the approved design clean.

Deviations from the mockup: the mockup uses Unicode stand-ins for Fluent glyphs, the shell background is illustrative context, and no live runtime capture was taken because the application was not running and requires interactive sign-in and live stores. The implemented XAML was checked statically against the approved layout.
