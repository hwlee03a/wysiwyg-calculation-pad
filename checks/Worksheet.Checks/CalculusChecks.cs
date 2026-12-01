using Worksheet.Core;
using Worksheet.Core.Units;
using static Program;

internal static class CalculusChecks
{
    private static Expr P(string source) => FormulaParser.Parse(source);
    private static void Close(double actual, double expected, double tolerance = 2e-8) =>
        Require(Math.Abs(actual - expected) <= tolerance * Math.Max(1, Math.Abs(expected)), $"Expected {expected:R}, got {actual:R}");

    private static void SubstitutionCases()
    {
        var scope = Scope.Empty.Set("force", new(new Quantity(2000, Catalog.Get("N").Dim), Substitution: "2 kN"))
            .Set("area", new(new Quantity(.002, Catalog.Get("m²").Dim), Substitution: "20 cm²"));
        Require(Substitution.Step(P("force/area"), scope) == "2 kN / (20 cm²)");
        var literal = P("20 @cm^2");
        Require(Substitution.Definition(literal, new Evaluator().Value(literal, scope), new Region()) == "20 cm²");
        var local = Scope.Empty.Set("k", new(new Quantity(3))).Set("x", new(new Quantity(100)));
        var f = new Function(["x"], P("k*x"), local);
        var current = local.Set("f", new(Function: f)).Set("k", new(new Quantity(7)));
        Require(Substitution.Step(P("f(2+3)"), current) == "3 × (2 + 3)");
        Require(Substitution.Step(P("integral(k*x,x,0,x)"), current) == "integral(7 × x, x, 0, 100)");
        Require(Substitution.Step(P("2+3"), current) == null);
        Require(Substitution.Step(P("k^2"), current.Set("k", new(new Quantity(-2)))) == "(-2) ^ 2");
    }

    private static void DoubleIntegrals()
    {
        Quantity Evaluate(string formula) =>
            new Evaluator().Value(FormulaParser.ParseInteractive(formula), Scope.Empty);
        Close(Evaluate("integral(integral(x+y,y,0,3),x,0,2)").Value, 15);
        Close(Evaluate("integral(integral(x+y,y,0,x),x,0,1)").Value, 0.5);
        Close(Evaluate("integral(integral(x+y,x,y,1),y,0,1)").Value, 0.5);
        Close(Evaluate("integral(integral(x+y,y,0,x),x,1,0)").Value, -0.5);
        Close(Evaluate("quad(quad(x+y,y,0,x),x,0,1)").Value, 0.5);
        Close(Evaluate("quad(exactint(x+y,y,0,x),x,0,1)").Value, 0.5);
        var area = Evaluate("integral(integral(1,y,0 m,3 m),x,0 m,2 m)");
        Require(area.Dim == Dimension.LengthBase.Pow(2));
        Close(area.Value, 6);
    }

