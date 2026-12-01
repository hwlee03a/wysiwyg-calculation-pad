namespace Worksheet.Core;

public static partial class NumericalSystems
{
    /// <summary>Finds a local minimum subject to closed bounds, g(x) ≥ 0 and h(x) = 0.</summary>
    public static double[] Minimize(Expr objective, string[] variables, double[] initial, double[] lower, double[] upper,
        Expr[] inequalities, Expr[] equalities, Scope scope, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        CheckVariables(variables, initial);
        int n = initial.Length, m = inequalities.Length, count = m + equalities.Length;
        if (lower.Length != n || upper.Length != n || count > 64)
            throw new MathError("Provide one lower and upper bound per variable and at most 64 constraints.");
        for (int i = 0; i < n; i++)
            if (double.IsNaN(lower[i]) || double.IsNaN(upper[i]) || lower[i] > upper[i] ||
                double.IsPositiveInfinity(lower[i]) || double.IsNegativeInfinity(upper[i]))
                throw new MathError("Invalid optimization bounds.");
        var x = initial.Select((v, i) => Math.Clamp(v, lower[i], upper[i])).ToArray();
        Expr[] expressions = [objective, .. inequalities, .. equalities];
        var evaluator = new SystemEvaluator(variables, scope, token);
        double[] Evaluate(double[] p) => evaluator.Evaluate(expressions, p);
        var values = Evaluate(x);
        var jac = Jacobian(Evaluate, x, values, lower, upper);
        // Nondimensionalize coordinates and constraint rows before measuring residuals or stationarity.
        var scale = x.Select(v => Math.Max(1, Math.Abs(v))).ToArray();
        var rowScale = new double[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            for (int j = 0; j < n; j++) rowScale[i] = Math.Max(rowScale[i], Math.Abs(jac[i, j] * scale[j]));
            if (rowScale[i] == 0) rowScale[i] = 1;
        }
        var multiplier = new double[count];
        double penalty = 4, lastViolation = double.PositiveInfinity;

        // Powell–Hestenes–Rockafellar augmented Lagrangian. Inequality multipliers stay nonnegative.
        double Merit(double[] v)
        {
            double result = v[0] / rowScale[0];
            for (int i = 0; i < count; i++)
            {
                double c = v[i + 1] / rowScale[i + 1];
                double shifted = multiplier[i] + penalty * (i < m ? -c : c);
                if (i < m) shifted = Math.Max(0, shifted);
                result += (shifted - multiplier[i]) * (shifted + multiplier[i]) / (2 * penalty);
            }
            return result;
        }

        double[] Gradient(double[] v, double[,] derivatives)
        {
            var grad = new double[n];
            for (int j = 0; j < n; j++)
            {
                grad[j] = derivatives[0, j] / rowScale[0];
                for (int i = 0; i < count; i++)
                {
                    double c = v[i + 1] / rowScale[i + 1];
                    double weight = i < m ? -Math.Max(0, multiplier[i] - penalty * c) : multiplier[i] + penalty * c;
                    grad[j] += weight * derivatives[i + 1, j] / rowScale[i + 1];
                }
                grad[j] *= scale[j];
            }
            if (grad.Any(g => !double.IsFinite(g))) throw new MathError("Nonfinite optimization gradient.");
            return grad;
        }

        double[] Projected(double[] grad) => grad.Select((g, j) =>
            x[j] <= lower[j] && g > 0 || x[j] >= upper[j] && g < 0 ? 0 : g).ToArray();

        for (int outer = 0; outer < 40; outer++)
        {
            var inverse = Identity(n);
            var grad = Gradient(values, jac);
            bool stationary = false;
            for (int inner = 0; inner < 200; inner++)
            {
                token.ThrowIfCancellationRequested();
                var projected = Projected(grad);
                if (projected.All(g => Math.Abs(g) <= 2e-6))
                {
                    // Escape simple stationary maxima and saddles before declaring a local solution.
                    if (TryDescentProbe(x, lower, upper, scale, values, Evaluate, Merit, out var probe, out var probed))
                    {
                        x = probe;
                        values = probed;
                        jac = Jacobian(Evaluate, x, values, lower, upper);
                        grad = Gradient(values, jac);
                        inverse = Identity(n);
                        continue;
                    }
                    stationary = true;
                    break;
                }
                var direction = new double[n];
                for (int j = 0; j < n; j++)
                    for (int k = 0; k < n; k++) direction[j] -= inverse[j, k] * projected[k];
                var moved = false;
                for (int attempt = 0; attempt < 2 && !moved; attempt++)
                {
                    if (attempt == 1) direction = projected.Select(g => -g).ToArray();
                    for (double a = 1; a >= 1e-13; a *= 0.5)
                    {
                        var candidate = x.Select((v, j) => Math.Clamp(v + a * scale[j] * direction[j], lower[j], upper[j])).ToArray();
                        var step = candidate.Select((v, j) => (v - x[j]) / scale[j]).ToArray();
                        double slope = Dot(step, grad);
                        if (!(slope < 0)) continue;
                        var next = Trial(Evaluate, candidate);
                        if (next == null || !double.IsFinite(Merit(next)) || Merit(next) > Merit(values) + 1e-4 * slope) continue;
                        var nextJac = Jacobian(Evaluate, candidate, next, lower, upper);
                        var nextGrad = Gradient(next, nextJac);
                        UpdateBfgs(inverse, step, nextGrad.Select((g, j) => g - grad[j]).ToArray());
                        x = candidate;
                        values = next;
                        jac = nextJac;
                        grad = nextGrad;
                        moved = true;
                        break;
                    }
                }
                if (!moved) break;
            }
            double violation = 0, complementarity = 0;
            for (int i = 0; i < count; i++)
            {
                double c = values[i + 1] / rowScale[i + 1];
                multiplier[i] = i < m ? Math.Max(0, multiplier[i] - penalty * c) : multiplier[i] + penalty * c;
                violation = Math.Max(violation, i < m ? Math.Max(0, -c) : Math.Abs(c));
                if (i < m) complementarity = Math.Max(complementarity, Math.Abs(multiplier[i] * c));
            }
            if (stationary && violation <= 1e-8 && complementarity <= 1e-7) return x;
            if (count == 0) break;
            if (violation > lastViolation * 0.5) penalty = Math.Min(penalty * 5, 1e12);
            lastViolation = violation;
        }
        throw new MathError("Constrained minimization did not converge to a feasible stationary point.");
    }

