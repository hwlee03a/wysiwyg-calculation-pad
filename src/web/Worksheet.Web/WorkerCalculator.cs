using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;
using Worksheet.Core;
using Worksheet.Core.Graphing;
using Worksheet.Core.Units;

namespace Worksheet.Web;

public sealed class WorkerCalculator(IJSRuntime js) : IAsyncDisposable
{
    private Task<bool>? initialization;
    private CancellationTokenSource? active;

    public Task InitializeAsync() => initialization ??= js.InvokeAsync<bool>("worksheetWorker.initialize").AsTask();

    public async Task<Dictionary<Guid, Answer>> CalculateAsync(Sheet sheet, long revision, CancellationToken token = default)
    {
        active?.Cancel();
        using var current = CancellationTokenSource.CreateLinkedTokenSource(token);
        active = current;
        try
        {
            current.Token.ThrowIfCancellationRequested();
            if (sheet.Regions.Length < 32 && !sheet.Regions.Any(r => r.Kind is "Surface" or "DataPlot" || Expensive(r.Formula)))
                return Calculation.Run(sheet, current.Token);

            if (initialization == null || !await initialization.WaitAsync(current.Token))
                return Calculation.Run(sheet, current.Token);

            var snapshot = JsonSerializer.Serialize(sheet, WorkerJson.Default.Sheet);
            using var registration = current.Token.Register(() =>
                ((IJSInProcessRuntime)js).InvokeVoid("worksheetWorker.cancel", sheet.DocumentId, revision));
            var rows = await js.InvokeAsync<WorkerResult[]?>("worksheetWorker.calculate", current.Token,
                [sheet.DocumentId, revision, snapshot]);
            current.Token.ThrowIfCancellationRequested();
            if (rows is null) throw new OperationCanceledException();
            return rows.ToDictionary(row => row.Id, row => row.ToAnswer());
        }
        finally
        {
            if (ReferenceEquals(active, current)) active = null;
        }
    }

    private static bool Expensive(Expr node) =>
        node.Op == "call" && (MatrixMath.IsFunction(node.Text) || AdvancedEvaluation.IsOperation(node.Text)) ||
        node.Args.Any(Expensive);

    public async ValueTask DisposeAsync()
    {
        active?.Cancel();
        await js.InvokeVoidAsync("worksheetWorker.dispose");
    }
}

// The worker starts a second instance of this assembly and invokes only this export.
[System.Runtime.Versioning.SupportedOSPlatform("browser")]
public static partial class WorkerEngine
{
    [JSExport]
    public static string Calculate(string sheetJson)
    {
        var sheet = JsonSerializer.Deserialize(sheetJson, WorkerJson.Default.Sheet)
            ?? throw new InvalidDataException("Missing worksheet.");
        var rows = Calculation.Run(sheet).Select(item =>
        {
            var answer = item.Value;
            var value = answer.Value is Quantity q ? WorkerValue.From(q) : null;
            var matrix = answer.Matrix is { } m ? new WorkerMatrix(m.Rows, m.Columns, m.Cells.Select(WorkerValue.From).ToArray()) : null;
            var mesh = answer.Mesh;
            return new WorkerRow(item.Key, answer.Display, answer.Failed, answer.Warning, value,
                mesh is null ? null : new WorkerMesh(mesh.Vertices, mesh.TriangleIndices), answer.Plot, matrix, answer.Primitive);
        }).ToArray();
        return JsonSerializer.Serialize(rows, WorkerJson.Default.WorkerRowArray);
    }
}

public sealed record WorkerValue(double Value, int[] Powers, bool Absolute, int InformationPower, string? Preferred)
{
    public static WorkerValue From(Quantity q) => new(q.Value, Catalog.Powers(q.Dim), q.Absolute, q.InformationPower, q.Preferred);

    public Quantity ToQuantity() => new(Value, new Dimension(Powers[0], Powers[1], Powers[2], Powers[3],
        Powers[4], Powers[5], Powers[6]), Absolute, InformationPower, Preferred);
}

internal sealed record WorkerRow(Guid Id, string Display, bool Failed, string? Warning, WorkerValue? Value, WorkerMesh? Mesh, DataPlotData? Plot, WorkerMatrix? Matrix, Expr? Primitive);
internal sealed record WorkerMesh(IReadOnlyList<SurfacePoint> Vertices, IReadOnlyList<int> Indices);

// Blazor's optimized byte-array interop carries the typed mesh buffers into the UI runtime.
public sealed record WorkerResult(Guid Id, string Display, bool Failed, string? Warning, WorkerValue? Value, byte[]? Vertices, byte[]? Indices, WorkerPlot? Plot, WorkerMatrix? Matrix, Expr? Primitive)
{
    public Answer ToAnswer()
    {
        SurfaceMesh? mesh = null;
        if (Vertices != null && Indices != null)
        {
            var coords = MemoryMarshal.Cast<byte, double>(Vertices);
            var vertices = new List<SurfacePoint>(coords.Length / 3);
            for (int i = 0; i < coords.Length; i += 3)
                vertices.Add(new(coords[i], coords[i + 1], coords[i + 2]));
            mesh = new(vertices, [.. MemoryMarshal.Cast<byte, int>(Indices)]);
        }
        return new(Display, Failed, Value?.ToQuantity(), mesh, Warning: Warning, Plot: Plot?.ToData(), Matrix: Matrix?.ToMatrix(), Primitive: Primitive);
    }
}

public sealed record WorkerMatrix(int Rows, int Columns, WorkerValue[] Cells)
{
    public MatrixValue ToMatrix() => new(Rows, Columns, Cells.Select(cell => cell.ToQuantity()).ToArray());
}

public sealed record WorkerPlot(byte[] X, byte[] Y, byte[]? Z, byte[]? Color, string[] Units)
{
    private static double[] Decode(byte[] data) => MemoryMarshal.Cast<byte, double>(data).ToArray();
    public DataPlotData ToData() => new(Decode(X), Decode(Y), Z == null ? null : Decode(Z), Color == null ? null : Decode(Color), Units);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, MaxDepth = 200)]
[JsonSerializable(typeof(Sheet))]
[JsonSerializable(typeof(WorkerRow[]))]
internal partial class WorkerJson : JsonSerializerContext;
