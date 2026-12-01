using Worksheet.Core;

internal static class DataPlotChecks
{
    public static void Run()
    {
        var definitions = new[] { "xs:=range(1,3)", "ys:=vec(2,4,8)", "data:=matrix(3,4,1,2,9,90,2,4,5,50,3,8,1,10)" }
            .Select((s, i) => new Region { Y = i, Formula = FormulaParser.ParseInteractive(s) }).ToArray();
        var r = new Region { Kind = "DataPlot", Y = 10, Plot = new() { Source = "Vectors", X = "xs", Y = "ys", Z = "ys", Color = "xs", Palette = "Heat" } };
        var sheet = Sheet.Blank() with { Regions = [.. definitions, r] };
        DataPlotData Compute(DataPlotSettings p) => Calculation.Run(sheet.Replace(r with { Plot = p }))[r.Id].Plot
            ?? throw new Exception("Missing computed plot.");
        var a = Compute(r.Plot);
        if (!a.X.SequenceEqual(new[] { 1d, 2d, 3d }) || !a.Y.SequenceEqual(new[] { 2d, 4d, 8d }) || a.Z?.Length != 3 || a.Color?.Length != 3)
            throw new Exception("Named vectors lost their ordered coordinates.");
        var columns = r.Plot with { Source = "Columns", Table = "data", X = "1", Y = "2", Z = "3", Color = "4" };
        var b = Compute(columns);
        if (!a.X.SequenceEqual(b.X) || !a.Y.SequenceEqual(b.Y) || !b.Z!.SequenceEqual(new[] { 9d, 5d, 1d }) || !b.Color!.SequenceEqual(new[] { 90d, 50d, 10d }))
            throw new Exception("Table columns lost their row correspondence.");
        var zero = DataPlotDrawing.Build(b, columns, new CameraState());
        var rotated = DataPlotDrawing.Build(b, columns, new CameraState(Yaw: 20));
        if (zero.Dots.SequenceEqual(rotated.Dots) || zero.Dots.Select(p => p.Color).Distinct().Count() != 3 ||
            !zero.Labels.Any(t => t.Label.Contains("Heat")) || zero.Dots.Count != 3)
            throw new Exception("Rotation, per-point color, scale or markers missing.");
        var sampled = Compute(new() { X = "t", Y = "t*t", Z = "", Color = "", Minimum = "0", Maximum = "2", Samples = 3 });
        if (!sampled.Y.SequenceEqual(new[] { 0d, 1d, 4d }) || sampled.Z != null || sampled.Color != null)
            throw new Exception("Sampled XY range did not evaluate at each t.");
        var bad = Calculation.Run(sheet.Replace(r with { Plot = r.Plot with { Color = "vec(1,2)" } }))[r.Id];
        if (!bad.Failed || !bad.Display.Contains("same nonzero length")) throw new Exception("Unequal plot vectors need a diagnostic.");
        var mixed = Calculation.Run(sheet.Replace(r with { Plot = r.Plot with {
            X = "vec(1 m, 2 s)", Y = "vec(0, 1)", Z = "", Color = "" } }))[r.Id];
        if (!mixed.Failed || !mixed.Display.Contains("compatible units")) throw new Exception("Dimensionally mixed plot axis was accepted.");
        var unitSample = Compute(new() { Minimum = "0 s", Maximum = "2 s", X = "t", Y = "t/(1 s)", Samples = 3 });
        if (unitSample.Units[0] != "s" || unitSample.Units[1] != "" || !unitSample.X.SequenceEqual(new[] { 0d, 1d, 2d }))
            throw new Exception("Sampled parameter dimensions were lost.");
        using var stream = new MemoryStream();
        SheetFile.Write(sheet, stream); stream.Position = 0;
        var reopened = SheetFile.Read(stream, ".wmws");
        if (reopened.Regions[^1].Plot != r.Plot || Calculation.Run(reopened)[r.Id].Plot?.X.Length != 3)
            throw new Exception("Native plot settings did not round trip.");
    }
}
