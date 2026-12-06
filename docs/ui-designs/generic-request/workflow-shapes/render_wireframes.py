"""Print the workflow-shape sheets to one US Letter PDF.

The printing, the merge and the page footers live in `../pdf_sheets.py`, because the screen-shape document in the
sibling folder prints the same way.
"""

import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent.parent))

import pdf_sheets  # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parent

SHEETS = (
    ("Cover", "0-cover.html"),
    ("Sheet 1 - what happens today", "1-today.html"),
    ("Sheet 2 - Idea A: every tap moves you on", "2-one-tap.html"),
    ("Sheet 3 - Idea B: one page, top to bottom", "3-one-page.html"),
    ("Sheet 4 - Idea C: say what you need, then check it", "4-search-first.html"),
    ("Sheet 5 - Idea D - start from last time", "5-repeat-last.html"),
    ("Sheet 6 - Idea E: keep the screens, show the shape", "6-show-the-shape.html"),
)


if __name__ == "__main__":
    pdf_sheets.print_sheets(
        mockups=ROOT / "mockups",
        sheets=SHEETS,
        output=ROOT / "generic-request-workflow-shapes.pdf",
        pngs=ROOT / "pngs",
        footer_prefix="MTM Waitlist - generic request workflow shapes",
        title="Generic request workflow shapes",
    )
