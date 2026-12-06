"""Build the screen-shape document: what each screen of the generic request draws, why, and the cuts.

Everything here is content. The shell mockup, the flowchart helper and the print stylesheet live in
`shell_parts.py`; printing lives in `../pdf_sheets.py`.
"""

import html
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent.parent))

from shell_parts import (
    SHEET_CSS,
    buttons,
    cards,
    chip_row,
    field,
    flow_svg,
    item_cards,
    page,
    rows,
    shell,
)

OUT = pathlib.Path(__file__).resolve().parent / "mockups"


# ---------------------------------------------------------------- present-day mockups

def before_category() -> str:
    return shell(
        page("Choose a category", "The category narrows the item list to the things this work center handles.",
             cards([("Pickup", "Move a thing from another location to this work center."),
                    ("Deliver", "Deliver a thing to this work center."),
                    ("Other", "Anything else, described in your own words.")])),
        actions=buttons(right=""))


def before_item(clipped: bool = True) -> str:
    items = [("Inventoried Goods", "Inventoried with: VISUAL"), ("Inventoried Goods", "Inventoried with: WIP App"),
             ("Die", ""), ("Finished Product", ""), ("Non-Conforming (NCM)", ""), ("Finished Product", ""),
             ("Finished Product", ""), ("Riser Table", ""), ("Dunnage", ""), ("Scrap", ""), ("Pickup Hopper", "")]
    body = item_cards(items)
    if clipped:
        body += ('<div class="note" style="margin-top:.4em">&#9660; the fourth row is cut off here: '
                 '11 cards, one screen, nothing scrolls to it</div>')
    return shell(page("Choose an item", "Pick the item this request is about.", body),
                 actions=buttons(right=""))


def before_die() -> str:
    body = field("Die number or part number") + '<div style="margin-top:.5em"></div>' + cards(
        [("FGT0279-02", "Bracket, left hand<br>Location: Die Shop rack 4"),
         ("FGT0311-01", "Bracket, right hand<br>Location: Die Shop rack 4"),
         ("FGT0455-03", "Gusset, 18 gauge<br>Location: Vits rack 1")])
    return shell(page("Find the die",
                      "Search by die (FGT) number or by the part the die makes, then choose every die the request needs.", body), actions=buttons(right="Continue"))


def before_part() -> str:
    body = field("Part number")
    body += cards([("S16678", "Bracket weld &middot; Inventoried with VISUAL")], columns=2)
    body += ' ' + card_row_placeholder()
    return shell(page("State the part",
                      "Type the part number, choose the sequence it is standing at, and check how much is on hand.",
                      body), actions=buttons(right="Continue"))


def card_row_placeholder() -> str:
    return ('<div class="ghost" style="margin-top:.3em">Sequence 10 &middot; Sequence 20 &middot; Sequence 30 '
            '&nbsp;&nbsp;|&nbsp;&nbsp; On hand 42 &middot; Answered by Infor Visual</div>')


def before_dunnage() -> str:
    types = [(f"Type {n}", "") for n in range(1, 13)]
    body = card_row_placeholder_types(types)
    return shell(page("Choose dunnage", "Choose a dunnage type, then the part that stands in for it.", body),
                 actions=buttons(right="Continue"))


def card_row_placeholder_types(types) -> str:
    cells = "".join(f'<div class="card" style="min-height:1.6em;padding:.3em .4em">'
                    f'<span class="nm">{name}</span></div>' for name, _ in types)
    return f'<div class="cards c6" style="grid-template-columns:repeat(6,1fr);gap:.3em">{cells}</div>'


def before_scrap() -> str:
    return shell(page("State the scrap type", "Pick the scrap type the request needs.",
                      cards([("3003 Aluminum", ""), ("5052 Aluminum", ""), ("Galvanized Steel", ""),
                             ("Steel", ""), ("Copper", ""), ("Brass", "")])),
                 actions=buttons(right="Continue"))


def before_details() -> str:
    body = ('<div class="fld" style="width:6em">1</div>'
            '<div class="note" style="margin-top:.5em">Quantity. The whole screen asks this one number.</div>')
    return shell(page("Details", "Say how many of this item the request is for. It is due at the end of the time its type allots.", body), actions=buttons(right="Continue"))


def before_review() -> str:
    body = rows([("Work center", "Die Shop"), ("Category", "Pickup"), ("Item", "Die"),
                 ("Die", "FGT0279-02 (Die Shop rack 4)"), ("Estimated minutes", "45"), ("Quantity", "1")])
    return shell(page("Review the request", "Check every answer. Going back keeps what you already chose.", body),
                 actions=buttons(right="Raise the request"))


def before_result() -> str:
    body = ('<div class="nm" style="font-size:1.2em">Request completed</div>'
            '<div class="note">The request was raised and is now on the waitlist.</div>'
            '<div style="margin-top:.6em;display:flex;gap:.4em"><span class="btn">Add Another Request</span>'
            '<span class="btn go">Return to Waitlist</span></div>')
    return shell(page("Result", "What happened when the request was raised.", body), actions=buttons(right=""))


# ---------------------------------------------------------------- proposed mockups

