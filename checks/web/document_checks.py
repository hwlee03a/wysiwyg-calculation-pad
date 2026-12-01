"""Interoperability fixtures exercised through the worksheet's file picker."""

from io import BytesIO
import json
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZIP_DEFLATED, ZipFile

from playwright.sync_api import expect

from editor_checks import button, expression


EXAMPLE = Path(__file__).resolve().parents[2] / "examples" / "Pressure.sm"


def open_bytes(page, name, contents, *, valid=True):
    page.locator("input[type=file]").set_input_files({
        "name": name, "mimeType": "application/octet-stream", "buffer": contents,
    })
    if valid:
        expect(page.locator(".worksheet-files [role=status]")).to_have_text(f"Opened {name}.")


def save_document(page):
    with TemporaryDirectory() as directory:
        with page.expect_download() as pending:
            page.get_by_role("button", name="Save .wmws", exact=True).click()
        download = pending.value
        assert download.suggested_filename.lower().endswith(".wmws")
        path = Path(directory) / "saved.wmws"
        download.save_as(path)
        return json.loads(path.read_bytes())


def reopen_saved(page, filename):
    document = save_document(page)
    open_bytes(page, filename, json.dumps(document).encode())
    assert save_document(page) == document


def node(op, text="", args=()):
    return {"op": op, "text": text, "args": list(args)}


def legacy_document():
    """Version 1 native worksheet with deliberately out-of-order Y positions."""
    power = node("^", args=[node("number", "5"), node("number", "3")])
    rows = [
        {"kind": "Note", "text": "현장 메모\nSecond page", "y": 1500},
        {"kind": "Math", "formula": power, "y": 25},
        {"kind": "Unsupported", "text": "Unsupported legacy region",
         "importedXml": '<custom title="표면"/>', "y": 125},
        {"kind": "Surface", "formula": node("+", args=[node("name", "x"), node("name", "y")]),
         "camera": {"yaw": 15, "pitch": 18, "width": 4, "panX": 0.1, "panY": 0.25},
         "y": 250, "width": 440, "height": 250},
    ]
    defaults = {"width": 0, "height": 0, "text": "", "unit": "", "mode": "Numeric",
                "variable": "x", "formula": node("hole", "?"), "importedXml": None,
                "surface": {"xMin": "-1", "xMax": "1", "yMin": "-1", "yMax": "1",
                            "xUnit": "1", "yUnit": "1", "zUnit": "1", "samples": 65,
                            "xDisplay": "", "yDisplay": "", "zDisplay": ""},
                "camera": {"yaw": -45, "pitch": 30, "width": 3.8, "panX": 0, "panY": 0}}
    for index, row in enumerate(rows, 1):
        for key, value in defaults.items():
            row.setdefault(key, value)
        row.update(id=f"72ff452e-c56c-4ccb-8688-00000000000{index}", x=40)
    return {"page": {"widthMm": 210, "heightMm": 297, "marginMm": 8.5},
            "formatId": "wmws", "schemaVersion": 1, "catalogVersion": 1,
            "documentId": "b5595e81-73c1-49c0-8bbe-b7df0433d93e", "regions": rows}


def import_pressure(page):
    original = EXAMPLE.read_bytes()
    compressed = BytesIO()
    with ZipFile(compressed, "w", compression=ZIP_DEFLATED) as archive:
        archive.writestr("sheet.sm", original)
    for filename, contents in (("Pressure.sm", original), ("Pressure.smz", compressed.getvalue())):
        open_bytes(page, filename, contents)
        expect(page.get_by_text("Pressure on a loaded surface", exact=True).first).to_be_visible()
        expect(page.locator("output").filter(has_text="1 MPa").first).to_be_visible()
        saved = save_document(page)
        assert len(saved["regions"]) == 6, (filename, saved)

    area = page.locator('.sheet-region[data-kind="Math"]').nth(1)
    twenty = area.locator('[data-op="number"]').get_by_text("20", exact=True)
    twenty.click()
    field = expression(page)
    field.fill("40")
    field.press("Enter")
    expect(page.get_by_text("0.5 MPa", exact=True)).to_be_visible()
    expect(page.get_by_text("(500/m²) · kN", exact=True)).to_be_visible()
    button(page, "Undo").click()
    expect(page.get_by_text("1 MPa", exact=True)).to_be_visible()


def check_annotation(page):
    annotated = b"""<worksheet><regions type="content"><region left="24" top="48">
      <math><input><e type="operand">12</e></input>
      <description lang="eng"><p>Measured at the inlet.</p></description></math>
    </region></regions></worksheet>"""
    open_bytes(page, "annotation.sm", annotated)
    row = page.locator('.sheet-region[data-kind="Math"]')
    expect(row.locator("output")).to_have_text("12")
    expect(row.get_by_text("Measured at the inlet.", exact=True)).to_be_visible()


def roundtrip(page):
    legacy = legacy_document()
    open_bytes(page, "legacy.wmws", json.dumps(legacy).encode())
    expect(page.locator("output").filter(has_text="125").first).to_be_visible()
    expect(page.get_by_text("BIT_OPERATION", exact=True)).to_have_count(0)
    saved = save_document(page)
    assert saved["documentId"] == legacy["documentId"]
    rows = {row["id"]: row for row in saved["regions"]}
    for expected in legacy["regions"]:
        actual = rows[expected["id"]]
        for key, value in expected.items():
            assert actual[key] == value, (key, actual[key], value)

    open_bytes(page, "web-save.wmws", json.dumps(saved).encode())
    expect(page.locator("output").filter(has_text="125").first).to_be_visible()
    assert save_document(page) == saved
    return saved



def rejected_files(page, saved):
    status = page.locator(".worksheet-files .error[role=status]")
    for filename, contents in (
        ("broken.wmws", b"{"),
        ("newer.wmws", json.dumps(dict(saved, schemaVersion=99)).encode()),
    ):
        open_bytes(page, filename, contents, valid=False)
        expect(status).to_be_visible()
        expect(page.locator("output").filter(has_text="125").first).to_be_visible()
        assert save_document(page) == saved
    with TemporaryDirectory() as directory:
        file = Path(directory) / "oversize.wmws"
        with file.open("wb") as stream:
            stream.truncate(64_000_001)
        page.locator("input[type=file]").set_input_files(file)
        expect(status).to_contain_text("exceeds")
        assert save_document(page) == saved
