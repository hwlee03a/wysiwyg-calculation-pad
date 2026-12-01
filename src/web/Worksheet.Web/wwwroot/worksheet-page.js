window.worksheetPage = (() => {
    let events;
    let printArea;
    let host;
    const cleanPrint = () => { printArea?.remove(); printArea = null; };
    function attachSidebar(workspace, options) {
        const divider = workspace.querySelector('.sidebar-divider');
        const inspector = workspace.querySelector('.inspector');
        const min = Number(divider.getAttribute('aria-valuemin'));
        const max = () => Math.max(min, workspace.clientWidth - 300);
        function setWidth(width) {
            workspace.style.setProperty('--sidebar-width', Math.round(Math.max(min, Math.min(max(), width))) + 'px');
        }
        const observer = new ResizeObserver(() => {
            divider.setAttribute('aria-valuemax', max());
            divider.setAttribute('aria-valuenow', inspector.offsetWidth);
        });
        observer.observe(workspace);
        observer.observe(inspector);
        options.signal.addEventListener('abort', () => observer.disconnect(), { once:true });

        let startX, startWidth;
        divider.addEventListener('pointerdown', e => {
            if (e.button !== 0 || !e.isPrimary) return;
            e.preventDefault();
            divider.focus({preventScroll:true});
            divider.setPointerCapture(e.pointerId);
            workspace.classList.add('resizing-sidebar');
            startX = e.clientX;
            startWidth = inspector.offsetWidth;
        }, options);
        divider.addEventListener('pointermove', e => {
            if (!divider.hasPointerCapture(e.pointerId)) return;
            const scale = workspace.getBoundingClientRect().width / workspace.offsetWidth || 1;
            setWidth(startWidth + (startX - e.clientX) / scale);
        }, options);
        divider.addEventListener('lostpointercapture', () => workspace.classList.remove('resizing-sidebar'), options);
        divider.addEventListener('keydown', e => {
            const current = inspector.offsetWidth;
            const widths = { ArrowLeft:current + 16, ArrowRight:current - 16, Home:min, End:max() };
            if (!Object.hasOwn(widths, e.key)) return;
            e.preventDefault();
            setWidth(widths[e.key]);
        }, options);
    }
    function attach(paper, owner) {
        events?.abort();
        host = owner;
        events = new AbortController();
        const options = { signal: events.signal };
        attachSidebar(paper.closest('.workspace'), options);
        window.addEventListener('beforeprint', () => {
            if (!printArea) prepare(paper, Number(paper.dataset.width), Number(paper.dataset.height), Number(paper.dataset.margin));
        }, options);
        const zoom = () => paper.getBoundingClientRect().width / paper.offsetWidth || 1;
        const cards = () => Array.from(paper.querySelectorAll(':scope > .sheet-region[data-region]'));
        const selectedCards = () => cards().filter(card => card.classList.contains('active'));
        const ids = items => items.map(card => card.dataset.region);
        const blank = target => target === paper;
        const isEditor = target => target.closest('.paper-editor,.cell-editor,.paper-insertion-region,input,textarea,select,[contenteditable=true]');
        let gesture;
        let suppressClick = false;

        function cleanGesture() {
            if (!gesture) return;
            const { marker, members, candidates, pointer } = gesture;
            gesture = null;
            marker?.remove();
            members?.forEach(card => card.style.removeProperty('transform'));
            candidates?.forEach(card => card.classList.remove('selection-hit', 'selection-miss'));
            if (paper.hasPointerCapture(pointer)) paper.releasePointerCapture(pointer);
        }
        events.signal.addEventListener('abort', cleanGesture);
        paper.addEventListener('pointerdown', event => {
            if (event.button !== 0 || !event.isPrimary) return;
            cleanGesture();
            suppressClick = false;
            const card = event.target.closest('.sheet-region[data-region]');
            if (isEditor(event.target) || (!card && !blank(event.target))) return;
            const modifier = event.ctrlKey || event.metaKey;
            if (card && !modifier && event.target.closest('canvas,.data-plot[data-xyz=true],button:not(.move-handle):not(.result-unit-trigger),a,[role=button]')) return;
            // Ctrl-click on a surface selects its cell before the canvas can start a camera gesture.
            if (card && modifier) { event.stopPropagation(); event.preventDefault(); }
            gesture = { card, modifier, pointer: event.pointerId, startX: event.clientX, startY: event.clientY,
                documentId: paper.dataset.document, moved: false };
        }, { ...options, capture: true });

        paper.addEventListener('dragstart', event => {
            // The browser otherwise turns an imported picture into an HTML drag payload.
            if (gesture?.card) event.preventDefault();
        }, options);

        function startDrag() {
            const g = gesture;
            g.moved = true;
            paper.setPointerCapture(g.pointer);
            if (g.card) {
                g.members = g.card.classList.contains('active') ? selectedCards() : [g.card];
                const x = card => parseFloat(card.style.left);
                const y = card => parseFloat(card.style.top);
                g.anchorX = x(g.card); g.anchorY = y(g.card);
                g.minX = Math.min(...g.members.map(x)); g.maxX = Math.max(...g.members.map(x));
                g.minY = Math.min(...g.members.map(y)); g.maxY = Math.max(...g.members.map(y));
            } else {
                g.candidates = cards();
                g.previous = new Set(g.modifier ? selectedCards() : []);
                g.marker = document.createElement('div');
                g.marker.className = 'selection-marquee';
                g.marker.setAttribute('aria-hidden', 'true');
                document.body.append(g.marker);
            }
        }
        function preview(event) {
            const g = gesture;
            const dx = event.clientX - g.startX, dy = event.clientY - g.startY;
            if (!g.moved) {
                if (Math.hypot(dx, dy) < 4) return;
                startDrag();
            }
            if (g.card) {
                const snap = (delta, origin, min, max) =>
                    delta === 0 ? 0 : Math.max(-min, Math.min(1e6-max, 4*Math.round((origin+delta)/4)-origin));
                g.dx = dx / zoom(); g.dy = dy / zoom();
                const x = snap(g.dx, g.anchorX, g.minX, g.maxX), y = snap(g.dy, g.anchorY, g.minY, g.maxY);
                g.members.forEach(card => card.style.transform = `translate(${x}px,${y}px)`);
            } else {
                const left = Math.min(g.startX, event.clientX), right = Math.max(g.startX, event.clientX);
                const top = Math.min(g.startY, event.clientY), bottom = Math.max(g.startY, event.clientY);
                const crossing = dx < 0;
                g.marker.classList.toggle('show-crossing', crossing);
                Object.assign(g.marker.style, { left:left+'px', top:top+'px', width:(right-left)+'px', height:(bottom-top)+'px' });
                g.hits = g.candidates.filter(card => {
                    const r = card.getBoundingClientRect();
                    const hit = g.previous.has(card) || (crossing
                        ? r.right >= left && r.left <= right && r.bottom >= top && r.top <= bottom
                        : r.left >= left && r.right <= right && r.top >= top && r.bottom <= bottom);
                    card.classList.toggle('selection-hit', hit);
                    card.classList.toggle('selection-miss', !hit);
                    return hit;
                });
            }
        }
        window.addEventListener('pointermove', event => {
            if (gesture?.pointer !== event.pointerId) return;
            if (gesture.documentId !== paper.dataset.document) { cleanGesture(); return; }
            preview(event);
        }, options);
        window.addEventListener('pointerup', event => {
            const g = gesture;
            if (g?.pointer !== event.pointerId) return;
            if (g.documentId !== paper.dataset.document) { cleanGesture(); return; }
            preview(event);
            if (g.moved) {
                suppressClick = true;
                if (g.card) owner.invokeMethodAsync('MoveSelection', g.documentId, ids(g.members), g.card.dataset.region, g.dx, g.dy);
                else owner.invokeMethodAsync('SelectCells', g.documentId, ids(g.hits));
            } else if (g.card && g.modifier) {
                suppressClick = true;
                owner.invokeMethodAsync('ToggleCell', g.documentId, g.card.dataset.region);
            } else if (!g.card && g.modifier) suppressClick = true;
            cleanGesture();
        }, options);
        function cancel(event) {
            if (gesture && (event.pointerId === undefined || gesture.pointer === event.pointerId)) {
                suppressClick = true;
                cleanGesture();
            }
        }
        paper.addEventListener('lostpointercapture', cancel, options);
        window.addEventListener('pointercancel', cancel, options);
        window.addEventListener('blur', cancel, options);
        window.addEventListener('keydown', event => { if (event.key === 'Escape') cancel(event); }, options);
        paper.addEventListener('click', event => {
            if (suppressClick && event.detail !== 0) {
                suppressClick = false; event.preventDefault(); event.stopPropagation(); return;
            }
            if (!blank(event.target) || event.detail > 1) return;
            const box = paper.getBoundingClientRect();
            owner.invokeMethodAsync('InsertAt', (event.clientX - box.left) / zoom(), (event.clientY - box.top) / zoom());
        }, { ...options, capture: true });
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
            if (!event.clipboardData) return;
            const rangePaste = event.target.closest('.paper-insertion') &&
                /[\t\r\n]/.test(event.clipboardData.getData('text/plain').replace(/[\r\n]+$/, ''));
            if (editable(event.target) && !rangePaste) return;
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
        const cards = Array.from(paper.querySelectorAll(':scope > .sheet-region[data-region]'));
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
            clone.querySelectorAll('.move-handle,.paper-editor,.cell-editor').forEach(node => node.remove());
            clone.querySelectorAll('.result-unit-trigger').forEach(button => button.replaceWith(...button.childNodes));
            clone.classList.remove('active','selection-hit','selection-miss');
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
    return { attach, resetSidebar(paper) { paper.closest('.workspace').style.removeProperty('--sidebar-width'); },
        scrollHome(paper) { paper.parentElement.scrollTo(0, 0); }, detach() { events?.abort(); cleanPrint(); },
        async print(paper, width, height, margin) {
            prepare(paper, width, height, margin);
            await Promise.allSettled(Array.from(printArea.querySelectorAll('img')).map(img => img.decode()));
            window.print();
        } };
})();