def after_category_folded() -> str:
    body = chip_row(["Pickup 11", "Deliver 9", "Other 1"], on=0)
    body += '<div style="margin-top:.5em"></div>'
    body += item_cards([("Die", "asks for a die"), ("Coil", "asks for a part"),
                        ("Dunnage", "asks for dunnage"), ("Scrap", "asks for a scrap type"),
                        ("Finished Product", "nothing more to ask")])
    return shell(page("Choose an item", "Pick what this request is about. The category narrows the list.",
                      body), actions=buttons(right=""))


def after_item() -> str:
    body = '<div class="note">Three used most at this work center</div>'
    body += '<div class="cards c3" style="margin-top:.3em">' + "".join(
        f'<div class="card hi" style="min-height:2.6em"><div class="nm">{n}</div>'
        f'<div class="de">{d}</div></div>' for n, d in
        (("Die", "asks for a die"), ("Coil", "asks for a part"), ("Finished Product", "nothing more to ask"))) + '</div>'
    body += '<div class="note" style="margin-top:.4em">Everything else</div>'
    body += ('<div class="list" style="margin-top:.2em">' + "".join(
        f'<div class="li"><span class="g">&#9642;</span><span>{n}</span>'
        f'<span style="margin-left:auto" class="note">{d}</span></div>'
        for n, d in (("Dunnage", "asks for dunnage"), ("Scrap", "asks for a scrap type"),
                     ("Non-Conforming (NCM)", "asks for a part"), ("Riser Table", ""),
                     ("Pickup Hopper", ""))) + '</div>')
    return shell(page("Choose an item", "The three this work center raises most, then everything else.",
                      body), actions=buttons(right=""))


def after_die() -> str:
    body = field("Die number or part number &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; 3 dies &nbsp; &#9745; I need more than one")
    body += '<div style="margin-top:.5em"></div>'
    body += cards([("FGT0279-02", "Bracket, left hand &middot; rack 4"),
                   ("FGT0311-01", "Bracket, right hand &middot; rack 4"),
                   ("FGT0455-03", "Gusset, 18 gauge &middot; Vits rack 1")])
    return shell(page("Find the die", "Search by die number or the part it makes. A click takes it.", body),
                 actions=buttons(right="Continue"))


def after_part() -> str:
    body = ('<div class="card hi"><div class="nm">S16678 &middot; Bracket weld</div>'
            '<div class="de">Inventoried with VISUAL &middot; Stage: WIP</div>'
            '<div class="row"><span class="badge">Sequence 10</span><span class="badge">Sequence 20</span>'
            '<span class="badge">Sequence 30</span></div>'
            '<div class="row"><span class="captionline">On hand at sequence 20:</span>'
            '<span class="nm">42</span></div></div>')
    body += ('<div class="note" style="margin-top:.35em">One panel: the part, its sequences as chips, and the '
             'figure for the sequence chosen.</div>')
    return shell(page("State the part", "Type the part number, pick the sequence, see what is on hand.", body),
                 actions=buttons(right="Use this part"))


def after_dunnage() -> str:
    body = field("Part number, or a word")
    body += '<div style="margin-top:.4em">' + chip_row(["All 24 types", "Bulk bags", "Totes", "Racks"], on=0) + '</div>'
    body += '<div class="list" style="margin-top:.4em">' + "".join(
        f'<div class="li"><span class="g">&#9642;</span><span>{p}</span>'
        f'<span style="margin-left:auto" class="note">{t} &middot; last used</span></div>'
        for p, t in (("DUN-004182", "Bulk bags"), ("DUN-004190", "Bulk bags"), ("DUN-003311", "Totes"),
                     ("DUN-002877", "Racks"))) + '</div>'
    return shell(page("Choose dunnage", "Type the part, or narrow by the type.", body),
                 actions=buttons(right="Use this one"))


def after_scrap() -> str:
    body = '<div style="margin-top:.3em">' + chip_row(
        ["3003 Aluminum", "5052 Aluminum", "Galvanized Steel", "Steel", "Copper", "Brass"]) + '</div>'
    body += '<div class="note" style="margin-top:.5em">One row of chips. A click takes the type and leaves.</div>'
    return shell(page("State the scrap type", "Pick the scrap type the request needs.", body),
                 actions=buttons(right=""))


def after_review() -> str:
    body = ('<div class="note" style="margin-bottom:.3em">Where</div>'
            + rows([("Work center", "Die Shop"), ("Category", "Pickup"), ("Item", "Die")])
            + '<div class="note" style="margin:.4em 0 .3em">What</div>'
            + rows([("Die", "FGT0279-02 &middot; rack 4"), ("Estimated minutes", "45")])
            + '<div class="note" style="margin:.4em 0 .3em">How many</div>'
            + rows([("Quantity", "1 &nbsp;&nbsp;<span class=\"badge\">change</span>")]))
    return shell(page("Review the request", "Three groups, each changeable in place.", body),
                 actions=buttons(right="Raise the request"))


def after_result() -> str:
    body = ('<div class="nm" style="font-size:1.2em">Request completed</div>'
            '<div class="note">The request was raised and is now on the waitlist.</div>'
            '<div style="margin-top:.6em;display:flex;gap:.4em"><span class="btn">New Request</span>'
            '<span class="btn go">Back to the Waitlist</span>'
            '<span class="note" style="margin-left:auto">More &#9662;</span></div>')
    return shell(page("Result", "What happened when the request was raised.", body), actions=buttons(right=""))


