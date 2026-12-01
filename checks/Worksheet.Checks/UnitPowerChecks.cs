using Worksheet.Core;
using Worksheet.Core.Units;
using static Program;

internal static class UnitPowerChecks
{
    public static void Run()
    {
        var oneThird = new Evaluator().Value(FormulaParser.ParseInteractive("1/3"), Scope.Empty);
        var scope = Scope.Empty.Set("third", new(oneThird));
        Quantity Evaluate(string text) => new Evaluator().Value(FormulaParser.ParseInteractive(text), scope);
        foreach (var (formula, target, expected) in new[]
        {
            ("(4 m²)**(3/2)", "", "8 m³"),
            ("(4 m)**1.5", "", "8 m^(3/2)"),
            ("(1 m)**(0.1+0.2)", "", "1 m^(3/10)"),
            ("(-8 m³)**abs(-third)", "", "-2 m"),
            ("(4 m)**(6/4)", "cm^(3/2)", "8000 cm^(3/2)"),
            ("sqrt(4 m)*sqrt(9 m)", "", "6 m"),
            ("sqrt(4 m)+(9 m)**0.5", "", "5 m^(1/2)"),
            ("(4 m/s)**(-1/2)", "(s/m)^(1/2)", "0.5 (s/m)^(1/2)"),
            ("(-8 m³)**third", "", "-2 m"),
            ("(-8 m³)**(2/3)", "", "4 m²"),
            ("((-8 m)**(1/3))**3", "", "-8 m"),
            ("(8 bit)**(1/3)", "", "2 bit^(1/3)"),
            ("(4 ΔK)**(1/2)", "ΔK^(1/2)", "2 ΔK^(1/2)"),
            ("((4 m)**(1/2)) / ((4 m)**(1/2))", "", "1")
        })
            Require(UnitDisplay.Format(Evaluate(formula), target) == expected, formula);

        foreach (var invalid in new[] { "(-8 m)**ln(2)", "sqrt(-1 m)", "(4 m)**(1 m)", "(20 °C)**0.5",
                                        "sqrt(4 m)+sqrt(4 s)", "(0 m)**(-1/2)", "(1 m)**(1/0)" })
            Throws<MathError>(() => Evaluate(invalid));

        // Multiplication, addition and unit conversion retain reduced dimensions past
        // the presentation layer, including information and all seven SI components.
        var third = new UnitPower(1, 3);
        var all = new Dimension(1, 2, 3, 4, 5, 6, 7);
        Require(all.Pow(third).Pow(3) == all);
        Require(new UnitPower(2, -4) + new UnitPower(1, 2) == default);
        var info = Evaluate("sqrt(4 bit*m)");
        Require(UnitDisplay.Format(info, "") == "2 bit^(1/2)·m^(1/2)");
        var labelUnit = UnitDisplay.Resolve("bit^(1/2)·m^(1/2)");
        Require(labelUnit.Dim == info.Dim && labelUnit.InformationPower == info.InformationPower);
        Require(Evaluate("(1 m)**(1/100000003)").Dim.Length == new UnitPower(1, 100000003));
        var close = new UnitPower(int.MaxValue - 1, int.MaxValue);
        Require(close / close == 1);
        Throws<OverflowException>(() => _ = new UnitPower(1, int.MaxValue) * new UnitPower(1, 2));
        var fractionalUnit = FormulaParser.Parse("cm^(3/2)");
        Require(UnitDisplay.Resolve(UnitDisplay.FromExpression(fractionalUnit)).Dim == Dimension.LengthBase.Pow(new UnitPower(3, 2)));

        var worksheet = Sheet.Blank() with { Regions = [
            WorksheetCases.MathRow("c := sqrt(4 m)"), WorksheetCases.MathRow("f(t) := c*t", y: 50),
            WorksheetCases.MathRow("exactint(f(t),t,0,1)", "cm^(1/2)", 100)
        ] };
        using var saved = new MemoryStream();
        SheetFile.Write(worksheet, saved);
        var result = Calculation.Run(SheetFile.Read(saved, ".wmws"))[worksheet.Regions[^1].Id];
        Require(result.Display == "10 cm^(1/2)", result.Display);

        const string h = "(1 m)/(4*π)*quad(quad(1/(u**2+v**2+(1 m)**2)**(3/2),v,0 m,1 m),u,0 m,1 m)";
        var integral = Evaluate(h);
        Require(integral.Dim == default && integral.InformationPower == 0 && Math.Abs(integral.Value - 1.0/24) < 1e-12);
    }
}
