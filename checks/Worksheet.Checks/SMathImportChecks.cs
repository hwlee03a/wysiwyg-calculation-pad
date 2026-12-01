using System.Text;
using System.Xml.Linq;
using Worksheet.Core;
using static Program;

internal static class SMathImportChecks
{
    private static string Operand(string value) => $"<e type='operand'>{value}</e>";
    private static string Unit(string symbol) => $"<e type='operand' style='unit'>{symbol}</e>";
    private static string Op(string value) => $"<e type='operator' args='2'>{value}</e>";
    private const string Round = "<e type='bracket'>(</e>";
    private static string MathRegion(string input, string afterInput = "", string settings = "") =>
        $"<math {settings}><input>{input}</input>{afterInput}</math>";
    private static string Contract(string tokens) => $"<contract>{tokens}</contract>";
    private static string Result(string action, string value) => $"<result action='{action}'>{Operand(value)}</result>";
    private static Sheet Read(string xml)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return SheetFile.Read(stream, ".sm");
    }
    private static Sheet Import(params string[] regions)
    {
        var rows = string.Concat(regions.Select((r, index) => $"<region top='{index * 40}'>{r}</region>"));
        return Read($"""
            <worksheet xmlns="http://smath.info/schemas/worksheet/1.0">
              <settings><calculation><precision>4</precision><exponentialThreshold>5</exponentialThreshold>
                <trailingZeros>false</trailingZeros><significantDigitsMode>false</significantDigitsMode></calculation></settings>
              <regions type="content">{rows}</regions>
            </worksheet>
            """);
    }
    private static Sheet Reopen(Sheet sheet)
    {
        using var stream = new MemoryStream();
        SheetFile.Write(sheet, stream);
        return SheetFile.Read(stream, ".wmws");
    }
    private static string GroupedDivision(string bracket) =>
        Operand("48") + Operand("12") + Operand("3") + Op("/") + bracket + Op("/");

    public static void Brackets()
    {
        foreach (var bracket in new[] { Round, "<e type='bracket' args='1'>(</e>" })
        {
            foreach (var (groupInput, groupUnit) in new[] { (true, false), (false, true), (true, true) })
            {
                var magnitude = groupInput ? GroupedDivision(bracket) : Operand("12");
                var sheet = Import(MathRegion(magnitude + Unit("m") + Op("*"), Contract(Unit("m") + (groupUnit ? bracket : ""))));
                var row = sheet.Regions.Single();
                Require(row.Kind == "Math");
                if (groupInput)
                {
                    var division = row.Formula.A;
                    Require(division.Op == "frac" && division.B.Op == "round" && division.B.A.Op == "frac");
                }
                Require(row.ImportDisplay?.UnitExpression?.Op == (groupUnit ? "round" : "unit"));
                var answer = Calculation.Run(sheet)[row.Id];
                Require(!answer.Failed && answer.Value?.Value == 12 && answer.Value?.Dim == Catalog.Get("m").Dim);
            }
        }
        foreach (var malformed in new[] {
            Round, Operand("1") + "<e type='bracket'>[</e>", Operand("1") + "<e type='bracket' args='0'>(</e>",
            Operand("1") + Operand("2") + "<e type='bracket' args='2'>(</e>",
            Operand("1") + "<e type='bracket' args='word'>(</e>",
            Operand("1") + "<e type='function'>sin</e>",
            Operand("1") + Operand("2") + "<e type='operator'>+</e>"
        })
        {
            var sheet = Import(MathRegion(malformed));
            var row = sheet.Regions.Single();
            Require(row.Kind == "Unsupported" && !string.IsNullOrWhiteSpace(row.Text));
            Require(Calculation.Run(sheet)[row.Id].Failed);
        }
    }

    public static void FailedContractAndInput()
    {
        string definition = Operand("reach") + Operand("3") + Unit("m") + Op("*") + Op(":");
        string use = Operand("reach") + Operand("2") + Op("*");
        var sheet = Import(MathRegion(definition, Contract(Unit("unlistedLength"))), MathRegion(use),
            MathRegion(Operand("reach") + Operand("9") + "<e type='operator' args='1'>unreadable</e>" + Op(":"),
                "<description lang='eng'><p>Keep this explanation.</p></description>"), MathRegion(use));
        foreach (var doc in new[] { sheet, Reopen(sheet) })
        {
            var rows = doc.Regions;
            var answers = Calculation.Run(doc);
            var fallback = rows[0];
            Require(fallback.Kind == "Math" && fallback.Formula.Op == ":=" && fallback.Unit == "");
            Require(fallback.ImportDisplay?.UnitWarning?.Contains("unlistedLength", StringComparison.Ordinal) == true);
            Require(fallback.ImportDisplay?.RequestedUnit?.Contains("unlistedLength", StringComparison.Ordinal) == true);
            Require(!answers[fallback.Id].Failed && answers[fallback.Id].Display == "3 m");
            Require(answers[rows[1].Id].Display == "6 m");
            var corrected = fallback.WithUnit("cm");
            Require(corrected.ImportDisplay is { UnitWarning: null, RequestedUnit: null, UnitExpression: null });
            Require(Calculation.Run(doc.Replace(corrected))[fallback.Id].Display == "300 cm");
            Require(rows[2].Kind == "Unsupported" && answers[rows[2].Id].Failed);
            Require(rows[2].UnsupportedDescription == "Keep this explanation.");
            var blocked = answers[rows[3].Id];
            Require(blocked.Failed && blocked.Display.Contains("unreadable", StringComparison.Ordinal));
        }
    }

    public static void RetryDisplayUnit()
    {
        foreach (var (original, requested, edited, expected, converted) in new[]
        {
            ("m", "°C", "reading := 32 °F", "1 m", "0 °C"),
            ("bit", "m", "reading := 1 m", "1 bit", "1 m")
        })
        {
            string definition = Operand("reading") + Operand("1") + Unit(original) + Op("*") + Op(":");
            var sheet = Import(MathRegion(definition, Contract(Unit(requested))), MathRegion(Operand("reading")));
            var row = sheet.Regions[0];
            var dependent = sheet.Regions[1];
            var answers = Calculation.Run(Reopen(sheet));
            var warning = answers[row.Id];
            Require(!warning.Failed && warning.Display == expected && !string.IsNullOrWhiteSpace(warning.Warning));
            Require(!answers[dependent.Id].Failed && answers[dependent.Id].Value == warning.Value);
            Require(row.ImportDisplay?.UnitExpression?.Op == "unit" && row.ImportDisplay.UnitWarning == null);
            var changed = sheet.Replace(row with { Formula = FormulaParser.Parse(edited) });
            var recalculated = Calculation.Run(Reopen(changed));
            Require(recalculated[row.Id].Display == converted && recalculated[row.Id].Warning == null);
            Require(recalculated[dependent.Id].Value == recalculated[row.Id].Value);
        }
    }

    public static void SharedFixture()
    {
        var sheet = SheetFile.Read(Path.Combine(AppContext.BaseDirectory, "Fixtures", "grouped-units.sm"));
        var rows = sheet.Regions;
        Require(rows.Select(row => row.Kind).SequenceEqual(["Note", "Math", "Math", "Math", "Math", "Unsupported"]));
        var answers = Calculation.Run(sheet);
        Require(!rows[1].ShouldShowResult(answers[rows[1].Id]));
        Require(answers[rows[2].Id].Value?.Value == 6 && answers[rows[2].Id].Display.Contains("21.6", StringComparison.Ordinal));
        Require(answers[rows[2].Id].Display.EndsWith("km/(h/rad)", StringComparison.Ordinal));
        Require(rows[3].ImportDisplay?.UnitWarning != null && answers[rows[3].Id].Value?.Value == 6);
        Require(answers[rows[4].Id].Failed && answers[rows[4].Id].Display.Contains("missingInput", StringComparison.Ordinal));
        var changed = sheet.Replace(rows[1] with { Formula = FormulaParser.Parse("distance := 48 m") });
        var recalculated = Calculation.Run(Reopen(changed));
        Require(recalculated[rows[2].Id].Display.Contains("43.2", StringComparison.Ordinal));
        Require(recalculated[rows[3].Id].Value?.Value == 12);
    }

    public static void ReferencesAndDisplay()
    {
        var unit = Unit("kN") + Unit("m") + Op("*") + Unit("rad") + Unit("s") + Op("/") + Round + Op("/");
        var sheet = Import("<text><p>Calibration run</p></text>",
            MathRegion(Operand("gain") + GroupedDivision(Round) + Op(":")),
            MathRegion(Operand("sample") + Operand("gain") + Unit("kN") + Op("*") + Unit("m") + Op("*") + Unit("s") + Op("*") + Op(":")),
            MathRegion(Operand("pair") + Operand("sample") + Operand("2") + Op("*") + Op(":")),
            MathRegion(Operand("sample"), Contract(unit) + Result("numeric", "777")),
            MathRegion(Operand("pair"), Contract(unit) + Result("numeric", "888"), "decimalPlaces='2' trailingZeros='true'"));
        Require(sheet.Regions.Count(r => r.Kind == "Note") == 1 && sheet.Regions.Count(r => r.Kind == "Math") == 5);
        foreach (var doc in new[] { sheet, Reopen(sheet) })
        {
            var rows = doc.Regions;
            var answers = Calculation.Run(doc);
            Require(rows[1].ImportDisplay?.ResultAction == null && !rows[1].ShouldShowResult(answers[rows[1].Id]));
            for (int i = 4; i <= 5; i++)
            {
                var row = rows[i];
                var display = row.ImportDisplay ?? throw new InvalidOperationException("Missing SMath display metadata.");
                Require(display is { ResultAction: "numeric", ExponentialThreshold: 5, SignificantDigits: false });
                Require(display.Precision == (i == 4 ? 4 : 2) && display.TrailingZeros == (i == 5));
                Require(display.UnitExpression?.Op == "frac" && display.UnitExpression.B.Op == "round");
                var reference = XElement.Parse(row.ImportedXml!).Descendants().Single(e => e.Name.LocalName == "result");
                Require(reference.Value == (i == 4 ? "777" : "888"));
                Require(row.ShouldShowResult(answers[row.Id]));
                Require(answers[row.Id].Display == (i == 4 ? "12 kN·m/(rad/s)" : "24.00 kN·m/(rad/s)"));
            }
            var edited = doc.Replace(rows[1] with { Formula = FormulaParser.Parse("gain := 1/3") });
            var recalculated = Calculation.Run(Reopen(edited));
            Require(recalculated[rows[4].Id].Display == "0.3333 kN·m/(rad/s)");
            Require(recalculated[rows[5].Id].Display == "0.67 kN·m/(rad/s)");
        }

        var powered = Import(MathRegion(Operand("5") + Unit("m") + Operand("2") + Op("^") + Op("*"),
            Contract(Unit("m") + Operand("2") + Op("^"))));
        var area = powered.Regions.Single();
        Require(area.ImportDisplay?.UnitExpression?.Op == "^" && Calculation.Run(powered)[area.Id].Display == "5 m²");

        var exponent = Import(MathRegion(Operand("567891"), "<result/>"));
        var number = exponent.Regions.Single();
        Require(number.ImportDisplay?.ResultAction == "");
        Require(Calculation.Run(exponent)[number.Id].Display == "5.6789E+5");

        const string legacy = """
            {"formatId":"wmws","schemaVersion":1,"catalogVersion":1,"documentId":"ea3a91ea-b210-4cc4-921e-8eff79f1516c",
             "page":{"widthMm":210,"heightMm":297,"marginMm":8.5},"regions":[
                {"kind":"Math","id":"bd98bb7a-ec3b-4b99-bba5-7aa4727ac61e","x":10,"y":20,"width":0,"height":0,
                 "text":"","mode":"Numeric","variable":"x","importedXml":null,
                 "surface":{"xMin":"-1","xMax":"1","yMin":"-1","yMax":"1","xUnit":"1","yUnit":"1","zUnit":"1",
                   "samples":65,"xDisplay":"","yDisplay":"","zDisplay":""},
                 "camera":{"yaw":-45,"pitch":30,"width":3.8,"panX":0,"panY":0},
                 "unit":"1","formula":{"op":"^","text":"","args":[
                    {"op":"number","text":"3","args":[]},{"op":"number","text":"2","args":[]}]}}
            ]}
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(legacy));
        var old = SheetFile.Read(stream, ".wmws");
        var oldRow = old.Regions.Single();
        var oldLayout = new AreaLayout(old);
        Require(oldRow.AreaId == null && !oldRow.Collapsed && oldLayout.IsVisible(oldRow));
        Require(oldLayout.DisplayY(oldRow.Y) == oldRow.Y && oldLayout.LogicalY(oldRow.Y) == oldRow.Y);
        var oldAnswer = Calculation.Run(old)[oldRow.Id];
        Require(oldRow.ImportDisplay == null && oldRow.ShouldShowResult(oldAnswer) && oldAnswer.Value?.Value == 9);
    }
}
