namespace Worksheet.Core;

public static class AdvancedEvaluation
{
    public static bool Accepts(string op, int count) => op switch
    {
        "piecewise" => count >= 3 && count % 2 == 1,
        "solve" => count is 2 or 3, "newton" or "ndiff" => count == 3,
        "bracket" or "integral" or "quad" or "exactint" => count == 4, "primitive" => count == 2,
        "system" => count == 3, "minimize" or "ode" => count == 7, _ => false
    };

    public static bool IsOperation(string name) => name is "piecewise" or "solve" or "newton" or "bracket" or
        "integral" or "quad" or "exactint" or "primitive" or "system" or "minimize" or "ode" or "ndiff";

    private static string Symbol(Expr n) => n.Op is "variable" or "name" && n.Text.Length > 0
        ? n.Text : throw new MathError("Enter a variable name in the symbol field.");
    private static Expr[] List(Expr e) => e.Op == "call" && e.Text == "vec" ? e.Args :
        throw new MathError("Use vec(...) to enclose the list of expressions or variables.");

    public static bool DeclaresAt(string operation, int child) => operation switch
    {
        "ode" => child is 1 or 2,
        "solve" or "newton" or "bracket" or "system" or "minimize" or "integral" or "quad" or "exactint" or "primitive" or "ndiff" => child == 1,
        _ => false
    };

    public static bool PendingLocals(Expr call, int child)
    {
        if (call.Op != "call" || !Accepts(call.Text, call.Args.Length)) return false;
        if (child != 0 && !(call.Text == "minimize" && child is 5 or 6)) return false;
        static bool HasHole(Expr e) => e.Op == "hole" || e.Args.Any(HasHole);
        return call.Args.Where((_, i) => DeclaresAt(call.Text, i)).Any(HasHole);
    }

    // Body and declaration slots see the local unknowns. Bounds and initial values use the surrounding worksheet.
    public static IEnumerable<string> Locals(Expr call, int child)
    {
        if (call.Op != "call" || !Accepts(call.Text, call.Args.Length)) yield break;
        IEnumerable<Expr> symbols = call.Text switch
        {
            "ode" when child is 0 or 1 or 2 => call.Args[2].Args.Prepend(call.B),
            "system" when child is 0 or 1 => call.B.Args,
            "minimize" when child is 0 or 1 or 5 or 6 => call.B.Args,
            "solve" or "newton" or "bracket" or "integral" or "quad" or "exactint" or "primitive" or "ndiff"
                when child is 0 or 1 => [call.B],
            _ => []
        };
        foreach (var n in symbols)
            if (n.Op is "name" or "variable") yield return n.Text;
    }

    private static Expr Ungroup(Expr e)
    {
        while (e.Op is "round" or "brace" or "square") e = e.A;
        return e;
    }

    private static Expr Residual(Expr e)
    {
        e = Ungroup(e);
        if (e.Op == "==") return Expr.Bin("-", e.A, e.B);
        if (e.Op is "and" or "!=" or ">" or "<" or ">=" or "<=") throw new MathError("Enter an equation or a residual equal to zero.");
        return e;
    }

    private static IEnumerable<Expr> Inequalities(Expr e)
    {
        e = Ungroup(e);
        if (e.Op == "and") return Inequalities(e.A).Concat(Inequalities(e.B));
        return [Inequality(e)];
    }

    private static Expr Inequality(Expr e) => e.Op switch
    {
        ">=" => Expr.Bin("-", e.A, e.B), "<=" => Expr.Bin("-", e.B, e.A),
        "!=" or "==" or ">" or "<" => throw new MathError("Use a closed inequality (>= or <=), or enter its g(x) >= 0 residual."),
        _ => e
    };

