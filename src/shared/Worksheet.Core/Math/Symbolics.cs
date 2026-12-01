using System.Globalization;
using System.Numerics;

namespace Worksheet.Core;

internal readonly record struct Rational
{
    public BigInteger Num { get; }
    public BigInteger Den { get; }
    public Rational(BigInteger n, BigInteger d)
    {
        if (d.IsZero) throw new MathError("Division by zero.");
        var gcd = BigInteger.GreatestCommonDivisor(n, d) * d.Sign;
        Num = n / gcd; Den = d / gcd;
        if (Num.GetBitLength() > 16384 || Den.GetBitLength() > 16384) throw new MathError("Symbolic coefficient limit exceeded.");
    }
    public static Rational Parse(string s)
    {
        string[] parts = s.ToLowerInvariant().Split('e');
        var exponent = parts.Length == 2 && int.TryParse(parts[1], out var e) ? e : 0;
        if (parts.Length == 2 && (!int.TryParse(parts[1], out _) || Math.Abs((long)exponent) > 1000)) throw new MathError("Exponent exceeds exact arithmetic limit.");
        int dot = parts[0].IndexOf('.');
        exponent -= dot < 0 ? 0 : parts[0].Length - dot - 1;
        var n = BigInteger.Parse(parts[0].Replace(".", ""), CultureInfo.InvariantCulture);
        return new(n * BigInteger.Pow(10, Math.Max(0, exponent)), BigInteger.Pow(10, Math.Max(0, -exponent)));
    }
    public static Rational operator +(Rational a, Rational b) => new(a.Num * b.Den + b.Num * a.Den, a.Den * b.Den);
    public static Rational operator *(Rational a, Rational b) => new(a.Num * b.Num, a.Den * b.Den);
    public static Rational operator -(Rational a) => new(-a.Num, a.Den);
    public override string ToString() => Den.IsOne ? Num.ToString() : $"{Num}/{Den}";
}

