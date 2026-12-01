using Worksheet.Core;
using static Program;

internal static class ExampleChecks
{
    public static void Run()
    {
        var files = WorksheetExamples.All.Select(e => e.FileName).ToHashSet();
        Require(files.Count == WorksheetExamples.All.Count);
        foreach (var entry in WorksheetExamples.All)
        {
            var sheet = WorksheetExamples.Open(entry);
            var fresh = WorksheetExamples.Open(entry);
            Require(sheet.DocumentId != fresh.DocumentId && !sheet.Regions.Select(r => r.Id).Intersect(fresh.Regions.Select(r => r.Id)).Any());
            Require(sheet.Ordered().First().Kind == "Note");
            var defaults = Calculation.Run(sheet);
            Require(defaults.Values.All(a => !a.Failed && a.Warning == null), entry.Title);

            var (input, replacement) = entry.FileName switch
            {
                "Pressure.sm" => ("area", "area := 40 cm²"),
                "UnitConversions.wmws" => ("pumpRate", "pumpRate := 3 L/s"),
                "EquationSolving.wmws" => ("target", "target := 16"),
                "Calculus.wmws" => ("elapsed", "elapsed := 3 s"),
                "PiecewiseFunctions.wmws" => ("extension", "extension := -2 mm"),
                "MatrixDataPlots.wmws" => ("survey", ""),
                "Oscillator.wmws" => ("amplitude", "amplitude := 2"),
                _ => throw new InvalidOperationException("Add an input change for " + entry.Title)
            };
            var definition = sheet.Regions.Single(r => r.Formula.Op == ":=" && r.Formula.A.Text == input);
            var changed = entry.FileName == "MatrixDataPlots.wmws"
                ? MatrixGrid.Replace(definition.Formula, MatrixGrid.Edit(definition.Formula.B, 3, 3, "80"))
                : ExpressionEdit.Bind(sheet, definition, [], FormulaParser.ParseInteractive(replacement));
            sheet = sheet.Replace(definition with { Formula = changed });
            using var stream = new MemoryStream();
            SheetFile.Write(sheet, stream);
            var results = Calculation.Run(SheetFile.Read(stream, ".wmws"));
            Require(results.Values.All(a => !a.Failed && a.Warning == null), entry.Title);
            bool Shows(string value) => results.Values.Any(a => a.Display == value);
            switch (entry.FileName)
            {
                case "Pressure.sm": Require(Shows("0.5 MPa")); break;
                case "UnitConversions.wmws": Require(Shows("180 L/min") && Shows("1 min")); break;
                case "EquationSolving.wmws":
                    var roots = results.Values.Single(a => a.Matrix != null).Matrix!;
                    Require(roots.Cells.Select(q => q.Value).SequenceEqual([-4d, 4]) && Shows("4"));
                    break;
                case "Calculus.wmws":
                    Require(results.Values.Count(a => a.Display == "27 m") == 2);
                    Require(results.Values.Any(a => a.Value is { } q && Math.Abs(q.Value - 18) < 1e-7 && a.Display.EndsWith("m/s²")));
                    Require(results.Values.Any(a => a.Primitive != null));
                    break;
                case "PiecewiseFunctions.wmws": Require(Shows("0 N")); break;
                case "MatrixDataPlots.wmws":
                    Require(Shows("35") && results.Values.Single(a => a.Plot?.Z != null).Plot!.Color!.Max() == 80);
                    break;
                case "Oscillator.wmws":
                    Require(Shows("2.0000") && results.Values.Single(a => a.Plot != null).Plot!.Y[0] == 2);
                    break;
            }
        }
    }
}
