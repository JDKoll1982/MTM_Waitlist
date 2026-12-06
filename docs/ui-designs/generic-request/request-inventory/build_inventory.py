"""Build the request-inventory document: every request the generic flow can produce, the outcomes that
duplicate each other, and the catalogue that would produce fewer of them.

Content only. The shell mockup, the vocabulary and the flowchart helper come from `../shell_parts.py`; printing comes
from `../pdf_sheets.py`.
"""

import html
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent.parent))

from shell_parts import (  # noqa: E402
    SHEET_CSS,
    buttons,
    cards,
    chip_row,
    flow_svg,
    item_cards,
    page,
    shell,
)

OUT = pathlib.Path(__file__).resolve().parent / "mockups"

# Every catalogue item, as the running screens present it.
# (category, item id, card title as drawn, what the next screen asks, shape, offered?)
P, PA, D, U, S, Q, T = (
    "part",
    "part + answer",
    "die",
    "dunnage",
    "scrap",
    "quantity only",
    "free text",
)

ITEMS = [
    ("Pickup", "pickup-coil", "Inventoried Goods", "part, sequence, on-hand", P, True),
    ("Pickup", "pickup-die", "Die", "one or more dies", D, True),
    ("Pickup", "pickup-component", "Inventoried Goods", "part, sequence, on-hand", P, True),
    ("Pickup", "pickup-fg", "Finished Product", "quantity", Q, True),
    ("Pickup", "pickup-ncm", "Non-Conforming (NCM)", "quantity", Q, True),
    ("Pickup", "pickup-wip", "Finished Product", "quantity", Q, True),
    ("Pickup", "pickup-outside-service", "Finished Product", "quantity", Q, True),
    ("Pickup", "pickup-riser-table", "Riser Table", "quantity", Q, True),
    ("Pickup", "pickup-dunnage", "Dunnage", "dunnage type, then part", U, True),
    ("Pickup", "pickup-scrap", "Scrap", "scrap type", S, True),
    ("Pickup", "pickup-hopper", "Pickup Hopper", "quantity", Q, True),
    ("Deliver", "deliver-coil", "Inventoried Goods", "part, sequence, on-hand", P, True),
    ("Deliver", "deliver-riser-table", "Riser Table", "quantity", Q, True),
    ("Deliver", "deliver-hopper", "Hopper", "quantity", Q, True),
    ("Deliver", "deliver-flatstock", "Inventoried Goods", "part, sequence, on-hand", P, True),
    ("Deliver", "deliver-component", "Inventoried Goods", "part, sequence, on-hand", P, True),
    ("Deliver", "deliver-die", "Die", "one or more dies", D, True),
    ("Deliver", "deliver-dunnage", "Dunnage", "dunnage type, then part", U, True),
    ("Deliver", "deliver-wrong-coil", "Wrong Coil", "part, then why it is wrong", PA, True),
    ("Deliver", "deliver-wrong-flatstock", "Wrong Flatstock", "part, then why it is wrong", PA, True),
    ("Assist", "assist-coil-turn", "Coil", "part, sequence, on-hand", P, False),
    ("Assist", "assist-table-place", "Place Parts on Table", "part, sequence, on-hand", P, False),
    ("Assist", "assist-table-remove", "Remove Parts from Table", "part, sequence, on-hand", P, False),
    ("Other", "other", "Other", "a short description, then quantity", T, True),
]

SHAPES = [P, PA, D, U, S, Q, T]

PROPOSED = [
    ("Part", "A part number, the sequence it stands at, what is on hand, and how many. One card covers every material "
             "and every product: the number itself says which it is.", "8 catalogue items"),
    ("Die", "One die by default; a tick turns on choosing several.", "2 items"),
    ("Dunnage", "A dunnage type, then the part that stands in for it.", "2 items"),
    ("Scrap", "One scrap type.", "1 item"),
    ("Thing at this work centre", "A short list of the fixed things a request can be about - a riser table, a hopper, "
                                  "a finished product and its kind - with how many. One card instead of six.",
     "8 items"),
    ("Other", "A short description, for anything the cards cannot say.", "1 item"),
]


