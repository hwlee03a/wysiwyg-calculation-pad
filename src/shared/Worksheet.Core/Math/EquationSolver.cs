using System.Numerics;

namespace Worksheet.Core;

/// <summary>Solves a real, dimensionless residual or a two-sided equality for one unknown.</summary>
public static class EquationSolver
{
    private const double Epsilon = 2.2204460492503131e-16;
    private const string NewtonFailure = "Newton did not converge to a verified real root. Choose Graph with a bracket around the crossing or change the initial guess.";

    public static double[] Solve(Expr residual, string variable, Scope scope, string method, double guess,
        double lower, double upper, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(variable)) throw new MathError("Choose a variable to solve for.");
        if (method is not ("Auto" or "Newton" or "Graph")) throw new MathError("Choose Auto, Newton or Graph.");
        if (method == "Graph" && (!double.IsFinite(lower) || !double.IsFinite(upper) || lower >= upper))
            throw new MathError("Graph requires a finite increasing bracket.");
        var expression = residual.Op == "==" ? Expr.Bin("-", residual.A, residual.B) : residual;
        Evaluator.CheckFunction(expression, [variable], scope, "");
        double Evaluate(double x)
        {
            token.ThrowIfCancellationRequested();
            var local = scope.Set(variable, new(new Quantity(x)));
            return Quantity.Scalar(new Evaluator(token).Value(expression, local));
        }

        // Keep the original tree for residual checks and numerical methods. A worksheet function
        // can expose a polynomial after substituting its arguments and its captured bindings.
        Expr analytic = expression;
        Rational[]? polynomial = null;
        try
        {
            if (method == "Auto") analytic = SymbolicFunctions.Expand(expression, scope, token);
            polynomial = Polynomial(analytic, variable, scope, token);
        }
        catch (MathError) { /* The expression may still be numerically evaluable, including unit cancellation. */ }

        if (polynomial is { Length: 1 })
        {
            if (polynomial[0].Num.IsZero) throw new MathError("Every real value satisfies this equation.");
            return [];
        }
        if (method == "Auto" && polynomial != null)
        {
            var coefficients = polynomial.Select(Approximate).ToArray();
            bool Verified(double candidate)
            {
                var error = TryValue(Evaluate, candidate);
                if (!double.IsFinite(error)) return false;
                double scale = 0;
                for (int i = coefficients.Length - 1; i >= 0; i--)
                    scale = scale * Math.Abs(candidate) + Math.Abs(coefficients[i]);
                return error == 0 || (double.IsFinite(scale) && Math.Abs(error) <= 512 * Epsilon * scale);
            }
            var intervals = new RootIntervals(polynomial, token);
            var candidates = coefficients.All(double.IsFinite) && coefficients[^1] != 0
                ? Unique(PolynomialRoots(coefficients).Where(Verified)) : [];
            if (!intervals.HasRepeated && intervals.Covers(candidates)) return candidates;
            var isolated = intervals.Isolate();
            if (isolated.All(Verified) && isolated.Distinct().Count() == isolated.Length) return isolated;
            throw new MathError("The complete set of polynomial roots could not be verified within numeric precision. Choose Graph with a bracket.");
        }
        if (method == "Auto" && Invert(analytic, variable, scope, Evaluate, token) is { } inverse) return inverse;

