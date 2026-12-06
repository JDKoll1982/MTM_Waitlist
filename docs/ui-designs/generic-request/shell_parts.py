"""Shared pieces for the screen-shape document: the print stylesheet, the app-shell mockup, and the SVG flowcharts.

The shell is reproduced from the running application: `Module_Core/Views/ShellPage.xaml` for the navigation pane and
its two items, `MainWindow` for the title bar, and the real captures in `mockups/img/` for the proportions and the
card styling. Its measurements are expressed in `em`, so the whole shell shrinks and grows with one font size and
keeps its proportions at any width on the sheet.
"""

SHEET_CSS = """
@page { size: 8.5in 11in; margin: 0.5in 0.55in 0.72in; }
* { box-sizing: border-box; }
html { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
body { margin: 0; font-family: "Segoe UI", "Segoe UI Variable Text", sans-serif;
  font-size: 9.4pt; line-height: 1.4; color: #1b1b1f; background: #fff; }
.sheet { break-before: page; }
.sheet:first-of-type { break-before: auto; }
.eyebrow { font-size: 7.8pt; letter-spacing: .09em; text-transform: uppercase; color: #7a4a00;
  font-weight: 600; margin: 0 0 3px; }
h1 { font-size: 18pt; line-height: 1.12; margin: 0 0 5px; letter-spacing: -.01em; }
h2 { font-size: 11.5pt; margin: 14px 0 4px; }
.pitch { margin: 0 0 9px; color: #3a3d44; font-size: 9.2pt; }
.score { display: flex; gap: 7px; margin: 0 0 10px; flex-wrap: wrap; }
.chip { border: 1px solid #d7d9de; border-radius: 6px; padding: 3px 9px; background: #f7f8fa;
  font-size: 8.4pt; min-width: 1in; }
.chip b { display: block; font-size: 11.5pt; line-height: 1.15; color: #0f6cbd; }
.chip span { color: #5f6168; font-size: 7.2pt; text-transform: uppercase; letter-spacing: .06em; }

.pair { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; margin: 0 0 4px; }
.pane { break-inside: avoid; }
.pane .cap { font-size: 7.4pt; color: #5f6168; margin-top: 3px; }
.pane .cap b { color: #1b1b1f; text-transform: uppercase; letter-spacing: .06em; font-size: 7pt; }
.cap .tag { display:inline-block; border-radius: 20px; padding: 0 5px; font-size: 6.6pt; font-weight:600;
  background:#eef0f3; color:#5f6168; }
.cap .real { background:#e6f2e8; color:#1d5c31; }
.cap .built { background:#fdf7ef; color:#7a4a00; }
.cap .new { background:#e8f0fb; color:#14335c; }

/* ---- the application shell, at mockup scale ---- */
.shell { width: 100%; font-size: 6.3pt; line-height: 1.35; border: 1px solid #c9ccd2; border-radius: 5px;
  overflow: hidden; background: #f3f3f3; color: #1b1b1f; }
.shell img { display: block; width: 100%; }
.shell .title { height: 2.6em; display: flex; align-items: center; gap: .5em; padding: 0 .7em;
  background: #f3f3f3; border-bottom: 1px solid #e3e3e3; }
.shell .title .chev { color: #444; font-size: 1.1em; }
.shell .title .appicon { width: 1.1em; height: 1.1em; border-radius: 2px; background: #2b88d8; }
.shell .title .appname { font-size: .95em; }
.shell .title .search { margin-left: auto; margin-right: auto; width: 12em; border: 1px solid #b9b9b9;
  border-radius: 3px; padding: .15em .4em; color: #8a8f97; background: #fff; font-size: .9em; }
.shell .title .caps { margin-left: auto; display: flex; gap: 1.1em; color: #444; font-size: .85em; }
.shell .main { display: grid; grid-template-columns: 8.6em 1fr; min-height: 15.5em; }
.shell .nav { background: #efefef; border-right: 1px solid #e3e3e3; padding: .5em .4em; }
.shell .nav .ham { color: #444; font-size: 1.1em; margin: 0 0 .7em .3em; }
.shell .nav .item { display: flex; align-items: center; gap: .5em; padding: .35em .4em; border-radius: 3px;
  color: #333; }
.shell .nav .item .ico { width: 1.3em; height: 1.3em; border-radius: 2px; background: #d7d9de; }
.shell .nav .item.on { background: #e6e6e6; font-weight: 600; }
.shell .nav .foot { margin-top: auto; }
.shell .content { background: #f3f3f3; position: relative; padding: .6em .9em 2.7em; }
.shell .head { display: flex; justify-content: flex-end; align-items: center; gap: .5em; font-size: .9em;
  color: #333; margin-bottom: .7em; }
.shell .pill { border: 1px solid #c9ccd2; border-radius: 3px; padding: .12em .5em; background: #fff; }
.shell .avatar { width: 1.5em; height: 1.5em; border-radius: 50%; background: #0f6cbd; color: #fff;
  display: flex; align-items: center; justify-content: center; font-size: .75em; }
.shell .ptitle { font-size: 1.7em; font-weight: 600; margin: .2em 0 .15em; }
.shell .pintro { color: #5f6168; font-size: .95em; margin-bottom: .7em; }
.shell .cards { display: grid; gap: .5em; }
.shell .cards.c3 { grid-template-columns: repeat(3, 1fr); }
.shell .cards.c2 { grid-template-columns: repeat(2, 1fr); }
.shell .card { border: 1px solid #bfc4cc; border-radius: 3px; background: #fff; padding: .5em .6em;
  min-height: 4.2em; }
.shell .card.hi { outline: 1.5px solid #4cc2c4; }
.shell .card .nm { font-weight: 600; font-size: 1em; }
.shell .card .hr { border-top: 1px solid #e6e8eb; margin: .35em 0; }
.shell .card .de { color: #5f6168; font-size: .9em; }
.shell .card .row { display: flex; gap: .4em; align-items: center; margin-top: .25em; }
.shell .captionline { color: #5f6168; font-size: .9em; }
.shell .badge { display: inline-block; border: 1px solid #d7d9de; border-radius: 20px; padding: 0 .45em;
  font-size: .85em; color: #444; background: #fafafa; }
.shell .chips { display: flex; gap: .4em; flex-wrap: wrap; }
.shell .chips .c { border: 1px solid #bfc4cc; border-radius: 20px; padding: .1em .6em; background: #fff;
  font-size: .95em; }
.shell .chips .c.on { background: #0f6cbd; border-color: #0f6cbd; color: #fff; }
.shell .fld { border: 1px solid #b9b9b9; border-radius: 3px; background: #fff; padding: .25em .5em;
  color: #8a8f97; font-size: .95em; }
.shell .rows { border: 1px solid #dfe1e6; border-radius: 3px; background: #fff; }
.shell .rows .r { display: flex; gap: .6em; padding: .18em .5em; border-bottom: 1px solid #f0f1f3; }
.shell .rows .r:last-child { border-bottom: 0; }
.shell .rows .k { color: #5f6168; width: 6em; flex: 0 0 auto; }
.shell .actions { position: absolute; left: .9em; right: .9em; bottom: 1.5em; display: flex;
  justify-content: space-between; }
.shell .btn { border: 1px solid #b9b9b9; border-radius: 3px; background: #fff; padding: .18em .8em;
  font-size: .95em; }
.shell .btn.go { background: #0f6cbd; border-color: #0f6cbd; color: #fff; }
.shell .btn.off { background: #e9e9e9; border-color: #d7d9de; color: #9aa0a8; }
.shell .banner { position: absolute; left: .9em; right: .9em; bottom: .3em; background: #fdf3d7;
  border: 1px solid #f2dfa8; border-radius: 2px; padding: .2em .5em; font-size: .85em; color: #5c4a12;
  display: flex; gap: .4em; }
.shell .note { color: #5f6168; font-size: .85em; }
.pair.tight .shell { font-size: 5.2pt; }
.pair.tight .shell .main { min-height: 12em; }
.shell .ghost { border: 1px dashed #c9ccd2; border-radius: 3px; padding: .45em; color: #6b6f77;
  text-align: center; font-size: .9em; background: #fafbfc; }
.shell .list .li { display: flex; gap: .5em; padding: .3em .1em; border-bottom: 1px solid #eceef1; }
.shell .list .li .g { color: #7a4a00; }

/* ---- page furniture ---- */
.blocks { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; margin: 10px 0 0; break-inside: avoid; }
.block { border-top: 2px solid #0f6cbd; padding-top: 6px; }
.block h3 { font-size: 8.6pt; margin: 0 0 4px; text-transform: uppercase; letter-spacing: .07em; color: #14335c; }
.block ul { margin: 0; padding-left: 13px; }
.block li { font-size: 8.5pt; margin-bottom: 3px; color: #33363c; }
.block p { margin: 0 0 4px; font-size: 8.6pt; color: #33363c; }
.cuts { margin: 10px 0 0; }
.cuts h3 { font-size: 8.6pt; margin: 0 0 5px; text-transform: uppercase; letter-spacing: .07em; color: #14335c;
  border-top: 2px solid #0f6cbd; padding-top: 6px; }
.cut { display: grid; grid-template-columns: 1.55em 1fr auto; gap: 6px; align-items: baseline;
  padding: 3px 0; border-bottom: 1px solid #f0f1f3; font-size: 8.6pt; }
.cut .n { font-weight: 700; color: #0f6cbd; font-size: 8pt; }
.cut .s { color: #1d5c31; background: #eef7f0; border-radius: 20px; padding: 0 7px; font-size: 7.4pt;
  white-space: nowrap; font-weight: 600; }
.verdict { margin: 10px 0 0; border-left: 3px solid #0f6cbd; background: #f4f7fb; padding: 7px 10px;
  font-size: 9pt; color: #14335c; break-inside: avoid; }
table.sum { width: 100%; border-collapse: collapse; font-size: 8.5pt; margin: 5px 0 0; }
table.sum th { text-align: left; font-size: 7.3pt; text-transform: uppercase; letter-spacing: .06em;
  color: #5f6168; border-bottom: 1px solid #c9ccd2; padding: 4px 6px; }
table.sum td { border-bottom: 1px solid #eef0f3; padding: 4px 6px; vertical-align: top; }
table.sum td.n { font-weight: 600; color: #0f6cbd; }
table.sum tr.today td { background: #fdf7ef; }
.legend { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; margin: 8px 0 0; }
.legend div { font-size: 8.5pt; color: #33363c; }
.legend b { color: #1b1b1f; }
.note { font-size: 8.3pt; color: #6b6f77; margin: 9px 0 0; }
figure { margin: 0; }
figcaption { font-size: 7.6pt; color: #5f6168; margin-top: 3px; }
"""


