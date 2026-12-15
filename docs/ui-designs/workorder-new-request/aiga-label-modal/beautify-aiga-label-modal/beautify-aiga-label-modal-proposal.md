# QOL Refactor — Before and After Design

Workflow: `workorder-new-request` · Screen: AIGA label modal · Refactor: `beautify-aiga-label-modal`

Proposed by: John Koll · Date: 2026-12-15 · Design record: `beautify-aiga-label-modal-design.json`

## A. Current State

The **Print AIGA Label** modal is built as a single vertical stack in `Services/AigaLabelService.cs` and hosted by `WindowedDialogHost`. Every field is a bold inline label followed by its value: Label, Part, Description, Work Order, Operation (Sequence), Next Operation, Next Resource ID, then Load Qty and Employee ID inputs and a red validation line. When the connected operation has no next step, the modal still draws the bold "Next Operation:" and "Next Resource ID:" lines with nothing after them. The dialog also sizes itself to the content, and the form fields are stacked even though they are short.

![BEFORE — current implementation](pngs/beautify-aiga-label-modal-before.png)

The BEFORE image is a **reconstruction** from `Services/AigaLabelService.cs`, `MTM_Waitlist.Shared/Dialogs/WindowedDialogHost.cs`, `Styles/RequestDialogs.xaml`, and `Strings/en-us/Resources.resw`. The application was not started for a capture; the reconstruction banner says so.

## B. Proposed Improvement

The dialog keeps the same host chrome, title, Print and Cancel buttons, validation rules, live button enablement and data; only the content is reorganized:

- A structured summary card leads with the label name beside a printer icon, then a two-column fact grid for Part, Description, Work Order, Operation (Sequence), Next Operation and Next Resource ID.
- **Next Operation** and **Next Resource ID** are shown only when the resolution carries a value. When the value is null or blank the row is removed instead of leaving an empty bold label.
- Load Qty and Employee ID move into a compact form card side by side. Validation appears as an inline error strip below the inputs and the Print button is disabled until the existing rules pass.
- The dialog content uses the shared `DialogSizing.PreferredWidth` width while keeping the existing `WindowedDialogHost` owner, title, modal lifetime and action buttons.

![AFTER — proposed QOL improvement](pngs/beautify-aiga-label-modal-after.png)

States rendered for the AFTER mockup: `default` (In Process Part Label with Next Operation 29 and Next Resource ID 100-1823), `state-no-next` (In Process Part Label with no next step; the two rows disappear), `state-finished` (Finished Part Label with no next rows), and `state-error` (empty Load Qty showing the existing validation message and disabled Print).

## C. Visual Comparison

![BEFORE and AFTER, side by side](beautify-aiga-label-modal-comparison.png)

1. The label identity and Part, Description, Work Order, Operation and next-step fields move into a structured summary card.
2. Next Operation and Next Resource ID appear only when values exist; null rows disappear instead of printing empty labels.
3. Load Qty and Employee ID sit side by side in a compact form card, with validation shown as an inline error strip.

## D. Expected User Benefits

- The operator can verify which label will print and which part, work order and operation it describes in one glance.
- Empty next-operation and next-resource labels no longer make the dialog look incomplete when the operation has no next step.
- The two short inputs sit together in one compact form card, while the validation message is visible in the same place as the value that needs fixing.
- The same modal serves both the generic and work-order review pages without changing validation or print behavior.

## E. Implementation Impact

| Area | What changes |
| --- | --- |
| XAML | add a dedicated dialog content view under `Module_Waitlist/Views/` (replacing the code-built `StackPanel` in `AigaLabelService.ShowPrintPromptAsync`) using `RequestDialogSectionCardStyle`, shared field styles and a two-column fact grid |
| Service / dialog wiring | `Services/AigaLabelService.cs` — construct the content view, populate the resolution fields, preserve `AigaLabelPromptRules`, live validation, Print/Cancel result and `ShowPrintPromptAsync` behavior |
| Dialog host | unchanged — `WindowedDialogHost.Create` still owns centering, title, modal lifetime and the Print/Cancel buttons; content uses `DialogSizing.PreferredWidth` |
| Resources | `Strings/en-us/Resources.resw` — reuse existing `AigaLabel_Prompt_*` and `AigaLabel_Prompt_*Required` wording; no invented labels |
| Shared presentation | `MTM_Waitlist.Core/Helpers/AigaLabelPresentation.cs` and `MTM_Waitlist.Core/Models/AigaLabelModels.cs` — expose non-empty next-step facts for both the dialog and review cards; keep resolution rules unchanged |
| Commands / navigation | unchanged — the print command still opens this modal from either review page |
| Regression risk | layout-only plus visibility projections; verify all dialog states, keyboard focus order, Print enablement and validation after implementation |

## Traceability

`workorder-new-request` has no built diagram specification in this checkout, so the flow source is recorded in the design record: `Services/AigaLabelService.cs`, `MTM_Waitlist.Core/Models/AigaLabelModels.cs`, `MTM_Waitlist.Core/Helpers/AigaLabelPresentation.cs`, `MTM_Waitlist.Shared/Dialogs/WindowedDialogHost.cs`, `Styles/RequestDialogs.xaml`, `Strings/en-us/Resources.resw`, and `Module_Waitlist/Views/NewRequestSummaryPage.xaml`.

| Workflow | Sheet | Node | Code file | Requirement |
| --- | --- | --- | --- | --- |
| `workorder-new-request` | not mapped | — | `Services/AigaLabelService.cs` | Owner request: beautify the AIGA label modal and show next-step values unless null |
| `workorder-new-request` | not mapped | — | `MTM_Waitlist.Shared/Dialogs/WindowedDialogHost.cs` | Existing modal host, centering and buttons |
| `workorder-new-request` | not mapped | — | `MTM_Waitlist.Core/Models/AigaLabelModels.cs` | Existing resolution fields and prompt validation |
| `workorder-new-request` | not mapped | — | `Strings/en-us/Resources.resw` | Existing AIGA prompt wording |

## Approval

Design rendered from the mockups in `mockups/` and approved on 2026-12-15 by John Koll. The approval hash covers the mockup sources and shared design assets; any change to them invalidates the approval and requires re-rendering and re-approval.

## Implementation Verification

Implemented on 2026-12-15 as `Module_Waitlist/Views/AigaLabelPrintDialog.xaml` with its code-behind, hosted through `WindowedDialogHost` from `Services/AigaLabelService.cs` at `DialogSizing.PreferredWidth`. The summary card shows the label name, Part, Description, Work Order and Operation; Next Operation and Next Resource ID rows collapse when their values are blank. Load Qty and Employee ID sit side by side in the form card, with the existing validation message in an inline error strip and live Print enablement through `AigaLabelPromptRules`. The new dialog is listed in `docs/guides/guides-xaml-surface-inventory.md`.

Validation: `dotnet build MTM_Waitlist.sln` succeeded with 0 errors; `MTM_Waitlist.Tests` passed 3,260 tests with 68 skipped and 0 failed; the design verifier reports the approved design clean.

Deviations from the mockup: the mockup uses Unicode stand-ins for Fluent glyphs, the shell background is illustrative context, and no live runtime capture was taken because the application was not running and requires interactive sign-in and live stores. The implemented XAML was checked statically against the approved layout.
