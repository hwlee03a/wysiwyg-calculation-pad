window.matrixGrid = {
    attach(panel, owner) {
        panel.addEventListener("paste", e => {
            const cell = e.target.closest("input[data-row]");
            const text = e.clipboardData?.getData("text/plain");
            if (!cell || !text || !/[\t\r\n]/.test(text.replace(/[\r\n]+$/, ""))) return;
            e.preventDefault();
            owner.invokeMethodAsync("Paste", Number(cell.dataset.row), Number(cell.dataset.col), text);
        });
    },
    cells(panel) { return Array.from(panel.querySelectorAll("input[data-row]"), cell => cell.value); },
    save(text) {
        const url = URL.createObjectURL(new Blob([text], {type: "text/csv;charset=utf-8"}));
        const link = document.createElement("a");
        link.href = url;
        link.download = "Matrix.csv";
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    }
};