public static class Symbolics
{
    private static Expr B(string op, Expr a, Expr b) => Expr.Bin(op, a, b);
    private static Expr N(int value) => Expr.Num(value.ToString(CultureInfo.InvariantCulture));
    public static string Run(Expr input, string mode, string variable, Scope scope, CancellationToken cancel)
    {
        int budget = 24000;
        void Step()
        {
            cancel.ThrowIfCancellationRequested();
            if (--budget < 0) throw new MathError("Symbolic expansion limit exceeded.");
        }
        Expr Inline(Expr n, Scope env, Dictionary<string, Expr> local, int depth)
        {
            Step();
            if (depth > 80) throw new MathError("Symbolic expression nesting limit exceeded.");
            if (n.Op is "round" or "square" or "brace") return Inline(n.A, env, local, depth + 1);
            if (n.Op is "variable" or "name" && local.TryGetValue(n.Text, out var bound)) return bound;
            var args = n.Args.Select(a => Inline(a, env, local, depth + 1)).ToArray();
            if (n.Op == "call" && env.Items.TryGetValue(n.Text, out var b))
            {
                var f = b.Function ?? throw new MathError(b.Error ?? "Expected a function.");
                if (args.Length != f.Parameters.Length) throw new MathError("Incorrect function argument count.");
                var bindings = f.Parameters.Zip(args).ToDictionary(p => p.First, p => p.Second);
                // Substitute scalar values captured at definition time.
                foreach (var (name, entry) in f.Closure.Items)
                    if (entry.Value is { Dim: var d } q && d == default)
                        bindings.TryAdd(name, Expr.Num(q.Value.ToString("R", CultureInfo.InvariantCulture)));
                return Inline(f.Body, f.Closure, bindings, depth + 1);
            }
            return n with { Args = args };
        }
        Expr Diff(Expr n)
        {
            Step();
            return n.Op switch
            {
                "number" or "unit" => N(0),
                "name" or "variable" => N(n.Text == variable ? 1 : 0),
                "+" or "-" => B(n.Op, Diff(n.A), Diff(n.B)),
                "neg" => new("neg", "", Diff(n.A)),
                "*" => B("+", B("*", Diff(n.A), n.B), B("*", n.A, Diff(n.B))),
                "/" or "skew" or "frac" => B("/", B("-", B("*", Diff(n.A), n.B), B("*", n.A, Diff(n.B))), B("^", n.B, N(2))),
                "^" when Integer(n.B) is int k => B("*", B("*", N(k), B("^", n.A, N(checked(k - 1)))), Diff(n.A)),
                "call" when n.Args.Length == 1 => B("*", n.Text switch
                {
                    "sin" => new("call", "cos", n.A),
                    "cos" => new("neg", "", new Expr("call", "sin", n.A)),
                    "asinh" => B("/", N(1), new("call", "sqrt", B("+", N(1), B("^", n.A, N(2))))),
                    "exp" => n,
                    "ln" => B("/", N(1), n.A),
                    _ => throw new MathError("Derivative is unsupported for " + n.Text + ".")
                }, Diff(n.A)),
                _ => throw new MathError("Unsupported derivative.")
            };
        }
        var expression = Inline(input, scope, [], 0);
        if (mode == "Differentiate") expression = Diff(expression);
        // A monomial key is the sorted list of its variable factors separated by spaces.
        Dictionary<string, Rational> Multiply(Dictionary<string, Rational> left, Dictionary<string, Rational> right)
        {
            var result = new Dictionary<string, Rational>();
            foreach (var (k, v) in left)
                foreach (var (j, w) in right)
                {
                    Step();
                    var key = string.Join(' ', (k + " " + j).Split(' ', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal));
                    Add(result, key, v * w);
                }
            return result;
        }
        Dictionary<string, Rational> Poly(Expr n)
        {
            Step();
            if (n.Op == "number") return new() { [""] = Rational.Parse(n.Text) };
            if (n.Op is "name" or "variable" or "unit") return new() { [n.Op == "unit" ? "@" + n.Text : n.Text] = new(1, 1) };
            if (n.Args.Length == 0) throw new MathError("Incomplete symbolic expression.");
            var a = Poly(n.A);
            if (n.Op == "neg") return a.ToDictionary(k => k.Key, k => -k.Value);
            if (n.Op == "^" && Integer(n.B) is >= 0 and <= 64)
            {
                var p = new Dictionary<string, Rational> { { "", new(1, 1) } };
                for (int i = 0; i < Integer(n.B); i++) p = Multiply(p, a);
                return p;
            }
            if (n.Op is not ("+" or "-" or "*" or "/" or "skew" or "frac")) throw new NotSupportedException();
            var b = Poly(n.B);
            if (n.Op == "*") return Multiply(a, b);
            if (n.Op is "/" or "skew" or "frac")
            {
                if (b.Count != 1 || !b.TryGetValue("", out var divisor)) throw new NotSupportedException();
                return a.ToDictionary(k => k.Key, k => k.Value * new Rational(divisor.Den, divisor.Num));
            }
            foreach (var (key, v) in b) Add(a, key, n.Op == "+" ? v : -v);
            return a;
        }
        try
        {
            var p = Poly(expression);
            return mode == "Factor" ? Factor(p) : Display(p);
        }
        catch (NotSupportedException) when (mode is "Simplify" or "Differentiate")
        {
            Expr Clean(Expr n)
            {
                Step();
                var a = n.Args.Select(Clean).ToArray();
                if (a.Length == 2 && n.Op == "*" && a[0] == a[1]) return B("^", a[0], N(2));
                if (a.Length == 2 && a[1] is { Op: "number", Text: "1" } && n.Op is "*" or "^" or "/") return a[0];
                if (a.Length == 2 && a[0] is { Op: "number", Text: "1" } && n.Op == "*") return a[1];
                if (a.Length == 2 && a[1] is { Op: "number", Text: "0" } && n.Op is "+" or "-") return a[0];
                return n with { Args = a };
            }
            return Clean(expression).Source();
        }
        catch (NotSupportedException) { throw new MathError("This operation requires a polynomial."); }
    }
    private static int? Integer(Expr n) => n.Op == "neg" ? -Integer(n.A) : n.Op == "number" && int.TryParse(n.Text, out int v) ? v : null;
    private static void Add(Dictionary<string, Rational> p, string key, Rational v)
    {
        if (p.TryGetValue(key, out var old)) v += old;
        if (v.Num.IsZero) p.Remove(key); else p[key] = v;
    }
    private static string Display(Dictionary<string, Rational> p)
    {
        var s = "";
        foreach (var (key, v) in p.OrderByDescending(k => k.Key.Length == 0 ? 0 : k.Key.Count(c => c == ' ') + 1).ThenBy(k => k.Key, StringComparer.Ordinal))
        {
            if (v.Num.IsZero) continue;
            var sign = v.Num.Sign < 0 ? (s == "" ? "−" : " − ") : (s == "" ? "" : " + ");
            string coefficient = new Rational(BigInteger.Abs(v.Num), v.Den).ToString();
            string factors = string.Join("·", key.Split(' ', StringSplitOptions.RemoveEmptyEntries).GroupBy(x => x)
                .Select(g =>
                {
                    string symbol = g.Key.StartsWith('@') ? Catalog.Get(g.Key[1..]).Symbol : g.Key;
                    return g.Count() switch { 1 => symbol, 2 => symbol + "²", 3 => symbol + "³", var n => symbol + "^" + n };
                }));
            s += sign + (factors != "" && coefficient == "1" ? "" : coefficient) + factors;
        }
        return s == "" ? "0" : s;
    }
    private static string? SquareRoot(string key, Rational value)
    {
        static BigInteger? ExactRoot(BigInteger n)
        {
            if (n.IsZero) return BigInteger.Zero;
            var x = BigInteger.One << (int)((n.GetBitLength() + 1) / 2);
            while (true)
            {
                var smaller = (x + n / x) / 2;
                if (smaller >= x) return x * x == n ? x : null;
                x = smaller;
            }
        }
        if (ExactRoot(value.Num) is not { } num || ExactRoot(value.Den) is not { } den) return null;
        var factors = key.Split(' ', StringSplitOptions.RemoveEmptyEntries).GroupBy(t => t).ToList();
        if (factors.Any(g => g.Count() % 2 != 0)) return null;
        var rootKey = string.Join(' ', factors.SelectMany(g => Enumerable.Repeat(g.Key, g.Count() / 2)));
        return Display(new() { [rootKey] = new(num, den) });
    }
    private static string Factor(Dictionary<string, Rational> p)
    {
        if (p.Count < 2) return Display(p);
        if (p.Count == 2)
        {
            var positive = p.FirstOrDefault(t => t.Value.Num.Sign > 0);
            var negative = p.FirstOrDefault(t => t.Value.Num.Sign < 0);
            if (positive.Key != null && negative.Key != null &&
                SquareRoot(positive.Key, positive.Value) is { } a && SquareRoot(negative.Key, -negative.Value) is { } b)
                return $"({a} − {b})({a} + {b})";
        }
        var common = p.Keys.First().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        foreach (var key in p.Keys.Skip(1))
        {
            var terms = key.Split(' ').ToList();
            common.RemoveAll(term => !terms.Remove(term));
        }
        BigInteger gcd = p.Values.Select(v => BigInteger.Abs(v.Num)).Aggregate(BigInteger.GreatestCommonDivisor);
        BigInteger lcm = p.Values.Select(v => v.Den).Aggregate((a, b) => a / BigInteger.GreatestCommonDivisor(a, b) * b);
        var coefficient = new Rational(gcd, lcm);
        if (common.Count == 0 && coefficient == new Rational(1, 1)) return Display(p);
        var inner = new Dictionary<string, Rational>();
        foreach (var (key, v) in p)
        {
            var terms = key.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            foreach (var term in common) terms.Remove(term);
            inner.Add(string.Join(' ', terms), v * new Rational(lcm, gcd));
        }
        return Display(new() { [string.Join(' ', common)] = coefficient }) + "(" + Display(inner) + ")";
    }
}
