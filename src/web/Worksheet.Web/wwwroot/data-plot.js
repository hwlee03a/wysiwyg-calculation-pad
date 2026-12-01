window.worksheetDataPlot = (() => {
    const controllers = new WeakMap();
    function attach(view, owner) {
        const controller = new AbortController();
        controllers.set(view, controller);
        const on = (event, fn) => view.addEventListener(event, fn, {signal:controller.signal});
        let drag;
        const rotate = (x,y,commit,reset=false) => owner.invokeMethodAsync("Rotate",x,y,commit,reset);
        on("pointerdown", e => {
            if (view.dataset.xyz !== "true" || e.button !== 0 || !e.isPrimary || e.ctrlKey || e.metaKey) return;
            drag = {id:e.pointerId, x:e.clientX, y:e.clientY};
            view.setPointerCapture(e.pointerId);
            view.querySelector("svg").focus({preventScroll:true});
        });
        on("pointermove", e => {
            if (drag?.id === e.pointerId) rotate((e.clientX-drag.x)*.6, (e.clientY-drag.y)*.5, false);
        });
        on("pointerup", e => {
            if (drag?.id !== e.pointerId) return;
            const dx=e.clientX-drag.x, dy=e.clientY-drag.y;
            drag=null;
            if (dx || dy) rotate(dx*.6, dy*.5,true);
        });
        on("lostpointercapture", () => { if(drag) {drag=null; rotate(0,0,false);} });
        on("keydown", e => {
            if(view.dataset.xyz!=="true") return;
            const keys = {ArrowLeft:[-10,0], ArrowRight:[10,0], ArrowUp:[0,10], ArrowDown:[0,-10], Home:[0,0]};
            if(!keys[e.key]) return;
            e.preventDefault(); e.stopPropagation(); rotate(...keys[e.key],true,e.key==="Home");
        });
    }
    return {attach, detach(view){controllers.get(view)?.abort();controllers.delete(view);}};
})();