def shell(content: str, *, nav: str = "Waitlist", nav_open: bool = True, head: bool = True,
          actions: str = "", banner: str = "Cached data in use - Infor Visual is unreachable. Cached data is being shown.") -> str:
    """The running application's own frame: title bar, navigation pane, header, content, action bar, cache banner."""
    nav_items = ""
    if nav_open:
        nav_items = """
        <div class="ham">&#9776;</div>
        <div class="item on"><span class="ico"></span>Waitlist</div>
        <div class="item"><span class="ico"></span>Work Center Setup</div>
        <div class="foot"><div class="item"><span class="ico"></span>Settings</div></div>"""
    else:
        nav_items = """
        <div class="ham">&#9776;</div>
        <div class="item on"><span class="ico"></span></div>
        <div class="item"><span class="ico"></span></div>
        <div class="foot"><div class="item"><span class="ico"></span></div></div>"""
    header = ('<div class="head"><span class="pill">Expo Drive &#9662;</span>'
              '<span class="avatar">&#9786;</span> JOHNK</div>') if head else ""
    action_bar = f'<div class="actions">{actions}</div>' if actions else ""
    warn = f'<div class="banner"><span>&#9888;</span>{banner}</div>' if banner else ""
    return f"""
    <div class="shell">
      <div class="title">
        <span class="chev">&#8592;</span><span class="appicon"></span><span class="appname">MTM_Waitlist</span>
        <span class="search">Search requests</span>
        <span class="caps"><span>&#8211;</span><span>&#9633;</span><span>&#10005;</span></span>
      </div>
      <div class="main">
        <div class="nav">{nav_items}</div>
        <div class="content">
          {header}
          {content}
          {action_bar}
          {warn}
        </div>
      </div>
    </div>"""


