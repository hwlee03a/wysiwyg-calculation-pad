"""Exercise the published WASM app at the same depth as the GitHub Pages site."""

import argparse
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Thread
from urllib.parse import urlsplit

from playwright.sync_api import expect, sync_playwright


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
        context = browser.new_context(service_workers="block")
        page = context.new_page()
        requests = []
        sockets = []
        errors = []
        context.on("request", lambda request: requests.append((request.method, request.url)))
        page.on("websocket", lambda socket: sockets.append(socket.url))
        page.on("pageerror", lambda error: errors.append(str(error)))

        page.goto(site_url)
        result = page.locator("output")
        expect(result).to_have_text("1 MPa", timeout=60_000)
        page.wait_for_load_state("networkidle")
        for method, url in requests:
            if urlsplit(url).scheme in {"http", "https"}:
                assert method == "GET" and url.startswith(site_url), (method, url)

        requests.clear()
        context.set_offline(True)
        expression = page.get_by_label("Expression")
        button = page.get_by_role("button", name="Calculate")
        expression.fill("2 kN / (40 cm²)")
        button.click()
        expect(result).to_have_text("0.5 MPa")
        expression.fill("1 m + 2 s")
        button.click()
        expect(result).to_contain_text("Incompatible dimensions")
        expression.fill("(")
        button.click()
        expect(result).to_contain_text("Expected")
        expression.fill("32 °F")
        page.get_by_label("Result unit").fill("°C")
        expression.press("Enter")
        expect(result).to_have_text("0 °C")
        assert not requests, requests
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
        print("PASS  Live Pages site, offline calculations, errors and recovery")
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
    print("PASS  Published app at project path, offline calculations, errors and recovery")
