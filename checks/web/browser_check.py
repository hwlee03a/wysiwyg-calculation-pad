"""Exercise the published WASM app at the same depth as the GitHub Pages site."""

import argparse
import re
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Thread
from urllib.parse import urlsplit

from playwright.sync_api import expect, sync_playwright

from example_checks import example_gallery
from layout_checks import worksheet_layout
from plot_example_checks import plot_worker_recovery
from advanced_math_checks import fractional_unit_powers, workbench
from matrix_checks import matrix_checks
from data_plot_checks import data_plots
from area_checks import nested_areas
from smath_checks import grouped_import, warning_layout, worker_unit_warning
from canvas_checks import calendar_time_units, cursor_arrows, group_selection, paper_result_units, type_on_paper
from document_checks import check_annotation, import_pressure, rejected_files, reopen_saved, roundtrip, save_document
from editor_checks import button, calculators, check_reopened_math, function_and_modes, names, scripts_and_bits, variants


PROJECT_PATH = "/wysiwyg-calculation-pad/"


class ProjectSite(SimpleHTTPRequestHandler):
    def do_GET(self):
        if not self.path.startswith(PROJECT_PATH):
            self.send_error(404)
            return
        self.path = "/" + self.path[len(PROJECT_PATH):]
        super().do_GET()

    def log_message(self, fmt, *args):
        pass


def check(site_url, chromium):
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(executable_path=chromium)
        # Inject startup delays and bridge failures on the local build. Exercise the
        # public Pages origin with Chrome's normal caching, redirects and asset requests.
        if urlsplit(site_url).hostname == "127.0.0.1":
            plot_worker_recovery(browser, site_url)
        context = browser.new_context(service_workers="block")
        page = context.new_page()
        requests = []
        sockets = []
        errors = []
        context.on("request", lambda request: requests.append((request.method, request.url)))
        page.on("websocket", lambda socket: sockets.append(socket.url))
        page.on("pageerror", lambda error: errors.append(str(error)))
        page.on("console", lambda msg: errors.append(msg.text) if msg.type == "error" and
                "Unhandled exception rendering component" in msg.text else None)

        failed_resources = []
        page.on("requestfailed", lambda req: failed_resources.append((req.url, req.failure)))
        page.on("response", lambda res: failed_resources.append((res.url, res.status)) if res.status >= 400 else None)
        response = page.goto(site_url)
        result = page.locator('.sheet-region[data-kind="Math"] output').first
        try:
            expect(result).to_have_text("1 MPa", timeout=60_000)
        except AssertionError:
            print("Worksheet startup:", page.url, response.status if response else None,
                  page.locator("body").inner_text()[:500], failed_resources[:8], errors[:4], flush=True)
            raise
        page.wait_for_function("window.worksheetWorker?.ready === true", timeout=60_000)
        page.wait_for_load_state("networkidle")
        for method, url in requests:
            if urlsplit(url).scheme in {"http", "https"}:
                assert method == "GET" and url.startswith(site_url), (method, url)

        requests.clear()
        context.set_offline(True)
        calculators(page)
        scripts_and_bits(page)
        variants(page)
        reopen_saved(page, "notations.wmws")
        check_reopened_math(page)
        names(page)
        reopen_saved(page, "names.wmws")
        math = page.locator('.sheet-region[data-kind="Math"]')
        expect(math.nth(1).locator("output")).to_have_text("4 m²")
        expect(math.nth(2).locator("output")).to_have_text("8 m³")
        expect(math.last.locator('[data-script="upper"]')).to_have_text("ref")
        function_and_modes(page)
        example_gallery(page)
        worksheet_layout(page)
        workbench(page)
        fractional_unit_powers(page)
        matrix_checks(page)
        type_on_paper(page)
        cursor_arrows(page)
        paper_result_units(page)
        calendar_time_units(page)
        group_selection(page)
        import_pressure(page)
        check_annotation(page)
        data_plots(page)
        nested_areas(page)
        warning_layout(page)
        grouped_import(page)
        worker_unit_warning(page)
        saved = roundtrip(page)

        rejected_files(page, saved)

        canvas = page.locator('canvas[aria-label^="3D surface"]').first
        expect(canvas).to_have_attribute("data-surface-ready", "true")
        expect(canvas).to_have_attribute("data-triangles", "8192")
        assert page.evaluate("window.worksheetWorker.completed > 0")
        canvas.scroll_into_view_if_needed()
        rect = canvas.bounding_box()
        x, y = rect["x"] + rect["width"] / 2, rect["y"] + rect["height"] / 2
        page.mouse.move(x, y)
        page.mouse.down()
        page.mouse.move(x + 40, y + 20, steps=4)
        page.mouse.up()
        changed = save_document(page)
        original = next(r for r in saved["regions"] if r["kind"] == "Surface")
        moved = next(r for r in changed["regions"] if r["id"] == original["id"])
        assert original["camera"]["yaw"] != moved["camera"]["yaw"]
        page.evaluate("window.print = () => { window.testPrinted = true; }")
        button(page, "Print").click()
        page.wait_for_function("window.testPrinted === true")
        page.emulate_media(media="print")
        sheets = page.locator(".print-sheet")
        expect(sheets).to_have_count(2)
        expect(sheets.first.locator('[data-kind="Surface"] img')).to_be_visible()
        expect(sheets.last).to_contain_text("현장 메모")
        pdf = page.pdf(prefer_css_page_size=True, print_background=True)
        assert pdf.startswith(b"%PDF-") and len(re.findall(rb"/Type\s*/Page\b", pdf)) == 2
        assert not [(m, u) for m, u in requests if urlsplit(u).scheme in ("http", "https")], requests
        assert not sockets, sockets
        assert not errors, errors
        browser.close()


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("target", help="Published wwwroot directory or live HTTPS site URL")
    parser.add_argument("--chromium", help="Path to an installed Chromium executable")
    args = parser.parse_args()
    if args.target.startswith("https://"):
        check(args.target.rstrip("/") + "/", args.chromium)
        print("PASS  Live Pages site, offline worksheet editing, file compatibility, surface and print")
        raise SystemExit(0)
    wwwroot = Path(args.target)
    if not (wwwroot / "index.html").is_file():
        parser.error("Pass the published wwwroot directory")
    handler = partial(ProjectSite, directory=str(wwwroot))
    with ThreadingHTTPServer(("127.0.0.1", 0), handler) as server:
        worker = Thread(target=server.serve_forever, daemon=True)
        worker.start()
        try:
            check(f"http://127.0.0.1:{server.server_port}{PROJECT_PATH}", args.chromium)
        finally:
            server.shutdown()
            worker.join()
    print("PASS  Published app at project path, offline worksheet editing, file compatibility, surface and print")
