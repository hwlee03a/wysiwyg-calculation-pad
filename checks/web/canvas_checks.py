"""Exercise direct worksheet typing, directional selection and grouped movement."""

import re

from playwright.sync_api import expect

from document_checks import open_bytes, reopen_saved, save_document
from editor_checks import button, math_rows


def type_on_paper(page):
    button(page, "New worksheet").click()
    paper = page.locator(".paper")
    paper.click(position={"x": 115, "y": 70})
    input_box = page.get_by_role("textbox", name="Worksheet expression", exact=True)
    expect(input_box).to_be_focused()
    expect(math_rows(page)).to_have_count(0)
    caret = paper.locator(".paper-insertion .paper-caret")
    expect(caret).to_be_visible()
    color = caret.evaluate("el => getComputedStyle(el).backgroundColor")
    red, green, blue = (int(channel) for channel in re.findall(r"\d+", color)[:3])
    assert red > green * 1.5 and red > blue * 1.5, color

    page.keyboard.type("7+5")
    first = math_rows(page).first
    expect(first.locator("output")).to_have_text("12")
    page.keyboard.press("Enter")
    expect(math_rows(page)).to_have_count(1)
    expect(input_box).to_be_focused()
    page.keyboard.type("4*3")
    second = math_rows(page).nth(1)
    expect(second.locator("output")).to_have_text("12")
    bounds = math_rows(page).evaluate_all("rows => rows.map(e => [e.offsetLeft,e.offsetTop])")
    assert abs(bounds[0][0] - 115) <= 4 and abs(bounds[0][1] - 70) <= 4, bounds
    assert bounds[0][0] == bounds[1][0] and bounds[1][1] > bounds[0][1], bounds

    first.get_by_text("5", exact=True).click()
    expect(input_box).to_be_focused()
    page.keyboard.type("8")
    expect(first.locator("output")).to_have_text("15")
    expect(second.locator("output")).to_have_text("12")


def cursor_arrows(page):
    button(page, "New worksheet").click()
    paper = page.locator(".paper")
    paper.click(position={"x": 120, "y": 80})
    cursor = paper.locator(".paper-insertion-region")
    field = paper.get_by_role("textbox", name="Worksheet expression")
    expect(field).to_be_focused()
    at = cursor.evaluate("e => [e.offsetLeft,e.offsetTop]")
    steps = (("ArrowLeft", -8, 0), ("ArrowUp", 0, -8), ("ArrowRight", 8, 0),
             ("ArrowDown", 0, 8), ("ArrowDown", 0, 8), ("ArrowRight", 8, 0))
    for key, dx, dy in steps:
        page.keyboard.press(key)
        at = [at[0] + dx, at[1] + dy]
        expect(cursor.locator(".paper-caret")).to_be_visible()
        assert cursor.evaluate("e => [e.offsetLeft,e.offsetTop]") == at
        expect(field).to_be_focused()
    expect(math_rows(page)).to_have_count(0)
    expect(button(page, "Undo")).to_be_disabled()

    page.keyboard.type("123")
    row = math_rows(page).first
    expect(row.locator("output")).to_have_text("123")
    row.locator('[data-op="number"]').click()
    expect(field).to_be_focused()
    page.keyboard.press("End")
    page.keyboard.press("ArrowLeft")
    page.keyboard.type("9")
    expect(row.locator("output")).to_have_text("1293")
    page.keyboard.press("Home")
    page.keyboard.press("ArrowRight")
    page.keyboard.type("6")
    expect(row.locator("output")).to_have_text("16293")
    doc = save_document(page)
    assert len(doc["regions"]) == 1
    saved_xy = [doc["regions"][0][key] for key in ("x", "y")]
    assert all(abs(value - pixel) <= 0.5 for value, pixel in zip(saved_xy, at)), (saved_xy, at)