def inventory_table() -> str:
    rows = []
    for index, (category, item_id, title, asks, shape, offered) in enumerate(ITEMS, start=1):
        klass = "" if offered else ' class="muted"'
        state = "offered" if offered else "never offered"
        rows.append(
            f"<tr{klass}><td class='n'>{index}</td><td>{category}</td><td class='mono'>{item_id}</td>"
            f"<td>{title}</td><td>{asks}</td><td>{shape}</td><td>{state}</td></tr>")
    return f"""
<table class="sum inv">
<tr><th>#</th><th>Category</th><th>Item</th><th>Card title, as drawn</th><th>What it asks next</th>
    <th>Shape</th><th>Offered?</th></tr>
{''.join(rows)}
</table>"""


def shape_table() -> str:
    rows = []
    for shape in SHAPES:
        members = [item for item in ITEMS if item[4] == shape]
        offered = [item for item in members if item[5]]
        rows.append(f"<tr><td class='n'>{shape}</td><td>{len(members)}</td><td>{len(offered)}</td>"
                    f"<td class='mono'>{', '.join(m[1] for m in members)}</td></tr>")
    return f"""
<table class="sum">
<tr><th>Shape</th><th>Items</th><th>Offered here</th><th>Which items</th></tr>
{''.join(rows)}
</table>"""


def before_item() -> str:
    items = [("Inventoried Goods", "Inventoried with: VISUAL"), ("Inventoried Goods", "Inventoried with: WIP App"),
             ("Die", ""), ("Finished Product", ""), ("Non-Conforming (NCM)", ""), ("Finished Product", ""),
             ("Finished Product", ""), ("Riser Table", ""), ("Dunnage", ""), ("Scrap", ""), ("Pickup Hopper", "")]
    return shell(page("Choose an item", "Pick the item this request is about.", item_cards(items, columns=3)),
                 actions=buttons(right=""))


def after_item() -> str:
    body = chip_row(["Pickup", "Deliver", "Other"], on=0)
    body += '<div style="margin-top:.5em"></div>'
    body += cards([("Part", "a part, its sequence, how many"),
                   ("Die", "one die, or several"),
                   ("Dunnage", "a type, then the part")])
    body += '<div style="margin-top:.5em"></div>'
    body += cards([("Thing at this work centre", "riser table, hopper, finished product"),
                   ("Scrap", "one scrap type"),
                   ("Other", "described in your own words")])
    return shell(page("Choose an item", "Six things a request can be about.", body), actions=buttons(right=""))


COLLAPSE = flow_svg(
    nodes=[
        ("a", 10, 30, 190, 56, "24 catalogue items", "21 offered, 3 never", "plain"),
        ("b", 250, 30, 190, 56, "20 cards today", "Pickup 11 &middot; Deliver 8 &middot; Other 1", "drop"),
        ("c", 490, 30, 170, 56, "7 shapes", "what is actually asked", "keep"),
        ("d", 710, 30, 210, 56, "6 cards proposed", "one per shape", "new"),
        ("e", 250, 150, 190, 56, "6 cards repeat it", "an outcome another card reaches", "drop"),
    ],
    edges=[("a", "b", ""), ("b", "c", ""), ("c", "d", ""), ("b", "e", "")],
    width=940, height=230)


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    sheets = []
    sheets.append(("0-cover.html", COVER))
    sheets.append(("1-inventory.html", INVENTORY))
    sheets.append(("2-duplicates.html", DUPLICATES))
    sheets.append(("3-what-app-shows.html", WHAT_APP_SHOWS))
    sheets.append(("4-proposal.html", PROPOSAL))
    sheets.append(("5-mapping.html", MAPPING))
    sheets.append(("6-impact.html", IMPACT))
    for name, markup in sheets:
        (OUT / name).write_text(markup, encoding="utf-8")
    print(f"wrote {len(sheets)} sheets to {OUT}")


def sheet_doc(eyebrow: str, title: str, pitch: str, body: str) -> str:
    return f"""<!doctype html><html><head><meta charset="utf-8"><title>{html.escape(title)}</title>
<style>{SHEET_CSS}{EXTRA_CSS}</style></head><body>
<section class="sheet">
<p class="eyebrow">{html.escape(eyebrow)}</p>
<h1>{html.escape(title)}</h1>
<p class="pitch">{pitch}</p>
{body}
</section></body></html>"""


