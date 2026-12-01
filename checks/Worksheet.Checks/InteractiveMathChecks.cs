using Worksheet.Core;
using static Program;

internal static class InteractiveMathChecks
{
    private static Expr Parse(string source) => FormulaParser.ParseInteractive(source);
    private static double Value(Expr expression) => new Evaluator().Value(expression, Scope.Empty).Value;

    public static void Operators()
    {
        foreach (var (source, op, value, hasBits) in new[]
        {
            ("5**3", "^", 125d, false), ("5³", "^", 125, false), ("5^3", "xor", 6, true),
            ("1+(5^3)", "+", 7, true), ("-1^3", "xor", -4, true),
            ("-2147483648^2147483647", "xor", -1, true), ("2**3**2", "^", 512, false),
            ("[(2+4) / {1+2}]", "square", 2, false), ("(2+4) /// (1+2)", "skew", 2, false),
            ("(2+4) // (1+2)", "frac", 2, false)
        })
        {
            var tree = Parse(source);
            var restored = Parse(tree.Source());
            Require(restored.Source() == tree.Source());
            Require(restored.Op == op && restored.HasBitOperation == hasBits && Value(restored) == value);
        }
        foreach (string invalid in new[] { "2.25^1", "2 m^1", "2 bit^1", "2147483648^0", "-2147483649^0" })
            Throws<MathError>(() => Value(Parse(invalid)));
        Require(Value(FormulaParser.Parse("5^3")) == 125);
        Require(Value(Parse(Expr.Bin("^", Expr.Num("-5"), Expr.Num("2")).Source())) == 25);
        Require(UnitDisplay.Resolve("m^2").Dim == Catalog.Get("m").Dim.Pow(2));
        var changed = ExpressionEdit.Replace(Parse("1+(5^3)"), [1, 0], Parse("5**3"));
        Require(!changed.HasBitOperation && Value(changed) == 126);

        Expr[] expressions = [FormulaParser.Parse("5^3"), Parse("5^3"), Parse("[{(6///3)}]"), Parse("6//3"), Parse("6/3")];
        var sheet = Sheet.Blank() with { Regions = expressions.Select(e => new Region { Formula = e }).ToArray() };
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wmws");
        try
        {
            SheetFile.Save(sheet, path);
            var restored = SheetFile.Read(path);
            for (int i = 0; i < expressions.Length; i++)
            {
                var actual = restored.Regions[i].Formula;
                Require(actual.Source() == expressions[i].Source() && actual.HasBitOperation == expressions[i].HasBitOperation);
                Require(Value(actual) == Value(expressions[i]));
            }
        }
        finally { File.Delete(path); }
    }

    public static void ScriptBindings()
    {
        string[] names = ["load", "load_{in}", "load_{out}", "T^{ref}_{in}", "T^{}_{in}", "T^{3}_{}", "T^{}_{}", "load_{in}max", "plain_name"];
        var rows = names.Select((name, i) => new Region { Y = i, Formula = Parse(name + ":=" + (i + 1)) }).ToList();
        rows.Add(new() { Y = 10, Formula = Parse("load_{in} := 3 m") });
        rows.AddRange(names.Select((name, i) => new Region { Y = 20 + i, Formula = Parse(name) }));
        var area = new Region { Y = 40, Formula = Parse("$load_{in} ** 2"), Unit = "m^2" };
        var volume = new Region { Y = 41, Formula = Parse("load_{in} ** 3"), Unit = "m^3" };
        rows.AddRange([area, volume]);
        var sheet = Sheet.Blank() with { Regions = rows.ToArray() };
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wmws");
        try
        {
            SheetFile.Save(sheet, path);
            var copy = SheetFile.Read(path);
            var results = Calculation.Run(copy);
            for (int i = 0; i < names.Length; i++)
            {
                var reference = copy.Regions[names.Length + 1 + i];
                Require(reference.Formula.Text == names[i]);
                Require(results[reference.Id].Value?.Value == (i == 1 ? 3 : i + 1));
            }
            Require(results[area.Id].Value?.Value == 9 && results[volume.Id].Value?.Value == 27);
            var edit = copy.Replace(rows[names.Length] with { Formula = Parse("load_{in} := 2 m") });
            var recalculated = Calculation.Run(edit);
            Require(recalculated[area.Id].Value?.Value == 4 && recalculated[volume.Id].Value?.Value == 8);
            Require(ExpressionEdit.VisibleVariables(copy, rows[1], "lo").SequenceEqual(["load"]));
            Require(ExpressionEdit.VisibleVariables(copy, area, "lo").SequenceEqual(["load", "load_{in}", "load_{in}max", "load_{out}"]));
        }
        finally { File.Delete(path); }
    }

    public static void Commands()
    {
        foreach (string name in new[] { "$load_{in}", "$load^{rated}_{in}max", "$load_{}_suffix", "load_factor" })
        {
            string sourceText = "2 + " + name + " / 3";
            int caret = sourceText.IndexOf("lo", StringComparison.Ordinal) + 2;
            var token = ExpressionEdit.CompletionToken(sourceText, caret);
            Require(token == (4, name.Length, "lo"));
            Require(sourceText.Remove(token.Start, token.Length).Insert(token.Start, "$load_{out}") == "2 + $load_{out} / 3");
        }
        Require(ExpressionEdit.CompletionToken("5^3", 3) == (3, 0, ""));
        var e = ExpressionEdit.Insert("1+e", 3, 0, "^");
        Require(e.Source == "1+e**?" && e.Start == 5 && e.Length == 1);
        Require(Math.Abs(Value(Parse(e.Source.Replace("?", "2"))) - (1 + Math.Exp(2))) < 1e-12);
        var sub = ExpressionEdit.Insert("load", 4, 0, "sub");
        Require(sub.Source == "load_{}" && sub.Start == 6 && sub.Length == 0);
        var both = ExpressionEdit.Insert("load_{in}", 9, 0, "scripts");
        Require(both.Source == "load^{}_{in}" && both.Start == 6 && both.Length == 0);
        var exponent = ExpressionEdit.Insert("$load_{in}", 10, 0, "^");
        Require(Parse(exponent.Source).A.Text == "load_{in}");
        foreach (var command in new[] { "round", "square", "brace" })
        {
            var group = ExpressionEdit.Insert("1+2", 0, 3, command);
            Require(Parse(group.Source).Op == command && group.Start == 1 && group.Length == 3);
        }
        string source = "(2+4)/(1+2)";
        foreach (string style in new[] { "skew", "frac", "/" })
        {
            source = ExpressionEdit.Insert(source, 0, source.Length, style).Source;
            Require(Parse(source).Op == style && Value(Parse(source)) == 2);
        }
        var inner = ExpressionEdit.Insert("a+sqrt(4)", 9, 0, "frac");
        Require(Parse(inner.Source).B.A.Op == "call");
    }
}
