"""Construct and edit advanced expressions through the worksheet workbench."""

import re

from playwright.sync_api import expect

from document_checks import reopen_saved
from editor_checks import button, enter, math_rows, replace


def workbench(page):
    button(page, "New worksheet").click()

    def insert(label):
        page.get_by_text("Insert", exact=True).click()
        button(page, label).click()

    def setup(label):
        button(page, "Add math").click()
        insert(label)
        return page.locator("form.advanced-tools")

    def commit(form):
        form.get_by_role("button", name="Insert expression", exact=True).click()
        expect(form).to_have_count(0)
        return math_rows(page).last

    button(page, "Add math").click()
    insert("Integral")
    row = math_rows(page).first
    integral = row.locator(".integral-expression")
    expect(integral).to_contain_text("∫")
    for index, value in ((2, "0"), (3, "2"), (1, "u"), (0, "u")):
        slot = integral.locator(f'.math-node[data-path="{index}"]')
        slot.click()
        page.get_by_role("textbox", name="Worksheet expression", exact=True).fill(value)
    expect(row.locator("output")).to_have_text("2")
    expect(integral).to_contain_text("d(")

    form = setup("Integral settings")
    form.get_by_label("Method").select_option("primitive")
    form.get_by_label("Integrand").fill("1/sqrt(1+x**2)")
    primitive = commit(form).locator("output")
    expect(primitive).to_contain_text("+ C")
    expect(primitive.locator(".math-node").first).to_be_visible()

    for integrand, upper, expected in (
        ("1/(x**2-1)", "0.5", "≈ -0.549306"),
        ("x**3*ln(1+x)", "1", "≈ 0.145833"),
    ):
        form = setup("Integral settings")
        form.get_by_label("Method").select_option("exactint")
        form.get_by_label("Integrand").fill(integrand)
        form.get_by_label("Lower limit").fill("0")
        form.get_by_label("Upper limit").fill(upper)
        expect(commit(form).locator("output")).to_have_text(expected)

    form = setup("Piecewise")
    form.get_by_label("Function definition (optional)").fill("clip(x)")
    form.get_by_label("Condition 1").fill("x < 0")
    form.get_by_label("Value 1").fill("-x")
    form.get_by_role("button", name="Add case").click()
    form.get_by_label("Condition 2").fill("0 <= x < 5")
    form.get_by_label("Value 2").fill("x")
    form.get_by_label("Otherwise").fill("5")
    piece = commit(form)
    expect(piece.locator(".piecewise-expression")).to_contain_text("otherwise")
    button(page, "Add math").click()
    replace(page, "clip(-3) + clip(4) + clip(7)")
    expect(math_rows(page).last.locator("output")).to_have_text("12")

    form = setup("Equation solver")
    form.get_by_label("Method").select_option("newton")
    form.get_by_label("Residual or equation").fill("x*x+1")
    form.get_by_label("Initial guess").fill("0")
    failure = commit(form)
    expect(failure.locator(".solver-input-label")).to_have_text("Solve equation")
    expect(failure.locator(".solver-arrow, .solver-output-label, output")).to_have_count(0)
    expect(failure.locator(".cell-diagnostics")).to_be_visible()
    expect(page.locator(".solver-hint")).to_contain_text("initial guess")
    insert("Equation solver")
    form = page.locator("form.advanced-tools")
    expect(form.get_by_label("Method")).to_have_value("newton")
    form.get_by_label("Method").select_option("bracket")
    form.get_by_label("Residual or equation").fill("x-3")
    form.get_by_label("Lower bound").fill("1")
    form.get_by_label("Upper bound").fill("5")
    solved = commit(form)
    expect(solved.locator(".solver-arrow")).to_have_text("→")
    expect(solved.locator(".solver-output-label")).to_have_text("Solution")
    expect(solved.locator("output")).to_contain_text("3")
    expect(solved.locator(".cell-diagnostics")).to_have_count(0)

    form = setup("Numeric derivative")
    form.get_by_label("Expression to differentiate").fill("x*x")
    form.get_by_label("Evaluation point").fill("3")
    expect(commit(form).locator("output")).to_have_text(re.compile(r"6"))

    for tool in ("Equation system", "Constrained minimization", "ODE"):
        form = setup(tool)
        if tool == "Constrained minimization":
            form.get_by_label("Upper bounds").fill("1.5")
        if tool == "ODE":
            form.get_by_label("Derivatives").fill("1")
            form.get_by_label("Steps").fill("2")
        row = commit(form)
        expect(row.locator("output")).to_be_visible()
        expect(row.locator(".cell-diagnostics")).to_have_count(0)

    button(page, "Add math").click()
    replace(page, "v := 2")
    button(page, "Add math").click()
    replace(page, "v/3")
    page.get_by_text("Result presentation", exact=True).click()
    page.get_by_label("Result format").select_option("Fixed")
    digits = page.get_by_label("Digits")
    digits.fill("3")
    digits.press("Tab")
    page.get_by_label("Show substitution").check()
    expect(math_rows(page).last.locator("output")).to_have_text(re.compile(r"2 / 3 = .*0\.667"))
    reopen_saved(page, "advanced-worksheet.wmws")
    expect(math_rows(page).first.locator("output")).to_have_text("2")
    expect(math_rows(page).last.locator("output")).to_have_text(re.compile(r"2 / 3 = .*0\.667"))


def fractional_unit_powers(page):
    button(page, "New worksheet").click()

    def calculate(source):
        button(page, "Add math").click()
        replace(page, source)
        return math_rows(page).last.locator("output")

    expect(calculate("(4 m²)**(3/2)")).to_have_text("8 m³")
    length_power = calculate("(4 m)**(3/2)")
    expect(length_power).to_have_text("8 m^(3/2)")
    enter(page.get_by_role("textbox", name="Result unit", exact=True), "cm^(3/2)")
    expect(length_power).to_have_text("8000 cm^(3/2)")

    calculate("dn := 1 m")
    calculate("ell := 1 m")
    kernel = "1/(u**2+v**2+ell**2)**(3/2)"
    result = calculate(f"dn/(4*π)*quad(quad({kernel},v,0 m,1 m),u,0 m,1 m)")
    expect(result).to_have_text("≈ 0.0416667", timeout=20_000)