EXTRA_CSS = """
table.sum.inv td { font-size: 8pt; padding: 3px 5px; }
table.sum.inv th { font-size: 7pt; padding: 3px 5px; }
table.sum .mono { font-family: Consolas, "Cascadia Mono", monospace; font-size: 7.6pt; }
table.sum tr.muted td { color: #9aa0a8; }
.blocks { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; margin: 10px 0 0; break-inside: avoid; }
.block { border-top: 2px solid #0f6cbd; padding-top: 6px; }
.block h3 { font-size: 8.6pt; margin: 0 0 4px; text-transform: uppercase; letter-spacing: .07em; color: #14335c; }
.block ul { margin: 0; padding-left: 13px; }
.block li { font-size: 8.5pt; margin-bottom: 3px; color: #33363c; }
.verdict { margin: 10px 0 0; border-left: 3px solid #0f6cbd; background: #f4f7fb; padding: 7px 10px;
  font-size: 9pt; color: #14335c; break-inside: avoid; }
.pair { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; margin: 0 0 4px; }
.pane .cap { font-size: 7.4pt; color: #5f6168; margin-top: 3px; }
.pane .cap b { color: #1b1b1f; text-transform: uppercase; letter-spacing: .06em; font-size: 7pt; }
.cap .tag { display:inline-block; border-radius: 20px; padding: 0 5px; font-size: 6.6pt; font-weight:600; }
.cap .real { background:#e6f2e8; color:#1d5c31; }
.cap .new { background:#e8f0fb; color:#14335c; }
figure { margin: 0; } figcaption { font-size: 7.6pt; color: #5f6168; margin-top: 3px; }
.shapes { display: grid; grid-template-columns: repeat(3, 1fr); gap: 6px; margin: 8px 0 0; }
.shape { border: 1px solid #dfe1e6; border-left: 3px solid #0f6cbd; border-radius: 4px; padding: 5px 7px; break-inside: avoid; }
.shape b { display: block; font-size: 8.8pt; color: #14335c; }
.shape span { font-size: 7.8pt; color: #33363c; }
.shape em { font-style: normal; font-size: 7pt; color: #5f6168; display: block; margin-top: 2px; }
.note { font-size: 8.3pt; color: #6b6f77; margin: 9px 0 0; }
"""


def blocks(pairs) -> str:
    out = []
    for heading, bullets in pairs:
        items = "".join(f"<li>{b}</li>" for b in bullets)
        out.append(f'<div class="block"><h3>{html.escape(heading)}</h3><ul>{items}</ul></div>')
    return f'<div class="blocks">{"".join(out)}</div>'


COVER = f"""<!doctype html><html><head><meta charset="utf-8"><title>What can be requested</title>
<style>{SHEET_CSS}{EXTRA_CSS}</style></head><body>
<section class="sheet">
<p class="eyebrow">MTM Waitlist - generic request - for review</p>
<h1>What can be requested, and how many ways</h1>
<p class="pitch">The third sheet set. The first asked whether the flow was the right shape; the second what each
screen draws. This one asks a bigger question: how many different requests the generic flow can produce, and how many
of them are the same request reached by a different card. It ends with a catalogue that produces six cards instead of
twenty.</p>

<div class="score">
  <div class="chip"><b>24</b><span>catalogue items</span></div>
  <div class="chip"><b>21</b><span>can be requested</span></div>
  <div class="chip"><b>20</b><span>cards drawn</span></div>
  <div class="chip"><b>7</b><span>request shapes</span></div>
  <div class="chip"><b>6</b><span>cards proposed</span></div>
</div>

{shape_table()}

{blocks([
    ("What this document found", [
        "Twenty cards stand in front of twenty-one items, but they ask only seven different questions.",
        "Four cards lead to the same request: a quantity of a finished product. Three of them even share the same "
        "title on screen.",
        "Two cards are both called Inventoried Goods and neither names the item behind it.",
        "The catalogue holds three Assist items that the generic flow deliberately never offers.",
        "Six cards ask nothing but a quantity, and one card hides 24 dunnage types and 158 parts.",
    ]),
    ("Where the facts come from", [
        "The 24 items and their card lines: <span class='mono'>RequestItemCatalog.cs</span>.",
        "The card titles: the resource file the item step resolves, plus the two family cards the flow adds itself.",
        "What each item asks: the token its card line declares, and its row in "
        "<span class='mono'>mtm_waitlist.waitlist_request_item_configs</span>.",
        "The card counts: a capture of the running application on 2026-12-06.",
    ]),
])}

<div class="verdict">The question is not how to draw twenty cards better. It is why a person choosing between
<b>Finished Product</b>, <b>Finished Product</b> and <b>Finished Product</b> is being asked to choose at all.</div>
</section></body></html>"""


