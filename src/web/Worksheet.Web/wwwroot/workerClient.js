// Retain startup assets as local Blob URLs. A busy, synchronous WASM worker can then
// be terminated and replaced even after the network has been disconnected.
window.worksheetWorker = (() => {
    let worker;
    let boot;
    let cancelBoot;
    let pending;
    let bootstrap;
    let loading;
    const urls = [];
    const api = { initialize, calculate, cancel, dispose, ready: false, completed: 0 };

    async function localAsset(path, integrity, signal) {
        const url = new URL(path, document.baseURI);
        if (url.origin !== location.origin) throw new Error("Worker resources must be local.");
        const response = await fetch(url, { cache: "force-cache", integrity, signal });
        if (!response.ok) throw new Error("Cannot load worker asset " + url.pathname);
        const bytes = await response.blob();
        signal.throwIfAborted();
        const blob = URL.createObjectURL(bytes);
        urls.push(blob);
        return blob;
    }

    async function initialize() {
        if (api.ready) return true;
        if (typeof Worker !== "function") return false;
        loading = new AbortController();
        const timer = setTimeout(() => loading?.abort(), 30000);
        const signal = loading.signal;
        try {
            const config = getDotnetRuntime(0).getConfig();
            const map = JSON.parse(document.querySelector('script[type="importmap"]').textContent);
            const framework = "./_framework/";
            const entry = map.imports[framework + "dotnet.js"] || framework + "dotnet.js";
            const assets = {};
            const jobs = [];
            for (const group of ["coreAssembly", "assembly", "jsModuleNative", "jsModuleRuntime", "wasmNative", "icu"]) {
                for (const asset of config.resources[group] || []) {
                    const path = framework + asset.name;
                    jobs.push(localAsset(path, asset.hash || map.integrity?.[path], signal)
                        .then(url => { assets[asset.name] = url; }));
                }
            }
            const [script, runtime] = await Promise.all([
                localAsset("workerEngine.js", undefined, signal),
                localAsset(entry, map.integrity?.[entry], signal),
                Promise.all(jobs)
            ]);
            bootstrap = { script, runtime, assets };
            await start();
            api.ready = true;
            return true;
        } catch (error) {
            console.warn("Background calculation unavailable.", error);
            dispose();
            return false;
        } finally {
            clearTimeout(timer);
        }
    }

    function start() {
        if (boot) return boot;
        worker = new Worker(bootstrap.script, { type: "module", name: "worksheet-calculation" });
        const instance = worker;
        boot = new Promise((resolve, reject) => {
            const timer = setTimeout(() => fail(new Error("Worker startup timed out.")), 20000);
            cancelBoot = () => {
                clearTimeout(timer);
                reject(new Error("Worker startup cancelled."));
            };
            function fail(error) {
                clearTimeout(timer);
                if (worker !== instance) return;
                cancelBoot = null;
                stop();
                reject(error);
                if (pending) {
                    const request = pending;
                    pending = null;
                    request.reject(error);
                }
            }
            instance.onerror = event => fail(new Error(event.message || "Worker failed."));
            instance.onmessage = ({ data }) => {
                if (worker !== instance) return;
                if (data.kind === "ready") {
                    clearTimeout(timer);
                    cancelBoot = null;
                    resolve();
                    return;
                }
                if (data.kind === "bootError") return fail(new Error(data.message));
                if (!pending || pending.documentId !== data.documentId || pending.revision !== data.revision) return;
                const request = pending;
                pending = null;
                if (data.kind === "error") return request.reject(new Error(data.message));
                api.completed++;
                request.resolve(data.rows.map(({ mesh, ...row }) => ({
                    ...row,
                    plot: row.plot ? Object.fromEntries(Object.entries(row.plot).map(([key,value]) =>
                        [key, value instanceof Float64Array ? new Uint8Array(value.buffer) : value])) : null,
                    vertices: mesh ? new Uint8Array(mesh.vertices.buffer) : null,
                    indices: mesh ? new Uint8Array(mesh.indices.buffer) : null
                })));
            };
            instance.postMessage({ kind: "boot", runtime: bootstrap.runtime, assets: bootstrap.assets });
        });
        return boot;
    }

    function stop() {
        cancelBoot?.();
        cancelBoot = null;
        worker?.terminate();
        worker = null;
        boot = null;
    }

    function cancel(documentId, revision) {
        if (!pending || pending.documentId !== documentId || pending.revision !== revision) return;
        if (pending.sent) stop();
        pending.resolve(null);
        pending = null;
    }

    function calculate(documentId, revision, sheetJson) {
        if (pending) cancel(pending.documentId, pending.revision);
        return new Promise((resolve, reject) => {
            const request = { documentId, revision, resolve, reject, sent: false };
            pending = request;
            start().then(() => {
                if (pending !== request) return;
                request.sent = true;
                worker.postMessage({ kind: "calculate", documentId, revision, sheetJson });
            }).catch(error => {
                if (pending === request) pending = null;
                reject(error);
            });
        });
    }

    function dispose() {
        loading?.abort();
        loading = null;
        if (pending) cancel(pending.documentId, pending.revision);
        stop();
        for (const url of urls.splice(0)) URL.revokeObjectURL(url);
        bootstrap = null;
        api.ready = false;
    }

    return api;
})();
