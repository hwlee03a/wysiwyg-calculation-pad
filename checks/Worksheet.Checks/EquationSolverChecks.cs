using Worksheet.Core;
using static Program;

internal static class EquationSolverChecks
{
    public static void Run()
    {
        static double[] Solve(string expression, string method = "Auto", double guess = 0, double lo = -5, double hi = 5) =>
            EquationSolver.Solve(FormulaParser.Parse(expression), "x", Scope.Empty, method, guess, lo, hi, default);
        static void Matches(double[] actual, params double[] expected)
        {
            Require(actual.Length == expected.Length, $"Expected [{string.Join(", ", expected)}], found [{string.Join(", ", actual)}].");
            for (int i = 0; i < actual.Length; i++)
                Require(Math.Abs(actual[i] - expected[i]) <= 5e-9 * Math.Max(1e-100, Math.Abs(expected[i])) || actual[i] == expected[i]);
        }
        Matches(Solve("2*x-6"), 3);
        Matches(Solve("x^2+100000000*x+1"), -1e8, -1e-8);
        Matches(Solve("x^2+1"));
        Matches(Solve("(x+2)^2"), -2);
        Matches(Solve("(x-0.12345)^2"), 0.12345);
        Matches(Solve("(x-0.12345)^2+1e-24"));
        Matches(Solve("(x+2)*(x-1)*(x-3)"), -2, 1, 3);
        Matches(Solve("x^3+1"), -1);
        Matches(Solve("(x+2)^2*(x-1)"), -2, 1);
        Matches(Solve("(x+2)*(x+1)*(x-1)*(x-4)"), -2, -1, 1, 4);
        Matches(Solve("(x-1)^4"), 1);
        Matches(Solve("(x+2)^2*(x-3)^2"), -2, 3);
        Matches(Solve("(x+7)^2*(x+6)*(x+3)"), -7, -6, -3);
        Matches(Solve("(x*x+1)*(x+2)*(x-1)"), -2, 1);
        Matches(Solve("x^4+1"));
        Matches(Solve("0*x+1"));
        Throws<MathError>(() => Solve("x-x"));
        var scope = Scope.Empty.Set("rate", new(new Quantity(3)));
        var equality = Expr.Bin("==", FormulaParser.Parse("rate*x"), Expr.Num("12"));
        Matches(EquationSolver.Solve(equality, "x", scope, "Auto", 0, -5, 5, default), 4);
        Matches(Solve("cos(x)-x"), 0.739085133215161);
        Matches(Solve("ln(2*x-1)-2"), (Math.Exp(2) + 1) / 2);
        Matches(Solve("3-sqrt(2*x+1)"), 4);
        Matches(Solve("0-exp(x)"));
        Matches(Solve("sqrt(x)+0", "Newton", 0), 0);
        Matches(Solve("x^2-9", "Newton", -1), -3);
        foreach (string failure in new[] { "x^2+1", "1/(x+0.01)" })
        {
            try { Solve(failure, "Newton"); throw new InvalidOperationException("Newton accepted a false root."); }
            catch (MathError ex) { Require(ex.Message.Contains("Graph")); }
        }
        Matches(Solve("sin(x)", "Graph", lo: -4, hi: 4), -Math.PI, 0, Math.PI);
        Matches(Solve("1/(x-0.12345)", "Graph"));
        Matches(Solve("tan(x)", "Graph", lo: 1, hi: 2));
        Matches(Solve("x*x-1", "Graph", lo: 1, hi: 2), 1);
        Throws<MathError>(() => Solve("x", "Graph", lo: 2, hi: 1));
        Throws<OperationCanceledException>(() => EquationSolver.Solve(equality, "x", scope, "Graph", 0, -5, 5, new(true)));
    }
}
