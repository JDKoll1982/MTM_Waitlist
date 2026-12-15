# Visual AIGA Label Research

Research into how Infor VISUAL's Barcode Labor application prints the AIGA production label when a skid is finished, and how MTM_Waitlist could print the same label without opening Barcode Labor.

**Sources checked:** the live `MTMFG` VISUAL database on `172.16.1.75`, the Visual application share `\\visual\visual908$\VMFG`, the installed Visual runtime and help files, the local workstation's installed printing software and fonts, the sample label `C:\Users\jkoll\Downloads\Label.png`, the generated sample `C:\Users\jkoll\Desktop\Label.pdf`, and this repository.

## Bottom Line

**Scope confirmed 2026-12-15:** both active AIGA variants are in scope — `MTAIGARPT1.QRP` (Finished Part Label) and `MTAIGARPT2.QRP` (In Process Part Label). The older `_REVA` files and `VMFGCustom` copies are historical backups, not active variants.

- **`Print AIGA Label` is not a standard Infor VISUAL feature.** It exists only in the customized Barcode Labor executable `\\visual\visual908$\VMFG\VMBCLABR.EXE` and is backed by two custom Centura (Gupta) QuickReport templates on the same share:
    - `MTAIGARPT1.QRP` — **Finished Part Label**, revision `QF860-1-10 REV B`
    - `MTAIGARPT2.QRP` — **In Process Part Label**, revision `QF860-1-11 REV B`
- **The AIGA label is not a thermal or Loftware label.** It is a one-page 8.5 × 11 inch landscape report printed on an office Konica Minolta printer. Visual's thermal label registry (`LABEL_FORMAT`) does not contain AIGA or any `LBR TRACEABLE` format.
- **There is no existing Visual command-line switch, API, stored procedure, or standalone QuickReport runner that our application can call to print the existing `.QRP` unchanged.** The QuickReport runtime library (`qrpti70.dll`) is present, but it is a runtime component loaded by customized Visual programs, not a documented standalone interface.
- **The two realistic ways to print without Barcode Labor are:**
    1. **Recommended for this repository:** add a dedicated AIGA label print layout to MTM_Waitlist, reusing the repository's existing WinUI `PrintManager` printing pattern (`MTM_Waitlist.Core/Services/ReportPrintService.cs`) and reproducing the `.QRP` layout from the sample and the template source. This uses no third-party label software and no Barcode Labor.
    2. **Ask the Visual customization owner** who maintains `VMBCLABR.EXE` to wrap the existing `MTAIGARPT1.QRP` / data queries in a small standalone print helper. This is the only path that truly reuses the existing report definition, but it depends on that owner's source code, tooling, and availability.

## What The AIGA Label Contains

The sample label `Label.png` and its generated PDF were compared with the `.QRP` definitions and the `MTMFG` database.

| Visible element | Sample value | Source and rule |
| --- | --- | --- |
| Title bar | `Finished Part Label` in a green filled rectangle | Constant `'Finished Part Label'` in `MTAIGARPT1.QRP`; the in-process template uses `'In Process Part Label'`. |
| Company name | `Manitowoc Tool and Manufacturing, LLC` | `select company_name from application_global` in the custom Barcode Labor code; matches `MTMFG.dbo.application_global.COMPANY_NAME`. |
| Top-right logo | MTM logo | JPEG embedded directly in `MTAIGARPT1.QRP` (`GUPTA:JPEG`, JFIF). |
| Top barcode | `*0L4449AAL0R*` | `PART_ID_BARCODE` in `Code 39 JK`; formula `'*' \|\| PART_ID_BARCODE \|\| '*'`. Value is `PART.ID` for the work order's part. |
| Part number | `PART: 0L4449AAL0R` | Same `PART.ID`; work order `WO-032516/1-0` row has `PART_ID = '0L4449AAL0R'`. |
| Description | `Exhaust End Pnl Wldmnt HSB Alum` | `PART.DESCRIPTION`; matches `PART.ID = '0L4449AAL0R'` exactly. |
| Quantity value | `QTY: 500` | `LOAD_QTY`, entered by the operator in the Print AIGA Label dialog. Not derived from work order quantity or labor tickets. Report formula: `NumberToStr( LOAD_QTY , 0 )`. |
| Quantity barcode | `*500*` | `LOAD_QTY_BARCODE`; formula `'*' \|\| part_qty_string() \|\| '*'`. |
| Date and time | `Date: 12/15/2026` `12:38:05 PM` | Print-time `CurrentDate()` / `CurrentTime()`, formatted `MM/dd/yyyy` and `hh:mm:ss AMPM`. |
| Employee | `Employee ID: 6229` | `EMPLOYEE_ID` from the Barcode Labor operator/print context. `EMPLOYEE` row `6229` is `Koll, John`, active, type `H`, department `60`. |
| Empty box | Outlined rectangle right of the quantity | Blank static rectangle in `MTAIGARPT1.QRP`; no data field. |
| Bottom barcode | `*%2WO-032516$1$0$0$99%*` | `WORKORDER_BARCODE` in `Code 39 JK`; formula `'*' \|\| WORKORDER_BARCODE \|\| '*'`. Custom code formats `%2` + base + `$` + lot + `$` + split + `$` + sub + `$` + operation sequence + `%`. Sample matches work order `WO-032516`, lot `1`, split `0`, sub `0`, final operation `99`. |
| Work order text | `WO-032516/1-0` | `WORKORDER`; formatted from `WORK_ORDER` key fields: base + `/` + lot + `-` + split. |
| Revision | `QF860-1-10 REV B` | Constant in `MTAIGARPT1.QRP`, bottom right. |
| Optional message | Blank in the sample | `SPECIAL_MESSAGE` field exists in the template and print parameter list; not visible when blank. |

