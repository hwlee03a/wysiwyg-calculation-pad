namespace Worksheet.Core;

public static partial class WorksheetCalculus
{
    // Nested integrals and derivatives all execute synchronously on the calling worker.
    // Share their sampling allowance so nested quadrature cannot multiply the cost without bound.
    [ThreadStatic] private static SamplingBudget? currentBudget;
    private sealed class SamplingBudget : IDisposable
    {
        private int remaining = 250_000;
        private int users;
        public static SamplingBudget Enter()
        {
            var budget = currentBudget ??= new();
            budget.users++;
            return budget;
        }
        public void Sample()
        {
            if (--remaining < 0) throw new MathError("Calculus evaluation limit exceeded.");
        }
        public void Dispose()
        {
            if (--users == 0) currentBudget = null;
        }
    }

    public static Quantity Integrate(Expr integrand, string variable, Quantity lower, Quantity upper,
        Scope scope, string method, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var budget = SamplingBudget.Enter();
        if (method is not ("Analytic" or "Numeric" or "Auto")) throw new MathError("Choose Auto, Analytic or Numeric integration.");
        _ = upper.Add(lower, true); // Checks bound dimensions and information exponents.
        if (lower.Absolute != upper.Absolute) throw new MathError("Both integration bounds must use the same temperature role.");
        Expr? primitive = null;
        if (method != "Numeric")
        {
            try { primitive = Primitive(integrand, variable, scope, token); }
            catch (MathError) when (method == "Auto") { }
        }

        Quantity Evaluate(Expr expr, double x)
        {
            budget.Sample();
            var argument = new Quantity(x, lower.Dim, lower.Absolute, lower.InformationPower);
            return new Evaluator(token).Value(expr, scope.Set(variable, new(argument)));
        }

        var model = Evaluate(integrand, lower.Value);
        var unit = new Quantity(1, model.Dim, model.Absolute, model.InformationPower)
            .Product(new Quantity(1, lower.Dim, false, lower.InformationPower), false);
        int samples = 0;
        double Sample(double value)
        {
            if (++samples > 64000) throw new MathError("The integral did not converge within the evaluation limit.");
            var q = Evaluate(integrand, value);
            if (q.Dim != model.Dim || q.InformationPower != model.InformationPower || q.Absolute != model.Absolute)
                throw new MathError("The integrand must retain its dimensions across the interval.");
            return q.Value;
        }

        if (lower.Value == upper.Value) return new(0, unit.Dim, false, unit.InformationPower);
        Sample(upper.Value);
        // An arbitrarily small pole can be invisible to a relative quadrature tolerance.
        // A sign change of a continuous denominator proves a zero by the intermediate value theorem.
        foreach (var denominator in Denominators(integrand, scope, token))
        {
            if (lower.Dim == default && lower.InformationPower == 0 &&
                EquationSolver.PolynomialHasRootOn(denominator, variable, scope, lower.Value, upper.Value, token))
                throw new MathError("The integrand has a singularity inside the integration interval.");
            double last = Evaluate(denominator, lower.Value).Value;
            for (int i = 1; i <= 16; i++)
            {
                double t = i / 16.0;
                double x = (1 - t) * lower.Value + t * upper.Value;
                double current = Evaluate(denominator, x).Value;
                if (current == 0 || last == 0 || Math.Sign(current) != Math.Sign(last))
                    throw new MathError("The integrand has a singularity inside the integration interval.");
                last = current;
            }
        }
        Quantity? analytic = null;
        if (primitive != null)
        {
            try
            {
                var from = Evaluate(primitive, lower.Value);
                var to = Evaluate(primitive, upper.Value);
                var exact = to.Add(from, true);
                if (exact.Dim == unit.Dim && exact.InformationPower == unit.InformationPower)
                {
                    analytic = exact;
                    // Entire elementary functions can use the fundamental theorem directly,
                    // including rapidly oscillating functions that require many samples.
                    double size = Math.Max(Math.Abs(from.Value), Math.Abs(to.Value));
                    if (Regular(integrand, scope) && (size == 0 || Math.Abs(exact.Value) > 1e-7 * size)) return exact;
                }
            }
            catch (MathError) when (method == "Auto") { }
        }
        // A quotient or restricted domain can have interior poles despite finite primitive
        // endpoints. Check these intervals, and endpoint differences subject to cancellation.
        double value = Quadrature(Sample, Math.Min(lower.Value, upper.Value), Math.Max(lower.Value, upper.Value), out double magnitude);
        if (lower.Value > upper.Value) value = -value;
        if (analytic is { } verified && Math.Abs(verified.Value - value) <= 1e-8 * magnitude) return verified;
        if (method == "Analytic") throw new MathError("The primitive could not be verified on this interval.");
        return new(value, unit.Dim, false, unit.InformationPower, unit.Preferred);
    }

