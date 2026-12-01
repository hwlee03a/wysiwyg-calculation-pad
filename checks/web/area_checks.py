"""Import, fold, print and reopen a nested SMath area through worksheet controls."""

from pathlib import Path

from playwright.sync_api import expect

from document_checks import open_bytes, reopen_saved, save_document
from editor_checks import button


def nested_areas(page):
    fixture = Path(__file__).resolve().parents[1] / "fixtures" / "areas.sm"
    open_bytes(page, fixture.name, fixture.read_bytes())
    paper = page.locator(".paper")
    document = save_document(page)
    ids = {r["y"]: r["id"] for r in document["regions"]}

    def cell(y, sheet=paper):
        return sheet.locator(f'.sheet-region[data-region="{ids[y]}"]')

    outer = cell(100).locator("button.area-toggle")
    inner = cell(200).locator("button.area-toggle")
    outside = cell(450)
    answer = outside.locator("output")

    def outside_y():
        return outside.evaluate("el => el.offsetTop")

    expect(paper.locator('[data-kind="Area"]')).to_have_count(2)
    expect(outer).to_have_attribute("aria-expanded", "true")
    expect(inner).to_have_attribute("aria-expanded", "false")
    expect(cell(220)).to_be_hidden()
    expect(cell(260)).to_be_hidden()
    expect(cell(335)).to_contain_text("Outer note")
    expect(answer).to_have_text("13")
    inner_closed = outside_y()
    assert inner_closed == 358
    cell(150).get_by_text("3", exact=True).click()
    expect(page.get_by_role("textbox", name="Worksheet expression")).to_be_focused()
    page.keyboard.type("5")
    expect(answer).to_have_text("21")

    inner.click()
    expect(cell(220)).to_contain_text("Inner note")
    expect(cell(260)).to_be_visible()
    expect(inner).to_have_attribute("aria-expanded", "true")
    expanded = outside_y()
    assert expanded == 450
    expect(paper.locator(".area-end")).to_have_count(2)

    outer.click()
    expect(outer).to_have_attribute("aria-expanded", "false")
    expect(inner).to_be_hidden()
    expect(cell(150)).to_be_hidden()
    expect(cell(335)).to_be_hidden()
    expect(answer).to_have_text("21")
    all_closed = outside_y()
    assert all_closed == 168
    expect(paper.locator(".area-end")).to_have_count(0)

    reopen_saved(page, "folded-areas.wmws")
    expect(outer).to_have_attribute("aria-expanded", "false")
    expect(answer).to_have_text("21")
    assert outside_y() == all_closed

    page.evaluate("window.print = () => { window.printedArea = true; }")
    button(page, "Print").click()
    page.wait_for_function("window.printedArea === true")
    page.emulate_media(media="print")
    printed = page.locator(".print-sheet")
    expect(cell(100, printed)).to_be_visible()
    expect(cell(450, printed).locator("output")).to_have_text("21")
    expect(cell(200, printed)).to_have_count(0)
    expect(cell(335, printed)).to_have_count(0)
    assert page.pdf(prefer_css_page_size=True, print_background=True).startswith(b"%PDF-")
    page.emulate_media(media="screen")

    outer.click()
    expect(inner).to_have_attribute("aria-expanded", "true")
    expect(cell(260)).to_be_visible()
    assert outside_y() == expanded
    inner.click()
    expect(cell(260)).to_be_hidden()
    assert outside_y() == inner_closed

    button(page, "New worksheet").click()
    button(page, "Add note").click()
    page.get_by_label("Note text").fill("Inspection note")
    button(page, "Add area").click()
    added = paper.locator('.sheet-region[data-kind="Area"] button.area-toggle')
    expect(added).to_have_attribute("aria-expanded", "true")
    note = paper.get_by_text("Inspection note", exact=True)
    expect(note).to_be_visible()
    added.click()
    expect(added).to_have_attribute("aria-expanded", "false")
    expect(note).to_be_hidden()
    added.click()
    expect(note).to_be_visible()

    button(page, "Add note").click()
    page.get_by_role("textbox", name="Note text").fill("Inside my new area")
    expect(paper.get_by_text("Inside my new area")).to_be_visible()
    added.click()
    expect(paper.get_by_text("Inside my new area")).to_have_count(0)
    added.click()
    expect(paper.get_by_text("Inside my new area")).to_be_visible()
