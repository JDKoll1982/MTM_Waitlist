"""Build the generic-request workflow wireframes, one print-ready HTML sheet per workflow shape.

Every sheet is US Letter portrait. A sheet whose screens do not fit on one page flows onto the next page rather than
being clipped, and `render_wireframes.py` numbers the pages sheet by sheet so a continued flow still reads as one
flow. Run this, then `render_wireframes.py`.
"""

import html
import pathlib

OUT = pathlib.Path(__file__).resolve().parent / "mockups"

# Each step is (number, screen title, tag, wire kind, what you see, what you tap).
# The screen titles are the real on-screen titles; the words are kept to two or three lines.

TODAY = [
    (1, "Choose a work center", "always", "list",
     "The work centers this building runs, with the building under each name.",
     "The work center, then Continue."),
    (2, "Choose a category", "always", "cards",
     "Pickup, Deliver, Assist, Other.",
     "The category. This one leaves on the tap."),
    (3, "Choose an item", "always", "items",
     "Only the items in that category. Some ask a question inside the card.",
     "The item. It may ask, then wait for an answer."),
    (4, "The one detail it needs", "depends on the item", "search",
     "A part, a die, dunnage or a scrap type - or, if it needs none, a lone quantity box on its own screen.",
     "The number or the card, then Continue."),
    (5, "Review the request", "always", "review",
     "Every answer on one list, with the estimated minutes.",
     "Raise the request."),
    (6, "Result", "always", "result",
     "Whether it went on the waitlist, or why it did not.",
     "Return to Waitlist."),
]

ONE_TAP = [
    (1, "Choose a work center", "always", "list",
     "The same list, with the same building under each name.",
     "The work center. It leaves on the tap."),
    (2, "Choose a category", "always", "cards",
     "The same four.",
     "The category. It leaves on the tap."),
    (3, "Choose an item", "always", "items",
     "The same items, with the same question inside the card that asks one.",
     "The item. It leaves, or shows its question first."),
    (4, "The one detail it needs", "depends on the item", "search",
     "The part, die, dunnage or scrap search. The lone quantity box is gone - it joins the review screen.",
     "The number or the card, then Use this one."),
    (5, "Review the request", "always", "review",
     "Every answer, the estimated minutes, and the quantity, still changeable.",
     "Raise the request - the only button left that is not a choice."),
    (6, "Result", "always", "result",
     "The same outcome screen.",
     "Return to Waitlist, or Add Another Request."),
]

ONE_PAGE = [
    (1, "The request, top to bottom", "one screen", "form",
     "Work center, category, item, the detail that item needs, and the quantity. Each part appears as the part above "
     "it is answered.",
     "One tap per choice, then Raise the request at the bottom."),
    (2, "Result", "always", "result",
     "The same outcome screen, or the reason it could not be sent.",
     "Return to Waitlist, or Add Another Request."),
]

SEARCH_FIRST = [
    (1, "What do you need?", "one screen", "search",
     "One box that takes a part number, a die number or a word. Under it, the last few things this person raised.",
     "Type or tap. The app fills in the work center, category and item."),
    (2, "Check what it worked out", "one screen", "review",
     "The four answers it filled in, each changeable, plus the quantity. Anything it guessed is marked.",
     "Change only what is wrong, then Raise the request."),
    (3, "Result", "always", "result",
     "The same outcome screen.",
     "Return to Waitlist, or Add Another Request."),
]

REPEAT_LAST = [
    (1, "What do you need?", "one screen", "requests",
     "The last requests this person raised, newest first, each naming work center, item and quantity.",
     "The one close to what you need, or Something else."),
    (2, "Change what differs", "one screen", "review",
     "The whole request already filled in, with the item and quantity editable.",
     "Change the one thing that differs, then Raise the request."),
    (3, "Result", "always", "result",
     "The same outcome screen.",
     "Return to Waitlist, or Add Another Request."),
]