Additional confirmations from the sample data:

- `WORK_ORDER` row `57431`: type `W`, base `WO-032516`, lot `1`, split `0`, sub `0`, part `0L4449AAL0R`, desired quantity `13,798`, status `C`. The printed `LOAD_QTY` of `500` proves that quantity is operator input, not a work-order or labor quantity.
- `OPERATION` rows for the same work order: sequence `5` resource `500-GRP` and sequence `99` resource `100-09` (status `C`). The `99` in the work-order barcode matches the final operation sequence.
- `PART` row `0L4449AAL0R`: description `Exhaust End Pnl Wldmnt HSB Alum`, stock UOM `EA`, product code `FG_PRESS`.
- The sample PDF is 792 × 612 points (11 × 8.5 inches, landscape), uses Arial, Times New Roman, and `Code 39 JK`, and carries PDF title `AIGA Label Report` and producer `Microsoft: Print To PDF`. The `Code 39 JK` font (`Code39JK.ttf`) is installed on this workstation.

## In Process Variant

`MTAIGARPT2.QRP` is the companion report, and its layout is a different form rather than a text swap on the Finished report. Checked against the In Process sample (`Label (1).png`, WO-074784, operation 5 with next operation 29 and resource `252-GRP`):

- Yellow title bar (RGB 255,255,0), narrower than the Finished green bar; title is `In Process Part Label` and revision is `QF860-1-11 REV B`.
- Smaller top barcode and smaller MTM logo (about 217.5 × 122.3 pt) at the upper right.
- Part number is about 42.5 pt Times; description is about 34.5 pt Times and runs across the page to about x = 756 pt, under the logo, instead of being capped at the Finished form's left column.
- Four full-width dividers at about y = 249.4, 303.6, 409.6 and 505.2 pt.
- Quantity row: smaller `QTY:` label (about 10.5 pt), `500` value (about 32 pt), smaller qty barcode (about 47.5 pt), and date/time/employee in smaller type than the Finished form.
- Next-step band between the second and third dividers: labels `Next Operation Step:` and `Next Resource ID:` sit above two pink value boxes (RGB 255,160,250) spanning x ≈ 80.5–200 and x ≈ 311.5–747.4, y ≈ 352.2–408; the values are large (about 49 pt and 44.5 pt Arial in the sample).
- Work-order barcode and display text are centered near the bottom; revision sits at the bottom right.
- The work-order barcode carries the **next operation** when a WIP tag has one: the sample's next step is 29 and its bottom barcode ends `$29%`. A finished label with no next step carries the final operation sequence.
- The sample's company line shows `Manitowoc Tool and Manufacturing,` clipped after the comma; the live `application_global.company_name` is `Manitowoc Tool and Manufacturing, LLC`, which the app prints in full.
- Its last-saved printer settings in `MTAIGARPT2.QRP` target `KONICA MINOLTA 308e` (`172.16.1.21`); the finished report targets `\\mtmanu-dc01\Nicks Office` on `KONICA MINOLTA Universal PS` (`172.20.21.31`), both on 8.5 × 11 paper. Older backups use `\\mtmanu-app\KONICA 308e office`.

Both active variants are in scope: `MTAIGARPT1` (Finished Part Label) and `MTAIGARPT2` (In Process Part Label). They share one layout and print-parameter model, so implement both together. `MTAIGARPT2` does not include the optional `SPECIAL_MESSAGE` field.

