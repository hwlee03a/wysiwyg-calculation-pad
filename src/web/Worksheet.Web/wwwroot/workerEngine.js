let engine;
// Register a listener so .NET recognizes an independent worker at startup.
self.addEventListener("message", async ({ data }) => {
    if (data.kind === "boot") {
        try {
            const { dotnet } = await import(data.runtime);
            const runtime = await dotnet.withOnConfigLoaded(config => {
                config.debugLevel = 0;
                for (const group of Object.values(config.resources)) {
                    if (!Array.isArray(group)) continue;
                    for (const asset of group) {
                        if (data.assets[asset.name]) asset.resolvedUrl = data.assets[asset.name];
                    }
                }
            }).withModuleConfig({
                locateFile: name => data.assets[name] || name
            }).create();
            engine = (await runtime.getAssemblyExports("Worksheet.Web.dll")).Worksheet.Web.WorkerEngine;
            self.postMessage({ kind: "ready" });
        } catch (error) {
            self.postMessage({ kind: "bootError", message: String(error) });
        }
        return;
    }

    const { documentId, revision, sheetJson } = data;
    try {
        const rows = JSON.parse(engine.Calculate(sheetJson));
        const buffers = [];
        for (const row of rows) {
            if (row.plot) {
                for (const key of ["x", "y", "z", "color"]) {
                    if (!row.plot[key]) continue;
                    row.plot[key] = Float64Array.from(row.plot[key]);
                    buffers.push(row.plot[key].buffer);
                }
            }
            if (!row.mesh) continue;
            const points = row.mesh.vertices;
            const vertices = new Float64Array(points.length * 3);
            points.forEach(({ x, y, z }, i) => vertices.set([x, y, z], i * 3));
            const indices = Uint32Array.from(row.mesh.indices);
            row.mesh = { vertices, indices };
            buffers.push(vertices.buffer, indices.buffer);
        }
        self.postMessage({ kind: "result", documentId, revision, rows }, buffers);
    } catch (error) {
        self.postMessage({ kind: "error", documentId, revision, message: String(error) });
    }
});
