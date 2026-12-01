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
        const json = engine.Calculate(sheetJson);
        self.postMessage({ kind: "result", documentId, revision, json });
    } catch (error) {
        self.postMessage({ kind: "error", documentId, revision, message: String(error) });
    }
});