def page(title: str, intro: str = "", body: str = "") -> str:
    return (f'<div class="ptitle">{title}</div>'
            f'<div class="pintro">{intro}</div>{body}')


def cards(items, columns: int = 3, hi: int = -1) -> str:
    """`items` is a list of (name, description) or (name, description, extra html)."""
    cells = []
    for index, item in enumerate(items):
        name, desc = item[0], item[1]
        extra = item[2] if len(item) > 2 else ""
        klass = "card hi" if index == hi else "card"
        line = f'<div class="hr"></div><div class="de">{desc}</div>' if desc else ""
        cells.append(f'<div class="{klass}"><div class="nm">{name}</div>{line}{extra}</div>')
    return f'<div class="cards c{columns}">{"".join(cells)}</div>'


def item_cards(items, columns: int = 3) -> str:
    """The item step's cards: an icon square, the name, and the line the item's configuration supplies."""
    cells = []
    for name, caption in items:
        cap = f'<div class="row"><span class="captionline">{caption}</span></div>' if caption else ""
        cells.append(f'<div class="card"><div class="row"><span class="badge">&#9635;</span>'
                     f'<span class="nm">{name}</span></div>{cap}</div>')
    return f'<div class="cards c{columns}">{"".join(cells)}</div>'


def chip_row(chips, on: int = -1) -> str:
    cells = "".join(f'<span class="c{" on" if index == on else ""}">{text}</span>'
                    for index, text in enumerate(chips))
    return f'<div class="chips">{cells}</div>'