RAIL = [
    (1, "Choose a work center", "always", "list-rail",
     "The same list, with a rail naming the screens this request will visit.",
     "The work center. It leaves on the tap."),
    (2, "Choose a category", "always", "cards-rail",
     "The same four, and the rail says which screen comes next.",
     "The category. It leaves on the tap."),
    (3, "Choose an item", "always", "items-rail",
     "The same items. Choosing one settles how many screens are left: Item 3 of 5.",
     "The item. It leaves on the tap."),
    (4, "The one detail it needs", "depends on the item", "search-rail",
     "The part, die, dunnage or scrap search, with the quantity in the same screen.",
     "The number or the card, then Use this one."),
    (5, "Review the request", "always", "review-rail",
     "Every answer, and the rail showing this is the last screen before it is sent.",
     "Raise the request."),
    (6, "Result", "always", "result",
     "The same outcome screen.",
     "Return to Waitlist, or Add Another Request."),
]

SHEETS = [
    {
        "slug": "1-today",
        "number": 1,
        "eyebrow": "Sheet 1 of 6 - what happens today",
        "title": "Today: one fact per screen",
        "pitch": "The request is built one answer at a time. Every request walks six screens, and three of them ask "
                 "the person to press a button to confirm what they just tapped.",
        "score": [("Screens", "6"), ("Taps", "8 to 9"), ("Confirm presses", "3"), ("Typing", "1 to 2 boxes")],
        "steps": TODAY,
        "cost": [
            ("Where it hurts", [
                "Which screens appear depends on the item, and nothing on the screen says how many are left.",
                "Two screens only confirm a tap: the work center, and the one detail.",
                "One screen asks a single number, and only for the items that need no part, die, dunnage or scrap.",
                "Going back keeps the answers, but there is no way to jump to the screen you want.",
            ]),
            ("What it gets right", [
                "Every screen asks one thing, so nothing on it is got wrong by rushing.",
                "The review screen is complete before the request is sent.",
            ]),
        ],
        "verdict": "Ten possible screens, six of them walked on any request. The flow is not broken; it is longer "
                   "than the work.",
    },
    {
        "slug": "2-one-tap",
        "number": 2,
        "eyebrow": "Sheet 2 of 6 - idea A",
        "title": "Idea A: every tap moves you on",
        "pitch": "The same screens, minus the ones that only confirm. A tap on a choice is the answer, so the button "
                 "beside it goes, and the quantity joins the review screen.",
        "score": [("Screens", "5"), ("Taps", "5 to 6"), ("Confirm presses", "1"), ("Typing", "1 to 2 boxes")],
        "steps": ONE_TAP,
        "cost": [
            ("What it costs", [
                "One screen fewer for every request; nothing else changes.",
                "The work center and the detail screen learn to leave on the tap. Category and item already do.",
                "The quantity box moves onto the review screen, where it is still editable.",
            ]),
            ("Best for", [
                "Any request: nothing new is asked, and fewer buttons do the asking.",
                "A first step that can ship on its own.",
            ]),
        ],
        "verdict": "The smallest change that removes a screen and three button presses. Six screens become five, and "
                   "the only button left is the one that sends.",
    },
    {
        "slug": "3-one-page",
        "number": 3,
        "eyebrow": "Sheet 3 of 6 - idea B",
        "title": "Idea B: one page, top to bottom",
        "pitch": "Everything on one scrolling screen. Each part appears as the part above it is answered, so a request "
                 "is finished in one place and sent from the bottom of it.",
        "score": [("Screens", "2"), ("Taps", "4 to 5"), ("Confirm presses", "1"), ("Typing", "1 to 2 boxes")],
        "steps": ONE_PAGE,
        "cost": [
            ("What it costs", [
                "The item list and the one detail search have to answer inside the page, not on a page of their own.",
                "A long page needs a bottom bar, or the send button scrolls out of reach.",
                "Changing an early answer means scrolling rather than going back.",
            ]),
            ("Best for", [
                "Short requests - a coil, a component, dunnage - where the whole request is four answers.",
                "Someone who knows what they want and does not want to be led.",
            ]),
        ],
        "verdict": "The fewest screens possible. It trades the safety of one question per screen for finishing in one "
                   "place.",
    },
    {
        "slug": "4-search-first",
        "number": 4,
        "eyebrow": "Sheet 4 of 6 - idea C",
        "title": "Idea C: say what you need, then check it",
        "pitch": "Start from the thing itself. Type or pick the part, die or word, and the app works out the work "
                 "center, category and item it belongs to - then shows its work for checking.",
        "score": [("Screens", "3"), ("Taps", "2 to 3"), ("Confirm presses", "1"), ("Typing", "1 box")],
        "steps": SEARCH_FIRST,
        "cost": [
            ("What it costs", [
                "The app has to know which work center and category a part belongs to, or ask for the ones it could "
                "not work out.",
                "The check screen is not optional: a guess shown is safe, a guess silent is not.",
                "\"Other\" has nothing to search for, so it keeps a short manual path of its own.",
            ]),
            ("Best for", [
                "Production work, where the person knows the part or die number and nothing else matters.",
                "Requests that repeat: the same number, a different quantity.",
            ]),
        ],
        "verdict": "The biggest cut - three screens, two of them about the same thing. It is also the only idea that "
                   "asks the app to infer something, so the check screen is what makes it safe.",
    },
    {
        "slug": "5-repeat-last",
        "number": 5,
        "eyebrow": "Sheet 5 of 6 - idea D",
        "title": "Idea D: start from last time",
        "pitch": "Most requests are a request already raised, with one thing changed. Offer the last few, and let the "
                 "person change only what differs.",
        "score": [("Screens", "3"), ("Taps", "3"), ("Confirm presses", "1"), ("Typing", "as much as differs")],
        "steps": REPEAT_LAST,
        "cost": [
            ("What it costs", [
                "The app must remember, per person and per work center, what was raised before.",
                "Repeats get faster and first-timers get slower, so the way to a new request must be as easy to see "
                "as the list.",
                "A copied request can carry a stale quantity or sequence past the review, so what was copied is "
                "marked as copied.",
            ]),
            ("Best for", [
                "Handlers who raise the same handful of requests all shift.",
                "Works beside any other idea: it is a doorway, not a flow.",
            ]),
        ],
        "verdict": "The fastest idea for the common case and no help at all for the rare one. Worth doing beside "
                   "another, not instead of one.",
    },
    {
        "slug": "6-show-the-shape",
        "number": 6,
        "eyebrow": "Sheet 6 of 6 - idea E",
        "title": "Idea E: keep the screens, show the shape",
        "pitch": "The screens stay one question each, but a rail down the side names the screens this request will "
                 "visit, so the person always knows how much is left and can go back to one that is done.",
        "score": [("Screens", "5"), ("Taps", "5 to 6"), ("Confirm presses", "1"), ("Typing", "1 to 2 boxes")],
        "steps": RAIL,
        "cost": [
            ("What it costs", [
                "Nothing moves for the data: it is Idea A with a rail and the quantity folded in.",
                "The rail can only be drawn after the item is chosen, because the item decides how many screens are "
                "left.",
                "A rail that says five screens when the person expected two is honest, and that honesty is the point.",
            ]),
            ("Best for", [
                "Anyone who has ever asked \"how many more of these?\"",
                "A companion to Idea A rather than a rival to it.",
            ]),
        ],
        "verdict": "It does not shorten the flow; it makes the length visible. Do this with Idea A and the flow stops "
                   "feeling open-ended.",
    },
]

