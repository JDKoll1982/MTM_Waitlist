# Generic request - workflow shapes

Six sheets that describe the generic request workflow in plain words: what a person walks today, and five ways it
could be simpler. One PDF, US Letter portrait, one sheet per page.

**The deliverable:** `generic-request-workflow-shapes.pdf`

| Sheet | Shape | Screens | Taps |
| --- | --- | --- | --- |
| 1 | What happens today | 6 | 8-9 |
| 2 | Idea A - every tap moves you on | 5 | 5-6 |
| 3 | Idea B - one page, top to bottom | 2 | 4-5 |
| 4 | Idea C - say what you need, then check it | 3 | 2-3 |
| 5 | Idea D - start from last time | 3 | 3 |
| 6 | Idea E - keep the screens, show the shape | 5 | 5-6 |

Nothing in the sheets is built. They change no business rule: every idea asks the same questions the request asks
today, or fewer.

## Rebuilding

```powershell
cd docs\ui-designs\generic-request\workflow-shapes
python build_wireframes.py     # writes mockups\*.html
python render_wireframes.py    # prints each sheet with headless Edge, merges, numbers the pages
```

`build_wireframes.py` holds the content: one tuple per screen, and one entry per sheet in `SHEETS`. Edit the words
there, never the generated HTML.

`render_wireframes.py` needs Microsoft Edge (present on Windows) and PyMuPDF. It prints each sheet separately, so a
sheet longer than one page flows onto the next page rather than being clipped, then merges the sheets in order and
adds a footer naming the sheet and its page count. A card never splits across the break.

## Layout

```
workflow-shapes/
  build_wireframes.py                the content and the stylesheet
  render_wireframes.py               Edge print, merge, footer, page images
  mockups\*.html                     generated, one per sheet
  pngs\page-NN.png                   one image per printed page
  printed\*.pdf                      one PDF per sheet, before the merge
  generic-request-workflow-shapes.pdf
```

## Where the screen names come from

The screen titles are the real ones: `MTM_Waitlist.GenericRequest/Strings/en-us/Resources.resw`. The step order and
the conditional steps come from `MTM_Waitlist.GenericRequest/Services/GenericRequestFlowRules.cs`. The categories and
items drawn on the cards are the ones in `mtm_waitlist.waitlist_request_item_configs`, read on 2026-12-06: Pickup,
Deliver, Assist and Other, with the items each carries.
