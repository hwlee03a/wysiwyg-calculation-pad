"""Browser regressions for SMath groups, displayed units and saved numeric results."""

import json
import re
from pathlib import Path

from playwright.sync_api import expect

from document_checks import open_bytes, reopen_saved, save_document
from editor_checks import button, math_rows


def grouped_import(page):
    fixture = Path(__file__).resolve().parents[1] / "fixtures" / "grouped-units.sm"
    open_bytes(page, fixture.name, fixture.read_bytes())
    paper = page.locator(".paper")
    math = math_rows(page)
    expect(math).to_have_count(4)
    expect(paper.locator('[data-kind="Note"]')).to_have_text(re.compile("Conveyor test"))
    expect(paper.locator('[data-kind="Unsupported"]')).to_have_count(1)
    expect(math.nth(0).locator("output,.equals")).to_have_count(0)
    converted = math.nth(1).locator("output")
    expect(converted).to_have_text(re.compile(r"^21\.6\s+"))
    unit = converted.inner_text().split(maxsplit=1)[1]
    assert unit == "km/(h/rad)", unit
    warning = math.nth(2).locator(".cell-diagnostics .import-unit-warning")
    expect(warning).to_contain_text("unlistedUnit")
    expect(math.nth(2).locator("output")).to_have_text("6 m/s")
    expect(math.nth(3).locator(".cell-diagnostics")).to_contain_text("Undefined variable")
    unsupported = paper.locator('[data-kind="Unsupported"]')
    expect(unsupported.locator(".cell-diagnostics")).to_contain_text("customPlugin")
    expect(unsupported).to_have_css("background-color", "rgb(248, 242, 236)")
    expect(paper).not_to_contain_text("99999")
    expect(paper).not_to_contain_text("43210")

    math.nth(0).get_by_text("24", exact=True).click()
    box = page.get_by_role("textbox", name="Worksheet expression")
    expect(box).to_be_focused()
    page.keyboard.type("48")
    expect(converted).to_have_text(f"43.2 {unit}")
    expect(math.nth(2).locator("output")).to_have_text("12 m/s")
    reopen_saved(page, "grouped-velocity.wmws")
    expect(converted).to_have_text(f"43.2 {unit}")
    expect(math.nth(0).locator("output,.equals")).to_have_count(0)
    expect(warning).to_contain_text("unlistedUnit")

    page.evaluate("window.print = () => { window.groupedPrint = true; }")
    button(page, "Print").click()
    page.wait_for_function("window.groupedPrint === true")
    page.emulate_media(media="print")
    printed = page.locator(".print-sheet")
    expect(printed).to_have_count(1)
    expect(printed.locator(".import-unit-warning")).to_be_visible()
    expect(printed).to_contain_text(f"43.2 {unit}")
    expect(printed.locator('[data-kind="Math"]').first.locator("output,.equals")).to_have_count(0)
    assert page.pdf(prefer_css_page_size=True, print_background=True).startswith(b"%PDF-")
    page.emulate_media(media="screen")


def worker_unit_warning(page):
    notes = "".join(f'<region top="{160 + i * 40}"><text><p>Note {i}</p></text></region>'
                    for i in range(30))
    source = f"""<worksheet><regions>
      <region top="24"><math><input><e type="operand">reading</e>
        <e type="operand">3</e><e type="operand" style="unit">m</e>
        <e type="operator" args="2">*</e><e type="operator" args="2">:</e>
      </input></math></region>
      <region top="80"><math><input><e type="operand">reading</e></input>
        <contract><e type="operand" style="unit">°C</e></contract></math></region>
      {notes}</regions></worksheet>"""
    completed = page.evaluate("window.worksheetWorker.completed")
    open_bytes(page, "worker-unit.sm", source.encode())
    row = math_rows(page).nth(1)
    expect(row.locator("output")).to_have_text("3 m")
    warning = row.locator(".import-unit-warning")
    expect(warning).to_contain_text("°C")
    expect(warning).to_contain_text("compatible absolute temperature")
    assert page.evaluate("window.worksheetWorker.completed") > completed

    completed = page.evaluate("window.worksheetWorker.completed")
    page.get_by_role("textbox", name="Expression", exact=True).fill("reading := 20 °C")
    expect(row.locator("output")).to_have_text("20 °C")
    expect(warning).to_have_count(0)
    assert page.evaluate("window.worksheetWorker.completed") > completed


def warning_layout(page):
    contents = b"""<worksheet><regions><region left="32" top="60" width="136">
        <math><input><e type="operand">pending</e></input>
        <description lang="eng"><p>Sensor reading</p></description></math></region>
        <region left="172" top="60" width="110"><text><p>Check inlet</p></text></region>
        </regions></worksheet>"""
    open_bytes(page, "annotated-warning.sm", contents)
    tint = "rgb(248, 242, 236)"

    def verify(sheet):
        row = sheet.locator('[data-kind="Math"]')
        note = sheet.locator('[data-kind="Note"]')
        annotation = row.get_by_text("Sensor reading", exact=True)
        diagnostic = row.locator(".cell-diagnostics")
        expect(diagnostic).to_be_visible()
        message = "Undefined variable 'pending'."
        expect(diagnostic).to_have_text(message)
        expect(diagnostic).to_have_attribute("title", message)
        expect(diagnostic).to_have_css("text-overflow", "ellipsis")
        expect(diagnostic).to_have_css("white-space", "nowrap")
        assert diagnostic.evaluate("el => el.scrollWidth > el.clientWidth")
        expect(row).to_have_css("background-color", tint)
        expect(row.locator(".math-line output,.math-line .equals")).to_have_count(0)
        line = row.locator(".math-line").bounding_box()
        cell = row.bounding_box()
        comment = annotation.bounding_box()
        warning = diagnostic.bounding_box()
        assert line["y"] + line["height"] <= comment["y"] + 1, (line, comment)
        assert comment["y"] + comment["height"] <= warning["y"] + 1, (comment, warning)
        assert abs(warning["x"] - comment["x"]) <= 2, (comment, warning)
        bottom_gap = (cell["y"] + cell["height"]) - (warning["y"] + warning["height"])
        assert -1 <= bottom_gap <= 10, (warning, cell)
        assert warning["x"] + warning["width"] <= cell["x"] + cell["width"] + 1
        assert cell["x"] + cell["width"] <= note.bounding_box()["x"] + 1, (cell, note.bounding_box(), warning)

    verify(page.locator(".paper"))
    native = save_document(page)
    page.evaluate("window.print = () => { window.warningPrinted = true; }")
    button(page, "Print").click()
    page.wait_for_function("window.warningPrinted === true")
    page.emulate_media(media="print")
    verify(page.locator(".print-sheet"))
    assert page.pdf(prefer_css_page_size=True, print_background=True).startswith(b"%PDF-")
    page.emulate_media(media="screen")

    row = math_rows(page).first
    row.locator('.math-node[data-path=""]').click()
    box = page.get_by_role("textbox", name="Worksheet expression")
    expect(box).to_be_focused()
    page.keyboard.type("12")
    expect(row.locator(".math-line output")).to_have_text("12")
    expect(row.locator(".cell-diagnostics")).to_have_count(0)
    expect(row).not_to_have_css("background-color", tint)
    expect(row.get_by_text("Sensor reading", exact=True)).to_be_visible()

    for cell in native["regions"]:
        cell["importedXml"] = None
        cell["importDisplay"] = None
        if cell["kind"] == "Math":
            cell["width"] = 0
        else:
            cell["x"] = 157
    open_bytes(page, "automatic-width.wmws", json.dumps(native).encode())
    verify(page.locator(".paper"))
