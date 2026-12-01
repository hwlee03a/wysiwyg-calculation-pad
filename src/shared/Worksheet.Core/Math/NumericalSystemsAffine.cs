namespace Worksheet.Core;

public static partial class NumericalSystems
{
    private static double[]? SolveAffine(Expr[] equations, string[] variables, Scope scope,
        Func<double[], double[]> evaluate, CancellationToken token)
    {
        int n = variables.Length;
        // Slots 0..n-1 are unknown coefficients. Slot n is the constant term.
        var unknowns = new Dictionary<string, double[]>(StringComparer.Ordinal);
        for (int j = 0; j < n; j++)
        {
            var basis = new double[n + 1];
            basis[j] = 1;
            unknowns.Add(variables[j], basis);
        }

        int budget = 30000;
        static bool Depends(Expr e, Dictionary<string, double[]> bindings) =>
            (e.Op is "name" or "variable" && bindings.ContainsKey(e.Text)) || e.Args.Any(child => Depends(child, bindings));

        double[]? Coefficients(Expr e, Scope environment, Dictionary<string, double[]> bindings, int depth)
        {
            token.ThrowIfCancellationRequested();
            if (--budget < 0 || depth > 80) return null;
            if (e.Op is "name" or "variable" && bindings.TryGetValue(e.Text, out var vector)) return vector;
            if (!Depends(e, bindings))
            {
                var constant = new double[n + 1];
                try
                {
                    // Linear units use SI internally. Re-evaluation checks units on the complete equation.
                    var quantity = new Evaluator(token).Value(e, environment);
                    if (quantity.Absolute) return null;
                    constant[n] = quantity.Value;
                }
                catch (MathError) { return null; }
                return constant;
            }
            if (e.Op == "call" && environment.Items.TryGetValue(e.Text, out var binding) &&
                binding.Function is { } function && e.Args.Length == function.Parameters.Length)
            {
                var local = new Dictionary<string, double[]>(StringComparer.Ordinal);
                for (int i = 0; i < e.Args.Length; i++)
                {
                    var argument = Coefficients(e.Args[i], environment, bindings, depth + 1);
                    if (argument == null) return null;
                    local.Add(function.Parameters[i], argument);
                }
                return Coefficients(function.Body, function.Closure, local, depth + 1);
            }
            if (e.Op is not ("round" or "brace" or "square" or "neg" or "+" or "-" or "*" or "/" or "frac" or "skew" or "^"))
                return null;
            var a = Coefficients(e.A, environment, bindings, depth + 1);
            if (a == null || e.Op is "round" or "brace" or "square") return a;
            if (e.Op == "neg") return a.Select(v => -v).ToArray();
            var b = Coefficients(e.B, environment, bindings, depth + 1);
            if (b == null) return null;
            bool Constant(double[] row) => row.AsSpan(0, n).IndexOfAnyExcept(0d) == -1;
            return e.Op switch
            {
                "+" => a.Zip(b, (x, y) => x + y).ToArray(),
                "-" => a.Zip(b, (x, y) => x - y).ToArray(),
                "*" when Constant(b) => a.Select(v => v * b[n]).ToArray(),
                "*" when Constant(a) => b.Select(v => v * a[n]).ToArray(),
                "/" or "frac" or "skew" when Constant(b) && b[n] != 0 => a.Select(v => v / b[n]).ToArray(),
                "^" when Constant(b) && b[n] == 1 => a,
                "^" when Constant(b) && b[n] == 0 => [.. new double[n], 1],
                _ => null
            };
        }

        var rows = new double[n][];
        for (int i = 0; i < n; i++)
        {
            var row = Coefficients(equations[i], scope, unknowns, 0);
            if (row == null) return null; // A nonlinear system uses the damped Newton solver.
            if (row.Any(v => !double.IsFinite(v))) throw new MathError("Nonfinite linear system coefficient.");
            rows[i] = row;
        }
        var coefficients = new double[n, n];
        var rhs = new double[n];
        var columnScales = new double[n];
        for (int i = 0; i < n; i++)
        {
            double rowScale = rows[i].Take(n).Max(Math.Abs);
            if (rowScale == 0) throw new MathError(rows[i][n] == 0
                ? "A redundant equation leaves no unique linear solution." : "The linear equations are inconsistent.");
            for (int j = 0; j < n; j++)
            {
                coefficients[i, j] = rows[i][j] / rowScale;
                columnScales[j] = Math.Max(columnScales[j], Math.Abs(coefficients[i, j]));
            }
            rhs[i] = -rows[i][n] / rowScale;
        }
        for (int j = 0; j < n; j++)
        {
            if (columnScales[j] == 0) throw new MathError("An unknown is absent from the linear system.");
            for (int i = 0; i < n; i++) coefficients[i, j] /= columnScales[j];
        }
        var solution = SolvePivoted(coefficients, rhs);
        for (int j = 0; j < n; j++) solution[j] /= columnScales[j];

        var residual = evaluate(solution);
        for (int i = 0; i < n; i++)
        {
            if (residual[i] == 0) continue;
            double magnitude = Math.Abs(rows[i][n]);
            for (int j = 0; j < n; j++) magnitude = Math.Max(magnitude, Math.Abs(rows[i][j] * solution[j]));
            if (!double.IsFinite(magnitude) || magnitude == 0 || Math.Abs(residual[i]) / magnitude > (n + 1) * 1e-13)
                throw new MathError("Linear solution did not satisfy the original equations within numerical precision.");
        }
        return solution;
    }
}
