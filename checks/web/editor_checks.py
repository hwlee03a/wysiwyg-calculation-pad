"""Keyboard, menu and pointer actions on the selected worksheet region."""

import re

from playwright.sync_api import expect


def button(page, name):
    return page.get_by_role("button", name=name, exact=True)


def expression(page):
    return page.get_by_role("textbox", name="Expression", exact=True)


def math_rows(page):
    return page.locator('.sheet-region[data-kind="Math"]')


def enter(field, value):
    field.fill(value)
    field.press("Enter")


def replace(page, value):
    enter(expression(page), value)


def assert_result(page, index, text):
    expect(math_rows(page).nth(index).locator("output")).to_have_text(text)


def whole(page):
    root = button(page, "Whole expression")
    if root.count():
        root.click()


def menu(page, label, section=None):
    page.get_by_text("Insert", exact=True).click()
    if section:
        page.get_by_text(section, exact=True).click()
    page.get_by_role("button", name=re.compile("^" + re.escape(label))).click()


def calculators(page):
    result = math_rows(page).first.locator("output")
    replace(page, "2 kN / (40 cm²)")
    expect(result).to_have_text("0.5 MPa")
    replace(page, "1 m + 2 s")
    expect(math_rows(page).first.locator(".cell-diagnostics")).to_contain_text("Incompatible dimensions")
    replace(page, "(")
    expect(page.get_by_text(re.compile("Expected"), exact=False).first).to_be_visible()
    enter(page.get_by_role("textbox", name="Result unit"), "°C")
    replace(page, "32 °F")
    expect(result).to_have_text("0 °C")

    button(page, "Add note").click()
    page.get_by_label("Note text").fill("단위 확인")
    note = page.locator('.sheet-region[data-kind="Note"]')
    expect(note).to_contain_text("단위 확인")
    page.get_by_role("combobox", name="Zoom").select_option("150")
    handle = note.get_by_role("button", name="Move Note region")
    handle.scroll_into_view_if_needed()
    box = handle.bounding_box()
    x, y = box["x"] + box["width"] / 2, box["y"] + box["height"] / 2
    before = note.evaluate("e => [e.offsetLeft, e.offsetTop]")
    page.mouse.move(x, y)
    page.mouse.down()
    page.mouse.move(x + 60, y + 30, steps=5)
    page.mouse.up()
    page.wait_for_function("""([x,y]) => {
        const e = document.querySelector('.sheet-region[data-kind="Note"]');
        return Math.abs(e.offsetLeft-x) <= 2 && Math.abs(e.offsetTop-y) <= 2;
    }""", arg=[before[0] + 40, before[1] + 20])
    button(page, "Delete region").click()
    expect(note).to_have_count(0)
    button(page, "Undo").click()
    expect(note).to_contain_text("단위 확인")
    page.get_by_role("combobox", name="Zoom").select_option("100")


def scripts_and_bits(page):
    button(page, "New worksheet").click()
    button(page, "Add math").click()
    field = expression(page)
    field.fill("e")
    field.press_sequentially("^ ")
    field.press_sequentially("2")
    field.press("Enter")
    expect(math_rows(page).first.locator("output")).to_contain_text("7.389")
    expect(page.locator(".bit-tag")).to_have_count(0)

    whole(page)
    field.fill("5")
    field.press_sequentially("^ 3")
    field.press("Enter")
    assert_result(page, 0, "125")
    whole(page)
    field.fill("")
    field.press_sequentially("5^3")
    field.press("Enter")
    assert_result(page, 0, "6")
    replace(page, "1 + (5^3)")
    assert_result(page, 0, "7")
    tag = math_rows(page).first.get_by_text("BIT_OPERATION", exact=True)
    expect(tag).to_be_visible()
    button(page, "Add math").click()
    expect(tag).to_be_visible()
    box = math_rows(page).first
    style = box.evaluate("""el => {
        const s=getComputedStyle(el); return [s.backgroundColor, s.borderTopWidth];
    }""")
    red, green, blue = [int(v) for v in re.findall(r"\d+", style[0])]
    assert red >= green > blue and green >= 190, style
    assert float(style[1].removesuffix("px")) > 0, style
    replace(page, "load := 3 m")
    button(page, "Add math").click()
    field.fill("lo")
    field.press("ArrowDown")
    field.press("ArrowUp")
    field.press("Tab")
    field.press_sequentially("^ 2")
    field.press("Enter")
    assert_result(page, 2, "9 m²")


def variants(page):
    button(page, "Add math").click()
    field = expression(page)
    source = "(2+4)/(1+2)"
    replace(page, source)
    row = math_rows(page).last
    for form in ("Inline", "Skewed", "Stacked"):
        whole(page)
        field.focus()
        field.press("ControlOrMeta+a")
        menu(page, form, "Fraction")
        expect(row.locator("output")).to_have_text("2")
        op = {"Inline": "/", "Skewed": "skew", "Stacked": "frac"}[form]
        expect(row.locator('.math-node[data-path=""]')).to_have_attribute("data-op", op)
    bar = row.locator(".fraction-bar")
    initial = bar.bounding_box()["width"]
    for slot in ("0", "1"):
        row.locator(f'.math-node[data-path="{slot}"]').click(position={"x": 1, "y": 1})
        replace(page, "123456789123456789")
        extended = bar.bounding_box()["width"]
        assert extended > initial + 25, (slot, initial, extended)
        button(page, "Undo").click()
        expect(row.locator("output")).to_have_text("2")
        assert abs(bar.bounding_box()["width"] - initial) < 1
    for name in ("Parentheses", "Square brackets", "Braces"):
        whole(page)
        field.focus()
        field.press("ControlOrMeta+a")
        menu(page, name, "Brackets")
        expect(row.locator("output")).to_have_text("2")
        op = {"Parentheses": "round", "Square brackets": "square", "Braces": "brace"}[name]
        expect(row.locator('.math-node[data-path=""]')).to_have_attribute("data-op", op)