        if (method is "Auto" or "Newton")
        {
            if (!double.IsFinite(guess)) throw new MathError("Enter a finite initial guess for Newton.");
            // Report an invalid starting domain or quantity before running iterations.
            try { Evaluate(guess); }
            catch (MathError ex) { throw new MathError(ex.Message + " " + NewtonFailure); }
            if (Newton(Evaluate, guess, double.NegativeInfinity, double.PositiveInfinity, token) is { } root)
                return [root];
            throw new MathError(NewtonFailure);
        }
        return Scan(Evaluate, lower, upper, token);
    }

    // The same Sturm sequence used by the equation solver counts distinct poles
    // even if two of them fall between consecutive quadrature samples.
    internal static bool PolynomialHasRootOn(Expr expression, string variable, Scope scope,
        double lower, double upper, CancellationToken token)
    {
        try
        {
            var coefficients = Polynomial(expression, variable, scope, token);
            if (coefficients is not { Length: > 1 }) return false;
            return new RootIntervals(coefficients, token).HasRootOn(Math.Min(lower, upper), Math.Max(lower, upper));
        }
        catch (MathError) { return false; } // Non-scalar coefficients or an unrepresentable global root bound.
    }

    private static double[]? Invert(Expr expression, string variable, Scope scope, Func<double, double> evaluate,
        CancellationToken token)
    {
        var call = expression;
        double target = 0;
        if (expression.Op == "-")
        {
            var constant = expression.B;
            call = expression.A;
            if (DependsOn(constant, variable)) (call, constant) = (constant, call);
            if (DependsOn(constant, variable)) return null;
            target = Quantity.Scalar(new Evaluator(token).Value(constant, scope));
        }
        if (call.Op != "call" || call.Args.Length != 1 || scope.Items.ContainsKey(call.Text) ||
            Polynomial(call.A, variable, scope, token) is not { Length: 2 } linear) return null;
        double rhs;
        switch (call.Text)
        {
            case "exp": if (target <= 0) return []; rhs = Math.Log(target); break;
            case "ln": rhs = Math.Exp(target); break;
            case "log": rhs = Math.Pow(10, target); break;
            case "sqrt": if (target < 0) return []; rhs = target * target; break;
            default: return null;
        }
        double root = (rhs - Approximate(linear[0])) / Approximate(linear[1]);
        double error = TryValue(evaluate, root);
        if (double.IsFinite(error) && Math.Abs(error) <= 128 * Epsilon * Math.Max(1, Math.Abs(target))) return [root];
        throw new MathError("The inverse-function root could not be verified within numeric precision. Choose Graph with a bracket.");
    }

    // The signs in a Sturm sequence certify the number of distinct real
    // roots, including repeated roots for which Ferrari's quadratics can
    // round a zero discriminant to either side. Every double coefficient is
    // an exact dyadic rational. Clearing powers of two gives integer signs.
    private sealed class RootIntervals
    {
        private readonly List<BigInteger[]> sequence;
        private readonly double bound;
        private readonly CancellationToken token;
        private readonly int left, right;
        public int Count => left - right;
        public bool HasRepeated { get; }

        public RootIntervals(Rational[] coefficients, CancellationToken token)
        {
            this.token = token;
            var denominator = coefficients.Aggregate(BigInteger.One, (lcm, c) =>
                lcm / BigInteger.GreatestCommonDivisor(lcm, c.Den) * c.Den);
            var polynomial = Primitive(coefficients.Select(c => c.Num * (denominator / c.Den)).ToArray());
            int degree = polynomial.Length - 1;
            double leadLog = BigInteger.Log(BigInteger.Abs(polynomial[^1]), 2);
            double log = Enumerable.Range(0, degree).Where(i => !polynomial[i].IsZero)
                .Select(i => (BigInteger.Log(BigInteger.Abs(polynomial[i]), 2) - leadLog) / (degree - i))
                .DefaultIfEmpty(0).Max();
            sequence = Sequence(polynomial);
            if (sequence[^1].Length > 1)
            {
                HasRepeated = true;
                // Remove repeated factors before evaluating variations at a root.
                var divisor = sequence[^1];
                var quotient = new BigInteger[polynomial.Length - divisor.Length + 1];
                for (int k = quotient.Length - 1; k >= 0; k--)
                {
                    quotient[k] = polynomial[k + divisor.Length - 1] / divisor[^1];
                    for (int j = 0; j < divisor.Length; j++) polynomial[k + j] -= quotient[k] * divisor[j];
                }
                sequence = Sequence(Primitive(quotient));
            }
            bound = Math.ScaleB(1, Math.Clamp((int)Math.Ceiling(log) + 2, -1074, 1024));
            if (!double.IsFinite(bound)) bound = double.MaxValue;
            left = InfinityVariation(negative: true); right = InfinityVariation(negative: false);
            int lowerChanges = Variation(-bound, out bool lowerRoot);
            if (left != lowerChanges + (lowerRoot ? 1 : 0) || right != Variation(bound, out _))
                throw new MathError("A real root lies outside the finite number range.");
        }

        private int InfinityVariation(bool negative)
        {
            int previous = 0, count = 0;
            foreach (var p in sequence)
            {
                int sign = p[^1].Sign * (negative && p.Length % 2 == 0 ? -1 : 1);
                if (previous != 0 && previous != sign) count++;
                previous = sign;
            }
            return count;
        }

        private static BigInteger[] Primitive(BigInteger[] p)
        {
            int last = Array.FindLastIndex(p, x => !x.IsZero);
            if (last < 0) return [];
            var gcd = p.Aggregate(BigInteger.Zero, BigInteger.GreatestCommonDivisor);
            return p[..(last + 1)].Select(c => c / gcd).ToArray();
        }

        private static List<BigInteger[]> Sequence(BigInteger[] p)
        {
            var sequence = new List<BigInteger[]> { p, Primitive(p.Skip(1).Select((c, i) => c * (i + 1)).ToArray()) };
            while (sequence[^1].Length > 1)
            {
                var divisor = sequence[^1];
                var remainder = sequence[^2];
                while (remainder.Length >= divisor.Length)
                {
                    int offset = remainder.Length - divisor.Length;
                    var f = remainder[^1] * divisor[^1].Sign;
                    var g = BigInteger.Abs(divisor[^1]);
                    remainder = remainder.Select(c => c * g).ToArray();
                    for (int i = 0; i < divisor.Length; i++) remainder[offset + i] -= divisor[i] * f;
                    remainder = Primitive(remainder);
                }
                if (remainder.Length == 0) break;
                sequence.Add(remainder.Select(c => -c).ToArray());
            }
            return sequence;
        }

        private int Variation(double x, out bool root)
        {
            token.ThrowIfCancellationRequested();
            var (num, power) = Parts(x);
            if (power > 0) num <<= power;
            int denominatorBits = Math.Max(0, -power);
            int changes = 0, previous = 0;
            root = false;
            foreach (var p in sequence)
            {
                BigInteger v = p[^1];
                int bits = 0;
                for (int i = p.Length - 2; i >= 0; i--)
                {
                    bits += denominatorBits;
                    v = v * num + (p[i] << bits);
                }
                if (v.IsZero)
                {
                    if (ReferenceEquals(p, sequence[0])) root = true;
                    continue;
                }
                if (previous != 0 && previous != v.Sign) changes++;
                previous = v.Sign;
            }
            return changes;
        }

        public bool HasRootOn(double lower, double upper)
        {
            int low = Variation(lower, out bool lowerRoot);
            int high = Variation(upper, out bool upperRoot);
            return lowerRoot || upperRoot || low > high;
        }

        public bool Covers(double[] roots)
        {
            if (roots.Length != Count) return false;
            for (int i = 1; i < roots.Length; i++)
                if (Variation(roots[i - 1] * 0.5 + roots[i] * 0.5, out _) != left - i) return false;
            return true;
        }

        public double[] Isolate()
        {
            var roots = new List<double>();
            for (int i = 0; i < Count; i++)
            {
                int target = left - i;
                double lo = -bound, hi = bound;
                if (i == 0 && Variation(lo, out bool exact) < target && exact) { roots.Add(lo); continue; }
                for (int iteration = 0; iteration < 2200; iteration++)
                {
                    double mid = Math.Sign(lo) == Math.Sign(hi) ? lo + (hi - lo) * 0.5 : lo * 0.5 + hi * 0.5;
                    if (mid == lo || mid == hi) break;
                    int changes = Variation(mid, out bool exactRoot);
                    if (exactRoot && changes == target - 1) { hi = mid; break; }
                    if (changes >= target) lo = mid; else hi = mid;
                }
                // The root lies in (lo, hi]; an exactly representable root is hi.
                roots.Add(hi);
            }
            return roots.ToArray();
        }
    }
    private static (BigInteger Mantissa, int Power) Parts(double x)
    {
        long bits = BitConverter.DoubleToInt64Bits(x);
        int power = (int)((bits >> 52) & 2047);
        long mantissa = bits & 0x000fffffffffffff;
        if (power != 0) mantissa |= 1L << 52;
        return (bits < 0 ? -mantissa : mantissa, Math.Max(1, power) - 1075);
    }

    private static double Approximate(Rational r)
    {
        int n = Math.Max(0, (int)BigInteger.Abs(r.Num).GetBitLength() - 54);
        int d = Math.Max(0, (int)r.Den.GetBitLength() - 54);
        return Math.ScaleB(r.Num.Sign * (double)(BigInteger.Abs(r.Num) >> n) / (double)(r.Den >> d), n - d);
    }

    private static readonly Rational Zero = new(0, 1), One = new(1, 1);

    private static Rational[]? Polynomial(Expr n, string variable, Scope scope, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (n.Op is "name" or "variable" && n.Text == variable) return [Zero, One];
        if (!DependsOn(n, variable))
        {
            var (m, power) = Parts(Quantity.Scalar(new Evaluator(token).Value(n, scope)));
            return [new Rational(m << Math.Max(0, power), BigInteger.One << Math.Max(0, -power))];
        }
        if (n.Op is not ("round" or "brace" or "square" or "neg" or "+" or "-" or "*" or "/" or "frac" or "skew" or "^")) return null;
        var a = Polynomial(n.A, variable, scope, token);
        if (a == null) return null;
        if (n.Op is "round" or "brace" or "square") return a;
        if (n.Op == "neg") return a.Select(v => -v).ToArray();
        var b = Polynomial(n.B, variable, scope, token);
        if (b == null) return null;
        Rational[]? c;
        switch (n.Op)
        {
            case "+": case "-":
                c = Enumerable.Repeat(Zero, Math.Max(a.Length, b.Length)).ToArray();
                a.CopyTo(c, 0);
                for (int i = 0; i < b.Length; i++) c[i] += n.Op == "+" ? b[i] : -b[i];
                break;
            case "*": c = Multiply(a, b); break;
            case "/": case "frac": case "skew":
                if (b.Length != 1 || b[0].Num.IsZero) return null;
                var reciprocal = new Rational(b[0].Den, b[0].Num);
                c = a.Select(v => v * reciprocal).ToArray(); break;
            default:
                if (b.Length != 1 || !b[0].Den.IsOne || b[0].Num < 0 || b[0].Num > 4) return null;
                c = [One];
                for (int i = 0; i < (int)b[0].Num && c != null; i++) c = Multiply(c, a);
                break;
        }
        if (c == null) return null;
        int last = Array.FindLastIndex(c, v => !v.Num.IsZero);
        return c[..Math.Max(1, last + 1)];
    }

    private static bool DependsOn(Expr n, string variable) =>
        (n.Op is "name" or "variable" && n.Text == variable) || n.Args.Any(child => DependsOn(child, variable));

    private static Rational[]? Multiply(Rational[] a, Rational[] b)
    {
        if (a.Length + b.Length - 2 > 4) return null;
        var product = Enumerable.Repeat(Zero, a.Length + b.Length - 1).ToArray();
        for (int i = 0; i < a.Length; i++)
            for (int j = 0; j < b.Length; j++) product[i + j] += a[i] * b[j];
        return product;
    }

    private static double[] PolynomialRoots(double[] c)
    {
        int degree = c.Length - 1;
        if (degree == 1) return [-c[0] / c[1]];
        if (c[0] == 0) return [0, .. PolynomialRoots(c[1..])];
        // x = 2^k y gives a monic polynomial with moderate coefficients.
        // Compute ratios with separate binary exponents to avoid overflow.
        int k = (int)Math.Ceiling(Enumerable.Range(0, degree).Where(i => c[i] != 0)
            .Max(i => (Math.Log2(Math.Abs(c[i])) - Math.Log2(Math.Abs(c[degree]))) / (degree - i)));
        k = Math.Clamp(k, -1074, 1023);
        int leadExp = Math.ILogB(Math.Abs(c[degree]));
        double lead = Math.ScaleB(c[degree], -leadExp);
        var m = new double[degree + 1];
        for (int i = 0; i <= degree; i++)
        {
            if (c[i] == 0) continue;
            int exp = Math.ILogB(Math.Abs(c[i]));
            m[i] = Math.ScaleB(Math.ScaleB(c[i], -exp) / lead, exp - leadExp + (i - degree) * k);
        }
        double[] roots = degree switch
        {
            2 => Quadratic(m[1], m[0]),
            3 => Cubic(m[2], m[1], m[0]),
            4 => Quartic(m[3], m[2], m[1], m[0]),
            _ => throw new MathError("Unsupported polynomial degree.")
        };
        return roots.Select(y => Math.ScaleB(y, k)).ToArray();
    }

    private static double[] Quadratic(double b, double c)
    {
        double d = Math.FusedMultiplyAdd(b, b, -4 * c);
        if (d < 0) return [];
        if (d == 0) return [-b / 2];
        double q = -0.5 * (b + Math.CopySign(Math.Sqrt(d), b));
        return [q, c / q];
    }

    private static double[] Cubic(double a, double b, double c)
    {
        // Cardano for the depressed cubic y³ + p y + q.
        double shift = a / 3, p = Math.FusedMultiplyAdd(-a, shift, b);
        double q = Math.FusedMultiplyAdd(shift, 2 * shift * shift - b, c);
        double h = q / 2, t = p / 3, t3 = t * t * t;
        double d = Math.FusedMultiplyAdd(h, h, t3);
        double tolerance = 16 * Epsilon * (h * h + Math.Abs(t3));
        if (d > tolerance)
        {
            double u = Math.Cbrt(-h - Math.CopySign(Math.Sqrt(d), h));
            return [u - t / u - shift];
        }
        if (d >= -tolerance)
        {
            double u = Math.Cbrt(-h);
            return u == 0 ? [-shift] : [2 * u - shift, -u - shift];
        }
        double radius = 2 * Math.Sqrt(-t);
        double theta = Math.Atan2(Math.Sqrt(-d), -h) / 3;
        return [radius * Math.Cos(theta) - shift, radius * Math.Cos(theta + 2 * Math.PI / 3) - shift,
            radius * Math.Cos(theta - 2 * Math.PI / 3) - shift];
    }

    private static double[] Quartic(double a, double b, double c, double d)
    {
        // Ferrari factors y⁴ + p y² + q y + r as
        // (y² + s y + t)(y² - s y + u), with z=s² from a resolvent cubic.
        double shift = a / 4, shift2 = shift * shift;
        double p = b - 6 * shift2, q = c + shift * (8 * shift2 - 2 * b);
        double r = d + shift * (shift * (b - 3 * shift2) - c);
        var roots = new List<double>();
        if (q == 0)
        {
            foreach (double z in Quadratic(p, r).Where(z => z >= 0))
            {
                double y = Math.Sqrt(z);
                roots.Add(y - shift);
                if (y != 0) roots.Add(-y - shift);
            }
        }
        else
        {
            double z = Cubic(2 * p, p * p - 4 * r, -q * q).Max();
            if (!(z > 0)) return []; // The root count will request interval isolation.
            double s = Math.Sqrt(z);
            double larger = 0.5 * (p + z + Math.CopySign(Math.Abs(q / s), p + z));
            double smaller = r / larger;
            bool upperLarger = Math.CopySign(1, p + z) == Math.CopySign(1, q);
            var (t, u) = upperLarger ? (smaller, larger) : (larger, smaller);
            roots.AddRange(Quadratic(s, t).Select(y => y - shift));
            roots.AddRange(Quadratic(-s, u).Select(y => y - shift));
        }
        return roots.ToArray();
    }

    private static double TryValue(Func<double, double> evaluate, double x)
    {
        if (!double.IsFinite(x)) return double.NaN;
        try { return evaluate(x); }
        catch (MathError) { return double.NaN; }
    }

    private static double[] Unique(IEnumerable<double> values)
    {
        var roots = new List<double>();
        foreach (double x in values.Where(double.IsFinite).Order())
            if (roots.Count == 0 || Math.Abs(x - roots[^1]) > 256 * Epsilon * Math.Max(Math.Abs(x), Math.Abs(roots[^1])))
                roots.Add(x == 0 ? 0 : x);
        return roots.ToArray();
    }

    private static double? Newton(Func<double, double> evaluate, double x, double lower, double upper, CancellationToken token)
    {
        for (int i = 0; i < 128; i++)
        {
            token.ThrowIfCancellationRequested();
            double f = TryValue(evaluate, x);
            if (!double.IsFinite(f)) return null;
            if (f == 0) return x;
            double h = 6e-6 * Math.Max(1, Math.Abs(x));
            double a = TryValue(evaluate, x - h), b = TryValue(evaluate, x + h);
            double slope = double.IsFinite(a) && double.IsFinite(b) ? (b - a) / (2 * h)
                : double.IsFinite(b) ? (b - f) / h : (f - a) / h;
            if (!double.IsFinite(slope) || slope == 0) return null;
            double correction = f / slope;
            if (Math.Abs(correction) <= 32 * Epsilon * Math.Max(1, Math.Abs(x)) &&
                Math.Abs(f) <= 1e-7 * Math.Max(Math.Abs(b - f), Math.Abs(f - a))) return x;
            double next = x - correction;
            if (!double.IsFinite(next) || next == x || next < lower || next > upper) return null;
            x = next;
        }
        return null;
    }

    private static double[] Scan(Func<double, double> evaluate, double lower, double upper, CancellationToken token)
    {
        const int intervals = 1024;
        var roots = new List<double>();
        double lastX = lower, lastF = TryValue(evaluate, lower), priorF = double.NaN, priorX = lower;
        if (lastF == 0) roots.Add(lower);
        int valid = double.IsFinite(lastF) ? 1 : 0;
        for (int i = 1; i <= intervals; i++)
        {
            token.ThrowIfCancellationRequested();
            double t = (double)i / intervals, x = (1 - t) * lower + t * upper;
            double f = TryValue(evaluate, x);
            if (double.IsFinite(f)) valid++;
            if (f == 0) roots.Add(x);
            if (double.IsFinite(lastF) && double.IsFinite(f) && lastF != 0 && f != 0 && Math.Sign(lastF) != Math.Sign(f) &&
                Bisect(evaluate, lastX, x, lastF, f, token) is { } crossing) roots.Add(crossing);
            if (double.IsFinite(priorF) && double.IsFinite(lastF) && double.IsFinite(f) && lastF != 0 &&
                Math.Sign(priorF) == Math.Sign(lastF) && Math.Sign(f) == Math.Sign(lastF) &&
                Math.Abs(lastF) < Math.Abs(priorF) && Math.Abs(lastF) < Math.Abs(f) &&
                Newton(evaluate, lastX, priorX, x, token) is { } tangent) roots.Add(tangent);
            priorX = lastX; priorF = lastF; lastX = x; lastF = f;
        }
        if (valid == 0)
            throw new MathError("No finite scalar values were found in the graph bracket.");
        return Unique(roots);
    }

    private static double? Bisect(Func<double, double> evaluate, double lo, double hi, double fl, double fh, CancellationToken token)
    {
        double initial = Math.Min(Math.Abs(fl), Math.Abs(fh));
        for (int i = 0; i < 160; i++)
        {
            token.ThrowIfCancellationRequested();
            double x = lo * 0.5 + hi * 0.5;
            if (x == lo || x == hi) break;
            double f = TryValue(evaluate, x);
            if (!double.IsFinite(f)) return null;
            if (f == 0) return x;
            if (Math.Sign(f) == Math.Sign(fl)) { lo = x; fl = f; }
            else { hi = x; fh = f; }
        }
        // A sign change at a pole also narrows to one representable x.
        // The residual must shrink as the interval closes around a true root.
        double best = Math.Min(Math.Abs(fl), Math.Abs(fh));
        return best <= initial * 1e-7 ? (Math.Abs(fl) < Math.Abs(fh) ? lo : hi) : null;
    }
}
