using Worksheet.Core;
using static Program;

internal static class NumericalSystemsChecks
{
    private static Expr E(string source) => FormulaParser.Parse(source);
    private static readonly Scope Scope = Worksheet.Core.Scope.Empty;
    private static void Close(double actual, double expected, double tol = 1e-6) =>
        Require(Math.Abs(actual - expected) <= tol * Math.Max(1, Math.Abs(expected)));

    public static void Systems()
    {
        var vars = new[] { "x", "y" };
        var scope = Scope.Set("target", new(new Quantity(5)));
        var linear = NumericalSystems.Solve([E("y - 2"), E("x + y - target")], vars, [0, 0], scope);
        Close(linear[0], 3);
        Close(linear[1], 2);
        // Evaluating even the initial residual with this guess would overflow.
        var catastrophic = NumericalSystems.Solve([E("12*y-24"), E("(4*x+8*y)/2-14")], vars,
            [double.MaxValue, double.MaxValue], Scope);
        Close(catastrophic[0], 3); Close(catastrophic[1], 2);
        var unitRatio = NumericalSystems.Solve([E("(x*12 m)/(2 m)-18")], ["x"], [double.MaxValue], Scope);
        Close(unitRatio[0], 3);
        var captured = scope.Set("line", new(Function: new(["a", "b"], E("target*a+b"), scope)));
        var called = NumericalSystems.Solve([E("line(x,y)-17"), E("y-2")], vars, [1e308, 1e308], captured);
        Close(called[0], 3); Close(called[1], 2);
        Throws<MathError>(() => NumericalSystems.Solve([E("x+y-2"), E("2*(x+y-2)")], vars, [1, 1], Scope));
        Throws<MathError>(() => NumericalSystems.Solve([E("x-x"), E("y-1")], vars, [0, 1], Scope));
        Throws<MathError>(() => NumericalSystems.Solve([E("x-x+1"), E("y-1")], vars, [0, 1], Scope));
        // Coefficient collection gives x=1, but the original floating-point expression is not zero there.
        Throws<MathError>(() => NumericalSystems.Solve([E("(1e16+x)-1e16-1")], ["x"], [0], Scope));
        var nonlinear = NumericalSystems.Solve([E("x*x + y*y - 5"), E("x-y-1")], vars, [1.3, 0.4], Scope);
        Close(nonlinear[0], 2);
        Close(nonlinear[1], 1);
        var scaled = NumericalSystems.Solve([E("1e-15*(x-3)"), E("1e15*(y-2)")], vars, [1, 1], Scope);
        Close(scaled[0], 3);
        Close(scaled[1], 2);
        Throws<MathError>(() => NumericalSystems.Solve([E("x+y"), E("x+y+1")], vars, [0, 0], Scope));
        Throws<MathError>(() => NumericalSystems.Solve([E("x*x+1")], ["x"], [2], Scope));
        Throws<MathError>(() => NumericalSystems.Solve([E("x+2 kg")], ["x"], [2], Scope));
        Throws<OperationCanceledException>(() => NumericalSystems.Solve([E("x")], ["x"], [2], Scope, new(true)));
    }

    public static void Optimization()
    {
        var vars = new[] { "x", "y" };
        var lo = new[] { double.NegativeInfinity, double.NegativeInfinity };
        var hi = new[] { double.PositiveInfinity, double.PositiveInfinity };
        var unconstrained = NumericalSystems.Minimize(E("(x-1)*(x-1)+3*(y+2)*(y+2)"), vars, [2, 0], lo, hi, [], [], Scope);
        Close(unconstrained[0], 1, 1e-5);
        Close(unconstrained[1], -2, 1e-5);
        var saddle = NumericalSystems.Minimize(E("x*y"), vars, [0, 0], [-1, -1], [1, 1], [], [], Scope);
        Close(saddle[0] * saddle[1], -1);
        var box = NumericalSystems.Minimize(E("(x-3)*(x-3)+y*y"), vars, [20, -1], [0, 2], [1, 2], [], [], Scope);
        Close(box[0], 1);
        Close(box[1], 2);
        var inequality = NumericalSystems.Minimize(E("x*x + y*y"), vars, [0, 0], lo, hi, [E("x+y-2")], [], Scope);
        Close(inequality[0], 1);
        Close(inequality[1], 1);
        var disk = NumericalSystems.Minimize(E("(x-3)*(x-3)+y*y"), vars, [0, 0], lo, hi, [E("1-x*x-y*y")], [], Scope);
        Close(disk[0], 1);
        Close(disk[1], 0);
        var equality = NumericalSystems.Minimize(E("x*x + 2*y*y"), vars, [2, 3], lo, hi, [], [E("x+y-3")], Scope);
        Close(equality[0], 2, 1e-5);
        Close(equality[1], 1, 1e-5);
        Throws<MathError>(() => NumericalSystems.Minimize(E("x*x"), ["x"], [0], [0], [1], [E("x-2")], [], Scope));
        Throws<OperationCanceledException>(() => NumericalSystems.Minimize(E("x"), ["x"], [0], [-1], [1], [], [], Scope, new(true)));
    }

    public static void Ode()
    {
        var solution = NumericalSystems.Integrate([E("v"), E("-x")], "t", ["x", "v"], [1, 0], 0, Math.PI, 12, Scope);
        Require(solution.Length == 13 && solution.All(row => row.Length == 3));
        foreach (var row in solution)
        {
            Close(row[1], Math.Cos(row[0]), 1e-7);
            Close(row[2], -Math.Sin(row[0]), 1e-7);
        }
        var positive = NumericalSystems.Integrate([E("-sqrt(x)")], "t", ["x"], [1], 0, 1.5, 1, Scope);
        Close(positive[^1][1], 0.0625, 1e-7);
        var reverse = NumericalSystems.Integrate([E("2*t")], "t", ["x"], [4], 2, -1, 3, Scope);
        Close(reverse[^1][0], -1);
        Close(reverse[^1][1], 1);
        Throws<MathError>(() => NumericalSystems.Integrate([E("x")], "x", ["x"], [1], 0, 1, 10, Scope));
        Throws<MathError>(() => NumericalSystems.Integrate([E("1/0")], "t", ["x"], [1], 0, 1, 10, Scope));
        Throws<OperationCanceledException>(() => NumericalSystems.Integrate([E("x")], "t", ["x"], [1], 0, 1, 10, Scope, new(true)));
    }
}
