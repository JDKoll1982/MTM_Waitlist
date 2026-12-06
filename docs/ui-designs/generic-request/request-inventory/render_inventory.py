"""Print the request-inventory sheets to one US Letter PDF."""

import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent.parent))

import pdf_sheets  # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parent

SHEETS = (
    ("Cover", "0-cover.html"),
    ("Sheet 1 - the inventory", "1-inventory.html"),
    ("Sheet 2 - the same request, reached twice", "2-duplicates.html"),
    ("Sheet 3 - what the running app shows", "3-what-app-shows.html"),
    ("Sheet 4 - the proposal", "4-proposal.html"),
    ("Sheet 5 - the mapping", "5-mapping.html"),
    ("Sheet 6 - what it does to the flow", "6-impact.html"),
)


if __name__ == "__main__":
    pdf_sheets.print_sheets(
        mockups=ROOT / "mockups",
        sheets=SHEETS,
        output=ROOT / "generic-request-what-can-be-requested.pdf",
        pngs=ROOT / "pngs",
        footer_prefix="MTM Waitlist - what can be requested",
        title="What can be requested, and how many ways",
    )
