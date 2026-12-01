// Only intercept keys which perform an editor action. Let the browser own ordinary
// text, selections, clipboard shortcuts and IME composition.
export function connect(input, owner) {
    let composing = false;
    let imeCommit = false;
    input.addEventListener("compositionstart", () => { composing = true; });
    input.addEventListener("compositionend", () => {
        composing = false;
        imeCommit = true;
        setTimeout(() => { imeCommit = false; }, 0);
        owner.invokeMethod("Typed", input.value, input.selectionStart);
    });
    input.addEventListener("input", e => {
        if (!e.isComposing && !composing) owner.invokeMethod("Typed", input.value, input.selectionStart);
    });
    // The renderer may remove the focused input during a document switch.
    // Let that render batch finish before re-entering the WASM runtime.
    input.addEventListener("blur", () => queueMicrotask(() => {
        if (input.isConnected && document.activeElement !== input) owner.invokeMethod("Dismiss");
    }));
    input.addEventListener("keydown", e => {
        if (e.isComposing || composing || imeCommit || e.keyCode === 229 || e.ctrlKey || e.metaKey || e.altKey) return;
        if (![" ", "Tab", "Enter", "ArrowUp", "ArrowDown", "Escape", "ArrowRight"].includes(e.key)) return;
        const handled = owner.invokeMethod("Key", e.key, input.value, input.selectionStart, input.selectionEnd);
        if (handled) {
            e.preventDefault();
            e.stopPropagation();
            if (e.key === "ArrowUp" || e.key === "ArrowDown") {
                const list = input.closest(".math-editor, .unit-editor")?.querySelector(".math-choices");
                const row = list?.querySelector('[aria-selected="true"]');
                if (row && row.offsetTop + row.offsetHeight > list.scrollTop + list.clientHeight)
                    list.scrollTop = row.offsetTop + row.offsetHeight - list.clientHeight;
                else if (row && row.offsetTop < list.scrollTop) list.scrollTop = row.offsetTop;
            }
        }
    });
}
export function range(input) { return [input.selectionStart, input.selectionEnd]; }
export function position(input, text, start, length) {
    input.value = text;
    input.focus({preventScroll:true});
    input.setSelectionRange(start, start + length);
}
export function closeMenu(input) {
    input.closest(".math-editor")?.querySelectorAll("details[open]").forEach(menu => menu.open = false);
}