COVER_SUMMARY = [
    ("1", "Today", "One fact per screen; six screens, three buttons that only confirm.", "6", "8-9", "none"),
    ("2", "Idea A - every tap moves you on", "Drop the confirming buttons and the one-number screen.", "5", "5-6", "small"),
    ("3", "Idea B - one page, top to bottom", "Everything on one scrolling screen.", "2", "4-5", "large"),
    ("4", "Idea C - say what you need", "Type the part or die; the app fills in the rest for checking.", "3", "2-3", "large"),
    ("5", "Idea D - start from last time", "Copy a request already raised, change one thing.", "3", "3", "medium"),
    ("6", "Idea E - keep the screens, show the shape", "A rail that says how many screens are left.", "5", "5-6", "small"),
]

COVER_FIT = [
    ("raises the same few requests all shift", "Idea D first, with A behind it"),
    ("knows the part or die number and little else", "Idea C"),
    ("fills in a one-off request now and then", "Idea A, or B if it is short"),
    ("is new and does not know what is coming next", "Idea E on top of A"),
]


def wire(kind: str, position: int = 0, total: int = 5) -> str:
    """A simplified thumbnail of one screen, with a hint of a step rail when the idea draws one."""
    rail = ""
    if kind.endswith("-rail"):
        kind = kind[:-5]
        marks = "".join(
            f'<i class="{"on" if index == position else ""}"></i>' for index in range(total))
        rail = f'<div class="rail">{marks}</div>'

    if kind == "list":
        body = "".join(f'<div class="row"><span class="dot"></span>{t}</div>'
                       for t in ("Die Shop", "Assembly", "Press Room"))
    elif kind == "requests":
        body = "".join(f'<div class="row"><span class="dot"></span>{t}</div>'
                       for t in ("Die Shop &middot; pickup-die &middot; 1",
                                 "Die Shop &middot; pickup-coil &middot; 2",
                                 "Deliver &middot; deliver-die &middot; 1"))
    elif kind == "cards":
        body = ('<div class="tiles">'
                '<div class="tile">Pickup</div><div class="tile">Deliver</div>'
                '<div class="tile">Assist</div><div class="tile">Other</div></div>')
    elif kind == "items":
        body = ('<div class="tiles">'
                '<div class="tile">Coil<em>pickup-coil</em></div>'
                '<div class="tile">Die<em>pickup-die</em></div>'
                '<div class="tile">Dunnage<em>pickup-dunnage</em></div>'
                '<div class="tile">Finished<em>pickup-fg</em></div></div>')
    elif kind == "search":
        body = ('<div class="pill">type a number</div>'
                '<div class="row"><span class="dot"></span>Sequence 10 &middot; on hand 42</div>'
                '<div class="row"><span class="dot"></span>Sequence 20 &middot; on hand 8</div>')
    elif kind == "review":
        body = ('<div class="row"><span class="k">Work center</span> Die Shop</div>'
                '<div class="row"><span class="k">Item</span> pickup-die</div>'
                '<div class="row"><span class="k">Quantity</span> 1</div>'
                '<div class="btn">Raise the request</div>')
    elif kind == "result":
        body = ('<div class="done">Request completed</div>'
                '<div class="muted">It is on the waitlist.</div>'
                '<div class="btn quiet">Return to Waitlist</div>')
    elif kind == "form":
        body = ('<div class="row"><span class="k">Work center</span> Die Shop</div>'
                '<div class="row"><span class="k">Category</span> Pickup</div>'
                '<div class="row"><span class="k">Item</span> pickup-die</div>'
                '<div class="pill">die number</div>')
    else:
        body = ""
    inner = f'<div class="railwrap">{rail}<div class="screen">{body}</div></div>' if rail else body
    return f'<div class="thumb"><div class="bar"><span></span><span></span><span></span></div><div class="body">{inner}</div></div>'


