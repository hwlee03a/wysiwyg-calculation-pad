using System.Globalization;

namespace Worksheet.Core;

public sealed record DataPlotSettings
{
    public string Source { get; init; } = "Sample";
    public string Table { get; init; } = "";
    public string X { get; init; } = "t";
    public string Y { get; init; } = "sin(t)";
    public string Z { get; init; } = "";
    public string Color { get; init; } = "";
    public string Minimum { get; init; } = "0";
    public string Maximum { get; init; } = "6.283185307";
    public int Samples { get; init; } = 65;
    public string Style { get; init; } = "Both";
    public string Palette { get; init; } = "Viridis";
}

public sealed record DataPlotData(double[] X, double[] Y, double[]? Z, double[]? Color, string[] Units);

public static class DataPlots
{
    public static readonly string[] Sources = ["Sample", "Vectors", "Columns"];
    public static readonly string[] Styles = ["Points", "Line", "Both"];
    public static readonly string[] Palettes = ["Viridis", "Heat", "CoolWarm"];
    public static void Validate(DataPlotSettings? settings)
    {
        if (settings == null || !Sources.Contains(settings.Source) || !Styles.Contains(settings.Style) ||
            !Palettes.Contains(settings.Palette) || settings.Samples is < 2 or > 4096 ||
            new[] { settings.X, settings.Y, settings.Z, settings.Color, settings.Table, settings.Minimum, settings.Maximum }
                .Any(s => s == null || s.Length > 16384))
            throw new InvalidDataException("Choose a valid plot source, style, color scale and 2 to 4096 samples.");
    }

    public static DataPlotData Calculate(Region region, Scope scope, CancellationToken token)
    {
        var p = region.Plot;
        Validate(p);
        string[] expressions = [p.X, p.Y, p.Z, p.Color];
        var inputs = new Quantity[]?[4];
        var scalar = new Evaluator(token);
        MatrixValue Matrix(string source)
        {
            if (!MatrixMath.TryEvaluate(FormulaParser.ParseInteractive(source), scope, token, out var m, out _) || m == null)
                throw new MathError("Expected a vector or matrix for " + source + ".");
            return m;
        }

        if (p.Source == "Sample")
        {
            var min = scalar.Value(FormulaParser.ParseInteractive(p.Minimum), scope);
            var max = scalar.Value(FormulaParser.ParseInteractive(p.Maximum), scope);
            if (!Compatible(min, max) || min.Value >= max.Value) throw new MathError("Sample range needs increasing bounds with compatible units.");
            var formulas = expressions.Select((s, i) => i >= 2 && string.IsNullOrWhiteSpace(s) ? null : FormulaParser.ParseInteractive(s)).ToArray();
            for (int k = 0; k < 4; k++) if (formulas[k] != null) inputs[k] = new Quantity[p.Samples];
            for (int i = 0; i < p.Samples; i++)
            {
                token.ThrowIfCancellationRequested();
                double f = (double)i / (p.Samples - 1);
                var local = scope.Set("t", new(new Quantity((1 - f) * min.Value + f * max.Value, min.Dim, min.Absolute, min.InformationPower, min.Preferred)));
                for (int k = 0; k < 4; k++)
                    if (formulas[k] is { } expr) inputs[k]![i] = new Evaluator(token).Value(expr, local);
            }
        }
        else
        {
            var table = p.Source == "Columns" ? Matrix(p.Table) : null;
            for (int k = 0; k < 4; k++)
            {
                token.ThrowIfCancellationRequested();
                if (k >= 2 && string.IsNullOrWhiteSpace(expressions[k])) continue;
                if (table != null)
                {
                    if (!int.TryParse(expressions[k], NumberStyles.None, CultureInfo.InvariantCulture, out int col) || col < 1 || col > table.Columns)
                        throw new MathError($"Choose a column from 1 to {table.Columns} for {new[] { "X", "Y", "Z", "Color" }[k]}.");
                    inputs[k] = Enumerable.Range(0, table.Rows).Select(row => table.Cells[row * table.Columns + col - 1]).ToArray();
                }
                else
                {
                    var m = Matrix(expressions[k]);
                    if (m.Rows != 1 && m.Columns != 1) throw new MathError("Each coordinate or color expression must be a row or column vector.");
                    inputs[k] = m.Cells;
                }
            }
        }
        var axes = new double[]?[4];
        var units = new string[4];
        for (int k = 0; k < 4; k++)
        {
            units[k] = "";
            if (inputs[k] is not { } series) continue;
            if (series.Length != inputs[0]!.Length || series.Length == 0) throw new MathError("All plot vectors must have the same nonzero length.");
            var first = series[0];
            var unit = first.Preferred is { } id ? Catalog.Lookup(id) : null;
            if (unit != null && (unit.Dim != first.Dim || unit.InformationPower != first.InformationPower || unit.Absolute != first.Absolute || unit.Constant)) unit = null;
            var symbol = Catalog.DimensionText(first.Dim);
            units[k] = unit?.Symbol ?? (symbol == "1" ? "" : symbol);
            if (unit == null && first.InformationPower != 0) units[k] = (units[k].Length == 0 ? "" : units[k] + "·") + (first.InformationPower == 1 ? "bit" : $"bit^{first.InformationPower}");
            var coords = new double[series.Length];
            for (int i = 0; i < series.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                if (!Compatible(first, series[i])) throw new MathError("Use compatible units within each plot coordinate or color vector.");
                coords[i] = unit == null ? series[i].Value : (series[i].Value - unit.Offset) / unit.Scale;
                if (!double.IsFinite(coords[i])) throw new MathError("Plot coordinate exceeds the finite range.");
            }
            axes[k] = coords;
        }
        return new(axes[0]!, axes[1]!, axes[2], axes[3], units);
    }

    private static bool Compatible(Quantity a, Quantity b) =>
        a.Dim == b.Dim && a.InformationPower == b.InformationPower && a.Absolute == b.Absolute;
}
