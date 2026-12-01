"""Open every bundled worksheet through the offline file toolbar."""

import re

from playwright.sync_api import expect

from document_checks import save_document
from editor_checks import expression
from solver_checks import solver_example


FILES = (
    "Pressure.sm", "UnitConversions.wmws", "EquationSolving.wmws", "Calculus.wmws",
    "PiecewiseFunctions.wmws", "MatrixDataPlots.wmws", "Oscillator.wmws",
)


def example_gallery(page):
    menu = page.get_by_role("combobox", name="Examples", exact=True)
    paper = page.locator(".paper")
    answers = paper.locator('.sheet-region[data-kind="Math"] output')
    options = menu.locator("option")
    expect(options.first).to_have_text("Examples")
    assert options.evaluate_all("(items) => items.map(item => item.value)") == ["", *FILES]

    def open_example(name):
        menu.select_option(name)
        expect(page.locator(".worksheet-files [role=status]")).to_have_text(f"Opened {name}.")
        expect(menu).to_have_value("")

    def answer(pattern):
        expect(answers.filter(has_text=re.compile(pattern)).first).to_be_visible(timeout=30000)

    for filename in FILES:
        open_example(filename)
        if filename == "Pressure.sm":
            answer(r"^1 MPa$")
        elif filename == "UnitConversions.wmws":
            answer(r"120 L/min")
            answer(r"1\.5 min")
        elif filename == "EquationSolving.wmws":
            solver_example(page)
        elif filename == "Calculus.wmws":
            answer(r"8 m$")
            answer(r"12 m/s²")
        elif filename == "PiecewiseFunctions.wmws":
            answer(r"60 N$")
            expect(paper.locator(".piecewise-expression").first).to_be_visible()
        elif filename == "MatrixDataPlots.wmws":
            for label in ("XY data plot", "XYZ data plot"):
                plot = paper.get_by_role("img", name=re.compile("^" + label))
                expect(plot).to_have_attribute("data-points", re.compile(r"^[1-9]\d*$"), timeout=30000)
        elif filename == "Oscillator.wmws":
            expect(answers.last).to_have_text(re.compile(r"\d"), timeout=30000)
            displacement = answers.last.inner_text().split("=")[-1].lstrip("≈ ").strip()
            assert abs(float(displacement.split()[0]) - 1) < 0.001, displacement
        expect(paper.locator(".cell-diagnostics")).to_have_count(0)

    # Edit and download a copy, then select the same example again without opening another file.
    open_example("Pressure.sm")
    operand = paper.locator('.sheet-region[data-kind="Math"] [data-op="number"]').get_by_text("20", exact=True)
    operand.click()
    editor = expression(page)
    editor.fill("40")
    editor.press("Enter")
    answer(r"^0\.5 MPa$")
    edited = save_document(page)
    open_example("Pressure.sm")
    answer(r"^1 MPa$")
    expect(operand).to_be_visible()
    restored = save_document(page)
    assert restored["documentId"] != edited["documentId"]
    assert len(restored["regions"]) == len(edited["regions"])
