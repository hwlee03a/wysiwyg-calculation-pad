namespace Worksheet.Core;

/// <summary>Dimensionless numerical systems evaluated in the worksheet's ordered scope.</summary>
public static partial class NumericalSystems
{
    // The cube root of machine epsilon balances roundoff and truncation for centered differences.
    private const double DifferenceStep = 6.055454452393343e-6;
    private const int MaxVariables = 32;

    private static void CheckVariables(string[] names, double[] initial)
    {
        if (names.Length is < 1 or > MaxVariables || initial.Length != names.Length ||
            names.Any(string.IsNullOrWhiteSpace) || names.Distinct(StringComparer.Ordinal).Count() != names.Length ||
            initial.Any(v => !double.IsFinite(v)))
            throw new MathError("Choose 1–32 distinct variables with finite initial values.");
    }

    private sealed class SystemEvaluator(string[] names, Scope scope, CancellationToken token)
    {
        private int evaluations;

        public double[] Evaluate(Expr[] expressions, double[] point, string? timeVariable = null, double time = 0)
        {
            token.ThrowIfCancellationRequested();
            if (++evaluations > 500000) throw new MathError("Numerical evaluation budget exceeded.");
            var local = scope;
            if (timeVariable != null) local = local.Set(timeVariable, new(new Quantity(time)));
            for (int i = 0; i < names.Length; i++) local = local.Set(names[i], new(new Quantity(point[i])));
            var result = new double[expressions.Length];
            for (int i = 0; i < result.Length; i++)
                result[i] = Quantity.Scalar(new Evaluator(token).Value(expressions[i], local));
            return result;
        }
    }

    private static double[]? Trial(Func<double[], double[]> evaluate, double[] point)
    {
        try { return evaluate(point); }
        catch (MathError) { return null; }
    }

    private static double[,] Jacobian(Func<double[], double[]> evaluate, double[] point, double[] value,
        double[]? lower = null, double[]? upper = null)
    {
        var jac = new double[value.Length, point.Length];
        var probe = (double[])point.Clone();
        for (int j = 0; j < point.Length; j++)
        {
            double x = point[j], h = DifferenceStep * Math.Max(1, Math.Abs(x));
            double lo = lower?[j] ?? double.NegativeInfinity, hi = upper?[j] ?? double.PositiveInfinity;
            if (lo == hi) continue;
            bool sampled = false;
            for (int attempt = 0; attempt < 12 && !sampled; attempt++, h *= 0.25)
            {
                double right = Math.Min(hi, x + h), left = Math.Max(lo, x - h);
                probe[j] = right;
                var plus = right > x ? Trial(evaluate, probe) : null;
                probe[j] = left;
                var minus = left < x ? Trial(evaluate, probe) : null;
                probe[j] = x;
                if (plus == null && minus == null) continue;
                sampled = true;
                for (int i = 0; i < value.Length; i++)
                {
                    // Use a one-sided difference at a domain edge or a box boundary.
                    jac[i, j] = plus == null ? (value[i] - minus![i]) / (x - left)
                        : minus == null ? (plus[i] - value[i]) / (right - x)
                        : (plus[i] - minus[i]) / (right - left);
                    if (!double.IsFinite(jac[i, j])) throw new MathError("Nonfinite numerical derivative.");
                }
            }
            if (!sampled) throw new MathError("Cannot estimate a derivative in the expression's domain.");
        }
        return jac;
    }