INVENTORY = sheet_doc(
    "Sheet 1 of 6 - the inventory",
    "Every request the generic flow can produce",
    "One row per catalogue item: what the card is called, what the next screen asks, and which shape the request "
    "takes. The three Assist rows are kept in view because they are configured, and never offered.",
    f"""{inventory_table()}
<div class="verdict">Twenty-four items, seven shapes. Everything a person can raise is one of: a part, a part plus a
reason, one or more dies, dunnage, a scrap type, a quantity of a fixed thing, or a description in their own words.
</div>""")

DUPLICATES = sheet_doc(
    "Sheet 2 of 6 - the same request, reached twice",
    "Seven shapes, and the paths that lead to the same place",
    "A card is a path. An outcome is what the handler is asked to do. Counting cards counts paths, not outcomes - and "
    "several paths land on the same outcome.",
    f"""{COLLAPSE}
<table class="sum">
<tr><th>Outcome the handler is given</th><th>Paths to it today</th><th>Why they differ</th></tr>
<tr><td>Bring a quantity of a finished product</td><td><b>4 cards</b> - Finished Product &times;3, Non-Conforming (NCM)</td>
    <td>Only the stored item code. Three of the four print the same title.</td></tr>
<tr><td>Bring a riser table or a hopper</td><td><b>4 cards</b> - pickup and deliver, riser table and hopper</td>
    <td>The object and the direction. Nothing else is asked on any of them.</td></tr>
<tr><td>Bring the right coil instead of the wrong one</td><td><b>2 cards</b> - Wrong Coil, and a Pickup of the right coil</td>
    <td>One describes the swap, the other describes the collection.</td></tr>
<tr><td>Collect one or more dies</td><td><b>2 cards</b> &times; the number of dies per request</td>
    <td>The direction. A request for two dies and two requests for one die are the same work.</td></tr>
<tr><td>Take this dunnage</td><td><b>2 cards</b> - pickup and deliver, each of 24 types &times; 158 parts</td>
    <td>The direction, then one pair out of 3,792.</td></tr>
<tr class="today"><td>Anything at all, in words</td><td><b>1 card</b> - Other, unbounded text</td>
    <td>It can describe every outcome above, so it duplicates all of them.</td></tr>
</table>
{blocks([
    ("What actually differs between the duplicates", [
        "A direction: pickup brings something here, deliver takes it somewhere.",
        "A stored code: FG, WIP, Outside Service and NCM are one request with four names.",
        "A number of things: one die or three, in one request or in three.",
        "Nothing at all: the three cards titled Finished Product ask the same question and store the same shape.",
    ]),
    ("What does not differ", [
        "The questions asked: each of the four finished-product cards asks only a quantity.",
        "The data captured: category, item, quantity, and nothing else for all four.",
        "The handler's work: one sentence naming what and how many, whatever card produced it.",
    ]),
])}
<div class="verdict">Six of the twenty cards exist only to tell the store which code to write. A code the requester
never sees, cannot choose between, and does not need to - because the store can derive it from what the request
already says.</div>""")

