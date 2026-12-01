"""Exercise sampled and table-driven XY/XYZ plots in the browser worker."""
from playwright.sync_api import expect
from document_checks import reopen_saved
from editor_checks import button


def data_plots(page):
    button(page, "New worksheet").click()
    button(page, "Add data plot").click()
    paper = page.locator(".paper")
    plot = paper.locator('[data-kind="DataPlot"]')
    svg = plot.locator("svg")
    expect(svg).to_have_attribute("data-points", "65", timeout=30000)
    expect(svg).to_have_attribute("aria-label", "XY data plot")
    page.get_by_label("Plot source").select_option("Columns")
    page.get_by_label("Data matrix").fill("matrix(3,4,1,3,2,0,2,5,1,7,4,1,3,10)")
    page.get_by_label("Z column", exact=False).fill("3")
    page.get_by_label("Color column", exact=False).fill("4")
    page.get_by_label("Color scale").select_option("Heat")
    page.get_by_label("Plot style").select_option("Points")
    button(page, "Apply plot settings").click()
    expect(svg).to_have_attribute("data-points", "3")
    expect(svg).to_have_attribute("data-color-scale", "Heat")
    expect(svg.get_by_text("Heat", exact=False)).to_have_count(1)
    marks = svg.locator('path[stroke-linecap="round"]')
    expect(marks).to_have_count(3)
    before = marks.first.get_attribute("d")
    svg.focus()
    svg.press("ArrowRight")
    expect(marks.first).not_to_have_attribute("d", before)
    after = marks.first.get_attribute("d")
    reopen_saved(page, "data-plot.wmws")
    expect(marks.first).to_have_attribute("d", after)
    page.evaluate("window.print = () => {window.plotPrinted=true;}")
    button(page, "Print").click()
    page.wait_for_function("window.plotPrinted === true")
    expect(page.locator(".print-sheet svg[data-points='3']")).to_have_count(1)
    page.evaluate("window.dispatchEvent(new Event('afterprint'))")