def after_build() -> str:
    """The one screen the four cheap cuts leave behind: category chips, the item, and its one detail."""
    body = chip_row(["Pickup 11", "Deliver 9", "Other 1"], on=0)
    body += ('<div class="cards c3" style="margin-top:.4em">'
             '<div class="card hi" style="min-height:2.4em"><div class="nm">Die</div>'
             '<div class="de">asks for a die</div></div>'
             '<div class="card" style="min-height:2.4em"><div class="nm">Coil</div>'
             '<div class="de">asks for a part</div></div>'
             '<div class="card" style="min-height:2.4em"><div class="nm">Finished Product</div>'
             '<div class="de">nothing more to ask</div></div></div>')
    body += '<div style="margin-top:.45em">' + field("Die number or part number &nbsp;&nbsp; 3 dies") + '</div>'
    body += ('<div class="rows" style="margin-top:.35em"><div class="r"><span class="k">FGT0279-02</span>'
             '<span>Bracket, left hand &middot; rack 4</span>'
             '<span style="margin-left:auto" class="note">click takes it</span></div></div>')
    return shell(page("New request", "Pick what you need; the list narrows as you choose.", body),
                 actions=buttons(right="Continue"))


# ---------------------------------------------------------------- flowcharts

TODAY_FLOW = flow_svg(
    nodes=[
        ("wait", 10, 40, 150, 62, "Waitlist", "the + button", "plain"),
        ("wc", 210, 40, 210, 62, "Select work center", "26 centres, 6-step rail", "drop"),
        ("cat", 480, 40, 170, 62, "Choose a category", "3 cards", "drop"),
        ("item", 710, 40, 200, 62, "Choose an item", "up to 11 cards", "keep"),
        ("detail", 150, 190, 250, 62, "The one detail step", "part, die, dunnage, scrap", "keep"),
        ("qty", 460, 190, 170, 62, "Details", "one number box", "drop"),
        ("review", 690, 190, 180, 62, "Review", "up to 10 rows", "keep"),
        ("done", 400, 330, 180, 62, "Result", "up to 5 buttons", "keep"),
    ],
    edges=[("wait", "wc", ""), ("wc", "cat", ""), ("cat", "item", ""), ("item", "detail", ""),
           ("detail", "qty", ""), ("qty", "review", ""), ("review", "done", "")],
    width=940, height=392)


AFTER_FLOW = flow_svg(
    nodes=[
        ("wait", 10, 60, 150, 62, "Waitlist", "the + button", "plain"),
        ("wc", 210, 60, 210, 62, "Select work center", "already asked here", "keep"),
        ("build", 480, 60, 230, 62, "Build the request", "chips, cards, one search", "new"),
        ("review", 770, 60, 160, 62, "Review", "3 groups", "keep"),
        ("done", 770, 200, 160, 62, "Result", "2 buttons", "keep"),
    ],
    edges=[("wait", "wc", ""), ("wc", "build", ""), ("build", "review", ""), ("review", "done", "")],
    width=960, height=272)


PART_FLOW = flow_svg(
    nodes=[
        ("p", 10, 20, 180, 56, "Type the part", "one field", "keep"),
        ("s", 230, 20, 180, 56, "Pick a sequence", "chips in the panel", "new"),
        ("q", 450, 20, 200, 56, "See what is on hand", "one figure", "keep"),
    ],
    edges=[("p", "s", ""), ("s", "q", "")],
    width=680, height=100, title="AFTER - one panel, no second grid")


DUNNAGE_FLOW = '<div style="display:grid;grid-template-columns:1fr 1fr;gap:14px">' + (
    flow_svg(nodes=[("t", 10, 20, 190, 56, "Choose a type", "24 cards", "drop"),
                    ("p", 260, 20, 200, 56, "Choose a part", "158 parts in all", "keep")],
             edges=[("t", "p", "then")], width=480, height=96, title="BEFORE - two grids in a row")
    + flow_svg(nodes=[("s", 10, 20, 300, 56, "One search, the type as a filter", "the part you know", "new"),
                      ("p", 370, 20, 200, 56, "Choose a part", "158 parts, 8 shown", "keep")],
               edges=[("s", "p", "then")], width=600, height=96, title="AFTER - one grid")) + '</div>'


# ---------------------------------------------------------------- sheet content

def cut(number: str, text: str, saving: str) -> str:
    return f'<div class="cut"><span class="n">C{number}</span><span>{text}</span><span class="s">{saving}</span></div>'


def cuts(items) -> str:
    body = "".join(cut(number, text, saving) for number, text, saving in items)
    return f'<div class="cuts"><h3>The cuts</h3>{body}</div>'


def blocks(pairs) -> str:
    out = []
    for heading, bullets in pairs:
        items = "".join(f"<li>{b}</li>" for b in bullets)
        out.append(f'<div class="block"><h3>{html.escape(heading)}</h3><ul>{items}</ul></div>')
    return f'<div class="blocks">{"".join(out)}</div>'


def pane(label: str, kind: str, content: str, caption: str) -> str:
    """One mockup beside its caption. `kind` is 'real' (a capture), 'built' (rebuilt) or 'new' (proposed)."""
    return (f'<figure class="pane"><div class="cap"><b>{html.escape(label)}</b> '
            f'<span class="tag {kind}">{ {"real": "real capture", "built": "rebuilt from the screen", "new": "proposed"}[kind] }</span></div>'
            f'{content}<figcaption>{caption}</figcaption></figure>')


