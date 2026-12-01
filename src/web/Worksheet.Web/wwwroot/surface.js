// Share one WebGL context across worksheet regions. Each region's canvas keeps its
// own printable bitmap while the page scrolls, resizes or edits another region.
window.worksheetSurface = (() => {
    const views = new WeakMap();
    const initial = [-45, 30, 3.8, 0, 0];
    const axisPoints = new Float32Array([-1,-1,-.72, 1,-1,-.72, -1,-1,-.72, -1,1,-.72, -1,-1,-.72, -1,-1,.72]);
    const axes = [[.7,.13,.13], [0,.39,0], [0,0,.5]];
    let renderer;

    function initRenderer() {
        const surface = document.createElement("canvas");
        const gl = surface.getContext("webgl2", { alpha: false, antialias: true, preserveDrawingBuffer: true });
        if (!gl) return null;
        const shader = (type, source) => {
            const id = gl.createShader(type);
            gl.shaderSource(id, source);
            gl.compileShader(id);
            if (!gl.getShaderParameter(id, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(id));
            return id;
        };
        const program = gl.createProgram();
        gl.attachShader(program, shader(gl.VERTEX_SHADER, `#version 300 es
            in vec3 position;
            uniform vec3 right, up, eye;
            uniform vec2 scale, pan;
            out vec3 world;
            void main() {
                world = position;
                vec2 projected = vec2(dot(position,right),dot(position,up));
                gl_Position = vec4((projected-pan)*scale, -dot(position,eye)*0.25, 1.);
            }`));
        gl.attachShader(program, shader(gl.FRAGMENT_SHADER, `#version 300 es
            precision highp float;
            in vec3 world;
            uniform vec3 color;
            uniform bool shade;
            out vec4 result;
            void main() {
                float light = 1.;
                if (shade) {
                    vec3 normal = normalize(cross(dFdx(world), dFdy(world)));
                    light = .42 + .58 * abs(dot(normal,normalize(vec3(1.,-1.,2.))));
                }
                result = vec4(color*light,1.);
            }`));
        gl.linkProgram(program);
        if (!gl.getProgramParameter(program, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(program));
        gl.useProgram(program);
        const position = gl.getAttribLocation(program, "position");
        const uniforms = Object.fromEntries(["right","up","eye","scale","pan","color","shade"].map(name =>
            [name, gl.getUniformLocation(program, name)]));
        gl.enableVertexAttribArray(position);
        gl.enable(gl.DEPTH_TEST);
        gl.depthFunc(gl.LEQUAL);
        const axisBuffer = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, axisBuffer);
        gl.bufferData(gl.ARRAY_BUFFER, axisPoints, gl.STATIC_DRAW);
        return { gl, surface, position, uniforms, axisBuffer };
    }

    function drawWebGL(view, basis) {
        const { gl, surface, position, uniforms, axisBuffer } = renderer;
        const { canvas, vertices, indices, camera } = view;
        if (!view.buffers) {
            const vertex = gl.createBuffer(), index = gl.createBuffer();
            gl.bindBuffer(gl.ARRAY_BUFFER, vertex);
            gl.bufferData(gl.ARRAY_BUFFER, vertices, gl.STATIC_DRAW);
            gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, index);
            gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, indices, gl.STATIC_DRAW);
            view.buffers = { vertex, index };
        }
        if (surface.width !== canvas.width) surface.width = canvas.width;
        if (surface.height !== canvas.height) surface.height = canvas.height;
        gl.viewport(0, 0, surface.width, surface.height);
        gl.clearColor(.96,.96,.96,1);
        gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
        for (const name of ["right", "up", "eye"]) gl.uniform3fv(uniforms[name], basis[name]);
        gl.uniform2f(uniforms.scale, 2 / camera[2], 2 * canvas.width / (camera[2] * canvas.height));
        gl.uniform2f(uniforms.pan, camera[3], camera[4]);
        gl.bindBuffer(gl.ARRAY_BUFFER, view.buffers.vertex);
        gl.vertexAttribPointer(position, 3, gl.FLOAT, false, 0, 0);
        gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, view.buffers.index);
        gl.uniform3f(uniforms.color, .165,.54,.624);
        gl.uniform1i(uniforms.shade, 1);
        gl.drawElements(gl.TRIANGLES, indices.length, gl.UNSIGNED_INT, 0);
        gl.bindBuffer(gl.ARRAY_BUFFER, axisBuffer);
        gl.vertexAttribPointer(position, 3, gl.FLOAT, false, 0, 0);
        gl.uniform1i(uniforms.shade, 0);
        axes.forEach((color, axis) => {
            gl.uniform3fv(uniforms.color, color);
            gl.drawArrays(gl.LINES, axis * 2, 2);
        });
        view.ctx.drawImage(surface, 0, 0);
    }

    // Browsers without WebGL still render and print a depth-sorted orthographic view.
    function drawSoftware(view, basis) {
        const {canvas, ctx, vertices, indices, camera} = view;
        const scale = canvas.width / camera[2];
        const project = (xyz, i) => {
            const dot = v => xyz[i]*v[0] + xyz[i+1]*v[1] + xyz[i+2]*v[2];
            return [canvas.width/2 + scale*(dot(basis.right)-camera[3]),
                canvas.height/2 - scale*(dot(basis.up)-camera[4]), dot(basis.eye)];
        };
        const points = Array.from({length:vertices.length/3}, (_, i) => project(vertices, 3*i));
        const triangles = [];
        for (let i=0; i < indices.length; i+=3) {
            const a=points[indices[i]], b=points[indices[i+1]], c=points[indices[i+2]];
            triangles.push({a,b,c,depth:a[2]+b[2]+c[2]});
        }
        triangles.sort((a,b) => a.depth-b.depth);
        ctx.fillStyle = "#f5f5f5";
        ctx.fillRect(0,0,canvas.width,canvas.height);
        for (const {a,b,c} of triangles) {
            const lx = (b[0]-a[0])/scale, ly = (a[1]-b[1])/scale, lz = b[2]-a[2];
            const mx = (c[0]-a[0])/scale, my = (a[1]-c[1])/scale, mz = c[2]-a[2];
            const nx = ly*mz-lz*my, ny=lz*mx-lx*mz, nz=lx*my-ly*mx;
            const lightDot = vec => (vec[0]-vec[1]+2*vec[2])/Math.sqrt(6);
            const light = .42+.58*Math.abs(nx*lightDot(basis.right)+ny*lightDot(basis.up)+nz*lightDot(basis.eye))/(Math.hypot(nx,ny,nz)||1);
            ctx.fillStyle = ctx.strokeStyle = `rgb(${42*light} ${138*light} ${159*light})`;
            ctx.beginPath();
            ctx.moveTo(a[0],a[1]); ctx.lineTo(b[0],b[1]); ctx.lineTo(c[0],c[1]); ctx.closePath();
            ctx.fill(); ctx.lineWidth = .35; ctx.stroke();
        }
        axes.forEach((color, axis) => {
            const a = project(axisPoints, 6*axis), b = project(axisPoints, 6*axis+3);
            ctx.strokeStyle = `rgb(${color.map(v => 255*v).join(" ")})`;
            ctx.lineWidth = devicePixelRatio;
            ctx.beginPath(); ctx.moveTo(a[0],a[1]); ctx.lineTo(b[0],b[1]); ctx.stroke();
        });
    }

    function draw(view) {
        const {canvas, camera} = view;
        if (!view.indices?.length || !canvas.clientWidth || !canvas.clientHeight) return;
        // Oversized imported regions can exceed the browser's drawing-buffer limits.
        const ratio = Math.min(devicePixelRatio, 4096 / Math.max(canvas.clientWidth, canvas.clientHeight),
            Math.sqrt(8388608 / (canvas.clientWidth * canvas.clientHeight)));
        const width = Math.max(1, Math.round(canvas.clientWidth * ratio));
        const height = Math.max(1, Math.round(canvas.clientHeight * ratio));
        if (canvas.width !== width) canvas.width = width;
        if (canvas.height !== height) canvas.height = height;
        const yaw = camera[0]*Math.PI/180, pitch = camera[1]*Math.PI/180;
        const cy = Math.cos(yaw), sy=Math.sin(yaw), cp=Math.cos(pitch), sp=Math.sin(pitch);
        const basis = {right:[-sy,cy,0], up:[-sp*cy,-sp*sy,cp], eye:[cp*cy,cp*sy,sp]};
        if (renderer === undefined) renderer = initRenderer();
        if (renderer && !renderer.gl.isContextLost()) drawWebGL(view,basis);
        else drawSoftware(view,basis);
        canvas.dataset.surfaceReady = "true";
        canvas.dataset.triangles = String(view.indices.length/3);
    }

    function releaseBuffers(view) {
        if (!view.buffers) return;
        renderer.gl.deleteBuffer(view.buffers.index);
        renderer.gl.deleteBuffer(view.buffers.vertex);
        view.buffers = null;
    }

    function attach(canvas, receiver) {
        const view = {canvas, ctx:canvas.getContext("2d"), camera:initial.slice()};
        views.set(canvas,view);
        const observer = new ResizeObserver(() => draw(view));
        observer.observe(canvas);
        const controller = new AbortController();
        const on = (name, fn) => canvas.addEventListener(name, fn, {signal:controller.signal, passive:false});
        view.dispose = () => { observer.disconnect(); controller.abort(); clearTimeout(view.wheelTimer); releaseBuffers(view); };
        const commit = () => {
            clearTimeout(view.wheelTimer);
            view.wheelTimer = null;
            receiver.invokeMethodAsync("CommitCamera", ...view.camera);
        };
        const fit = () => { view.camera = initial.slice(); draw(view); commit(); };
        let drag;
        on("pointerdown", e => {
            if (e.button !== 0 || !e.isPrimary) return;
            if (view.wheelTimer) commit();
            drag = {x:e.clientX,y:e.clientY,id:e.pointerId,moved:false};
            canvas.setPointerCapture(e.pointerId); canvas.focus({preventScroll:true});
        });
        on("pointermove", e => {
            if (!drag || drag.id !== e.pointerId) return;
            const rect = canvas.getBoundingClientRect();
            const dx = (e.clientX-drag.x)*canvas.clientWidth/rect.width;
            const dy = (e.clientY-drag.y)*canvas.clientHeight/rect.height;
            drag.x=e.clientX; drag.y=e.clientY;
            if (!dx && !dy) return;
            drag.moved = true;
            if (e.shiftKey) {
                view.camera[3] -= dx*view.camera[2]/canvas.clientWidth;
                view.camera[4] += dy*view.camera[2]/canvas.clientWidth;
            } else {
                view.camera[0] += dx*.6;
                view.camera[1] = Math.max(-85,Math.min(85,view.camera[1]+dy*.5));
            }
            draw(view);
        });
        on("lostpointercapture", e => {
            if (drag?.id !== e.pointerId) return;
            if (drag.moved) commit();
            drag = null;
        });
        on("dblclick", e => { e.preventDefault(); fit(); });
        const zoom = delta => {
            view.camera[2]=Math.max(.3,Math.min(40,view.camera[2]*Math.pow(.88,delta)));
            draw(view);
        };
        on("wheel", e => {
            e.preventDefault(); e.stopPropagation();
            zoom(-e.deltaY*(e.deltaMode===1 ? 16 : e.deltaMode===2 ? canvas.clientHeight : 1)/100);
            clearTimeout(view.wheelTimer);
            view.wheelTimer=setTimeout(commit,100);
        });
        on("keydown", e => {
            const c = view.camera;
            if (e.key === "Home") { e.preventDefault(); e.stopPropagation(); fit(); return; }
            if (e.key === "+" || e.key === "=") zoom(1);
            else if (e.key === "-") zoom(-1);
            else if (["ArrowRight","ArrowLeft","ArrowUp","ArrowDown"].includes(e.key)) {
                const dx = Number(e.key==="ArrowRight")-Number(e.key==="ArrowLeft");
                const dy = Number(e.key==="ArrowUp")-Number(e.key==="ArrowDown");
                if (e.shiftKey) { c[3]+=dx*c[2]/20; c[4]+=dy*c[2]/20; }
                else { c[0]+=dx*5; c[1]=Math.max(-85,Math.min(85,c[1]+dy*5)); }
            } else return;
            e.preventDefault(); e.stopPropagation(); draw(view); commit();
        });
    }
    return {
        attach,
        setMesh(canvas, xyz, triangles) {
            const view = views.get(canvas);
            if (!view) return;
            releaseBuffers(view);
            view.vertices = new Float32Array(xyz.slice().buffer);
            view.indices = new Uint32Array(triangles.slice().buffer);
            canvas.dataset.surfaceReady = "false";
            delete canvas.dataset.triangles;
            draw(view);
        },
        setCamera(canvas,...camera) {
            const view = views.get(canvas);
            if (!view) return;
            clearTimeout(view.wheelTimer);
            view.camera = camera;
            draw(view);
        },
        detach(canvas) {
            views.get(canvas)?.dispose();
            views.delete(canvas);
        }
    };
})();
