"""Edit and transfer spreadsheet ranges through the worksheet and inspector."""

from pathlib import Path

from playwright.sync_api import expect

from editor_checks import button, expression


def matrix_checks(page):
    button(page, "New worksheet").click()
    paper = page.locator(".paper")
    paper.click(position={"x": 70, "y": 60})
    blank = page.get_by_role("textbox", name="Worksheet expression", exact=True)
    expect(blank).to_be_focused()
    def paste(locator, value):
        locator.evaluate("""(el, text) => {
            const data = new DataTransfer(); data.setData('text/plain', text);
            el.dispatchEvent(new ClipboardEvent('paste',{clipboardData:data, bubbles:true, cancelable:true}));
        }""",value)

    paste(blank, "1\t2\t3\r\n4\t5\t6\r\n")
    grid = page.get_by_role("region", name="Matrix editor")
    cells = grid.locator("td input")
    expect(cells).to_have_count(6)
    expect(paper.locator(".matrix-display-cell")).to_have_count(6)
    box0 = paper.locator(".matrix-display-cell").nth(0).bounding_box()
    box3 = paper.locator(".matrix-display-cell").nth(3).bounding_box()
    assert abs(box0["x"] - box3["x"]) < 1 and box3["y"] >= box0["y"] + box0["height"] - 1
    def values():
        return cells.evaluate_all("els => els.map(el => el.value)")
    assert values() == ["1","2","3","4","5","6"]
    grid.get_by_label("Rows", exact=True).fill("3")
    grid.get_by_label("Columns", exact=True).fill("2")
    grid.get_by_role("button",name="Resize matrix").click()
    assert values() == ["1","2","4","5","0","0"]
    button(page,"Undo").click()
    assert values() == ["1","2","3","4","5","6"]
    grid.get_by_label("Rows", exact=True).fill("13")
    grid.get_by_label("Columns", exact=True).fill("9")
    grid.get_by_role("button", name="Resize matrix").click()
    expect(cells).to_have_count(117)
    expect(paper.locator(".matrix-display-cell")).to_have_count(96)
    expect(paper.locator(".matrix-dimensions")).to_contain_text("13 × 9")
    button(page, "Undo").click()
    expect(cells).to_have_count(6)
    paste(cells.nth(4), "-2.5\t7\n8\t9")
    expect(cells).to_have_count(9)
    assert values() == ["1","2","3","4","-2.5","7","0","8","9"]
    paste(cells.first,"1\t#VALUE!")
    expect(grid.get_by_role("status")).to_contain_text("column 2")
    assert values()[0] == "1"
    grid.get_by_label("Excel numbers").select_option("comma")
    paste(cells.first, "1,5\t2,25")
    expect(cells.first).to_have_value("1.5")
    grid.get_by_label("Import CSV").set_input_files({"name":"data.csv","mimeType":"text/csv","buffer":b'1,"log(8,2)"\r\n3,4'})
    expect(cells).to_have_count(4)
    with page.expect_download() as event:
        grid.get_by_role("button",name="Export CSV").click()
    assert '"log(8, 2)"' in Path(event.value.path()).read_text()
    expression(page).fill("A := matrix(2,3,1,2,3,4,5,6)")
    page.get_by_role("button",name="Add math").click()
    expression(page).fill("A * vec(1,0,1)")
    output = page.locator('.sheet-region output').last
    expect(output).to_contain_text("10")
    expect(output).to_contain_text("4")
    with page.expect_download() as event:
        page.get_by_role("button", name="Export values (SI CSV)").click()
    assert Path(event.value.path()).read_text().splitlines() == ["4", "10"]
    for formula in ("fill(q) := 12 L/q", "flows := range(1 L/min, 10 L/min, 1 L/min)",
                    "times := map(fill, flows)", "at(times,10,1)"):
        page.get_by_role("button",name="Add math").click()
        expression(page).fill(formula)
    expect(page.locator(".sheet-region output").last).to_have_text("72 s")
