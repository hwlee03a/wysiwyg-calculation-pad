window.worksheetPage = (() => {
    let events;
    let printArea;
    let host;
    const cleanPrint = () => { printArea?.remove(); printArea = null; };
    function attach(paper, owner) {
        events?.abort();
        host = owner;
        events = new AbortController();
        const options = { signal: events.signal };
        window.addEventListener('beforeprint', () => {
            if (!printArea) prepare(paper, Number(paper.dataset.width), Number(paper.dataset.height), Number(paper.dataset.margin));
        }, options);
        const zoom = () => paper.getBoundingClientRect().width / paper.offsetWidth || 1;
        let drag;
        paper.addEventListener('pointerdown', event => {
            const handle = event.target.closest('.move-handle');
            if (!handle || event.button !== 0) return;
            event.preventDefault();
            const card = handle.closest('.sheet-region');
            handle.setPointerCapture(event.pointerId);
            drag = { card, startX: event.clientX, startY: event.clientY,
                x: card.offsetLeft, y: card.offsetTop, id: event.pointerId };
        }, options);
        paper.addEventListener('pointermove', event => {
            if (drag?.id !== event.pointerId) return;
            const dx = (event.clientX - drag.startX) / zoom(), dy = (event.clientY - drag.startY) / zoom();
            drag.card.style.transform = 'translate(' + dx + 'px,' + dy + 'px)';
        }, options);
        function finish(event) {
            if (drag?.id !== event.pointerId) return;
            drag.card.style.transform = '';
            if (event.type === 'pointerup') owner.invokeMethodAsync('MoveRegion', drag.card.dataset.region,
                drag.x + (event.clientX - drag.startX) / zoom(), drag.y + (event.clientY - drag.startY) / zoom());
            drag = null;
        }
        paper.addEventListener('pointerup', finish, options);
        paper.addEventListener('pointercancel', finish, options);
        paper.addEventListener('dblclick', event => {
            if (event.target !== paper) return;
            const box = paper.getBoundingClientRect();
            owner.invokeMethodAsync('InsertAt', (event.clientX - box.left) / zoom(), (event.clientY - box.top) / zoom());
        }, options);
        const editable = target => target.closest('input,textarea,select,[contenteditable=true]');
        window.addEventListener('copy', event => {
            if (editable(event.target) || !event.clipboardData || !window.getSelection()?.isCollapsed) return;
            const data = owner.invokeMethod('CopyDocumentFragment');
            if (!data.length) return;
            event.clipboardData.setData('application/x-calculation-pad', data[0]);
            event.clipboardData.setData('text/plain', data[1]);
            event.preventDefault();
        }, options);
        window.addEventListener('paste', event => {
            if (editable(event.target) || !event.clipboardData) return;
            const json = event.clipboardData.getData('application/x-calculation-pad');
            const plain = event.clipboardData.getData('text/plain');
            if (!json && !plain) return;
            event.preventDefault();
            owner.invokeMethodAsync('PasteDocumentFragment', json, plain);
        }, options);
        window.addEventListener('keydown', event => {
            const mod = event.ctrlKey || event.metaKey;
            const editing = event.target.closest('input,textarea,select,[contenteditable=true]');
            let command;
            if (mod && event.key.toLowerCase() === 'p') command = 'print';
            else if (!editing && mod) command = ({ z: event.shiftKey ? 'redo' : 'undo', y: 'redo' })[event.key.toLowerCase()];
            else if (!editing && event.key === 'Delete') command = 'delete';
            if (command) { event.preventDefault(); owner.invokeMethodAsync('Shortcut', command); }
        }, options);
    }

    function prepare(paper, widthMm, heightMm, marginMm) {
        cleanPrint();
        printArea = document.createElement('div');
        printArea.className = 'printed-pages';
        const style = document.createElement('style');
        style.textContent = '@page { size: ' + widthMm + 'mm ' + heightMm + 'mm; margin: 0 }';
        printArea.append(style);
        const cards = Array.from(paper.querySelectorAll(':scope > .sheet-region'));
        const placements = host.invokeMethod('LayoutPrint', cards.map(c => c.dataset.region),
            cards.map(c => [c.offsetWidth, c.offsetHeight]));
        function page() {
            const el = document.createElement('div');
            el.className = 'print-sheet';
            el.style.width = widthMm + 'mm'; el.style.height = heightMm + 'mm';
            printArea.append(el);
            return el;
        }
        const pages = [page()];
        cards.forEach((card, index) => {
            const [number, left, top, fit] = placements[index];
            while (pages.length <= number) pages.push(page());
            const clone = card.cloneNode(true);
            clone.querySelectorAll('.move-handle').forEach(node => node.remove());
            const canvases = card.querySelectorAll('canvas');
            clone.querySelectorAll('canvas').forEach((c,i) => {
                const img = new Image();
                img.src = canvases[i].toDataURL();
                img.style.cssText = 'display:block;width:' + canvases[i].clientWidth + 'px;height:' + canvases[i].clientHeight + 'px';
                c.replaceWith(img);
            });
            Object.assign(clone.style, { left: left + 'px', top: top + 'px',
                transformOrigin: 'top left', width: card.offsetWidth + 'px', transform: 'scale(' + fit + ')' });
            pages[number].append(clone);
        });
        document.body.append(printArea);
    }
    window.addEventListener('afterprint', cleanPrint);
    return { attach, detach() { events?.abort(); cleanPrint(); },
        async print(paper, width, height, margin) {
            prepare(paper, width, height, margin);
            await Promise.allSettled(Array.from(printArea.querySelectorAll('img')).map(img => img.decode()));
            window.print();
        } };
})();
