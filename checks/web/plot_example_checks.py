"""Exercise the plot examples through worker startup, offline use, and bridge failure."""

import re

from playwright.sync_api import expect


EXAMPLE_PLOTS = {
    "PiecewiseFunctions.wmws": [("XY", 61)],
    "MatrixDataPlots.wmws": [("XY", 4), ("XYZ", 4)],
    "Oscillator.wmws": [("XY", 25)],
}


def plotted_example(page, name):
    plots = page.locator('.paper .sheet-region[data-kind="DataPlot"] svg')
    expected = EXAMPLE_PLOTS[name]
    expect(plots).to_have_count(len(expected), timeout=30000)
    for index, (dimension, points) in enumerate(expected):
        plot = plots.nth(index)
        expect(plot).to_have_attribute("aria-label", re.compile("^" + dimension + " data plot"))
        expect(plot).to_have_attribute("data-points", str(points))
        # Count the actual SVG data segments; axes, ticks and color keys have different widths.
        paths = plot.locator('path[stroke-width="1.5"]').evaluate_all("(els) => els.map(e => e.getAttribute('d'))")
        assert sum(path.count("L") for path in paths) == points - 1, (name, paths)
        assert all("NaN" not in path and "Infinity" not in path for path in paths), name
    expect(page.locator(".inspector .status")).to_be_empty()
    expect(page.locator(".paper .cell-diagnostics")).to_have_count(0)


def plot_worker_recovery(browser, site_url):
    # Hold the independent calculation worker's boot script while the app itself starts.
    context = browser.new_context(service_workers="block")
    page = context.new_page()
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.on("console", lambda msg: errors.append(msg.text) if msg.type == "error" and
            "Simulated plot bridge failure" not in msg.text else None)
    held = []
    page.route(re.compile(r"/[^/?]*worker[^/?]*engine[^/?]*\.js(?:\?.*)?$", re.I), lambda route: held.append(route))
    try:
        page.goto(site_url)
        expect(page.locator("output").first).to_have_text("1 MPa", timeout=60000)
        menu = page.get_by_label("Examples", exact=True)
        assert not page.evaluate("window.worksheetWorker.ready")
        # Wrap the real browser bridge before Blazor looks it up for its first expensive calculation.
        page.evaluate("""() => {
            const calculate = window.worksheetWorker.calculate;
            window.worksheetWorker.calculate = (...args) => {
                if (window.testRejectPlotBridge) {
                    window.testRejectPlotBridge = false;
                    window.testPlotBridgeRejected = true;
                    return Promise.reject("Simulated plot bridge failure");
                }
                return calculate(...args);
            };
        }""")
        menu.select_option("MatrixDataPlots.wmws")
        # Playwright dispatches the route callback while processing browser events.
        page.wait_for_function("document.querySelector('.paper [data-kind=DataPlot]') !== null")
        assert len(held) == 1 and not page.evaluate("window.worksheetWorker.ready")
        expected_engine = page.evaluate("""() => {
            const map = JSON.parse(document.querySelector('script[type=importmap]').textContent);
            const engine = map.imports["./workerEngine.js"];
            if (!engine || engine === "./workerEngine.js" || !map.integrity[engine]?.startsWith("sha256-"))
                throw Error("The worker URL must identify the exact published script.");
            return new URL(engine, document.baseURI).href;
        }""")
        assert held[0].request.url == expected_engine
        held[0].continue_()
        plotted_example(page, "MatrixDataPlots.wmws")
        page.wait_for_function("window.worksheetWorker.ready && window.worksheetWorker.completed > 0")

        page.wait_for_load_state("networkidle")
        context.set_offline(True)
        page.evaluate("window.testRejectPlotBridge = true")
        menu.select_option("PiecewiseFunctions.wmws")
        plotted_example(page, "PiecewiseFunctions.wmws")
        assert page.evaluate("window.testPlotBridgeRejected === true")
        completed = page.evaluate("window.worksheetWorker.completed")
        menu.select_option("Oscillator.wmws")
        plotted_example(page, "Oscillator.wmws")
        assert page.evaluate("window.worksheetWorker.completed") > completed
        assert not errors, errors
    finally:
        context.close()