WHAT_APP_SHOWS = sheet_doc(
    "Sheet 3 of 6 - what the running app shows",
    "Eleven cards for one category, and three of them are the same",
    "The item step as captured on this workstation. The three anomalies below are visible in it, and each is a "
    "catalogue decision rather than a drawing mistake.",
    f"""<figure class="pane"><div class="cap"><b>THE ITEM STEP</b> <span class="tag real">real capture</span></div>
  <div class="shell"><img src="img/before-item.png" alt="the item step in the running application"></div>
  <figcaption>Pickup, captured at 1769 &times; 937 on 2026-12-06. Eleven cards; the fourth row is cut off behind the
  action bar.</figcaption></figure>
  <div>
    {blocks([
        ("Anomaly 1 - two cards with one name", [
            "The first two cards are both titled Inventoried Goods. Neither prints the item behind it: one is the coil "
            "and flatstock lookup in Visual, the other the component lookup in the WIP app.",
            "The item step already folds five catalogue items into these two cards, so the flow can simplify when it "
            "wants to - it has simply stopped half way.",
        ]),
        ("Anomaly 2 - four cards, one request", [
            "Finished Product appears three times (FG, WIP, Outside Service) and Non-Conforming (NCM) sits beside "
            "them. All four ask a quantity and store a code.",
            "A person cannot tell the three Finished Product cards apart, so the choice is not a choice.",
        ]),
        ("Anomaly 3 - three rows that can never appear", [
            "The catalogue holds Assist items (coil turn, place parts, remove parts) and the category is deliberately "
            "not offered to a generic request.",
            "Three of the twenty-four rows are therefore configuration that no screen can ever use.",
        ]),
        ("Anomaly 4 - one card, 3,792 answers", [
            "The dunnage card opens a grid of 24 types and then 158 parts. The item step asks one question; the next "
            "screen asks from a list larger than every other screen combined.",
        ]),
    ])}
  </div>
<div class="verdict">None of these is a layout defect. Each is a catalogue that grew by adding a row for every
distinction, when the flow only ever needed the distinction the handler acts on.</div>""")

PROPOSAL = sheet_doc(
    "Sheet 4 of 6 - the proposal",
    "Six cards, one per shape",
    "The same six questions the flow asks today, in the fewest cards that can ask them. Nothing a handler acts on is "
    "lost: what to bring, how many, and which one.",
    f"""<div class="pair">
  <figure class="pane"><div class="cap"><b>BEFORE</b> <span class="tag real">rebuilt from the running screen</span></div>
  {before_item()}<figcaption>Eleven cards for Pickup, three of them the same request, two of them sharing a title.
  </figcaption></figure>
  <figure class="pane"><div class="cap"><b>AFTER</b> <span class="tag new">proposed</span></div>
  {after_item()}<figcaption>Six cards, one per shape. The part card absorbs every material and product; the thing card
  absorbs the four fixed objects.</figcaption></figure>
</div>
<div class="shapes">
{''.join(f'<div class="shape"><b>{html.escape(name)}</b><span>{html.escape(text)}</span><em>{html.escape(covers)}</em></div>'
         for name, text, covers in PROPOSED)}
</div>
{blocks([
    ("What is preserved", [
        "Every question: a part number and its sequence, a die, a dunnage pair, a scrap type, how many, or a "
        "description.",
        "Every stored value: the request still carries a category, an item code, the answer and the quantity - the "
        "code is derived from the shape and the card, not chosen by the person.",
    ]),
    ("What is dropped", [
        "The person's choice between four codes that ask the same question.",
        "Two cards that share one title and name no item.",
        "Three catalogue rows that can never be offered.",
    ]),
])}
<div class="verdict">Six cards where there were twenty, and six shapes where there were seven. The proposal is not a
new flow: it is the same flow with the catalogue stopped from growing a row per synonym.</div>""")

