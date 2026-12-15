# Prompt: waitlist-only dunnage catalogue with waitlist names

Implement the waitlist-side changes for the dunnage "Waitlist Names" feature that has just been added to `MTM_Receiving_Application`.

## What changed in the receiving database (already done)

`mtm_receiving_application.dunnage_parts` now has two columns:

- `waitlist_item TINYINT(1) NOT NULL DEFAULT 0` — whether the dunnage part is a waitlist item.
- `waitlist_name VARCHAR(100) NULL` — the display name for the part on waitlist surfaces; NULL when `waitlist_item` is 0. The receiving app keeps names unique (case-insensitive) among waitlist items.

The receiving stored procedures now return both columns on every dunnage part read:

- `sp_Dunnage_Parts_GetAll` returns `waitlist_item` and `waitlist_name`.
- `sp_Dunnage_Parts_GetByType` returns `waitlist_item` and `waitlist_name`.
- `sp_Dunnage_Parts_GetById` and `sp_Dunnage_Parts_Search` return both columns too.

The receiving app maintains these values through `sp_Dunnage_Parts_Waitlist_GetAll` (setup table) and `sp_Dunnage_Parts_Waitlist_Set` (one row). The receiving app's Non-Inventoried Labels Settings hub has a new "Waitlist Names" page where an operator checks "Waitlist Item" and enters a required, unique "Waitlist Name" for each part.

Do not modify the receiving repository, its schema, or its stored procedures from this prompt. This repository only reads the columns and procedures above.

## What to implement in this repository

### 1. Read and carry the new fields

- `MTM_Waitlist.Setup/Models/SetupModels.cs` — `SetupDunnagePart`: add `WaitlistItem` (bool) and `WaitlistName` (string, trimmed, default empty) and set them in the projections in `MTM_Waitlist.Setup/Services/DunnageWorkflowService.cs`:
  - `GetAllDunnagePartsFromBackendAsync` from the `sp_Dunnage_Parts_GetAll` row columns `waitlist_item` and `waitlist_name`.
  - `GetDunnagePartsFromBackendAsync` from the `sp_Dunnage_Parts_GetByType` row columns.
  Use the existing row helper (`GetValueAsString`/equivalent) for the string and parse `waitlist_item` robustly for 0/1 values.
- `MTM_Waitlist.Shared/Models/DunnageCataloguePart.cs` — add `WaitlistItem` and `WaitlistName` and copy them in `MTM_Waitlist.Setup/Services/DunnageCatalogueReader.cs` (`ToCataloguePart`).
- `MTM_Waitlist.Settings/Models/RequestDunnagePart.cs` — add `WaitlistItem` and `WaitlistName`; map them in `Services/DunnageSubstitutePicker.cs`, `Services/RequestJobAvailabilityProvider.cs` (`MapDunnagePart`), and `Services/DunnageWorkflowService` consumers that build `RequestDunnagePart` from `SetupDunnagePart` (search for every `new RequestDunnagePart` and `Map(SetupDunnagePart)` call site).

### 2. Only show waitlist items

The waitlist catalogue must only show dunnage rows whose `waitlist_item` is true.

- Filter in the waitlist-facing read so no surface can display a non-waitlist part:
  - `MTM_Waitlist.Setup/Services/DunnageCatalogueReader.cs` `ReadAllAsync` — filter the mapped parts to `WaitlistItem` before returning.
  - `MTM_Waitlist.Setup/Services/DunnageWorkflowService.cs` — `GetAllDunnagePartsFromBackendAsync` returns only `waitlist_item = 1` rows for waitlist-facing consumers. If `GetDunnagePartsFromBackendAsync` (work-order setup dunnage selection via `sp_Dunnage_Parts_GetByType`) is also a waitlist surface, filter it the same way; otherwise document why that setup path keeps all parts.
- Keep any administrative/setup-only lists that are not waitlist surfaces unchanged unless they call the filtered read.
- Existing test doubles that implement `IDunnageCatalogueReader` or `IDunnageWorkflowService` must be updated to the new contract.

### 3. Always display the waitlist name

Every user-facing text for a dunnage part on waitlist surfaces must use `WaitlistName`; never show `PartNumber` or `DisplayName` as the visible card title, filter label, tooltip, automation name or summary.

- `MTM_Waitlist.Shared/Models/DunnageCataloguePart.cs` — give the UI a clear display property (for example `DisplayName`/`WaitlistDisplayName`) that resolves to `WaitlistName`, trimmed, with a safe fallback only if the data is somehow blank.
- `Module_Shared/Controls/DunnageCatalogueView.xaml` — card text, automation names and tooltips currently bind `PartNumber`; bind the waitlist name instead. Keep the image/the card layout otherwise unchanged.
- `MTM_Waitlist.Shared/ViewModels/DunnageCatalogueViewModel.cs` — sort cards by waitlist name, and make the one-box filter match the waitlist name (and type/home location as it does today). Keep `PartNumber` internally if a caller needs it to select a previously chosen part by number; do not display it.
- `MTM_Waitlist.Waitlist.NewRequest/ViewModels/NewRequestDunnageViewModel.cs` and `Models/NewRequestDunnageOption.cs` — the card `Title` must be the part's `WaitlistName` (fallback only if empty); the secondary line/summary must use the waitlist name, not the part number. `PartNumber` may remain the internal value stored in `state.InputValue`/`SelectedDunnagePart` for matching saved selections, but it must not appear in visible text.
- `MTM_Waitlist.Settings/Models/RequestDunnagePart.cs` `Summary` — stop returning the part number; show the waitlist name (or empty/type text) so no waitlist UI surfaces the raw part number.
- Check every other waitlist view or control that binds dunnage `PartNumber`, `DisplayName` or `Title` and switch visible text to the waitlist name.

### 4. Tests

Add or update focused tests in `MTM_Waitlist.Tests` covering:

- `DunnageCatalogueReaderTests` — non-waitlist parts are excluded; `WaitlistItem` and `WaitlistName` map through; existing projection expectations stay valid.
- `DunnageCatalogueViewModelTests` — sorting and filtering by waitlist name; non-waitlist rows never appear.
- Tests for `DunnageCataloguePart` display text and `NewRequestDunnageViewModel`/`DunnageSubstitutePicker` showing the waitlist name and never the part number.
- Any existing test that asserts the old visible part number text must be updated to the waitlist name.

Keep tests passing, including the repository's `*AuditTests` guardrails, which enforce that data access goes through stored procedures and that retired symbols do not return.

## Validation

Run these from the repository root and report the results:

```powershell
dotnet build MTM_Waitlist.sln
dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj
```

Do not weaken or skip a guardrail test. If a guardrail fails, read the failing test and fix the implementation.