def steps_html(steps) -> str:
    rail_total = 5 if any(step[3].endswith("-rail") for step in steps) else 1
    out = []
    for number, title, tag, kind, see, tap in steps:
        out.append(
            '<div class="step">'
            f'<div class="badge">{number}</div>'
            '<div class="stepbody">'
            f'<div class="steptitle">{html.escape(title)}</div>'
            f'<div class="tag">{html.escape(tag)}</div>'
            f'{wire(kind, number - 1, rail_total)}'
            f'<p>{html.escape(see)}</p>'
            f'<p class="tap"><b>You tap:</b> {html.escape(tap)}</p>'
            '</div></div>')
    return f'<div class="flow">{"".join(out)}</div>'


def block(pairs) -> str:
    out = []
    for heading, bullets in pairs:
        items = "".join(f"<li>{html.escape(b)}</li>" for b in bullets)
        out.append(f'<div class="block"><h3>{html.escape(heading)}</h3><ul>{items}</ul></div>')
    return f'<div class="blocks">{"".join(out)}</div>'


CSS = """
@page { size: 8.5in 11in; margin: 0.5in 0.55in 0.72in; }
* { box-sizing: border-box; }
html { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
body {
  margin: 0; font-family: "Segoe UI", "Segoe UI Variable Text", sans-serif;
  font-size: 9.4pt; line-height: 1.4; color: #1b1b1f; background: #fff;
}
.sheet { break-before: page; }
.sheet:first-of-type { break-before: auto; }
.eyebrow {
  font-size: 7.8pt; letter-spacing: .09em; text-transform: uppercase; color: #7a4a00;
  font-weight: 600; margin: 0 0 3px;
}
h1 { font-size: 18pt; line-height: 1.12; margin: 0 0 5px; letter-spacing: -.01em; }
.pitch { margin: 0 0 9px; color: #3a3d44; font-size: 9.2pt; }
.score { display: flex; gap: 7px; margin: 0 0 10px; flex-wrap: wrap; }
.chip {
  border: 1px solid #d7d9de; border-radius: 6px; padding: 3px 9px; background: #f7f8fa;
  font-size: 8.4pt; min-width: 1.05in;
}
.chip b { display: block; font-size: 11.5pt; line-height: 1.15; color: #0f6cbd; }
.chip span { color: #5f6168; font-size: 7.2pt; text-transform: uppercase; letter-spacing: .06em; }
.flow { display: grid; grid-template-columns: repeat(3, 1fr); gap: 8px; }
.step { break-inside: avoid; }
.badge {
  width: 0.2in; height: 0.2in; border-radius: 50%; background: #0f6cbd; color: #fff;
  font-size: 7.6pt; font-weight: 600; display: flex; align-items: center; justify-content: center;
  margin-bottom: 3px;
}
.stepbody { border: 1px solid #dfe1e6; border-radius: 7px; padding: 6px 7px 7px; }
.steptitle { font-size: 9.4pt; font-weight: 600; line-height: 1.25; }
.tag {
  display: inline-block; font-size: 6.6pt; font-weight: 600; text-transform: uppercase; letter-spacing: .05em;
  color: #5f6168; background: #eef0f3; border-radius: 20px; padding: 1px 5px; margin: 2px 0 5px;
}
.stepbody p { margin: 4px 0 0; font-size: 8.1pt; line-height: 1.32; color: #33363c; }
.stepbody .tap { color: #14335c; }
.thumb { border: 1px solid #cfd2d8; border-radius: 5px; overflow: hidden; background: #fbfcfd; }
.thumb .bar { background: #eceef1; padding: 2px 4px; display: flex; gap: 3px; }
.thumb .bar span { width: 4px; height: 4px; border-radius: 50%; background: #c3c7cd; display: block; }
.thumb .body { padding: 4px 5px 5px; font-size: 6.7pt; line-height: 1.3; color: #33363c; }
.thumb .row { padding: 1.5px 0; border-bottom: 1px solid #eef0f3; display: flex; gap: 3px; align-items: baseline; }
.thumb .row:last-child { border-bottom: 0; }
.thumb .railwrap { display: grid; grid-template-columns: 0.44in 1fr; gap: 4px; }
.thumb .rail { border-right: 1px solid #e5e7ea; padding-right: 3px; }
.thumb .rail i { display: block; height: 3px; border-radius: 2px; background: #e3e6ea; margin-bottom: 2px; }
.thumb .rail i.on { background: #0f6cbd; }
.thumb .dot { width: 5px; height: 5px; border: 1px solid #9aa0a8; border-radius: 1px; flex: 0 0 auto; }
.thumb .k { color: #6b6f77; min-width: .55in; }
.thumb .tiles { display: grid; grid-template-columns: 1fr 1fr; gap: 2px; }
.thumb .tile {
  border: 1px solid #c9ccd2; border-radius: 3px; padding: 3px 2px; text-align: center; background: #fff;
}
.thumb .tile em { display: block; font-style: normal; font-size: 5.9pt; color: #8a8f97; }
.thumb .pill {
  border: 1px solid #c9ccd2; border-radius: 20px; padding: 1px 5px; color: #8a8f97; margin-bottom: 2px;
}
.thumb .btn { margin-top: 3px; background: #0f6cbd; color: #fff; border-radius: 3px; text-align: center; padding: 2px; }
.thumb .muted { color: #6b6f77; }
.thumb .done { font-weight: 600; }
.blocks { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; margin: 11px 0 0; break-inside: avoid; }
.block { border-top: 2px solid #0f6cbd; padding-top: 6px; }
.block h3 { font-size: 8.6pt; margin: 0 0 4px; text-transform: uppercase; letter-spacing: .07em; color: #14335c; }
.block ul { margin: 0; padding-left: 13px; }
.block li { font-size: 8.5pt; margin-bottom: 3px; color: #33363c; }
.verdict {
  margin: 10px 0 0; border-left: 3px solid #0f6cbd; background: #f4f7fb; padding: 7px 10px;
  font-size: 9pt; color: #14335c; break-inside: avoid;
}
table.sum { width: 100%; border-collapse: collapse; font-size: 8.6pt; margin: 5px 0 0; }
table.sum th {
  text-align: left; font-size: 7.3pt; text-transform: uppercase; letter-spacing: .06em; color: #5f6168;
  border-bottom: 1px solid #c9ccd2; padding: 4px 6px;
}
table.sum td { border-bottom: 1px solid #eef0f3; padding: 4px 6px; vertical-align: top; }
table.sum td.n { font-weight: 600; color: #0f6cbd; }
table.sum tr.today td { background: #fdf7ef; }
h2 { font-size: 11.5pt; margin: 16px 0 3px; }
.legend { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; margin: 8px 0 0; }
.legend div { font-size: 8.5pt; color: #33363c; }
.legend b { color: #1b1b1f; }
.note { font-size: 8.3pt; color: #6b6f77; margin: 9px 0 0; }
"""