    public static bool TryNumeric(Expr expr, Scope scope, CancellationToken token, out MatrixValue? matrix, out Quantity? scalar)
    {
        matrix = null;
        scalar = null;
        if (expr.Op != "call" || scope.Items.ContainsKey(expr.Text) || !IsOperation(expr.Text)) return false;
        var args = expr.Args;
        if (!Accepts(expr.Text, args.Length)) throw new MathError($"Wrong argument count for {expr.Text}.");
        token.ThrowIfCancellationRequested();
        var evaluator = new Evaluator(token);
        Quantity Value(Expr n) => evaluator.Value(n, scope);
        double Number(Expr n) => Quantity.Scalar(Value(n));
        double[] Numbers(Expr n) => List(n).Select(Number).ToArray();
        static MatrixValue Column(double[] values) => new(values.Length, 1, values.Select(v => new Quantity(v)).ToArray());
        switch (expr.Text)
        {
            case "piecewise":
                var branch = args[^1];
                for (int i = 0; i + 1 < args.Length; i += 2)
                    if (Number(args[i]) != 0) { branch = args[i + 1]; break; }
                if (!MatrixMath.TryEvaluate(branch, scope, token, out matrix, out scalar)) scalar = Value(branch);
                break;
            case "solve": case "newton": case "bracket":
                var roots = EquationSolver.Solve(Residual(args[0]), Symbol(args[1]), scope,
                    expr.Text switch { "solve" => "Auto", "newton" => "Newton", _ => "Graph" },
                    args.Length == 3 ? Number(args[2]) : 1, args.Length == 4 ? Number(args[2]) : 0,
                    args.Length == 4 ? Number(args[3]) : 0, token);
                if (roots.Length == 0) throw new MathError(expr.Text == "bracket" ? "No verified real root in the selected interval." : "No real solution.");
                if (roots.Length == 1) scalar = new(roots[0]); else matrix = Column(roots);
                break;
            case "system":
                matrix = Column(NumericalSystems.Solve(List(args[0]).Select(Residual).ToArray(),
                    List(args[1]).Select(Symbol).ToArray(), Numbers(args[2]), scope, token));
                break;
            case "minimize":
                var names = List(args[1]).Select(Symbol).ToArray();
                double[] Bounds(Expr e, double unbounded) => List(e).Length == 0
                    ? Enumerable.Repeat(unbounded, names.Length).ToArray() : Numbers(e);
                matrix = Column(NumericalSystems.Minimize(args[0], names, Numbers(args[2]),
                    Bounds(args[3], double.NegativeInfinity), Bounds(args[4], double.PositiveInfinity),
                    List(args[5]).SelectMany(Inequalities).ToArray(), List(args[6]).Select(Residual).ToArray(), scope, token));
                break;
            case "ode":
                var states = List(args[2]).Select(Symbol).ToArray();
                double steps = Number(args[6]);
                if (steps < 1 || steps > 10000 || steps != Math.Truncate(steps)) throw new MathError("Enter 1–10000 whole output intervals.");
                MatrixMath.CheckSize((int)steps + 1, states.Length + 1);
                var table = NumericalSystems.Integrate(List(args[0]), Symbol(args[1]), states,
                    Numbers(args[3]), Number(args[4]), Number(args[5]), (int)steps, scope, token);
                matrix = new(table.Length, states.Length + 1, table.SelectMany(row => row).Select(v => new Quantity(v)).ToArray());
                break;
            case "integral": case "quad": case "exactint":
                scalar = WorksheetCalculus.Integrate(args[0], Symbol(args[1]), Value(args[2]), Value(args[3]),
                    scope, expr.Text switch { "quad" => "Numeric", "exactint" => "Analytic", _ => "Auto" }, token);
                break;
            case "ndiff":
                scalar = WorksheetCalculus.DerivativeAt(args[0], Symbol(args[1]), Value(args[2]), scope, token);
                break;
            case "primitive":
                throw new MathError("An indefinite integral gives a family of functions. For a numeric value, use a definite integral.");
        }
        return true;
    }

    public static Quantity ObjectiveAt(Expr call, MatrixValue optimum, Scope scope, CancellationToken token)
    {
        var variables = List(call.B);
        for (int i = 0; i < variables.Length; i++)
            scope = scope.Set(Symbol(variables[i]), new(optimum[i, 0]));
        return new Evaluator(token).Value(call.A, scope);
    }

    public static Expr Antiderivative(Expr call, Scope scope, CancellationToken token)
    {
        if (call.Args.Length != 2) throw new MathError("Enter an integrand and its integration variable.");
        return WorksheetCalculus.Primitive(call.A, Symbol(call.B), scope, token);
    }
}