    private static double Dot(double[] a, double[] b)
    {
        double sum = 0;
        for (int i = 0; i < a.Length; i++) sum += a[i] * b[i];
        return sum;
    }

    private static double[,] Identity(int n)
    {
        var matrix = new double[n, n];
        for (int j = 0; j < n; j++) matrix[j, j] = 1;
        return matrix;
    }

    private static void UpdateBfgs(double[,] inverse, double[] step, double[] difference)
    {
        double curvature = Dot(step, difference);
        if (!(curvature > 1e-12 * Math.Sqrt(Dot(step, step) * Dot(difference, difference)))) return;
        int n = step.Length;
        var product = new double[n];
        for (int j = 0; j < n; j++)
            for (int k = 0; k < n; k++) product[j] += inverse[j, k] * difference[k];
        double factor = 1 + Dot(product, difference) / curvature;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                inverse[i, j] += (factor * step[i] * step[j] - step[i] * product[j] - product[i] * step[j]) / curvature;
    }

    private static bool TryDescentProbe(double[] x, double[] lower, double[] upper, double[] scale, double[] values,
        Func<double[], double[]> evaluate, Func<double[], double> merit, out double[] probe, out double[] probed)
    {
        double current = merit(values);
        bool Descends(double[] candidate, out double[] sampled)
        {
            sampled = Trial(evaluate, candidate) ?? [];
            return sampled.Length > 0 && merit(sampled) < current - 1e-12 * Math.Max(1, Math.Abs(current));
        }
        for (int j = 0; j < x.Length; j++)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                probe = (double[])x.Clone();
                probe[j] = Math.Clamp(x[j] + sign * 1e-4 * scale[j], lower[j], upper[j]);
                if (probe[j] == x[j]) continue;
                if (Descends(probe, out probed)) return true;
                // Negative curvature can lie between coordinate axes (for example f = x*y).
                for (int k = j + 1; k < x.Length; k++)
                {
                    for (int secondSign = -1; secondSign <= 1; secondSign += 2)
                    {
                        probe[k] = Math.Clamp(x[k] + secondSign * 1e-4 * scale[k], lower[k], upper[k]);
                        if (probe[k] != x[k] && Descends(probe, out probed)) return true;
                    }
                    probe[k] = x[k];
                }
            }
        }
        probe = x;
        probed = values;
        return false;
    }
}
