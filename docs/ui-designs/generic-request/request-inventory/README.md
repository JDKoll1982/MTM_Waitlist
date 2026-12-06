# What can be requested, and how many ways

The third sheet set for the generic request. The first asked whether the flow is the right shape; the second what
each screen draws; this one asks how many different requests the flow can produce, which of them are the same
request reached by a different card, and what a catalogue that produces fewer of them looks like.

**The deliverable:** `generic-request-what-can-be-requested.pdf` - 7 sheets, US Letter portrait.

| Sheet | Content |
| --- | --- |
| Cover | The headline counts and the shape table (24 items, 21 requestable, 20 cards, 7 shapes, 6 proposed) |
| 1 | The inventory: one row per catalogue item, its card title, what it asks, its shape, whether it is offered |
| 2 | The duplicates: seven shapes and the paths that lead to the same outcome, with the collapse diagram |
| 3 | The running app's item step, captured, and the four catalogue anomalies visible in it |
| 4 | The proposal: BEFORE/AFTER of the item step, and the six cards that replace twenty |
| 5 | The mapping from every current item to a card, and the four decisions only the plant can make |
| 6 | What it does to the flow: screens, taps, cards, and what must not change |

## Where the facts come from

| Fact | Source |
| --- | --- |
| The 24 items, their categories and card-line tokens | `MTM_Waitlist.Settings/Models/RequestItemCatalog.cs` |
| The card titles as drawn | `RequestItem_*.DisplayName` in the resource files, plus the two family cards the flow adds in `GenericRequestItemViewModel.AddInventoriedGoodsCards` |
| Which items the family cards replace | `GenericRequestPartKind.s_inventoriedItemCodes` (5 items) |
| Assist never being offered | `GenericRequestCategoryCatalog.All()` and its own remarks |
| What each item asks | the token its card line declares, plus its row in `mtm_waitlist.waitlist_request_item_configs` |
| Card counts (Pickup 11, Deliver 8, Other 1) | a capture of the running application on 2026-12-06 |
| The dunnage list size (24 types, 158 parts) | `mtm_receiving_application.dunnage_types`, `dunnage_parts` |

## Rebuilding

```powershell
cd docs\ui-designs\generic-request\request-inventory
python build_inventory.py   # writes mockups\*.html
python render_inventory.py  # prints each sheet with headless Edge, merges, numbers the pages
```

The content is the `ITEMS` table and the sheet constants in `build_inventory.py`. The shell frame, the content
vocabulary and the flowchart helper are shared with the sibling documents through `../shell_parts.py`, and printing
through `../pdf_sheets.py`.
