using System.Text.Json;
using System.Text.Json.Serialization;

namespace Worksheet.Core;

public record CameraState(double Yaw = -45, double Pitch = 30, double Width = 3.8, double PanX = 0, double PanY = 0);
public record SurfaceSettings(string XMin = "-1", string XMax = "1", string YMin = "-1", string YMax = "1",
    string XUnit = "1", string YUnit = "1", string ZUnit = "1", int Samples = 65, string XDisplay = "", string YDisplay = "", string ZDisplay = "");
public sealed record SMathDisplay
{
    // null means no <result>; an empty string preserves a present result without an action.
    public string? ResultAction { get; init; }
    public int? Precision { get; init; }
    public int? ExponentialThreshold { get; init; }
    public bool TrailingZeros { get; init; }
    public bool SignificantDigits { get; set; }
    public Expr? UnitExpression { get; init; }
    public string? RequestedUnit { get; init; }
    public string? UnitWarning { get; init; }
    public bool ShowResult { get; init; }
}

public sealed record Region
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Kind { get; init; } = "Math";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Guid? AreaId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Collapsed { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public Expr Formula { get; init; } = new("hole", "?");
    public string Text { get; init; } = "";
    public string Unit { get; init; } = "";
    public string Mode { get; init; } = "Numeric";
    public bool ShowSubstitution { get; init; }
    public string ResultFormat { get; set; } = "General";
    public int Digits { get; set; } = 6;
    public DataPlotSettings Plot { get; set; } = new();
    public string Variable { get; init; } = "x";
    public string? ImportedXml { get; init; }
    [JsonIgnore] public string UnsupportedDescription { get; internal init; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SMathDisplay? ImportDisplay { get; init; }

    public bool ShouldShowResult(Answer answer) =>
        answer.Failed || Formula.Op != ":=" || ImportDisplay == null || ImportDisplay.ShowResult ||
        ImportDisplay.ResultAction != null || ImportDisplay.RequestedUnit != null || Unit.Length != 0;

    public Region WithUnit(string unit) => this with
    {
        Unit = unit,
        ImportDisplay = ImportDisplay is null ? null : ImportDisplay with
        {
            ShowResult = true, RequestedUnit = null, UnitWarning = null, UnitExpression = null
        }
    };

    public SurfaceSettings Surface { get; init; } = new();
    public CameraState Camera { get; init; } = new();
}
public sealed record PageSettings(double WidthMm = 210, double HeightMm = 297, double MarginMm = 8.5)
{
    [JsonIgnore] public double Width => WidthMm * 96 / 25.4;
    [JsonIgnore] public double Height => HeightMm * 96 / 25.4;
    [JsonIgnore] public double Margin => MarginMm * 96 / 25.4;
    public void Validate()
    {
        if (!double.IsFinite(WidthMm) || !double.IsFinite(HeightMm) || !double.IsFinite(MarginMm) ||
            WidthMm is < 25 or > 2000 || HeightMm is < 25 or > 2000 || MarginMm < 0 || 2 * MarginMm >= Math.Min(WidthMm, HeightMm))
            throw new InvalidDataException("Choose a valid paper size and margins inside the page.");
    }
}
public sealed record Sheet
{
    public Guid DocumentId { get; init; } = Guid.NewGuid();
    public PageSettings Page { get; init; } = new();
    public required string FormatId { get; init; }
    public required int SchemaVersion { get; init; }
    public required int CatalogVersion { get; init; }
    public required Region[] Regions { get; init; }
    public static Sheet Blank() => new() { FormatId = "wmws", SchemaVersion = 1, CatalogVersion = 1, Regions = [] };
    public IEnumerable<Region> Ordered() => Regions.OrderBy(r => r.Y).ThenBy(r => r.X).ThenBy(r => r.Id);
    public Sheet Replace(Region region) => this with { Regions = Regions.Select(r => r.Id == region.Id ? region : r).ToArray() };
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, MaxDepth = 200)]
[JsonSerializable(typeof(Sheet))]
internal partial class SheetJsonContext : JsonSerializerContext;

public static class SheetFile
{
    public static int SizeLimit(string extension) => extension.ToLowerInvariant() switch
    {
        ".wmws" => 64_000_000,
        ".sm" or ".smz" => SMathReader.Limit,
        _ => throw new InvalidDataException("Choose a .wmws, .sm or .smz worksheet.")
    };

    public static Sheet Read(string path)
    {
        using var file = File.OpenRead(path);
        return Read(file, Path.GetExtension(path));
    }