    public static double[] Solve(Expr[] equations, string[] variables, double[] initial, Scope scope,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        CheckVariables(variables, initial);
        int n = variables.Length;
        if (equations.Length != n) throw new MathError("Provide one zero-residual equation per variable.");
        var evaluator = new SystemEvaluator(variables, scope, token);
        double[] Evaluate(double[] p) => evaluator.Evaluate(equations, p);
        var direct = SolveAffine(equations, variables, scope, Evaluate, token);
        if (direct != null) return direct;
        var x = (double[])initial.Clone();
        var f = Evaluate(x);
        for (int iteration = 0; iteration < 100; iteration++)
        {
            token.ThrowIfCancellationRequested();
            if (f.All(v => v == 0)) return x;
            var jac = Jacobian(Evaluate, x, f);
            var scales = x.Select(v => Math.Max(1, Math.Abs(v))).ToArray();
            var rowScales = new double[n];
            var rhs = new double[n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    jac[i, j] *= scales[j];
                    rowScales[i] = Math.Max(rowScales[i], Math.Abs(jac[i, j]));
                }
                if (!(rowScales[i] > 0) || !double.IsFinite(rowScales[i]))
                    throw new MathError("Singular or nonfinite equation Jacobian.");
                for (int j = 0; j < n; j++) jac[i, j] /= rowScales[i];
                rhs[i] = -f[i] / rowScales[i];
            }
            double Residual(double[] residual) => residual.Select((v, i) => Math.Abs(v / rowScales[i])).Max();
            double norm = Residual(f);
            var step = SolvePivoted(jac, rhs);
            if (norm <= 1e-10 && step.All(v => Math.Abs(v) <= 1e-10)) return x;
            bool advanced = false;
            for (double alpha = 1; alpha >= 1e-9; alpha *= 0.5)
            {
                var next = x.Select((v, j) => v + alpha * step[j] * scales[j]).ToArray();
                var values = Trial(Evaluate, next);
                if (values == null || Residual(values) >= norm) continue;
                x = next;
                f = values;
                advanced = true;
                break;
            }
            if (!advanced) break;
        }
        throw new MathError("Equation solver did not converge to a verified root.");
    }

    // Gaussian elimination with partial pivoting after equation/variable scaling.
    private static double[] SolvePivoted(double[,] a, double[] b)
    {
        int n = b.Length;
        for (int k = 0; k < n; k++)
        {
            int pivot = k;
            for (int i = k + 1; i < n; i++)
                if (Math.Abs(a[i, k]) > Math.Abs(a[pivot, k])) pivot = i;
            if (Math.Abs(a[pivot, k]) < 1e-13) throw new MathError("Singular or ill-conditioned equation system.");
            for (int j = k; j < n; j++) (a[k, j], a[pivot, j]) = (a[pivot, j], a[k, j]);
            (b[k], b[pivot]) = (b[pivot], b[k]);
            for (int i = k + 1; i < n; i++)
            {
                double factor = a[i, k] / a[k, k];
                for (int j = k + 1; j < n; j++) a[i, j] -= factor * a[k, j];
                b[i] -= factor * b[k];
            }
        }
        for (int i = n - 1; i >= 0; i--)
        {
            for (int j = i + 1; j < n; j++) b[i] -= a[i, j] * b[j];
            b[i] /= a[i, i];
            if (!double.IsFinite(b[i])) throw new MathError("Nonfinite equation solver step.");
        }
        return b;
    }

    public static double[][] Integrate(Expr[] derivatives, string timeVariable, string[] variables, double[] initial,
        double start, double end, int steps, Scope scope, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        CheckVariables(variables, initial);
        if (derivatives.Length != variables.Length || string.IsNullOrWhiteSpace(timeVariable) ||
            variables.Contains(timeVariable) || steps is < 1 or > 10000 || start == end ||
            !double.IsFinite(start) || !double.IsFinite(end) || !double.IsFinite(end - start))
            throw new MathError("Choose distinct time and state variables, finite distinct endpoints, and 1–10000 output intervals.");
        var evaluator = new SystemEvaluator(variables, scope, token);
        var result = new double[steps + 1][];
        var y = (double[])initial.Clone();
        double t = start, h = (end - start) / steps;
        result[0] = [t, .. y];
        double[] Rk4(double time, double[] state, double dt)
        {
            double[] Stage(double[] slope, double span) => state.Select((v, i) => v + span * slope[i]).ToArray();
            var a = evaluator.Evaluate(derivatives, state, timeVariable, time);
            var b = evaluator.Evaluate(derivatives, Stage(a, dt / 2), timeVariable, time + dt / 2);
            var c = evaluator.Evaluate(derivatives, Stage(b, dt / 2), timeVariable, time + dt / 2);
            var d = evaluator.Evaluate(derivatives, Stage(c, dt), timeVariable, time + dt);
            return state.Select((v, i) => v + dt * (a[i] / 6 + b[i] / 3 + c[i] / 3 + d[i] / 6)).ToArray();
        }
        for (int k = 1; k <= steps; k++)
        {
            double target = k == steps ? end : start + (end - start) * ((double)k / steps);
            if (target == t) throw new MathError("Output time spacing is below numerical precision.");
            int rejectedDomainSteps = 0;
            while (t != target)
            {
                token.ThrowIfCancellationRequested();
                double distance = target - t;
                bool final = Math.Abs(h) >= Math.Abs(distance);
                if (final) h = distance;
                if (t + h == t || h == 0) throw new MathError("ODE integration step is below numerical precision.");
                double[] full, refined;
                try
                {
                    full = Rk4(t, y, h);
                    var half = Rk4(t, y, h / 2);
                    refined = Rk4(t + h / 2, half, h / 2);
                }
                catch (MathError) when (++rejectedDomainSteps <= 20)
                {
                    // A coarse intermediate stage may leave a valid trajectory's domain.
                    h *= 0.25;
                    continue;
                }
                double ratio = 0;
                for (int i = 0; i < y.Length; i++)
                {
                    double correction = (refined[i] - full[i]) / 15;
                    ratio = Math.Max(ratio, Math.Abs(correction) / (1e-10 + 1e-8 * Math.Max(Math.Abs(y[i]), Math.Abs(refined[i]))));
                    refined[i] += correction;
                }
                if (!double.IsFinite(ratio) || refined.Any(v => !double.IsFinite(v))) throw new MathError("Nonfinite ODE solution.");
                if (ratio <= 1)
                {
                    rejectedDomainSteps = 0;
                    y = refined;
                    t = final ? target : t + h;
                }
                h *= Math.Clamp(0.9 * Math.Pow(Math.Max(1e-15, ratio), -0.2), 0.1, 4);
            }
            result[k] = [target, .. y];
        }
        return result;
    }
}