## Evidence

### Custom Barcode Labor executable and toolbars

- `\\visual\visual908$\VMFG\VMBCLABR.EXE` — 26,128,767 bytes, modified 2022-07-07, version 9.0.8.016. It contains the custom AIGA strings and logic:
    - `frmPrintAIGA`, `dlgToolbarAIGA`, and `AIGA Label Report`
    - validation messages: `You must provide a valid part id to print a label.` and `You must provide a valid load qty to print a label.` (with identifiers `InvalidPartId` and `InvalidLoadQty`)
    - literal report filenames `MTAIGARPT1.QRP` and `MTAIGARPT2.QRP`
    - parameter lists for the templates: company name, part barcode, description, load quantity barcode, load quantity, special message, employee ID, work-order barcode, work order, plus next operation and next resource ID for the in-process template
    - SQL for work order key lookup, part lookup, company name, employee lookup, `MAX(SEQUENCE_NO)`, current operation status, and next operation/resource
- `VMBCLABR.STD.EXE` (2021-03-03) has zero `AIGA` occurrences. Every custom backup (`VMBCLABR.CUSTOM.11092021.EXE`, `VMBCLABR.CUSTOM.03042022.EXE`, `VMBCLABR.CUSTOM.04272022.EXE`, `VMBCLABR.orig.EXE`) contains it. This confirms AIGA is a local customization, not an Infor feature.
- `\\visual\visual908$\VMFG\VMBCLABR.INI` contains the toolbar registration `[Toolbars]` / `dlgToolbarAIGA_Style=529`; `VMLABENT.INI` contains no AIGA entry, so the visible AIGA menu/toolbar is wired only to Barcode Labor.

### Report templates and runtime

