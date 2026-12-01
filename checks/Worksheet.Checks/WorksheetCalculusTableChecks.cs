using Worksheet.Core;
using static Program;

internal static class WorksheetCalculusTableChecks
{
    public static void Run()
    {
        var scope = Scope.Empty.Set("frequency", new(new Quantity(2)));
        foreach (var (source, point) in new[]
        {
            ("1/(1+x^2)", 1.2), ("1/(x*x+4)", -1.3), ("2*x/(1+(x^2)^2)", 1.4),
            ("1/sqrt(1-x^2)", -0.5), ("1/sqrt(4-(2*x+1)^2)", 0.2),
            ("sinh(3*x-1)", 0.4), ("cosh(x)", -0.6), ("tanh(x)", 0.5),
            ("sin(x)^2", 0.6), ("sin(x)*sin(x)", 0.3), ("cos(2*x-1)^2", 1.1),
            ("exp(2*x)*sin(frequency*x-0.3)", 0.6), ("cos(3*x+1)*exp(-2*x+0.2)", 1.3),
            ("x^3*ln(x)", 1.3), ("ln(x)/x", 1.8), ("ln(x)*x^(-2)", 0.7)
        })
        {
            var integrand = FormulaParser.Parse(source);
            var result = WorksheetCalculus.Primitive(integrand, "x", scope, default);
            double Eval(Expr n, double x) => new Evaluator().Value(n, scope.Set("x", new(new Quantity(x)))).Value;
            const double h = 0.00001;
            double derivative = (Eval(result, point + h) - Eval(result, point - h)) / (2 * h);
            double expected = Eval(integrand, point);
            Require(Math.Abs(derivative - expected) < 2e-8 * Math.Max(1, Math.Abs(expected)), source);
        }
        foreach (string source in new[] { "exp(x^2)*sin(x)", "1/sqrt(1+x^2)", "1/(x^2-1)", "x^3*ln(x+1)" })
            Throws<MathError>(() => WorksheetCalculus.Primitive(FormulaParser.Parse(source), "x", scope, default));
        var arcsine = WorksheetCalculus.Primitive(FormulaParser.Parse("1/sqrt(1-x^2)"), "x", scope, default);
        Throws<MathError>(() => new Evaluator().Value(arcsine, scope.Set("x", new(new Quantity(2)))));
        var log = WorksheetCalculus.Primitive(FormulaParser.Parse("x*ln(x)"), "x", scope, default);
        Throws<MathError>(() => new Evaluator().Value(log, scope.Set("x", new(new Quantity(-1)))));
    }
}
