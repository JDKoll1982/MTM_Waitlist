"""Print the screen-shape sheets to one US Letter PDF."""

import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent.parent))

import pdf_sheets  # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parent

SHEETS = (
    ("Cover", "0-cover.html"),
    ("Sheet 1 - the flow today, drawn", "1-flow-today.html"),
    ("Sheet 2 - the flow after the cheap cuts", "2-flow-after.html"),
    ("Sheet 3 - choose a category", "3-category.html"),
    ("Sheet 4 - choose an item", "4-item.html"),
    ("Sheet 5 - find the die", "5-die.html"),
    ("Sheet 6 - state the part", "6-part.html"),
    ("Sheet 7 - choose dunnage", "7-dunnage.html"),
    ("Sheet 8 - state the scrap type", "8-scrap.html"),
    ("Sheet 9 - the last three screens", "9-last-three.html"),
    ("Sheet 10 - the cuts, ranked", "10-ranked.html"),
    ("Sheet 11 - appendix", "11-appendix.html"),
)


if __name__ == "__main__":
    pdf_sheets.print_sheets(
        mockups=ROOT / "mockups",
        sheets=SHEETS,
        output=ROOT / "generic-request-screens-and-shapes.pdf",
        pngs=ROOT / "pngs",
        footer_prefix="MTM Waitlist - generic request screens and shapes",
        title="Generic request screens and shapes",
    )
