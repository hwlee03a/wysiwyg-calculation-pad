using Worksheet.Core.Units;

if (args.Length > 0)
{
    foreach (var path in args)
    {
        var sheet = Worksheet.Core.SheetFile.Read(path);
        var answers = Worksheet.Core.Calculation.Run(sheet);
        Console.WriteLine($"{Path.GetFileName(path)}: {sheet.Regions.Length} regions");
        foreach (var r in sheet.Ordered())
            if (answers.TryGetValue(r.Id, out var a))
                Console.WriteLine($"  ({r.X},{r.Y}) {r.Kind} {(a.Failed ? "Uncalculated" : "OK")}  {a.Display}");
    }
    return 0;
}

var checks = new (string Name, Action Run)[]
{
    ("Bundled example worksheets recalculate when their inputs change", ExampleChecks.Run),
    ("Matrix-valued functions, unit-aware vectors, ranges and arithmetic", MatrixChecks.Calculations),
    ("Excel ranges, CSV round trips and coordinate-preserving matrix resize", MatrixChecks.Tables),
    ("Real polynomial roots, Newton convergence and bracketed roots", EquationSolverChecks.Run),
    ("Inverse, trigonometric and repeated integration formulas", WorksheetCalculusTableChecks.Run),
    ("Coupled linear and nonlinear systems", NumericalSystemsChecks.Systems),
    ("Closed constraints and local minimization", NumericalSystemsChecks.Optimization),
    ("Adaptive integration of coupled states", NumericalSystemsChecks.Ode),
    ("Primitive rules, quadrature, numerical derivatives and substitution display", CalculusChecks.Run),
    ("XY and XYZ data, axes and selectable color scales", DataPlotChecks.Run),
    ("Advanced worksheet entry, ordered bindings and native persistence", AdvancedWorksheetChecks.Run),
    ("Pressure divided by force has dimensions of inverse area", () =>
    {
        var area = Dimension.LengthBase.Pow(2);
        var force = Dimension.MassBase * Dimension.LengthBase / Dimension.TimeBase.Pow(2);
        var pressure = force / area;
        Require(pressure == new Dimension(-1, 1, -2, 0, 0, 0, 0));
        Require(pressure / force == Dimension.LengthBase.Pow(-2));
        Require(pressure * area == force);
    }),
    ("All seven SI dimensions compose and cancel independently", () =>
    {
        var combined = Dimension.LengthBase * Dimension.MassBase.Pow(2)
            * Dimension.TimeBase.Pow(3) * Dimension.CurrentBase.Pow(4)
            * Dimension.TemperatureBase.Pow(5) * Dimension.AmountBase.Pow(6)
            * Dimension.LuminousIntensityBase.Pow(7);
        Require(combined == new Dimension(1, 2, 3, 4, 5, 6, 7));
        Require(combined / combined == Dimension.Dimensionless);
        Require(combined.Pow(0) == default);
    }),
    ("Boundary exponents either cancel correctly or report overflow", () =>
    {
        var min = Dimension.LengthBase.Pow(int.MinValue);
        Require(min / min == Dimension.Dimensionless);
        Throws<OverflowException>(() => min.Pow(-1));
        Throws<OverflowException>(() => _ = Dimension.LengthBase.Pow(int.MaxValue) * Dimension.LengthBase);
        Throws<OverflowException>(() => _ = min / Dimension.LengthBase);
    }),
    ("Pressure surface has expected values, size, and triangle winding", SurfaceChecks.Pressure),
    ("Nonfinite samples leave holes in the surface", SurfaceChecks.Holes),
    ("Invalid bounds and grid sizes are rejected before evaluation", SurfaceChecks.InvalidInputs),
    ("Cancellation interrupts evaluation and function errors reach the caller", SurfaceChecks.Interruption),
    ("Rational powers of unit-bearing quantities and the rectangular integral", UnitPowerChecks.Run),
    ("Engineering catalog, unit completion and temperature roles", WorksheetCases.UnitsAndTemperatures),
    ("Duration and engineering aliases in formulas, results and completion", WorksheetCases.UnitAliases),
    ("Ordered bindings, function capture and typed units", WorksheetCases.WorksheetOrder),
    ("Shared subtree editing preserves definitions, unit identity and the previous tree", WorksheetCases.EditExpression),
    ("Interactive operators, literal XOR and legacy powers round trip", InteractiveMathChecks.Operators),
    ("Scripted names preserve declaration, completion and file identity", InteractiveMathChecks.ScriptBindings),
    ("Shared insert commands retain operands and select editable slots", InteractiveMathChecks.Commands),
    ("Exact symbolic operations and domain preservation", WorksheetCases.Symbolic),
    ("Worksheet and camera round trip with recalculated surface", WorksheetCases.SurfaceAndFile),
    ("SMath nested areas retain absolute bounds, parent links and hidden definitions", AreaChecks.Import),
    ("Native v1 retained SMath area XML upgrades without duplicating nested regions", AreaChecks.LegacyArea),
    ("Grouping, copying and moving nested areas preserves hidden children and valid parent links", AreaChecks.EditAreas),
    ("Nested collapse maps visible coordinates reversibly and persists native worksheet state", AreaChecks.LayoutAndPersistence),
    ("Cross-host grouped-unit worksheet imports, reopens and recalculates", SMathImportChecks.SharedFixture),
    ("SMath postfix groups in inputs and contracts enforce valid arities", SMathImportChecks.Brackets),
    ("SMath contract warnings preserve quantities and broken definitions shadow earlier bindings", SMathImportChecks.FailedContractAndInput),
    ("Valid SMath display units are retried when dependent dimensions change", SMathImportChecks.RetryDisplayUnit),
    ("SMath result references and display settings survive native round trips and recalculate", SMathImportChecks.ReferencesAndDisplay),
    ("SMath XML, packed LZW and ZIP import, edits and unsupported regions", WorksheetCases.Import),
};

int failures = 0;
foreach (var check in checks)
{
    try
    {
        check.Run();
        Console.WriteLine($"PASS  {check.Name}");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"FAIL  {check.Name}: {ex}");
        failures++;
    }
}
Console.WriteLine($"{checks.Length - failures}/{checks.Length} passed");
return failures == 0 ? 0 : 1;

internal partial class Program
{
    internal static void Require(bool condition, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
            throw new InvalidOperationException(expression);
    }

    internal static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }
}
