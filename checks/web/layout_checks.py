"""Measure the actual paper, resize handle, zoom origin and typeset punctuation."""

from playwright.sync_api import expect

from editor_checks import button, math_rows


def vector_commas(page):
    # The oscillator's ode(...) has three two-row vector arguments alongside scalars.
    # A Range measures the comma glyph itself even if its enclosing flex box stretches.
    metrics = page.locator(".paper .argument-separator").evaluate_all("""commas => commas.flatMap(comma => {
        const fence = comma.closest('.math-fence');
        if (!fence || !fence.querySelector('.matrix-layout')) return [];
        const range = document.createRange();
        range.selectNodeContents(comma);
        const glyph = range.getBoundingClientRect(), box = fence.getBoundingClientRect();
        if (box.height <= 1.6 * glyph.height) return [];
        return [(glyph.top + glyph.height / 2) - (box.top + box.height / 2)];
    })""")
    assert len(metrics) >= 3 and max(map(abs, metrics)) <= 3, metrics


def worksheet_layout(page):
    button(page, "New worksheet").click()
    divider = page.get_by_role("separator", name="Resize sidebar")
    inspector = page.locator(".inspector")
    paper = page.locator(".paper")
    zoom = page.get_by_role("combobox", name="Zoom", exact=True)
    custom = page.get_by_role("spinbutton", name="Custom zoom percent")
    reset = button(page, "Return to default layout")
    expect(divider).to_be_visible()
    expect(divider).to_have_attribute("aria-orientation", "vertical")

    initial = inspector.bounding_box()
    handle = divider.bounding_box()
    x = handle["x"] + handle["width"] / 2
    y = handle["y"] + 40
    page.mouse.move(x, y)
    page.mouse.down()
    page.mouse.move(x - 88, y, steps=5)
    page.mouse.up()
    wider = inspector.bounding_box()["width"]
    assert abs(wider - initial["width"] - 88) <= 3, (initial, wider)
    divider.focus()
    divider.press("ArrowRight")
    narrower = inspector.bounding_box()["width"]
    assert narrower < wider, (wider, narrower)
    divider.press("ArrowLeft")
    assert abs(inspector.bounding_box()["width"] - wider) <= 1

    base_width = paper.bounding_box()["width"]
    zoom.select_option("custom")
    for percent, key in ((25, "Enter"), (400, "Tab"), (137.5, "Enter")):
        custom.fill(str(percent))
        custom.press(key)
        expect(paper).to_have_css("zoom", str(percent / 100).removesuffix(".0"))
        width = paper.bounding_box()["width"]
        assert abs(width - base_width * percent / 100) <= 1, (percent, width, base_width)
        assert abs(inspector.bounding_box()["width"] - wider) <= 1

    # Mouse coordinates are in screen pixels. The worksheet stores its logical DIP coordinates.
    box = paper.bounding_box()
    page.mouse.click(box["x"] + 110, box["y"] + 88)
    expect(page.get_by_role("textbox", name="Worksheet expression", exact=True)).to_be_focused()
    page.keyboard.type("6+3")
    row = math_rows(page).first
    expect(row.locator("output")).to_have_text("9")
    position = row.evaluate("e => [parseFloat(e.style.left), parseFloat(e.style.top)]")
    assert abs(position[0] - 80) < 2 and abs(position[1] - 64) < 2, position

    reset.click()
    expect(zoom).to_have_value("100")
    expect(custom).to_have_count(0)
    assert abs(paper.bounding_box()["width"] - base_width) <= 1
    assert abs(inspector.bounding_box()["width"] - initial["width"]) <= 1
    expect(row.locator("output")).to_have_text("9")

    # A CSS-zoomed host changes the coordinate scale for the divider independently of the paper.
    page.evaluate("document.documentElement.style.zoom = '1.25'")
    try:
        handle = divider.bounding_box()
        old_width = inspector.bounding_box()["width"]
        x, y = handle["x"] + handle["width"] / 2, handle["y"] + 24
        page.mouse.move(x, y)
        page.mouse.down()
        page.mouse.move(x - 60, y, steps=4)
        page.mouse.up()
        assert abs(inspector.bounding_box()["width"] - old_width - 60) <= 3
    finally:
        page.evaluate("document.documentElement.style.removeProperty('zoom')")
        reset.click()

    size = page.viewport_size
    try:
        page.set_viewport_size({"width": 600, "height": 800})
        expect(divider).to_be_hidden()
        expect(zoom).to_be_visible()
        expect(reset).to_be_visible()
        workbench = page.locator(".workbench").bounding_box()
        assert inspector.bounding_box()["y"] >= workbench["y"] + workbench["height"] - 1
    finally:
        page.set_viewport_size(size)