def capture(name: str, alt: str) -> str:
    return f'<div class="shell"><img src="img/{name}" alt="{alt}"></div>'


def sheet(spec: dict) -> str:
    return f"""<!doctype html><html><head><meta charset="utf-8"><title>{html.escape(spec['title'])}</title>
<style>{SHEET_CSS}</style></head><body>
<section class="sheet">
<p class="eyebrow">{html.escape(spec['eyebrow'])}</p>
<h1>{html.escape(spec['title'])}</h1>
<p class="pitch">{spec['pitch']}</p>
{spec['body']}
</section>
</body></html>"""


def page_cover() -> str:
    return f"""<!doctype html><html><head><meta charset="utf-8"><title>Generic request - screens and shapes</title>
<style>{SHEET_CSS}</style></head><body>
<section class="sheet">
<p class="eyebrow">MTM Waitlist - generic request - for review</p>
<h1>Every screen, what it draws, and the cuts</h1>
<p class="pitch">The companion to the workflow-shape sheets. This one takes each screen of the generic request in
turn: what it puts in front of a person, the rule that decides that, and the specific things that could be drawn
less. Every suggestion carries the saving in screens, cards or taps, so the cheap ones can be told from the
expensive ones. Nothing here is built.</p>

<style>.shots{{display:grid;grid-template-columns:1fr 1fr;gap:10px;margin:6px 0 0}}</style>
<div class="shots">
  {pane("The running app, today", "real", capture("before-category.png",
        "the running application showing the category step"), "The category step, captured from the running app on this workstation (1769 x 937). The frame, the pane, the header and the banner are the real ones.")}
  {pane("The running app, today", "real", capture("before-item.png",
        "the running application showing the item step"),
        "The item step. Eleven cards do not fit: the fourth row is cut off behind the action bar. This is the defect the shapes make for themselves on the busiest screen.")}
</div>

<h2>The arithmetic, in one place</h2>
<table class="sum">
<tr><th>Screen</th><th>What it puts on the screen</th><th>Decisions it asks</th><th>Cuts</th></tr>
<tr class="today"><td>Choose a work center</td><td>1 card here (26 in the catalogue, 1 marked generic)</td><td>1</td><td>C22, C23</td></tr>
<tr><td>Choose a category</td><td>3 cards, each with a description</td><td>1</td><td>C1, C2, C3</td></tr>
<tr><td>Choose an item</td><td>up to 11 cards, 5 lines each</td><td>1 (plus its question)</td><td>C4 - C7</td></tr>
<tr><td>The one detail step</td><td>part: 2 grids and 6 rows &middot; die: 3 cards &middot; dunnage: 24 + 158 &middot; scrap: 6 cards</td><td>1 - 3</td><td>C8 - C17</td></tr>
<tr><td>Details</td><td>one number box</td><td>1</td><td>C18</td></tr>
<tr><td>Review</td><td>up to 10 rows</td><td>1</td><td>C19, C20</td></tr>
<tr><td>Result</td><td>up to 5 buttons</td><td>1</td><td>C21</td></tr>
</table>

<div class="legend">
<div><b>Real capture</b> - a photograph of the running application, taken on this workstation.</div>
<div><b>Rebuilt</b> - drawn from that screen's own markup, for a screen that was not captured.</div>
<div><b>Proposed</b> - the screen as the cut would leave it. Nothing on it exists yet.</div>
<div><b>Cn</b> - a numbered cut, collected and ranked on the last sheet.</div>
</div>

<p class="note">The counts are this workstation's, read on 2026-12-06: one generic work center (Die Shop), three
categories offered (Pickup 11 items, Deliver 9, Other 1), six dies in the Visual mirror, six scrap types, 24 dunnage
types holding 158 parts.</p>
</section>
</body></html>"""


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    files = [("0-cover.html", page_cover())]
    files.extend((name, sheet(spec)) for name, spec in SHEETS)
    for name, markup in files:
        (OUT / name).write_text(markup, encoding="utf-8")
    print(f"wrote {len(files)} sheets to {OUT}")