def field(text: str) -> str:
    return f'<div class="fld">{text}</div>'


def rows(pairs) -> str:
    body = "".join(f'<div class="r"><span class="k">{k}</span><span>{v}</span></div>' for k, v in pairs)
    return f'<div class="rows">{body}</div>'


def buttons(left: str = "Back", right: str = "", right_enabled: bool = True) -> str:
    left_html = f'<span class="btn">{left}</span>' if left else "<span></span>"
    if not right:
        return left_html
    klass = "btn go" if right_enabled else "btn off"
    return f'{left_html}<span class="{klass}">{right}</span>'


def flow_svg(nodes, edges, *, width=980, height=430, title="") -> str:
    """A left-to-right flowchart. `nodes` are (id, x, y, w, h, title, subtitle, tone)."""
    parts = []
    centers = {node[0]: (node[1] + node[3] / 2, node[2] + node[4] / 2) for node in nodes}
    for start, end, label in edges:
        x1, y1 = centers[start]
        x2, y2 = centers[end]
        parts.append(f'<path d="M{x1},{y1} C{x1 + 40},{y1} {x2 - 40},{y2} {x2},{y2}" fill="none" '
                     f'stroke="#9aa0a8" stroke-width="1.6" marker-end="url(#arrow)"/>')
        if label:
            mx, my = (x1 + x2) / 2, (y1 + y2) / 2 - 6
            parts.append(f'<text x="{mx}" y="{my}" font-family="Segoe UI" font-size="13" fill="#5f6168" '
                         f'text-anchor="middle">{label}</text>')
    for node_id, x, y, w, h, name, sub, tone in nodes:
        fill, stroke, text = {
            "keep": ("#eaf2fb", "#0f6cbd", "#14335c"),
            "drop": ("#fdf1ef", "#c0392b", "#7d2a1d"),
            "new": ("#eef7f0", "#2f7d45", "#1d5c31"),
            "plain": ("#f7f8fa", "#c9ccd2", "#1b1b1f"),
        }[tone]
        parts.append(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="8" fill="{fill}" '
                     f'stroke="{stroke}" stroke-width="1.4"/>')
        parts.append(f'<text x="{x + w / 2}" y="{y + (h / 2 - 2 if sub else h / 2 + 5)}" '
                     f'font-family="Segoe UI" font-size="15" font-weight="600" fill="{text}" '
                     f'text-anchor="middle">{name}</text>')
        if sub:
            parts.append(f'<text x="{x + w / 2}" y="{y + h / 2 + 15}" font-family="Segoe UI" font-size="12.5" '
                         f'fill="{text}" text-anchor="middle">{sub}</text>')
    heading = (f'<text x="0" y="18" font-family="Segoe UI" font-size="13" font-weight="600" fill="#5f6168">'
               f'{title}</text>') if title else ""
    return f"""<svg viewBox="0 0 {width} {height}" width="100%" xmlns="http://www.w3.org/2000/svg">
  <defs><marker id="arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7"
      orient="auto-start-reverse"><path d="M 0 0 L 10 5 L 0 10 z" fill="#9aa0a8"/></marker></defs>
  {heading}{"".join(parts)}
</svg>"""