MAPPING = sheet_doc(
    "Sheet 5 of 6 - the mapping, and what has to be decided",
    "Where every current item goes",
    "Nothing is deleted from the store by this document. Each current item maps to a card and a stored code, so the "
    "queue, the audit and the review keep a value they can read.",
    """<table class="sum">
<tr><th>Today</th><th>Card after</th><th>What the store keeps</th></tr>
<tr><td>pickup-coil, pickup-component, deliver-coil, deliver-flatstock, deliver-component</td>
    <td><b>Part</b></td><td>The item code is derived from the part number's kind and the direction.</td></tr>
<tr><td>assist-coil-turn, assist-table-place, assist-table-remove</td><td><b>Part</b></td>
    <td>Unchanged, and still never offered to a generic request.</td></tr>
<tr><td>deliver-wrong-coil, deliver-wrong-flatstock</td><td><b>Part</b>, with its question</td>
    <td>The answer becomes the part card's own question rather than a separate item.</td></tr>
<tr><td>pickup-die, deliver-die</td><td><b>Die</b></td><td>Direction and the dies chosen.</td></tr>
<tr><td>pickup-dunnage, deliver-dunnage</td><td><b>Dunnage</b></td><td>Direction, type and part.</td></tr>
<tr><td>pickup-scrap</td><td><b>Scrap</b></td><td>The scrap type.</td></tr>
<tr><td>pickup-fg, pickup-wip, pickup-outside-service, pickup-ncm</td><td><b>Thing</b>, kind chosen on the card</td>
    <td>The kind, only if the plant decides it wants it.</td></tr>
<tr><td>pickup-riser-table, deliver-riser-table, pickup-hopper, deliver-hopper</td><td><b>Thing</b></td>
    <td>Which object, and the direction.</td></tr>
<tr><td>other</td><td><b>Other</b></td><td>The description, unchanged.</td></tr>
</table>
<div class="blocks" style="grid-template-columns:1fr 1fr">
  <div class="block"><h3>The decisions only the plant can make</h3><ul>
    <li>Does a handler act differently on a finished good, work in process, outside-service stock and a
        non-conforming item? If not, one card and one code.</li>
    <li>Is a riser table or a hopper a thing to ask for, or a part number like any other? If it is a part, the thing
        card loses two of its four entries and could fold into the part card.</li>
    <li>Is "bring the right coil instead" a separate request, or a note on a delivery? One card or none.</li>
    <li>Does any report or audit key on the item code? That answer sets how the derived codes must look.</li>
  </ul></div>
  <div class="block"><h3>What must not change</h3><ul>
    <li>The review still lists every answer, and the quantity stays editable there.</li>
    <li>The queue still stores a category, an item and the answer, so a handler's screen is unchanged.</li>
    <li>Pickup and deliver stay distinct: they are different work, not two names for one.</li>
    <li>The three Assist items stay out of the generic flow, as the flow's own catalogue says they should.</li>
  </ul></div>
</div>
<div class="verdict">Every row above is a mapping, not a deletion. The only irreversible part is the answer to the
first question - whether the four finished-product codes earn their keep - and that is a plant decision, not a
drawing one.</div>""")

IMPACT = sheet_doc(
    "Sheet 6 of 6 - what it does to the flow",
    "What the person sees, and what it saves",
    "The catalogue is upstream of every screen. Fewer cards means fewer shapes on the item screen, fewer branches "
    "after it, and less to explain in the review.",
    """<table class="sum">
<tr><th></th><th>Today</th><th>After</th></tr>
<tr class="today"><td>Screens to raise a request</td><td>6</td><td>3 - build, review, result</td></tr>
<tr><td>Taps</td><td>8 to 9</td><td>5</td></tr>
<tr><td>Cards on the item step, Pickup</td><td>11</td><td>6</td></tr>
<tr><td>Cards across every category</td><td>20</td><td>6 per direction</td></tr>
<tr><td>Distinct requests a person can name</td><td>21 items</td><td>6 shapes</td></tr>
<tr><td>Paths to "a quantity of finished product"</td><td>4</td><td>1</td></tr>
<tr><td>Choices on the dunnage step</td><td>24 types, then 158 parts</td><td>a search, and a filter</td></tr>
<tr><td>Catalogue rows no screen can offer</td><td>3</td><td>0</td></tr>
</table>
{blocks([
    ("What this lets the other two documents do", [
        "The first document's Idea A becomes safe to build: with six cards there is nothing to scroll, so the step "
        "that clipped its fourth row cannot clip.",
        "The second document's cut C1 - folding the category into a chip - needs only one category vocabulary rather "
        "than an item per synonym.",
        "Cut C5 - ordering cards by use - has six things to order instead of eleven, and a use count that means "
        "something.",
    ]),
    ("What has to happen first", [
        "Answer the four questions on the previous sheet. The catalogue change is one commit; the answer to the "
        "finished-product question changes what that commit deletes.",
        "Decide whether existing queue rows are left as they are. They can be: the mapping reads both ways.",
        "Then the flow cuts in the second document land on six cards instead of twenty.",
    ]),
])}
<div class="verdict">The smallest version of this is not the six cards. It is deleting the three cards that are
copy of a fourth, which needs one decision and touches one catalogue table.</div>""")


if __name__ == "__main__":
    main()
