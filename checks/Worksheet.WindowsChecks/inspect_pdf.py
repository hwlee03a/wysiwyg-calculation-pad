"""CI inspection of the actual Windows PDF printer output."""
import sys
import pymupdf

with pymupdf.open(sys.argv[1]) as pdf:
    if len(pdf) != 2:
        raise ValueError(f"Expected two pages, found {len(pdf)}")
    first, second = pdf[0], pdf[1]
    page_text = first.get_text()
    compact = "".join(page_text.split())
    if "Pressure" not in compact or "검산" not in compact:
        raise ValueError(f"Missing English or Korean note in rendered PDF: {page_text!r}")
    if "log" not in "".join(second.get_text().split()):
        raise ValueError("Logarithm is missing on page two")
    # The surface is teal. A blank 3D viewport still contains black axis labels.
    rgb = first.get_pixmap(colorspace=pymupdf.csRGB, alpha=False).samples
    teal_pixels = sum(g > r + 15 and b > r + 15 for r, g, b in zip(rgb[::3], rgb[1::3], rgb[2::3]))
    if teal_pixels < 250:
        raise ValueError(f"Surface is missing on page one ({teal_pixels} colored pixels)")
    for page in pdf:
        for x0, y0, x1, y1, *_ in page.get_text("blocks"):
            if x0 < 0 or y0 < 0 or x1 > page.rect.width + 1 or y1 > page.rect.height + 1:
                raise ValueError(f"Content exceeds page {page.number + 1}")
    print(f"PASS  Two PDF pages, English and Korean text, printed surface ({teal_pixels} pixels)")
