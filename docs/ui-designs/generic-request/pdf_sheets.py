"""Print a set of HTML sheets to one US Letter PDF, with a footer that names the sheet and its page count.

Each sheet is printed by headless Edge on its own, so a sheet longer than one page flows onto the next page instead
of being clipped; the pages are then merged in order and stamped. Edge ships with Windows and is the only rendering
dependency, alongside PyMuPDF for the merge.
"""

import pathlib
import subprocess
import tempfile

import pymupdf

EDGE_CANDIDATES = (
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
)

FOOTER_FONT = pathlib.Path(r"C:\Windows\Fonts\segoeui.ttf")
INK = (0.24, 0.25, 0.28)
MUTED = (0.42, 0.43, 0.46)
PAGE_WIDTH, PAGE_HEIGHT = 612.0, 792.0


def find_edge() -> pathlib.Path:
    for candidate in EDGE_CANDIDATES:
        path = pathlib.Path(candidate)
        if path.is_file():
            return path
    raise SystemExit("Microsoft Edge was not found; install it or set MTM_EDGE")


def print_sheet(edge: pathlib.Path, html_path: pathlib.Path, pdf_path: pathlib.Path, work: pathlib.Path) -> None:
    profile = work / f"profile-{html_path.stem}"
    subprocess.run(
        [
            str(edge), "--headless=new", "--disable-gpu", "--no-pdf-header-footer",
            "--no-first-run", "--no-default-browser-check",
            f"--user-data-dir={profile}",
            f"--print-to-pdf={pdf_path}",
            html_path.as_uri(),
        ],
        check=True,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
        timeout=180,
    )
    if not pdf_path.is_file():
        raise SystemExit(f"Edge produced no PDF for {html_path.name}")


def print_sheets(mockups: pathlib.Path, sheets, output: pathlib.Path, pngs: pathlib.Path | None = None,
                 footer_prefix: str = "MTM Waitlist", title: str = "") -> None:
    """Print `sheets` ((label, html file name), in order) into `output`."""
    edge = find_edge()
    if pngs is not None:
        pngs.mkdir(exist_ok=True)
        for stale in pngs.glob("page-*.png"):
            stale.unlink()

    merged = pymupdf.open()
    with tempfile.TemporaryDirectory() as tmp:
        work = pathlib.Path(tmp)
        for label, name in sheets:
            html_path = mockups / name
            if not html_path.is_file():
                raise SystemExit(f"missing source {html_path}; run the builder first")
            pdf_path = work / f"{html_path.stem}.pdf"
            print_sheet(edge, html_path, pdf_path, work)

            part = pymupdf.open(pdf_path)
            first = merged.page_count
            merged.insert_pdf(part)
            part.close()
            count = merged.page_count - first
            for offset in range(count):
                page = merged[first + offset]
                width, height = page.rect.width, page.rect.height
                y = height - 26
                page.draw_line((36, y - 8), (width - 36, y - 8), color=(0.85, 0.86, 0.88), width=0.7)
                page.insert_text((36, y + 1), footer_prefix, fontsize=7.6,
                                 fontname="F0", fontfile=str(FOOTER_FONT), color=MUTED)
                right = f"{label} - page {offset + 1} of {count}"
                text_width = pymupdf.get_text_length(right, fontname="helv", fontsize=7.6)
                page.insert_text((width - 36 - text_width, y + 1), right, fontsize=7.6,
                                 fontname="F0", fontfile=str(FOOTER_FONT), color=INK)

    for index, page in enumerate(merged):
        rect = (round(page.rect.width), round(page.rect.height))
        if rect != (int(PAGE_WIDTH), int(PAGE_HEIGHT)):
            raise SystemExit(f"page {index + 1} is {rect}, not US Letter portrait")

    merged.set_metadata({"title": title or output.stem, "author": "MTM Waitlist"})
    merged.save(output, garbage=3, deflate=True)

    if pngs is not None:
        for index in range(merged.page_count):
            merged[index].get_pixmap(dpi=110).save(pngs / f"page-{index + 1:02d}.png")

    print(f"wrote {output.name}: {merged.page_count} pages, {PAGE_WIDTH:.0f} x {PAGE_HEIGHT:.0f} pt")
    merged.close()