    private static IEnumerable<Expr> Denominators(Expr node, Scope scope, CancellationToken token)
    {
        // Branches and scoped inner expressions are evaluated only by their owning operation.
        if (node.Op == "call" && scope.Items.ContainsKey(node.Text))
        {
            Expr expanded;
            try { expanded = SymbolicFunctions.Expand(node, scope, token); }
            catch (MathError) { yield break; }
            foreach (var nested in Denominators(expanded, scope, token)) yield return nested;
            yield break;
        }
        if (node.Op == "call" && AdvancedEvaluation.IsOperation(node.Text)) yield break;
        Expr? denominator = node.Op switch
        {
            "/" or "frac" or "skew" => node.B,
            "^" when node.B.Op == "neg" || node.B.Op == "number" && node.B.Text.StartsWith('-') => node.A,
            _ => null
        };
        if (denominator != null)
        {
            while (denominator.Op is "round" or "square" or "brace" || denominator.Op == "^" &&
                   denominator.B.Op == "number" && int.TryParse(denominator.B.Text, out int degree) && degree > 0)
                denominator = denominator.A;
            if (Regular(denominator, scope)) yield return denominator;
        }
        foreach (var child in node.Args)
        {
            foreach (var nested in Denominators(child, scope, token)) yield return nested;
            if (node.Op == "and") break; // The right operand may be skipped at its poles.
        }
    }

    private static bool Regular(Expr node, Scope scope)
    {
        bool entire = node.Op switch
        {
            "number" or "variable" or "name" or "unit" or "neg" or "+" or "-" or "*" or "round" or "brace" or "square" => true,
            "^" => node.B.Op == "number" && uint.TryParse(node.B.Text, out _),
            "call" => !scope.Items.ContainsKey(node.Text) && node.Text is "exp" or "cos" or "sin" or "abs",
            _ => false
        };
        return entire && node.Args.All(a => Regular(a, scope));
    }

    // Embedded 7-point Gauss / 15-point Kronrod rule on each subinterval.
    private static readonly double[] Nodes = [.9914553711208126,.9491079123427585,.8648644233597691,.7415311855993944,
        .5860872354676911,.4058451513773972,.2077849550078985];
    private static readonly double[] Kronrod = [.02293532201052922,.06309209262997855,.1047900103222502,.1406532597155259,
        .1690047266392679,.1903505780647854,.2044329400752989,.2094821410847278];
    private static readonly double[] Gauss = [.1294849661688697, .2797053914892767, .3818300505051189, .4179591836734694];

    private readonly record struct Panel(double Left, double Right, double Value, double Magnitude, double Error);