def cover() -> str:
    rows = "".join(
        f'<tr class="{"today" if n == "1" else ""}"><td class="n">{n}</td><td>{html.escape(name)}</td>'
        f'<td>{html.escape(shape)}</td><td>{screens}</td><td>{taps}</td><td>{effort}</td></tr>'
        for n, name, shape, screens, taps, effort in COVER_SUMMARY)
    fit = "".join(f"<tr><td>{html.escape(who)}</td><td>{html.escape(what)}</td></tr>"
                  for who, what in COVER_FIT)
    return f"""<!doctype html><html><head><meta charset="utf-8"><title>Generic request - workflow shapes</title>
<style>{CSS}</style></head><body>
<section class="sheet">
<p class="eyebrow">MTM Waitlist - generic request - for review</p>
<h1>Making the generic request simpler, in plain words</h1>
<p class="pitch">Six sheets. Sheet 1 is what a person walks today. Sheets 2 to 6 are five ways it could be simpler,
each described screen by screen in the words that would appear on it. Nothing here is built, and nothing here
changes a business rule: every idea asks the same questions the request asks today, or fewer.</p>

<table class="sum">
<tr><th>#</th><th>Shape</th><th>In one line</th><th>Screens</th><th>Taps</th><th>Work</th></tr>
{rows}
</table>

<h2>How to read a sheet</h2>
<div class="legend">
<div><b>The numbered circle</b> is the order a person meets the screens.</div>
<div><b>The small window</b> is a simplified picture of the screen; the boxes are what is on it.</div>
<div><b>The words under it</b> say what the person sees, and what they tap to get past it.</div>
<div><b>The four boxes at the top</b> count the screens, taps and typing for a typical request.</div>
</div>

<h2>Which shape suits whom</h2>
<table class="sum">
<tr><th>The person...</th><th>Fits best</th></tr>
{fit}
</table>

<p class="note">A request today walks six screens, whichever item it is about: the work center, the category, the
item, the one detail that item needs, the review, and the result. A screen that asks a question inside an item card
keeps the request on that screen until the answer is given. "Taps" counts every press, including the ones that only
confirm the tap before it.</p>

<div class="verdict"><b>If you read only one thing:</b> the flow is not wrong, it is long. Idea A is the smallest
change that removes a screen and three presses, and Idea C is the one that would change how the flow feels. Idea D
works beside either of them.</div>
</section>
</body></html>"""


def sheet(spec: dict) -> str:
    return f"""<!doctype html><html><head><meta charset="utf-8"><title>{html.escape(spec['title'])}</title>
<style>{CSS}</style></head><body>
<section class="sheet">
<p class="eyebrow">{html.escape(spec['eyebrow'])}</p>
<h1>{html.escape(spec['title'])}</h1>
<p class="pitch">{html.escape(spec['pitch'])}</p>
<div class="score">
{"".join(f'<div class="chip"><b>{v}</b><span>{html.escape(k)}</span></div>' for k, v in spec["score"])}
</div>
{steps_html(spec["steps"])}
{block(spec["cost"])}
<div class="verdict">{html.escape(spec["verdict"])}</div>
</section>
</body></html>"""


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "0-cover.html").write_text(cover(), encoding="utf-8")
    for spec in SHEETS:
        (OUT / f"{spec['slug']}.html").write_text(sheet(spec), encoding="utf-8")
    print(f"wrote {1 + len(SHEETS)} sheets to {OUT}")


if __name__ == "__main__":
    main()
