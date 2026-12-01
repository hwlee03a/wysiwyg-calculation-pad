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
            try
            {
                // The JS bridge carries one string, including optional axes. Decode it with the
                // same managed contract that wrote it, independently of Blazor's byte-array queue.
                var json = await js.InvokeAsync<string?>("worksheetWorker.calculate", current.Token,
                    [sheet.DocumentId, revision, snapshot]);
                current.Token.ThrowIfCancellationRequested();
                if (json == null) throw new JsonException("Missing worker response.");
                var rows = JsonSerializer.Deserialize(json, WorkerJson.Default.WorkerRowArray)
                    ?? throw new JsonException("Missing worker results.");
                return rows.ToDictionary(row => row.Id, row => row.ToAnswer());
            }
            catch (Exception ex) when (ex is Microsoft.JSInterop.JSException or JsonException)
            {
                current.Token.ThrowIfCancellationRequested();
                Console.Error.WriteLine($"Background calculation failed; retrying in the worksheet. {ex.Message}");
                return Calculation.Run(sheet, current.Token);
            }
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

public sealed record WorkerValue(double Value, int[] Powers, bool Absolute, int InformationPower, string? Preferred,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? Denominators = null)
{
    public static WorkerValue From(Quantity q)
    {
        var si = Catalog.Powers(q.Dim);
        int[]? denominators = null;
        if (q.InformationPower.Denominator != 1 || si.Any(p => p.Denominator != 1))
            denominators = [.. si.Select(p => p.Denominator), q.InformationPower.Denominator];
        return new(q.Value, si.Select(p => p.Numerator).ToArray(), q.Absolute, q.InformationPower.Numerator,
            q.Preferred, denominators);
    }

    public Quantity ToQuantity()
    {
        UnitPower Power(int i) => new(Powers[i], Denominators?[i] ?? 1);
        return new(Value, new Dimension(Power(0), Power(1), Power(2), Power(3), Power(4), Power(5), Power(6)),
            Absolute, new UnitPower(InformationPower, Denominators?[7] ?? 1), Preferred);
    }
}

internal sealed record WorkerRow(Guid Id, string Display, bool Failed, string? Warning, WorkerValue? Value,
    WorkerMesh? Mesh, DataPlotData? Plot, WorkerMatrix? Matrix, Expr? Primitive)
{
    public Answer ToAnswer() => new(Display, Failed, Value?.ToQuantity(), Mesh?.ToMesh(),
        Warning, Plot, Matrix?.ToMatrix(), Primitive);
}

internal sealed record WorkerMesh(IReadOnlyList<SurfacePoint> Vertices, IReadOnlyList<int> Indices)
{
    public SurfaceMesh ToMesh() => new([.. Vertices], [.. Indices]);
}

public sealed record WorkerMatrix(int Rows, int Columns, WorkerValue[] Cells)
{
    public MatrixValue ToMatrix() => new(Rows, Columns, Cells.Select(cell => cell.ToQuantity()).ToArray());
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, MaxDepth = 200)]
[JsonSerializable(typeof(Sheet))]
[JsonSerializable(typeof(WorkerRow[]))]
internal partial class WorkerJson : JsonSerializerContext;
