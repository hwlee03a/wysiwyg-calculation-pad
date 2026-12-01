"""Exercise direct worksheet typing, directional selection and grouped movement."""

import re

from playwright.sync_api import expect

from document_checks import open_bytes, save_document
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