def names(page):
    button(page, "New worksheet").click()
    button(page, "Add math").click()
    field = expression(page)
    field.fill("load")
    field.press_sequentially("_ in")
    field.press("ArrowRight")
    field.press_sequentially(" := 3 m")
    field.press("Enter")
    field.press("Enter")
    definition = math_rows(page).first
    expect(definition.locator('[data-script="lower"]')).to_have_text("in")
    expect(definition.locator(".math-variable").first).to_have_css("font-style", "italic")
    for power, key in ((2, "Tab"), (3, "Enter")):
        button(page, "Add math").click()
        field.fill("lo")
        candidates = page.get_by_role("listbox").get_by_role("option")
        expect(candidates.first).to_be_visible()
        field.press("ArrowDown")
        field.press("ArrowUp")
        field.press(key)
        field.press_sequentially(f"^ {power}")
        field.press("Enter")
        assert_result(page, power - 1, "9 m²" if power == 2 else "27 m³")

    definition.get_by_text("3", exact=True).first.click()
    replace(page, "2")
    assert_result(page, 1, "4 m²")
    assert_result(page, 2, "8 m³")

    button(page, "Add math").click()
    field.fill("T")
    menu(page, "Superscript and subscript")
    field.press("ArrowRight")
    field.press("ArrowRight")
    field.press_sequentially(" := 4")
    field.press("Enter")
    last = math_rows(page).last
    expect(last.locator('[data-script="upper"]')).to_have_text("")
    expect(last.locator('[data-script="lower"]')).to_have_text("")
    expect(last.locator("output")).to_have_text("4")
    button(page, "Add math").click()
    field.fill("T")
    field.press("Tab")
    field.press_sequentially("^ 2")
    assert_result(page, 4, "16")

    button(page, "Add math").click()
    field.fill("T")
    field.press_sequentially("^_ ref")
    field.press("ArrowDown")
    field.press_sequentially("in")
    field.press("ArrowRight")
    field.press_sequentially(" := 8")
    target = math_rows(page).last
    expect(target.locator('[data-script="upper"]')).to_have_text("ref")
    expect(target.locator('[data-script="lower"]')).to_have_text("in")
    expect(target.locator("output")).to_have_text("8")
    button(page, "Copy").click()
    button(page, "Paste").click()
    expect(math_rows(page).last.locator('[data-script="upper"]')).to_have_text("ref")
    expect(math_rows(page).last.locator("output")).to_have_text("8")


def check_reopened_math(page):
    rows = math_rows(page)
    expect(rows.first.get_by_text("BIT_OPERATION", exact=True)).to_be_visible()
    assert_result(page, 0, "7")
    assert_result(page, 2, "9 m²")
    expect(rows.last.locator(".fraction-bar")).to_have_count(1)
    expect(rows.last.locator('[data-op="brace"]')).to_have_count(1)
    expect(rows.last.locator('[data-op="square"]')).to_have_count(1)
    expect(rows.last.locator("output")).to_have_text("2")
    replace(page, "5^3")
    assert_result(page, 0, "6")
    replace(page, "5")
    assert_result(page, 0, "5")
    expect(rows.first.locator(".bit-tag")).to_have_count(0)
    expect(rows.first).not_to_have_class(re.compile(r"worksheet-bit"))


def function_and_modes(page):
    button(page, "New worksheet").click()
    for source in ("a := 2", "f(t) := a * t", "a := 5", "f(3)"):
        button(page, "Add math").click()
        replace(page, source)
    assert_result(page, 3, "6")
    math_rows(page).first.get_by_text("2", exact=True).first.click()
    replace(page, "4")
    assert_result(page, 3, "12")

    button(page, "Add math").click()
    replace(page, "(x+1)²")
    mode = page.get_by_role("combobox", name="Mode", exact=True)
    mode.select_option("Expand")
    assert_result(page, 4, "x² + 2x + 1")
    replace(page, "x²-1")
    mode.select_option("Factor")
    assert_result(page, 4, "(x − 1)(x + 1)")
    mode.select_option("Differentiate")
    assert_result(page, 4, "2x")
    expect(math_rows(page).nth(4).get_by_text("→", exact=True)).to_be_visible()

    button(page, "Add math").click()
    field = expression(page)
    field.fill("81")
    field.press("ControlOrMeta+a")
    menu(page, "Square root")
    row = math_rows(page).last
    expect(row.locator(".radicand")).to_have_text("81")
    expect(row.locator("output")).to_have_text("9")

    button(page, "Add math").click()
    field.fill("8")
    field.press("ControlOrMeta+a")
    menu(page, "Logarithm with base")
    field.press_sequentially("2")
    expect(row.locator("sub")).to_have_text("2")
    expect(row.locator("output")).to_have_text("3")
