"""Verify the on-paper representation of the three standalone equation solvers."""

import re

from playwright.sync_api import expect

from editor_checks import button, math_rows, replace


def solver_example(page):
    rows = math_rows(page)
    expect(rows.first.locator(".equals")).to_have_text("=")
    expect(rows.first.locator(".solver-line")).to_have_count(0)
    expect(page.locator(".paper .solver-line")).to_have_count(3)

    for index, method in enumerate(("Automatic", "Newton", "Bracketed"), 1):
        line = rows.nth(index).locator(".solver-line")
        equation = line.locator(".solver-equation")
        settings = line.locator(".solver-settings")
        expect(line.locator(".solver-input-label")).to_have_text("Solve equation")
        expect(equation).to_contain_text("side")
        eq_text = equation.inner_text()
        assert eq_text.count("=") == 1, eq_text
        assert ("".join(eq_text.split()).endswith("=0")) == (index != 1), eq_text
        expect(line).to_contain_text(re.compile(r"for\s*side", re.I))
        expect(settings).to_contain_text(method)
        if index == 2:
            expect(settings).to_contain_text(re.compile(r"start\s*[:=]?\s*2", re.I))
        if index == 3:
            expect(settings).to_contain_text(re.compile(r"\[\s*0\s*,\s*6\s*\]"))
        arrow = line.locator(".solver-arrow")
        label = line.locator(".solver-output-label")
        value = line.locator("output")
        expect(arrow).to_have_text("→")
        expect(label).to_have_text("Solution")
        if index == 1:
            expect(value).to_have_text(re.compile(r"\{\s*[−-]3\s*,\s*3\s*\}"))
        else:
            expect(value.get_by_role("button", name="Edit result unit")).to_have_text("3")

        # Measure the rendered boundaries, including the control and result labels.
        left = [item.bounding_box() for item in (equation, settings, line.locator(".solver-input-label"))]
        arrow_box, title_box, result_box = (item.bounding_box() for item in (arrow, label, value))
        assert max(b["x"] + b["width"] for b in left) + 2 <= arrow_box["x"], method
        assert arrow_box["x"] + arrow_box["width"] + 2 <= min(title_box["x"], result_box["x"]), method

    newton = rows.nth(2)
    guess = newton.locator('.solver-settings .math-node[data-path="2"]')
    guess.click()
    paper_input = page.get_by_role("textbox", name="Worksheet expression", exact=True)
    expect(paper_input).to_have_value("2")
    paper_input.fill("-2")
    expect(newton.locator("output")).to_have_text(re.compile(r"[−-]3"))
    newton.get_by_role("button", name="Edit result unit").click()
    expect(newton.get_by_role("textbox", name="Worksheet result unit")).to_be_visible()
    newton.get_by_role("textbox", name="Worksheet result unit").press("Escape")

    button(page, "Add math").click()
    replace(page, "1+newton(x-3,x,2)")
    nested = rows.last
    expect(nested.locator("output")).to_have_text("4")
    expect(nested.locator(".solver-line")).to_have_count(0)
    expect(nested.locator(".equals")).to_have_text("=")
    expect(nested).to_contain_text("newton")