- `\\visual\visual908$\VMFG\MTAIGARPT1.QRP` — 74,985 bytes, modified 2025-07-29.
- `\\visual\visual908$\VMFG\MTAIGARPT2.QRP` — 72,919 bytes, modified 2023-11-20.
- Older copies exist beside them and in `\\visual\visual908$\VMFGCustom\`: `MTAIGARPT1_REVA.QRP` (2022-09-15), `MTAIGARPT2_REVA.QRP` (2022-06-07), `VMFGCustom\MTAIGARPT1.QRP` (24,809 bytes, 2025-07-29), and `VMFGCustom\MTAIGARPT2.QRP` (14,525 bytes, 2021-11-09). The active production files are the current ones in `VMFG`.
- The `.QRP` files are Centura/Gupta QuickReport definitions. Visual's help (`Printing_Formats`, `Modifying_Report_Formats`) says report formats are modified with Centura Report Builder. `C:\Visual\Runtime70\qrpti70.dll` is the Quick Report 7.0 runtime DLL, but no standalone runner or Centura Report Builder is installed on this workstation.

### Visual database and standard label path

- No database object named `%AIGA%` exists in `MTMFG`.
- `REPORT` has zero rows. `QRP_CONTROL` has 60 rows; none mention AIGA.
- `LABEL_FORMAT` has six rows — `CARLISLE CONFORMANCE`, `DAIMLER PL`, `Electrolux`, `kohler Pl`, `Training`, and `ZF PL` — all pointing at Loftware `.lwl` files, mostly `SHIPPING`; none are `LBR TRACEABLE` and none reference AIGA.
- `LABEL_TYPE` still contains the standard `LBR TRACEABLE` label type. VISUAL's standard Barcode Labor help describes `File > Print Trace Labels` using `LBR TRACEABLE` thermal labels; neither the help nor the standard executable mentions AIGA.
- The demo label PDF `Label.pdf` was produced with title `AIGA Label Report`; it has the same content as `Label.png` and confirms the printed page is landscape letter.

## Replication Options

| Option | What it involves | Assessment |
| --- | --- | --- |
| **A. Native WinUI label print in MTM_Waitlist (recommended)** | Add a fixed-layout `UIElement` print document (792 × 612 points, landscape) that reproduces `MTAIGARPT1.QRP`, following the existing `PrintManager` / `PrintDocument` pattern in `MTM_Waitlist.Core/Services/ReportPrintService.cs`. Populate the fields from VISUAL data plus operator inputs and show the normal Windows print dialog. | No Barcode Labor and no extra label software. Reuses the repository's existing print plumbing and the installed `Code 39 JK` font. The layout and revision text must be maintained by us; the current `ReportPrintService` renders only text sections, so it needs a label-layout sibling. |
| **B. Standalone helper built by the Visual customization owner** | Ask the owner of the customized `VMBCLABR.EXE` to expose the existing `Print AIGA Label` routine (or a small command-line/print service that loads `MTAIGARPT1.QRP` and `MTAIGARPT2.QRP`) without the Barcode Labor UI. | Reuses the exact template and data queries with minimal duplication. Depends on the customization owner, their Centura/Team Developer tooling, licensing, and release process. Worth requesting in parallel, especially for layout change control. |
| **C. Automate the customized Barcode Labor window** | Use UI Automation or synthetic input to open `Print AIGA Label`, fill load quantity, and print. | Still requires Barcode Labor, is brittle, and is not suitable for unattended or programmatic printing. Not recommended. |
| **D. Thermal label route from the existing label printing guide** | Design a new thermal label in LabelView/Label Matrix and export raw printer code as described in `docs/guides/guides-labelprinting-labelview-integration.md`. | Not a match for this label: AIGA prints on an 8.5 × 11 landscape office printer, not a thermal label printer. Only relevant if the physical process changes to a thermal printer; it would not reproduce the existing form factor. |

## Recommended Implementation Path

1. **Implement both active variants.** Use `MTAIGARPT1.QRP` (Finished Part Label, revision `QF860-1-10 REV B`) and `MTAIGARPT2.QRP` (In Process Part Label, revision `QF860-1-11 REV B`) plus the sample as the canonical specification. Record page size (8.5 × 11 landscape), typography, dividers, green title bar, empty right-hand box, and the extra in-process next-operation/resource fields.
2. **Add a dedicated AIGA label print document in MTM_Waitlist.** Follow the WinUI `PrintManagerInterop` / `PrintDocument` pattern already used by `IReportPrintService` rather than the text-only `PrintableReport` layout. Build one shared fixed 792 × 612 XAML page, switching the title, revision, and next-operation/resource fields for the two variants. Use Arial and Times New Roman for text, `Code 39 JK` (or generated Code 39 bars) for barcodes, and the embedded logo asset from the `.QRP`. Set landscape orientation and send to the Konica print queue chosen in the standard print dialog.
3. **Collect the same inputs as Barcode Labor.**
    - Part and description: work order `PART_ID`, then `PART.DESCRIPTION`.
    - Work order: base, lot, split, sub, and operation sequence from `WORK_ORDER` / `OPERATION`; construct the display value `WO-032516/1-0` and the barcode payload `%2WO-032516$1$0$0$99%` with the same separators.
    - Load quantity: required operator-entered positive integer; validate it the way the custom dialog does.
    - Employee ID: current operator / selected active employee from the application context; sample maps `6229` to `Koll, John`.
    - Company name: `application_global.company_name`.
    - Timestamp: local print time, not stored work-order time.
    - Optional special message: only if the business needs it; the field exists in the template and print parameter list but is blank in the sample.
    - In-process variant: use `MTAIGARPT2` fields `NEXT_OPERATION` and `NEXT_RESOURCE_ID` from the next operation (`SEQUENCE_NO > current`, ascending), matching Barcode Labor's query; omit `SPECIAL_MESSAGE` on this variant.
4. **Keep barcode bytes exact.** The sample values to reproduce are `*0L4449AAL0R*`, `*500*`, and `*%2WO-032516$1$0$0$99%*`. Do not omit the leading/trailing `*`, and do not change the `%` and `$` separators in the work-order barcode. Confirm the formula with a second sample when `SUB_ID` or `SPLIT_ID` is non-zero.
5. **Add focused tests.** Cover the rendered document data, the three barcode payloads, load-quantity validation, the finished/in-process selection if added, and a golden layout comparison to the sample. Verify one real print on the target Konica queue against the Barcode Labor output.
6. **Verify assets and change control.** `Code 39 JK` is installed here as `C:\Windows\Fonts\Code39JK.ttf`; confirm it is present on every printing workstation or generate the Code 39 bars in code. Extract the embedded logo JPEG once from `MTAIGARPT1.QRP` (or obtain the official asset) and keep it in the repository. Record that future `.QRP` revisions on the Visual share are not automatically reflected in our layout.

## Open Questions And Risks

- **Printer destination:** The finished `.QRP` currently stores `\\mtmanu-dc01\Nicks Office` on `KONICA MINOLTA Universal PS`, while the in-process `.QRP` stores `KONICA MINOLTA 308e`. This workstation lists other `\\mtmanu-dc01\...` Konica queues but not `Nicks Office`. Confirm the production queue name and whether operators choose a printer each time.
- **Template ownership:** The `.QRP` files live on the Visual share and are not in this repository. Identify the Visual customization owner and agree who updates the layout when the form revision changes (`QF860-1-10 REV B` / `QF860-1-11 REV B`).
- **Employee ID source:** Confirm whether the printed employee is the Barcode Labor login's employee, the last employee who recorded the labor ticket, or a field entered in the Print AIGA Label dialog.
- **Special message:** Confirm whether anyone uses `SPECIAL_MESSAGE`; the sample is blank.
- **Work-order barcode rule:** The `%2...$...%` structure and the `99` final-operation value are confirmed for the sample only. Validate non-zero sub/split cases and in-process operation values before replacing Barcode Labor.
- **Physical stock:** The report draws a green filled title bar and white page. Confirm whether production prints on plain white paper or preprinted label stock, and whether the target printer is color or monochrome.
- **Variant selection rule:** confirmed against live data and operator feedback — for the part's available sequences, the last sequence in the line prints Finished; an earlier sequence whose Next Resource ID is `OUTSIDE_SERVICE` is Outside Service (still an In Process label naming the next resource); every other sequence is Work In Process (In Process label). Operation status and NCM stock do not change this rule. The in-process sample also confirms the reworked In Process form layout (yellow title bar, pink next-step boxes, full-width description).

## Queueing Labels From MTM_Waitlist Only

**Yes.** No Visual file, `.QRP` template, Visual database object, or Barcode Labor file needs to change. The app can decide which label(s) to create from its data and queue them, because the app owns the print layout and can submit to a normal Windows printer queue.

- **Data-driven decisions stay in app code.** MTM_Waitlist can decide when to create a label, whether to use the Finished (`MTAIGARPT1`) or In Process (`MTAIGARPT2`) form, how many copies to print, and whether to print immediately or hold for approval. It can read the needed VISUAL fields (`WORK_ORDER`, `PART`, `OPERATION`, `EMPLOYEE`, `application_global`) read-only; no Visual change is required.
- **Two queue levels are possible.**
    - **In-app pending queue:** persist pending label jobs in `mtm_waitlist` (a queue table plus stored procedures, following the normal schema/SP rules) or keep them in memory for the session. A background worker takes jobs in order, retries when the printer is unavailable, and records success/failure so nothing is lost on restart.
    - **Windows printer queue:** submit the rendered label to an installed printer queue by name (for example the Konica Minolta queue used by the current form). Windows holds the job while the printer is offline; the app queue supplies retry and audit at the business level.
- **The existing print service is interactive only.** `ReportPrintService` uses WinUI `PrintManager` and always opens the Windows print dialog. It is suitable for an operator clicking Print on queued labels, but not silent automatic printing. For unattended printing, add an app-side direct print renderer/writer in MTM_Waitlist (for example render the 792 × 612 label to XPS/PDF or GDI and submit it to the Windows spooler, or use a raw spool writer with a matching printer language). That work lives entirely in this repository and does not touch Visual.
- **The app must carry the pieces Visual currently supplies.** Keep the exact layout revisions (`QF860-1-10 REV B` and `QF860-1-11 REV B`), the embedded logo asset, `Code 39 JK` font (or generated Code 39 bars), barcode payload rules (`*...*`, `%2...$...%`), and the load-quantity/employee inputs. If the layout changes on the Visual share later, MTM_Waitlist will not pick it up automatically.
- **No Visual-side change is needed for routing.** Printer selection, copy count, hold/release, deduplication, and scheduling can all be implemented as app rules and app settings.

## See Also

- [Label printing integration guide](docs/guides/guides-labelprinting-labelview-integration.md) — existing repository plan for thermal label printing; useful for print-service patterns but not the AIGA office-printer format.
- [ReportPrintService.cs](MTM_Waitlist.Core/Services/ReportPrintService.cs) — existing WinUI `PrintManager` implementation in this repository.
- [IReportPrintService.cs](MTM_Waitlist.Core/Contracts/Services/IReportPrintService.cs) — existing print service contract.
- Sample label image: `C:\Users\jkoll\Downloads\Label.png`
- Sample label PDF: `C:\Users\jkoll\Desktop\Label.pdf`
- Visual template files: `\\visual\visual908$\VMFG\MTAIGARPT1.QRP`, `\\visual\visual908$\VMFG\MTAIGARPT2.QRP`
- Visual help files checked locally: `C:\Visual\VMFG908\BARCODE.CHM` and `C:\Visual\VMFG908\VM.CHM`