    // Decoders sniff archive headers and rewind. The caller owns the seekable stream.
    public static Sheet Read(Stream input, string extension)
    {
        int limit = SizeLimit(extension);
        if (!input.CanSeek) throw new ArgumentException("A seekable worksheet stream is required.", nameof(input));
        if (input.Length > limit) throw new InvalidDataException("Worksheet exceeds the supported file size.");
        input.Position = 0;
        if (!extension.Equals(".wmws", StringComparison.OrdinalIgnoreCase))
            return SMathReader.Read(input, extension);
        var sheet = JsonSerializer.Deserialize(input, SheetJsonContext.Default.Sheet) ?? throw new InvalidDataException("Empty worksheet.");
        Validate(sheet);
        var recovered = new List<Region>();
        bool upgraded = false;
        foreach (var original in sheet.Regions)
        {
            var region = original;
            if (region.Kind == "Unsupported" && SMathReader.RecoverArea(region) is { } area)
            {
                recovered.AddRange(area);
                upgraded = true;
                continue;
            }
            if (region.Kind == "Unsupported" && region.ImportedXml != null)
                region = region with { UnsupportedDescription = SMathReader.SavedDescription(region.ImportedXml) };
            recovered.Add(region);
        }
        sheet = sheet with { Regions = recovered.ToArray(), SchemaVersion = upgraded ? 2 : sheet.SchemaVersion };
        if (upgraded) Validate(sheet);
        return sheet;
    }

    public static void Write(Sheet sheet, Stream output)
    {
        Validate(sheet);
        JsonSerializer.Serialize(output, sheet, SheetJsonContext.Default.Sheet);
    }

    public static void Validate(Sheet sheet)
    {
        if (sheet.FormatId != "wmws" || sheet.SchemaVersion is not (1 or 2) || sheet.CatalogVersion != 1) throw new InvalidDataException("Unsupported worksheet or catalog version.");
        if (sheet.Page == null || sheet.DocumentId == Guid.Empty) throw new InvalidDataException("Invalid worksheet settings.");
        sheet.Page.Validate();
        var ids = new HashSet<Guid>();
        if (sheet.Regions == null || sheet.Regions.Length > 10000) throw new InvalidDataException("Invalid region list.");
        foreach (var r in sheet.Regions)
        {
            if (r == null || !ids.Add(r.Id) || r.Id == Guid.Empty || r.Kind is not ("Note" or "Math" or "Surface" or "Unsupported" or "Picture" or "Area" or "DataPlot")
              || r.Mode is not ("Numeric" or "Simplify" or "Expand" or "Factor" or "Differentiate")
              || r.ResultFormat is not ("General" or "Fixed" or "Scientific" or "Engineering") || r.Digits is < 0 or > 15
              || r.Camera == null || r.Surface == null || r.Unit == null || r.Variable == null || r.Text == null
              || new[] { r.X, r.Y, r.Width, r.Height }.Any(v => !double.IsFinite(v) || v < 0 || v > 1000000)
              || new[] { r.Camera.Yaw, r.Camera.Pitch, r.Camera.Width, r.Camera.PanX, r.Camera.PanY }.Any(v => !double.IsFinite(v))
              || r.Camera.Width <= 0 || r.Surface.Samples is < 2 or > 256)
                throw new InvalidDataException("Invalid worksheet region.");
            if ((r.Kind == "Area" || r.AreaId != null) && sheet.SchemaVersion < 2)
                throw new InvalidDataException("Areas require worksheet version 2.");
            if (r.Kind == "DataPlot") DataPlots.Validate(r.Plot);
            var s=r.Surface;
            if(new[]{s.XMin,s.XMax,s.YMin,s.YMax,s.XUnit,s.YUnit,s.ZUnit,s.XDisplay,s.YDisplay,s.ZDisplay}.Any(t=>t==null))
                throw new InvalidDataException("Missing surface settings.");
            if(r.Kind=="Surface")
            {
                foreach(var (source,target) in new[]{(s.XUnit,s.XDisplay),(s.YUnit,s.YDisplay),(s.ZUnit,s.ZDisplay)})
                    if(target.Length>0) UnitDisplay.AxisValue(0,source,target);
            }
            if (r.ImportDisplay is { } display)
            {
                if (display.Precision is < 0 or > 15 || display.ExponentialThreshold is < 0 or > 308)
                    throw new InvalidDataException("Invalid SMath result format.");
                if (display.UnitExpression is { } unitExpression) ValidateExpression(unitExpression);
            }
            ValidateExpression(r.Formula);
        }
        if (sheet.SchemaVersion == 2) _ = new AreaLayout(sheet);
    }
    internal static void ValidateExpression(Expr e, int depth = 0)
    {
        if (depth > 80 || e == null || e.Args == null || e.Text == null) throw new InvalidDataException("Invalid expression tree.");
        int arity = e.Op switch
        {
            "number" or "unit" or "name" or "variable" or "hole" => 0,
            "neg" or "round" or "square" or "brace" => 1,
            "+" or "-" or "*" or "/" or "frac" or "skew" or "xor" or "^" or ":=" or "and" or "==" or "!=" or "<" or ">" or "<=" or ">=" => 2,
            "call" => e.Args.Length,
            _ => -1
        };
        if (arity != e.Args.Length) throw new InvalidDataException("Unknown expression or missing operand.");
        if (e.Op == "unit") Catalog.Get(e.Text);
        if (e.Op == "number" && !double.TryParse(e.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _)) throw new InvalidDataException("Invalid numeric literal.");
        foreach (var a in e.Args) ValidateExpression(a, depth + 1);
    }
    public static void Save(Sheet sheet, string path)
    {
        if (!Path.GetExtension(path).Equals(".wmws", StringComparison.OrdinalIgnoreCase)) throw new IOException("Save the worksheet with the .wmws extension.");
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                Write(sheet, file);
                file.Flush(true);
            }
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