    public static void Run()
    {
        SubstitutionCases();
        DoubleIntegrals();
        var empty = Scope.Empty;
        Quantity Integral(string f, double a, double b, string method = "Analytic") =>
            WorksheetCalculus.Integrate(P(f), "x", new(a), new(b), empty, method, default);
        foreach (var (f, limit, expected) in new[]
        {
            ("x^3",2.0,4.0), ("x*(x+1)",2,14.0/3), ("3*x^2+2*x+1",1,3),
            ("x*sin(x)",Math.PI,Math.PI), ("x*exp(-x)",1,1-2/Math.E),
            ("x^2*(x^3+5)^9",1,(Math.Pow(6,10)-Math.Pow(5,10))/30),
            ("x*sin(x^2)",1,(1-Math.Cos(1))/2), ("exp(3*x+1)",1,(Math.Exp(4)-Math.E)/3),
            ("cos(x)^3*sin(x)",Math.PI/2,.25), ("x^2*exp(x)",1,Math.E-2),
            ("2^x",1,1/Math.Log(2))
        })
        {
            var primitive = WorksheetCalculus.Primitive(P(f), "x", empty, default);
            double At(double x) => new Evaluator().Value(primitive, empty.Set("x", new(new Quantity(x)))).Value;
            Close(At(limit) - At(0), expected);
            Close(Integral(f, 0, limit).Value, expected);
            Close(Integral(f, limit, 0).Value, -expected);
        }

        Close(Integral("1/x", 1, 2).Value, Math.Log(2));
        Close(Integral("sin(1000000*x)", 0, 1).Value, (1 - Math.Cos(1e6)) / 1e6);
        Close(Integral("sqrt(x)", 0, 1).Value, 2.0 / 3);
        Close(Integral("exp(-x^2)", 0, 1, "Auto").Value, .746824132812427);
        Close(Integral("exp(-x^2)", 0, 1, "Numeric").Value, .746824132812427);
        Close(Integral("1/(1+x^2)", -1, 1, "Numeric").Value, Math.PI / 2);
        Throws<MathError>(() => Integral("exp(-x^2)", 0, 1));
        foreach (string method in new[] { "Auto", "Numeric", "Analytic" })
        {
            Throws<MathError>(() => Integral("1/(x-0.12345)", 0, 1, method));
            Throws<MathError>(() => Integral("1+1e-20/(x-0.12345)^2", 0, 1, method));
            Throws<MathError>(() => Integral("1/x", -1, 1, method));
            Throws<MathError>(() => Integral("sqrt(x)", -1, 1, method));
        }
        foreach (var (input, expected) in new (string Source, string? Fraction)[]
        {
            ("exactint(x^2,x,0,1)", "1/3"), ("exactint(x^2,x,1,0)", "-1/3"),
            ("exactint(0.3*x,x,0,1)", "3/20"), ("exactint(x,x,0,2)", null),
            ("exactint(sin(x),x,0,1)", null), ("quad(x^2,x,0,1)", null),
            ("exactint(x,x,0,1 @m)", null)
        })
            Require(WorksheetCalculus.ExactFraction(P(input), empty, default) == expected);
        var floating = empty.Set("a", new(new Quantity(1.0 / 3)));
        Require(WorksheetCalculus.ExactFraction(P("exactint(a*x,x,0,1)"), floating, default) == null);
        var length = Dimension.LengthBase;
        var area = WorksheetCalculus.Integrate(P("2*x"), "x", new(1, length), new(3, length), empty, "Auto", default);
        Require(area.Dim == length.Pow(2)); Close(area.Value, 8);
        Throws<MathError>(() => WorksheetCalculus.Integrate(P("x"), "x", new(0, length), new(2), empty, "Auto", default));
        var closure = empty.Set("rate", new(new Quantity(3, length)));
        var environment = closure.Set("f", new(Function: new(["t"], P("rate*t"), closure)))
            .Set("rate", new(new Quantity(9, length)));
        var captured = WorksheetCalculus.Integrate(P("f(x)"), "x", new(0), new(2), environment, "Analytic", default);
        Close(captured.Value, 6); Require(captured.Dim == length);
        var derivatives = new[] { ("sin(x)", .4, Math.Cos(.4)), ("exp(x)", 1.0, Math.E), ("x^3", 0.0, 0.0), ("x^4", 0.0, 0.0) };
        foreach (var (f, x, expected) in derivatives)
            Close(WorksheetCalculus.DerivativeAt(P(f), "x", new(x), empty, default).Value, expected);
        var slope = WorksheetCalculus.DerivativeAt(P("x^2"), "x", new(3, length), empty, default);
        Require(slope.Dim == length); Close(slope.Value, 6);
        Throws<MathError>(() => WorksheetCalculus.DerivativeAt(P("abs(x)"), "x", new(0), empty, default));
        Throws<MathError>(() => WorksheetCalculus.DerivativeAt(P("1e-13*abs(x)"), "x", new(0), empty, default));
        using var canceled = new CancellationTokenSource(); canceled.Cancel();
        Throws<OperationCanceledException>(() => WorksheetCalculus.Primitive(P("x"), "x", empty, canceled.Token));
        Throws<OperationCanceledException>(() => WorksheetCalculus.Integrate(P("x"), "x", new(0), new(1), empty, "Auto", canceled.Token));
        Throws<OperationCanceledException>(() => WorksheetCalculus.DerivativeAt(P("x"), "x", new(1), empty, canceled.Token));
    }
}