    private static double Quadrature(Func<double, double> sample, double lo, double hi, out double magnitude)
    {
        Panel Estimate(double left, double right)
        {
            double half = right / 2 - left / 2, mid = left / 2 + right / 2;
            double center = sample(mid);
            double high = Kronrod[7] * center, low = Gauss[3] * center, abs = Kronrod[7] * Math.Abs(center);
            for (int i = 0; i < Nodes.Length; i++)
            {
                double a = sample(mid - half * Nodes[i]), b = sample(mid + half * Nodes[i]);
                high += Kronrod[i] * (a + b);
                abs += Kronrod[i] * (Math.Abs(a) + Math.Abs(b));
                if ((i & 1) == 1) low += Gauss[i / 2] * (a + b);
            }
            double result = high * half, scale = abs * half;
            if (!double.IsFinite(result) || !double.IsFinite(scale)) throw new MathError("The integral exceeds the finite range.");
            return new(left, right, result, scale, Math.Abs(high - low) * half);
        }
        var panels = new PriorityQueue<Panel, double>();
        double total = 0, error = 0, scale = 0;
        void Include(Panel p)
        {
            panels.Enqueue(p, -p.Error);
            total += p.Value; error += p.Error; scale += p.Magnitude;
        }
        for (int i = 0; i < 4; i++)
        {
            double left = (1 - i / 4.0) * lo + (i / 4.0) * hi;
            double right = (1 - (i + 1) / 4.0) * lo + ((i + 1) / 4.0) * hi;
            sample(left);
            Include(Estimate(left, right));
        }
        while (error > 1e-11 * scale)
        {
            var worst = panels.Dequeue();
            double mid = worst.Left / 2 + worst.Right / 2;
            if (mid == worst.Left || mid == worst.Right) throw new MathError("The integral did not converge on this interval.");
            total -= worst.Value; error -= worst.Error; scale -= worst.Magnitude;
            Include(Estimate(worst.Left, mid));
            Include(Estimate(mid, worst.Right));
        }
        magnitude = scale;
        return total;
    }

    public static Quantity DerivativeAt(Expr expression, string variable, Quantity point, Scope scope, CancellationToken token)
    {
        using var budget = SamplingBudget.Enter();
        Quantity Sample(double x)
        {
            token.ThrowIfCancellationRequested();
            budget.Sample();
            var arg = new Quantity(x, point.Dim, point.Absolute, point.InformationPower);
            return new Evaluator(token).Value(expression, scope.Set(variable, new(arg)));
        }
        var center = Sample(point.Value);
        var unit = new Quantity(1, center.Dim, false, center.InformationPower)
            .Product(new Quantity(1, point.Dim, false, point.InformationPower), true);
        double h = (point.Value == 0 ? 1 : Math.Abs(point.Value)) * 0.001;
        double Side(double step)
        {
            double x = point.Value + step;
            if (x == point.Value) throw new MathError("Cannot resolve a derivative step at this point.");
            return Sample(x).Add(center, true).Value / (x - point.Value);
        }
        double? previous = null, referenceSlope = null;
        for (int i = 0; i < 42; i++, h /= 2)
        {
            if (point.Value + h / 4 == point.Value || point.Value - h / 4 == point.Value) break;
            double left, right, halfLeft, halfRight, quarterLeft, quarterRight;
            try
            {
                left = Side(-h); right = Side(h);
                halfLeft = Side(-h / 2); halfRight = Side(h / 2);
                quarterLeft = Side(-h / 4); quarterRight = Side(h / 4);
            }
            catch (MathError)
            {
                // A valid interior point may lie very close to the boundary of the real domain.
                previous = null;
                continue;
            }
            // Extrapolate each one-sided secant to zero step, eliminating the first
            // two error terms before comparing the sides (a cusp retains two slopes).
            double fromLeft = (8 * quarterLeft - 6 * halfLeft + left) / 3;
            double fromRight = (8 * quarterRight - 6 * halfRight + right) / 3;
            double estimate = (fromLeft + fromRight) / 2;
            double noise = 64 * 2.220446049250313e-16 *
                (Math.Abs(center.Value) / h + Math.Max(Math.Abs(left), Math.Abs(right)));
            referenceSlope ??= Math.Max(Math.Abs(left), Math.Abs(right));
            double tolerance = 1e-8 * Math.Max(referenceSlope.Value, Math.Abs(estimate)) + noise;
            if (previous.HasValue && Math.Abs(fromLeft - fromRight) <= tolerance &&
                Math.Abs(estimate - previous.Value) <= tolerance)
                return new(estimate, unit.Dim, false, unit.InformationPower);
            previous = estimate;
        }
        throw new MathError("The derivative did not converge to a common slope at this point.");
    }
}
