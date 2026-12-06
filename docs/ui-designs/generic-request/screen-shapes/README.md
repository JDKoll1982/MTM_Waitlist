# Generic request - screens and shapes

The companion to `../workflow-shapes/`. That document asks whether the flow is the right shape. This one takes each
screen in turn, says what it draws, the rule that decides it, and the specific things that could be drawn less - with
a saved count against every suggestion.

**The deliverable:** `generic-request-screens-and-shapes.pdf` - 12 sheets, US Letter portrait, one sheet per page.

| Sheet | Content |
| --- | --- |
| Cover | Two real captures of the running app, the per-screen arithmetic, the reading legend |
| 1 | Flowchart of the flow today, and the data behind each screen |
| 2 | Flowchart after the cheap cuts, and a mockup of the one screen they leave behind |
| 3 - 9 | One sheet per screen: BEFORE and AFTER mockups, what it draws, why, and the cuts |
| 10 | All 23 cuts ranked, what not to cut, and the order worth doing |
| 11 | Appendix: four captures of the running application |

## Where the pictures come from

- **Real capture** - a screenshot of the running application, taken with `scripts/ui-automation/capture_app_window.ps1`
  on 2026-12-06. The originals are in `mockups/img/`.
- **Rebuilt from the screen** - drawn in the same shell frame from that screen's own XAML and view model, for a screen
  that was not captured (part, dunnage, scrap, details, review, result).
- **Proposed** - the screen as the cut would leave it. None of it exists yet.

The shell frame itself is reproduced from `Module_Core/Views/ShellPage.xaml` (navigation pane and its two items),
the window's title bar, and the captures: title bar with the centred search box and caption buttons, an expanded
pane with Waitlist, Work Center Setup and Settings, the header with the facility dropdown and the signed-in user, the
Back-left / Continue-right action bar, and the amber cache banner across the bottom.

## The counts

Read from this workstation's own stores on 2026-12-06:

| What | Count | Where |
| --- | --- | --- |
| Work centers in the catalogue | 26 | `mtm_waitlist.setup_work_centers_catalog` |
| Of those marked generic | 1 (Die Shop) | same table, `is_generic = 1` |
| Categories offered | 3 (Pickup, Deliver, Other) | the run's own category step |
| Items: Pickup / Deliver / Other | 11 / 9 / 1 | `mtm_waitlist.waitlist_request_item_configs` |
| Items that ask nothing / a choice / text | 15 / 6 / 3 | same table, `requires_answer` |
| Dies in the Visual mirror | 6 | `mtm_mock.visual_die_search_result` |
| Scrap types | 6 | `mtm_waitlist.waitlist_lugger_scrap_assignments` |
| Dunnage types / parts | 24 / 158 (19 in the busiest) | `mtm_receiving_application.dunnage_types`, `dunnage_parts` |

## Rebuilding

```powershell
cd docs\ui-designs\generic-request\screen-shapes
python build_sheets.py     # writes mockups\*.html
python render_sheets.py    # prints each sheet with headless Edge, merges, numbers the pages
```

Content lives in `build_sheets.py`: one function per mockup, one entry per sheet in `SHEETS`. The shell frame, the
content vocabulary and the SVG flowchart helper are in `shell_parts.py`. Printing is shared with the sibling document
through `../pdf_sheets.py`, which also refuses to write a PDF that is not US Letter portrait and stamps each page with
the sheet it belongs to.
