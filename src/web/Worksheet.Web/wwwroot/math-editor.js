// Only intercept keys which perform an editor action. Let the browser own ordinary
// text, selections, clipboard shortcuts and IME composition.
export function connect(input, owner, advance) {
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
        if (!e.shiftKey && advance && input.value === "" && input.closest(".paper-insertion") &&
            ["ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown"].includes(e.key) &&
            owner.invokeMethod("MovePaper", e.key)) {
            e.preventDefault();
            e.stopPropagation();
            return;
        }
        if (![" ", "Tab", "Enter", "ArrowUp", "ArrowDown", "Escape", "ArrowRight"].includes(e.key)) return;
        let handled = owner.invokeMethod("Key", e.key, input.value, input.selectionStart, input.selectionEnd);
        if (!handled && advance && e.key === "Enter") {
            advance();
            handled = true;
        }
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
export function range(input) { input = editingInput(input); return [input.selectionStart, input.selectionEnd]; }
export function position(input, text, start, length) {
    const session = paperSessions.get(input);
    input = editingInput(input);
    input.value = text;
    input.focus({preventScroll:true});
    input.setSelectionRange(start, start + length);
    if (session && input === session.input) layoutPaper(session);
}
export function closeMenu(input) {
    input.closest(".math-editor")?.querySelectorAll("details[open]").forEach(menu => menu.open = false);
}

// The paper and sidebar are two input surfaces for a single structural editor.
// The native input receives composition, selection and clipboard events. A
// measured I-beam follows the rendered math, including fraction/script slots.
const paperSessions = new WeakMap();

export function syncPaper(sidebar, regionId, owner, draft, path, script, invalid, focus) {
    const wrapper = document.querySelector('.paper-editor[data-owner="' + regionId + '"]');
    if (!wrapper) return;
    const input = wrapper.querySelector("input");
    let session = paperSessions.get(sidebar);
    if (session?.input !== input) {
        if (!session) sidebar.addEventListener("focus", () => { paperSessions.get(sidebar).onPaper = false; });
        session = { input, wrapper, onPaper: false };
        paperSessions.set(sidebar, session);
        connect(input, owner, () => owner.invokeMethod("NextPaper", nextPaperY(wrapper.parentElement)));
        input.addEventListener("focus", () => { session.onPaper = true; });
        input.addEventListener("selectionchange", () => layoutPaper(session));
    }
    session.target = wrapper.parentElement.querySelector('.math-node[data-path="' + path + '"]');
    if (script) session.target = session.target?.querySelector('[data-script="' + script + '"]');
    session.invalid = invalid;
    session.sidebar = sidebar;
    if (input.value !== draft) input.value = draft;
    if (focus) session.onPaper = true;
    layoutPaper(session);
    if (focus) wrapper.scrollIntoView({ block: "nearest", inline: "nearest" });
}
function layoutPaper(session) {
    const { wrapper, input, target } = session;
    if (!target?.isConnected || !wrapper.isConnected) return;
    const card = wrapper.parentElement;
    const anchor = target.getBoundingClientRect();
    const box = card.getBoundingClientRect();
    const scale = parseFloat(getComputedStyle(card.closest(".paper")).zoom) || 1;
    const empty = wrapper.classList.contains("paper-insertion");
    const raw = session.invalid || (input.selectionStart !== input.selectionEnd && document.activeElement === input) ||
        (input.selectionEnd !== input.value.length && document.activeElement === input);
    wrapper.classList.toggle("paper-raw", !empty && raw);
    wrapper.style.setProperty("--draft-length", String(input.value.length + 1));
    const left = empty ? 0 : (anchor.left - box.left) / scale - card.clientLeft;
    const top = empty ? 0 : (anchor.top - box.top) / scale - card.clientTop;
    wrapper.style.left = left + "px";
    wrapper.style.top = top + "px";
    wrapper.style.height = Math.max(16, anchor.height / scale) + "px";
    wrapper.style.minWidth = Math.max(3, anchor.width / scale) + "px";
    let caret = empty || input.value.length === 0 ? 0 : anchor.width / scale;
    if (raw && !empty) {
        const canvas = session.measure ??= document.createElement("canvas").getContext("2d");
        canvas.font = getComputedStyle(input).font;
        caret = canvas.measureText(input.value.slice(0, input.selectionEnd)).width - input.scrollLeft;
    }
    wrapper.style.setProperty("--caret-x", Math.max(0, caret) + "px");
    const list = session.sidebar.closest(".math-editor").querySelector(".math-choices");
    if (list && document.activeElement === input) {
        list.style.position = "fixed";
        list.style.left = Math.min(anchor.left, window.innerWidth - 220) + "px";
        list.style.top = Math.min(anchor.bottom + 4, window.innerHeight - 100) + "px";
        list.style.zIndex = 20;
    }
}
function editingInput(sidebar) {
    const session = paperSessions.get(sidebar);
    return session?.onPaper && session.input.isConnected ? session.input : sidebar;
}

function nextPaperY(current) {
    const paper = current.closest(".paper");
    const scale = parseFloat(getComputedStyle(paper).zoom) || 1;
    const origin = paper.getBoundingClientRect();
    const x = parseFloat(current.style.left);
    let next = parseFloat(current.style.top) + Math.max(32, Math.ceil(current.offsetHeight / 4) * 4 + 8);
    const bounds = Array.from(paper.querySelectorAll(".sheet-region[data-region]"), row => row.getBoundingClientRect());
    bounds.sort((a,b) => a.top - b.top);
    for (const box of bounds) {
        const left = (box.left - origin.left) / scale, right = (box.right - origin.left) / scale;
        const top = (box.top - origin.top) / scale, bottom = (box.bottom - origin.top) / scale;
        if (x + 24 > left && x < right && next + 24 > top && next < bottom)
            next = Math.ceil((bottom + 8) / 4) * 4;
    }
    return next;
}
