using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Worksheet.Core;

namespace Worksheet.Web;

public partial class App
{
    private Sheet sheet = Sheet.Blank();
    private readonly List<Sheet> undo = [], redo = [];
    private Dictionary<Guid, Answer> answers = [];
    private Region? copied;
    private Guid? selected;
    private Region? insertion;
    private Guid? paperEditor;
    private Region? Current => insertion is { } cursor && cursor.Id == selected ? cursor : sheet.Regions.FirstOrDefault(r => r.Id == selected);
    private IEnumerable<Region> PaperRegions => insertion is { } cursor ? sheet.Regions.Append(cursor) : sheet.Regions;
    private MathEditor? editor;
    private int[]? pendingPath;
    private MathScriptSelection? pendingScript;
    private ElementReference paper;
    private DotNetObjectReference<App>? reference;
    private WorkerCalculator? calculator;
    private CancellationTokenSource? pending;
    private long revision;
    private int zoom = 100;
    private string status = "";
    private static string N(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    private static string Text(ChangeEventArgs e) => e.Value?.ToString() ?? "";
    private static bool Number(ChangeEventArgs e, out double value) =>
        double.TryParse(Text(e), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    private string PaperStyle => $"width:{N(Math.Max(sheet.Page.Width, PaperRegions.Select(r => r.X + Math.Max(r.Width, 120)).DefaultIfEmpty().Max()))}px;min-height:{N(Math.Max(sheet.Page.Height, PaperRegions.Select(r => r.Y + EstimatedHeight(r) + 48).DefaultIfEmpty().Max()))}px;zoom:{N(zoom / 100d)}";
    private static double EstimatedHeight(Region r) => Math.Max(r.Height, r.Kind == "Surface" ? 275 : 40);
    private string Position(Region r, bool hasWarning) => $"left:{N(r.X)}px;top:{N(r.Y)}px;" +
        (hasWarning ? $"--warning-max-width:{N(CellDisplay.WarningTextWidth(r, sheet))}px;" : "") +
        (r.Kind is "Note" or "Picture" && r.Width > 0 ? $"width:{N(r.Width)}px;" : "");

    protected override void OnInitialized()
    {
        var first = new Region { X = 32, Y = 40, Formula = FormulaParser.Parse("2 kN / (20 cm²)"), Unit = "MPa" };
        first = first with { Formula = ExpressionEdit.Bind(sheet, first, [], first.Formula) };
        sheet = sheet with { Regions = [first] };
        selected = first.Id;
        answers = Calculation.Run(sheet);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            reference = DotNetObjectReference.Create(this);
            await JS.InvokeVoidAsync("worksheetPage.attach", paper, reference);
            calculator = new WorkerCalculator(JS);
            await calculator.InitializeAsync();
        }
        if (pendingScript is {} script && editor != null)
        {
            pendingScript = null;
            editor.EditPaperScript(script);
        }
        if (pendingPath != null && editor != null)
        {
            var path = pendingPath;
            pendingPath = null;
            editor.EditPaperPath(path);
        }
    }

    private static void Remember(List<Sheet> history, Sheet snapshot)
    {
        if (history.Count >= 100) history.RemoveAt(0);
        history.Add(snapshot);
    }

    private Task Change(Sheet next, bool calculate = true)
    {
        if (next == sheet) return Task.CompletedTask;
        Remember(undo, sheet);
        redo.Clear();
        sheet = next;
        status = "";
        return calculate ? Recalculate() : Task.CompletedTask;
    }

    private async Task Recalculate()
    {
        var ticket = ++revision;
        pending?.Cancel();
        var source = new CancellationTokenSource();
        pending = source;
        try
        {
            var snapshot = sheet;
            answers = [];
            var computed = calculator == null ? Calculation.Run(snapshot, source.Token) :
                await calculator.CalculateAsync(snapshot, ticket, source.Token);
            if (ticket == revision) answers = computed;
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested) { }
        catch (Exception ex) when (ex is JSException or InvalidOperationException)
        {
            if (ticket == revision) status = ex.Message;
        }
        finally
        {
            if (pending == source) pending = null;
            source.Dispose();
        }
    }

    private async Task OpenDocument(Sheet document)
    {
        insertion = null; paperEditor = null;
        ClearGroupSelection();
        sheet = document;
        selected = sheet.Ordered().FirstOrDefault(r => r.Kind == "Math")?.Id ?? sheet.Ordered().FirstOrDefault()?.Id;
        undo.Clear(); redo.Clear(); pendingPath = null; pendingScript = null; status = "";
        await Recalculate();
    }

    private Task NewDocument() => OpenDocument(Sheet.Blank());

    private Task Add(string kind) => AddAt(kind, 32, sheet.Regions.Select(r => r.Y + EstimatedHeight(r) + 20).DefaultIfEmpty(32).Max());

    private Task AddAt(string kind, double x, double y)
    {
        var region = new Region
        {
            Kind = kind, X = x, Y = y,
            Formula = kind == "Surface" ? FormulaParser.Parse("sin(x)*cos(y)") : new Expr("hole", "?")
        };
        Select(region.Id);
        return Change(sheet with { Regions = [.. sheet.Regions, region] });
    }

    private void Select(Guid id)
    {
        ClearGroupSelection();
        if (selected != id)
        {
            if (insertion?.Id != id) insertion = null;
            paperEditor = null;
            selected = id; pendingPath = null; pendingScript = null;
        }
    }

    private void Pick(Guid id, int[] path)
    {
        Select(id);
        paperEditor = id;
        pendingPath = path;
    }

    private void PickScript(Guid id, MathScriptSelection slot)
    {
        Select(id);
        pendingPath = null;
        paperEditor = id;
        pendingScript = slot;
    }

    private Task UpdateFormula(Guid id, Expr value)
    {
        if (insertion is { } cursor && cursor.Id == id)
        {
            insertion = null;
            return Change(sheet with { Regions = [.. sheet.Regions, cursor with { Formula = value }] });
        }
        var region = sheet.Regions.FirstOrDefault(r => r.Id == id);
        return region == null ? Task.CompletedTask : UpdateRegion(region with { Formula = value });
    }

    private Task UpdateRegion(Region region)
    {
        var old = sheet.Regions.FirstOrDefault(r => r.Id == region.Id);
        if (old == null || old == region) return Task.CompletedTask;
        return Change(sheet.Replace(region), old with { Camera = region.Camera, Text = region.Text } != region);
    }

    private Task Undo() => Restore(undo, redo);
    private Task Redo() => Restore(redo, undo);
    private async Task Restore(List<Sheet> from, List<Sheet> to)
    {
        if (from.Count == 0) return;
        insertion = null; paperEditor = null;
        Remember(to, sheet);
        sheet = from[^1]; from.RemoveAt(from.Count - 1);
        PruneGroupSelection();
        if (Current == null) selected = sheet.Ordered().LastOrDefault()?.Id;
        pendingPath = null; pendingScript = null;
        await Recalculate();
    }

    private void CopyRegion()
    {
        if (Current is { } region && region.Id != insertion?.Id) copied = region;
    }
    [JSInvokable]
    public string[] CopyDocumentFragment()
    {
        if (Current is not { } region || region.Id == insertion?.Id) return [];
        copied = region;
        using var output = new MemoryStream();
        SheetFile.Write(sheet with { Regions = [region] }, output);
        return [System.Text.Encoding.UTF8.GetString(output.ToArray()), region.Kind == "Math" ? region.Formula.Source() : region.Text];
    }

    [JSInvokable]
    public async Task PasteDocumentFragment(string json, string plain)
    {
        try
        {
            if (json.Length > 0)
            {
                if (json.Length > 64000000) throw new InvalidDataException("Worksheet exceeds the supported file size.");
                using var input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
                copied = SheetFile.Read(input, ".wmws").Regions.Single();
            }
            else
            {
                try
                {
                    var expr = FormulaParser.ParseInteractive(plain);
                    copied = new Region { Formula = expr };
                }
                catch (MathError) { copied = new Region { Kind = "Note", Text = plain }; }
            }
            await PasteRegion();
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException or InvalidOperationException or MathError)
        {
            status = ex.Message;
        }
        StateHasChanged();
    }

    private Task PasteRegion()
    {
        if (copied == null) return Task.CompletedTask;
        var region = copied with { Id = Guid.NewGuid(), X = (Current?.X ?? copied.X) + 16,
            Y = Math.Min(1_000_000, (Current?.Y ?? copied.Y) + EstimatedHeight(copied) + 12) };
        Select(region.Id);
        return Change(sheet with { Regions = [.. sheet.Regions, region] });
    }

    private Task DeleteRegion()
    {
        if (Current == null) return Task.CompletedTask;
        paperEditor = null;
        if (insertion != null && selected == insertion.Id)
        {
            insertion = null; selected = null;
            return Task.CompletedTask;
        }
        var ids = SelectionIds().ToHashSet();
        var remaining = sheet.Regions.Where(r => !ids.Contains(r.Id)).ToArray();
        ClearGroupSelection();
        selected = remaining.LastOrDefault()?.Id;
        return Change(sheet with { Regions = remaining });
    }

    private Task MoveField(Region r, ChangeEventArgs e, bool horizontal)
    {
        if (!Number(e, out var value) || value is < 0 or > 1_000_000) return Task.CompletedTask;
        return UpdateRegion(horizontal ? r with { X = value } : r with { Y = value });
    }

    private Task SetPage(string field, ChangeEventArgs e)
    {
        if (!Number(e, out var value)) return Task.CompletedTask;
        var page = field switch { "Width" => sheet.Page with { WidthMm = value },
            "Height" => sheet.Page with { HeightMm = value }, _ => sheet.Page with { MarginMm = value } };
        try { page.Validate(); } catch (InvalidDataException ex) { status = ex.Message; return Task.CompletedTask; }
        return Change(sheet with { Page = page }, false);
    }

    private async Task Print() => await JS.InvokeVoidAsync("worksheetPage.print", paper,
        sheet.Page.WidthMm, sheet.Page.HeightMm, sheet.Page.MarginMm);

    [JSInvokable]
    public double[][] LayoutPrint(string[] ids, double[][] sizes)
    {
        var regions = sheet.Regions.ToDictionary(r => r.Id);
        var measures = ids.Select((id, index) =>
        {
            var r = regions[Guid.Parse(id)];
            return new MeasuredRegion(r.Id, r.X, r.Y, sizes[index][0], sizes[index][1]);
        });
        var placements = PrintLayout.Arrange(measures, sheet.Page.Width, sheet.Page.Height, sheet.Page.Margin)
            .ToDictionary(p => p.Id);
        return ids.Select(id =>
        {
            var p = placements[Guid.Parse(id)];
            return new double[] { p.Page, p.Left, p.Top, p.Scale };
        }).ToArray();
    }

    private void DismissPaperEditor()
    {
        if (insertion?.Id == selected) selected = null;
        insertion = null;
        paperEditor = null;
        pendingPath = null;
        pendingScript = null;
    }

    [JSInvokable]
    public void InsertAt(double x, double y)
    {
        DismissPaperEditor();
        ClearGroupSelection();
        var cursor = new Region { X = Math.Clamp(x, 0, 1_000_000), Y = Math.Clamp(y, 0, 1_000_000) };
        Select(cursor.Id);
        insertion = cursor;
        paperEditor = cursor.Id;
        pendingPath = [];
        StateHasChanged();
    }

    private void MoveInsertion(string key)
    {
        if (insertion is not { } cursor || cursor.Id != selected || cursor.Id != paperEditor) return;
        const int step = 8;
        var (dx, dy) = key switch
        {
            "ArrowLeft" => (-step, 0), "ArrowRight" => (step, 0),
            "ArrowUp" => (0, -step), "ArrowDown" => (0, step),
            _ => (0, 0)
        };
        insertion = cursor with { X = Math.Clamp(cursor.X + dx, 0, 1_000_000), Y = Math.Clamp(cursor.Y + dy, 0, 1_000_000) };
    }

    private void AdvancePaper(double y)
    {
        if (Current is { } current) InsertAt(current.X, y);
    }

    [JSInvokable]
    public async Task Shortcut(string key)
    {
        switch (key)
        {
            case "undo": await Undo(); break;
            case "redo": await Redo(); break;
            case "delete": await DeleteRegion(); break;
            case "print": await Print(); break;
        }
        StateHasChanged();
    }

    public async ValueTask DisposeAsync()
    {
        pending?.Cancel();
        if (reference != null)
        {
            await JS.InvokeVoidAsync("worksheetPage.detach");
            reference.Dispose();
        }
        if (calculator != null) await calculator.DisposeAsync();
    }
}