SHEETS = [
    ("1-flow-today.html", {
        "eyebrow": "Sheet 1 of 11 - the flow today, drawn",
        "title": "Six screens, and a rail that promises the wrong ones",
        "pitch": "Every generic request walks the same ladder. Which detail step appears depends on the item, and the only progress indicator the person has seen so far belongs to a different flow.",
        "body": f"""
{TODAY_FLOW}
{blocks([
    ("What the data actually holds", [
        "26 work centers in the catalogue; exactly 1 is marked generic, so the work center screen shows 1 card.",
        "3 categories are offered - Pickup, Deliver, Other. Pickup carries 11 items, Deliver 9, Other 1.",
        "Of the 24 configured items, 15 ask nothing, 6 ask a choice and 3 ask for text.",
        "The detail step draws from 6 dies, 6 scrap types, or 24 dunnage types holding 158 parts.",
    ]),
    ("What that costs the person", [
        "The rail on the selecting screen reads Work Center, Category, Item, Details, Confirm, Complete - the work-order flow's steps. A die request walks Work Center, Category, Item, Die, Review, Result: the rail names a screen that never comes and never names the one that does.",
        "Two screens ask for one thing and then a button: the work center, and the detail step.",
        "One screen asks a single number, and only for items that need no part, die, dunnage or scrap.",
        "The busiest screen (11 item cards) does not fit: the fourth row is clipped behind the action bar.",
    ]),
])}
<div class="verdict">The flow is not broken. It is longer than the work, and it hides how much is left. Everything
on the following sheets is a way to draw less without asking less.</div>
""",
    }),

    ("2-flow-after.html", {
        "eyebrow": "Sheet 2 of 11 - the flow after the cheap cuts",
        "title": "Three screens instead of six",
        "pitch": "Four cuts do almost all of the work: the work center comes from the screen that already asked, the category becomes a filter, the detail step keeps its search, and the one-number screen goes away.",
        "body": f"""
{AFTER_FLOW}
<div class="pair">
  {pane("AFTER", "new", after_build(),
        "The one screen the four cheap cuts leave behind, in the application's own frame: the category as chips, the item as a card, and the one detail the item needs, on the same page.")}
</div>
{blocks([
    ("What it costs to get there", [
        "C23 - the entry screen has already been told the work center, so stop asking for it a second time.",
        "C1 - the three categories become chips at the top of the item screen, carrying their counts.",
        "C12 - the detail step keeps one search and one panel, instead of a second grid and three retries.",
        "C18 - the quantity stops being a screen and becomes a row in the review, still editable.",
    ]),
    ("What it saves", [
        "Screens a request walks: 6 to 3 (build, review, result), with the work center taken from the entry.",
        "Taps: 8 to 9 becomes 5 - one chip, one card, one search or one click, one raise, one dismiss.",
        "Card shapes on the busiest screen: 11 cards of 5 lines becomes 3 cards of 2 lines and a list.",
        "Two screens that only confirmed a tap are gone; nothing that was asked is lost.",
    ]),
])}
<div class="verdict">The whole request becomes the thing it is: pick what you need, then check it and send it. The
rest of the sheets show each cut on its own screen, in the application's own frame.</div>
""",
    }),

    ("3-category.html", {
        "eyebrow": "Sheet 3 of 11 - choose a category",
        "title": "Three cards that only narrow a list",
        "pitch": "The category screen exists to filter the item screen. It shows three cards, each with a description, and then leaves on the tap.",
        "body": f"""
<div class="pair">
  {pane("BEFORE", "real", capture("before-category.png", "the category step in the running app"),
        "Captured from the running app. Three cards, a hairline, one description each, and Back. No Continue - the tap is the answer.")}
  {pane("AFTER", "new", after_category_folded(),
        "The same choice as a chip row above the items, each chip carrying how many items it holds. The category screen is gone; the filter is where it is used.")}
</div>
{blocks([
    ("What it draws", [
        "3 cards, 3 lines each: the name, a rule, and a one-line description.",
        "A Back button. There is no Continue, because a tap already answers.",
        "Behind it: GenericRequestCategoryCatalog filtered to the categories that hold at least one item.",
    ]),
    ("Why those", [
        "The screen is a filter and says so: its own intro reads &quot;The category narrows the item list&quot;. A filter drawn as a screen costs a whole screen and a whole navigation for one of three answers.",
        "The descriptions are true but not decision-shaped: nobody chooses Pickup because it means moving a thing.",
        "When a job is running, this screen also carries the fill offer - a second question on a one-question screen.",
    ]),
])}
{cuts([
    ("1", "Fold the three categories into a chip row on the item screen, each chip carrying its count.", "-1 screen, -1 tap"),
    ("2", "If the cards stay, trade the description for the count: &quot;Pickup 11&quot; decides, a description does not.", "-3 lines"),
    ("3", "Move the job-fill offer to the item screen, where the job actually fills something in.", "-6 elements"),
])}
<div class="verdict">The cheapest screen to delete is the one whose answer is a filter. Cut C1 removes it and gives the item screen a better header at the same time.</div>
""",
    }),

    ("4-item.html", {
        "eyebrow": "Sheet 4 of 11 - choose an item",
        "title": "Eleven cards, five lines each, one of them clipped",
        "pitch": "The busiest screen in the flow. Eleven cards, each with an icon, a name, and whatever the item's own configuration says about it - and the last row is cut off behind the action bar.",
        "body": f"""
<div class="pair">
  {pane("BEFORE", "real", capture("before-item.png", "the item step in the running app"),
        "Captured from the running app at 1769 x 937. Eleven cards: the fourth row is clipped behind the action bar, and nothing on the screen scrolls to it.")}
  {pane("AFTER", "new", after_item(),
        "Three cards for the items this work center raises most, then one line each for the rest. Everything fits, and each card says what the choice will ask next.")}
</div>
{blocks([
    ("What it draws", [
        "Up to 11 cards, each a 5-line shape: icon tile, name, &quot;Inventoried with:&quot; line, badge, and a divider.",
        "For 9 of the 24 items, a question appears inside the chosen card - a text box with a counter, or a choice list - plus a note when the answer is too short.",
        "No Continue unless a question was asked: the card is the way on.",
    ]),
    ("Why those", [
        "The items are the picker's list for the chosen category, in its order, and each needs a configuration row or the whole step reports unavailable rather than dropping it silently.",
        "The caption and the badge are the item's own card lines: they explain the item where it is chosen.",
        "Nothing orders the list by use, and nothing caps it, so the screen grows with the catalogue and clips at four rows on a 937-pixel window.",
    ]),
])}
{cuts([
    ("4", "One line per card: the name and what it will ask. Drop the icon tile and the &quot;Inventoried with&quot; caption.", "-2 lines x 11 cards"),
    ("5", "Order by use: three cards for the items raised most, the rest as a compact list.", "11 equal cards become 3 + 8"),
    ("6", "Fix the clipping: a scrolling grid, or fewer rows by C5. The fourth row is unreachable today.", "-1 defect"),
    ("7", "Ask the item's question on the review, where the item is listed anyway, not inside the grid.", "-3 shapes in the grid"),
])}
<div class="verdict">This is the screen where &quot;fewer shapes&quot; is not a preference. The card is carrying five lines to say what the name already says, and the screen is clipping the answer to its own question.</div>
""",
    }),

    ("5-die.html", {
        "eyebrow": "Sheet 5 of 11 - find the die",
        "title": "Mark, then confirm - for a request that usually needs one",
        "pitch": "A search box, then die cards that are marked rather than taken, and a Continue that stays disabled until something is marked.",
        "body": f"""
<div class="pair">
  {pane("BEFORE", "built", before_die(),
        "Rebuilt from the screen's markup. Search, then up to 6 die cards showing number, name, description and location; a click marks a card, and Continue sends the marks.")}
  {pane("AFTER", "new", after_die(),
        "A click takes the die and leaves. A tick beside the search turns on choosing several, which is when the mark-and-continue behaviour earns its keep.")}
</div>
{blocks([
    ("What it draws", [
        "One search box - the die number or the part it makes.",
        "Up to 6 cards, 4 lines each: die number, name, description, location.",
        "A marked state on each card, a match count, a no-match line, and a Continue disabled until a card is marked.",
    ]),
    ("Why those", [
        "A request may carry several dies, so the step is a multi-choice and a click cannot mean &quot;done&quot;.",
        "The search runs as the term is typed, and a read that lands after a later one is dropped, so there is no search button.",
        "The description line is the die's own description from Visual; the location is where it is kept.",
    ]),
])}
{cuts([
    ("8", "A click takes the die and leaves. A &quot;more than one&quot; tick turns on multi-choice for the rare case.", "-1 tap, every die request"),
    ("9", "Keep number, name and location; drop the description line.", "-1 line x 6 cards"),
    ("10", "Put the search hint in the box and the match count beside it, not in two more lines.", "-2 lines"),
])}
<div class="verdict">The multi-choice is right; making every request pay for it is not. Cut C8 keeps the capability and removes the extra press from the common case.</div>
""",
    }),

    ("6-part.html", {
        "eyebrow": "Sheet 6 of 11 - state the part",
        "title": "Two grids, six rows, three retries",
        "pitch": "The screen that reads the most, splits its reads into three, and therefore carries a retry for each one - all for a part number and one figure.",
        "body": f"""
<div class="pair">
  {pane("BEFORE", "built", before_part(),
        "Rebuilt from the screen's markup. A search, part cards, a second grid of sequences, a panel of up to six read values, a non-conforming choice, three retry buttons and five empty-state messages.")}
  {pane("AFTER", "new", after_part(),
        "One panel: the part, its sequences as chips, and the figure for the sequence chosen. A failed read shows one strip in place of the value it could not read.")}
</div>
{PART_FLOW}
{blocks([
    ("What it draws", [
        "A search box, then part cards with the part number and where it is inventoried.",
        "A second grid for sequences, with a chosen state per card.",
        "A panel of up to 6 rows: part, description, stage, next resource, on hand, answered by.",
        "A non-conforming choice, 3 retry buttons and 5 messages for the states a read can end in.",
    ]),
    ("Why those", [
        "Three separate Visual reads sit behind it - the part, its sequences, and the on-hand figure for the sequence chosen - and each can fail on its own, which is why each has its own retry.",
        "The sequence decides the figure, so it cannot be dropped: the same part is a different quantity at sequence 10 and sequence 20.",
        "The answered-by row is diagnostic: it says which system supplied the figure, which no requester decides on.",
    ]),
])}
{cuts([
    ("11", "Sequences become chips inside the chosen part's panel, not a second grid on the page.", "-1 grid"),
    ("12", "One retry strip per source, shown in place of the value it could not read, instead of 3 buttons and 5 messages.", "-7 shapes"),
    ("13", "Drop the answered-by row; show the stage as a chip on the part card.", "-1 row"),
])}
<div class="verdict">Two of the three reads still have to happen. What can go is the second grid and the diagnostic rows - the screen would show the same three facts with a third of the shapes.</div>
""",
    }),

    ("7-dunnage.html", {
        "eyebrow": "Sheet 7 of 11 - choose dunnage",
        "title": "Twenty-four types, then 158 parts",
        "pitch": "Two grids in a row: every dunnage type, then every part in the type chosen. The busiest type holds 19 parts.",
        "body": f"""
<div class="pair">
  {pane("BEFORE", "built", before_dunnage(),
        "Rebuilt from the screen's markup: 24 type cards, then a second grid of the parts in the chosen type. The catalogue is the receiving application's own control.")}
  {pane("AFTER", "new", after_dunnage(),
        "One search over parts, with the type as a filter chip. The type grid only appears for a person who does not know the part number.")}
</div>
{DUNNAGE_FLOW}
{blocks([
    ("What it draws", [
        "A grid of 24 dunnage types.",
        "Then a grid of the parts in the type chosen - 158 in total, 19 in the busiest type, 3 types holding 15 or more.",
        "A chosen-part line, a note when only one part qualifies, and a Continue disabled until a part is chosen.",
    ]),
    ("Why those", [
        "One part may be chosen, and the shared catalogue is the only place that knows both lists - the step reuses the receiving application's control so the two can never disagree.",
        "Types first is the catalogue's shape, not the request's: a requester arrives knowing a part number far more often than a type.",
    ]),
])}
{cuts([
    ("14", "One search over types and parts, with the type as a chip filter, instead of a grid before the grid.", "-1 grid, -24 cards"),
    ("15", "Show each type's last part used, since the same handler raises the same dunnage.", "-1 guess"),
    ("16", "Cap the parts shown per type at 8 with &quot;show all&quot;.", "-11 cards in the busiest type"),
])}
<div class="verdict">The only screen where the sheer number of cards is the problem rather than their shape. A search that spans both lists is the whole fix.</div>
""",
    }),

    ("8-scrap.html", {
        "eyebrow": "Sheet 8 of 11 - state the scrap type",
        "title": "Six cards to say one word",
        "pitch": "The smallest of the detail steps: six scrap types, a chosen state, and a Continue.",
        "body": f"""
<div class="pair">
  {pane("BEFORE", "built", before_scrap(),
        "Rebuilt from the screen's markup: six cards, six names, no descriptions, and a Continue.")}
  {pane("AFTER", "new", after_scrap(),
        "One row of chips. A click takes the type and leaves; the screen draws nothing else.")}
</div>
{blocks([
    ("What it draws", [
        "6 cards, one word each, with a chosen state and an outline.",
        "Back and Continue.",
    ]),
    ("Why those", [
        "The list is the plant's scrap types plus the lugger arrangement, deduplicated and kept in the lugger's own order.",
        "Six is few enough that a grid adds nothing a row of chips does not: the card chrome is larger than the content it holds.",
    ]),
])}
{cuts([
    ("17", "Six cards become one row of chips that leave on the click.", "-1 tap, -6 card outlines"),
])}
<div class="verdict">The clearest case of chrome outweighing content in the flow. One row, one click, done.</div>
""",
    }),

    ("9-last-three.html", {
        "eyebrow": "Sheet 9 of 11 - the last three screens",
        "title": "A screen for one number, ten loose rows, and five buttons",
        "pitch": "The three screens after the detail step ask almost nothing and draw a lot: one quantity, one list of everything, and an outcome.",
        "body": f"""
<div class="pair tight">
  {pane("BEFORE", "built", before_details(),
        "Details: one number box and a Continue. The description box that used to live here was removed, so this is the whole screen.")}
  {pane("BEFORE", "built", before_review(),
        "Review: every non-empty answer as its own row - up to ten of them, with no grouping and no way to change one except by going back.")}
</div>
<div class="pair tight">
  {pane("AFTER", "new", after_review(),
        "The quantity becomes a row in the review, under a how-many heading, with a change affordance on it. The details screen is gone and the rows are grouped into where, what and how many.")}
  {pane("AFTER", "new", after_result(),
        "Two buttons - a new request or the waitlist - with the rarer outcomes behind More.")}
</div>
{blocks([
    ("What it draws", [
        "Details: a NumberBox at 1, and a Continue. No other control.",
        "Review: up to 10 label-and-value rows, every one the same weight, plus Raise the request.",
        "Result: a heading, a sentence, and up to 5 buttons across the success, duplicate and failure shapes.",
    ]),
    ("Why those", [
        "The review builds its rows from every answer the draft holds and skips the empty ones, which is why the list length changes with the item.",
        "The details screen survives because a quantity has to be stated somewhere - and the result switches on what the submission did, offering its own way out per shape.",
    ]),
])}
{cuts([
    ("18", "Delete the Details screen; the quantity becomes an editable row in the review.", "-1 screen, -1 to 2 taps"),
    ("19", "Group the review into where, what and how many, so ten rows read as three answers.", "0 shapes, more clarity"),
    ("20", "Give each review group a change affordance back to the screen that owns it.", "-up to 4 Back presses"),
    ("21", "Two buttons on the result; the rest behind More.", "-3 buttons"),
])}
<div class="verdict">These three screens are where the flow stops asking and starts confirming. Confirming is worth one screen - the review. The other two are either one row or a menu.</div>
""",
    }),

    ("10-ranked.html", {
        "eyebrow": "Sheet 10 of 11 - the cuts, ranked",
        "title": "What to do first, and what not to cut",
        "pitch": "Every cut on one page, in the order they are worth doing. The cheap ones are all shape changes; the expensive ones are the ones that have to think.",
        "body": f"""
<table class="sum">
<tr><th>#</th><th>Screen</th><th>Cut</th><th>Saves</th><th>Effort</th></tr>
<tr class="today"><td class="n">C23</td><td>Entry</td><td>Take the work center from the screen that already asked</td><td>1 screen, 2 taps</td><td>small</td></tr>
<tr class="today"><td class="n">C18</td><td>Details</td><td>Delete the screen; quantity becomes a review row</td><td>1 screen, 1-2 taps</td><td>small</td></tr>
<tr><td class="n">C6</td><td>Item</td><td>Stop clipping the fourth row</td><td>1 defect</td><td>small</td></tr>
<tr><td class="n">C8</td><td>Die</td><td>A click takes; a tick enables several</td><td>1 tap per die request</td><td>small</td></tr>
<tr><td class="n">C17</td><td>Scrap</td><td>Six chips, click leaves</td><td>1 tap</td><td>small</td></tr>
<tr><td class="n">C4</td><td>Item</td><td>One line per card</td><td>22 lines</td><td>small</td></tr>
<tr><td class="n">C9</td><td>Die</td><td>Drop the description line</td><td>6 lines</td><td>small</td></tr>
<tr><td class="n">C10</td><td>Die</td><td>Hint and count into the search box</td><td>2 lines</td><td>small</td></tr>
<tr><td class="n">C13</td><td>Part</td><td>Drop the diagnostic row</td><td>1 row</td><td>small</td></tr>
<tr><td class="n">C21</td><td>Result</td><td>Two buttons, rest behind More</td><td>3 buttons</td><td>small</td></tr>
<tr><td class="n">C16</td><td>Dunnage</td><td>Cap parts per type at 8</td><td>11 cards</td><td>small</td></tr>
<tr><td class="n">C22</td><td>Entry</td><td>Replace the work-order rail with the generic steps</td><td>1 wrong promise</td><td>small</td></tr>
<tr><td class="n">C1</td><td>Category</td><td>Fold the categories into chips on the item screen</td><td>1 screen, 1 tap, 3 cards</td><td>medium</td></tr>
<tr><td class="n">C2</td><td>Category</td><td>Description becomes a count (if the cards stay)</td><td>3 lines</td><td>small</td></tr>
<tr><td class="n">C11</td><td>Part</td><td>Sequences as chips in the panel</td><td>1 grid</td><td>medium</td></tr>
<tr><td class="n">C12</td><td>Part</td><td>One retry strip per source</td><td>7 shapes</td><td>medium</td></tr>
<tr><td class="n">C19</td><td>Review</td><td>Group the rows into three answers</td><td>readability</td><td>medium</td></tr>
<tr><td class="n">C20</td><td>Review</td><td>A change affordance per group</td><td>up to 4 presses</td><td>medium</td></tr>
<tr><td class="n">C5</td><td>Item</td><td>Order by use, three cards then a list</td><td>scan time</td><td>medium</td></tr>
<tr><td class="n">C3</td><td>Category</td><td>Move the job-fill offer to the item screen</td><td>6 elements</td><td>medium</td></tr>
<tr><td class="n">C7</td><td>Item</td><td>Ask the item's question on the review</td><td>3 shapes</td><td>medium</td></tr>
<tr><td class="n">C15</td><td>Dunnage</td><td>Show each type's last part used</td><td>1 guess</td><td>medium</td></tr>
<tr><td class="n">C14</td><td>Dunnage</td><td>One search, type as a filter</td><td>24 cards, 1 grid</td><td>large</td></tr>
</table>

{blocks([
    ("What not to cut", [
        "The review screen. It is the only place every answer is visible before the request is sent.",
        "The sequence choice on the part step. The same part is a different quantity at a different sequence.",
        "The ability to request several dies. It is rare, and it is the reason the die step exists at all.",
        "The item's question itself. Whether it is asked in the grid or on the review is a layout choice; that it is asked is the request.",
    ]),
    ("The order worth doing", [
        "First the four that remove a screen or a press and touch no data: C23, C18, C8, C17.",
        "Then the item screen, because it is the busiest and the one that clips: C6, C4, C5.",
        "Then the part step's two grids, which is the largest piece of drawing to remove: C11, C12.",
        "Then anything that needs a new read or a new store: C14, C15, C20.",
    ]),
])}
<div class="verdict">Eleven of the twenty-three cuts are small, and between them they remove one screen, six presses and about forty card lines. None of them changes what a request asks.</div>
""",
    }),

    ("11-appendix.html", {
        "eyebrow": "Sheet 11 of 11 - appendix",
        "title": "The running application, as captured",
        "pitch": "Four photographs of the application on this workstation, taken while preparing this document. They are the reference the mockups in this document were drawn against.",
        "body": f"""
<div class="pair">
  {pane("The shell", "real", capture("before-waitlist.png", "the waitlist in the running app"),
        "The waitlist: title bar, navigation pane, header, the empty-state card, and the cache banner across the bottom. The generic request steps run inside this exact frame.")}
  {pane("The detail step", "real", capture("before-die.png", "the die step in the running app"),
        "Find the die before a search: the intro carries the hint, the search box is empty, Back sits left and Continue sits greyed right.")}
</div>
<div class="pair">
  {pane("Choose a category", "real", capture("before-category.png", "the category step in the running app"),
        "Three cards on a wide column, each a name over a rule over a description, with Back below.")}
  {pane("Choose an item", "real", capture("before-item.png", "the item step in the running app"),
        "Eleven cards, three across: the fourth row runs under the action bar and is not reachable.")}
</div>
<p class="note">Captured 2026-12-06 at 1769 x 937 on the development workstation, with Infor Visual unreachable, which is why the cache banner is showing on every screen.</p>
""",
    }),
]