def paper_result_units(page):
    button(page, "New worksheet").click()
    paper = page.locator(".paper")
    paper.click(position={"x": 120, "y": 80})
    expect(paper.get_by_role("textbox", name="Worksheet expression")).to_be_focused()
    page.keyboard.type("1 m")
    row = math_rows(page).first
    result = row.locator(".math-line output")
    expect(result).to_have_text("1 m")
    field = row.get_by_role("textbox", name="Worksheet result unit")

    result.click()
    expect(field).to_be_focused()
    page.keyboard.type("cm")
    page.keyboard.press("Enter")
    expect(result).to_have_text("100 cm")
    expect(field).to_have_count(0)
    button(page, "Undo").click()
    expect(result).to_have_text("1 m")
    button(page, "Redo").click()
    expect(result).to_have_text("100 cm")
    reopen_saved(page, "display-unit.wmws")
    expect(result).to_have_text("100 cm")

    result.click()
    expect(field).to_have_value("cm")
    field.fill("notAUnit")
    field.press("Enter")
    expect(row.locator(".math-line output")).to_have_text("1 m")
    expect(row.locator(".cell-diagnostics")).to_contain_text("notAUnit")
    result.click()
    field.fill("cm")
    row.get_by_role("option").first.click()
    expect(result).to_have_text("100 cm")
    expect(row.locator(".cell-diagnostics")).to_have_count(0)
    result.click()
    field.fill("mm")
    field.press("Escape")
    expect(result).to_have_text("100 cm")
    result.click()
    field.fill("")
    field.press("Enter")
    expect(result).to_have_text("1 m")
    assert save_document(page)["regions"][0]["unit"] == ""


def calendar_time_units(page):
    button(page, "New worksheet").click()
    paper = page.locator(".paper")
    paper.click(position={"x": 120, "y": 80})
    expect(paper.get_by_role("textbox", name="Worksheet expression")).to_be_focused()
    page.keyboard.type("1 year + 1 month")
    row = math_rows(page).first
    result = row.locator("output")
    expect(result).to_have_text("34 186 698 s")

    result.click()
    unit = row.get_by_role("textbox", name="Worksheet result unit")
    unit.fill("months")
    row.get_by_role("option", name=re.compile(r"^mo · month · Unit")).click()
    expect(result).to_have_text("13 mo")
    reopen_saved(page, "time-units.wmws")
    expect(result).to_have_text("13 mo")
    expect(row.locator(".math-unit")).to_have_text(["yr", "mo"])

    paper.click(position={"x": 120, "y": 180})
    expect(paper.get_by_role("textbox", name="Worksheet expression")).to_be_focused()
    page.keyboard.type("2 weeks")
    week = math_rows(page).nth(1)
    week.locator("output").click()
    hours = week.get_by_role("textbox", name="Worksheet result unit")
    hours.fill("hours")
    hours.press("Enter")
    expect(week.locator("output")).to_have_text("336 h")


def group_selection(page):
    sample = b"""<worksheet><regions type="content">
        <region left="80" top="60" width="120"><text><p>Alpha</p></text></region>
        <region left="180" top="120" width="160"><text><p>Bravo</p></text></region>
        <region left="350" top="175" width="120"><text><p>Charlie</p></text></region>
        </regions></worksheet>"""
    open_bytes(page, "selections.sm", sample)
    paper = page.locator(".paper")
    notes = paper.locator('[data-kind="Note"]')
    selected = paper.locator(".sheet-region.active .note-content")

    notes.get_by_text("Alpha", exact=True).click()
    notes.get_by_text("Charlie", exact=True).click(modifiers=["Control"])
    expect(selected).to_have_text(["Alpha", "Charlie"])
    notes.get_by_text("Charlie", exact=True).click(modifiers=["Control"])
    expect(selected).to_have_text(["Alpha"])

    area = paper.bounding_box()
    start = area["x"] + 40, area["y"] + 32
    end = area["x"] + 240, area["y"] + 160
    for origin, destination, crossing in ((start, end, False), (end, start, True)):
        page.mouse.move(*origin)
        page.mouse.down()
        page.mouse.move(*destination, steps=5)
        marquee = page.locator(".selection-marquee")
        expect(marquee).to_be_visible()
        if crossing:
            expect(marquee).to_have_class(re.compile("show-crossing"))
        page.mouse.up()
        expect(selected).to_have_text(["Alpha", "Bravo"] if crossing else ["Alpha"])

    def positions():
        return {r["text"]: (r["x"], r["y"]) for r in save_document(page)["regions"]}

    original = positions()
    alpha = notes.get_by_text("Alpha", exact=True).bounding_box()
    x, y = alpha["x"] + alpha["width"] / 2, alpha["y"] + alpha["height"] / 2
    page.mouse.move(x, y)
    page.mouse.down()
    page.mouse.move(x + 48, y + 32, steps=5)
    page.mouse.up()
    expect(selected).to_have_text(["Alpha", "Bravo"])
    assert positions() == {name: (left + 48, top + 32) if name in ("Alpha", "Bravo") else (left, top)
                           for name, (left, top) in original.items()}
    button(page, "Undo").click()
    assert positions() == original
