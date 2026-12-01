using System.Numerics;

namespace Worksheet.Core;

public static partial class WorksheetCalculus
{
    // Called after interval/domain verification. Only numeric literals and operations
    // that can be evaluated exactly may contribute to this optional presentation.
    public static string? ExactFraction(Expr exactintCall, Scope scope, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (exactintCall is not { Op: "call", Text: "exactint", Args.Length: 4 } ||
            exactintCall.B.Op is not ("name" or "variable") || scope.Items.ContainsKey("exactint")) return null;
        string variable = exactintCall.B.Text;
        int budget = 6000;
        void Step()
        {
            token.ThrowIfCancellationRequested();
            if (--budget < 0) throw new MathError("Exact fraction evaluation limit exceeded.");
        }
        bool RationalSource(Expr e)
        {
            Step();
            return e.Op switch
            {
                "number" => true,
                "variable" or "name" => e.Text == variable,
                "round" or "square" or "brace" or "neg" or "+" or "-" or "*" or "/" or "frac" or "skew" or "^" => e.Args.All(RationalSource),
                _ => false
            };
        }
        Rational? Evaluate(Expr e, Rational? x)
        {
            Step();
            if (e.Op == "number") return e.Text.Length > 1200 ? null : Rational.Parse(e.Text);
            if (e.Op is "variable" or "name") return e.Text == variable ? x : null;
            if (e.Args.Length == 0 || Evaluate(e.A, x) is not { } a) return null;
            if (e.Op is "round" or "square" or "brace") return a;
            if (e.Op == "neg") return -a;
            if (e.Args.Length != 2 || Evaluate(e.B, x) is not { } b) return null;
            switch (e.Op)
            {
                case "+": return a + b;
                case "-": return a + (-b);
                case "*": return a * b;
                case "/": case "skew": case "frac": return a * new Rational(b.Den, b.Num);
                case "^":
                    if (a.Num.IsOne && a.Den.IsOne) return a;
                    if (a.Num.IsZero && b.Num.Sign > 0) return a;
                    if (!b.Den.IsOne || BigInteger.Abs(b.Num) > 256) return null;
                    int power = (int)b.Num;
                    long bits = Math.Max(a.Num.GetBitLength(), a.Den.GetBitLength());
                    if (bits * Math.Abs(power) > 16384) return null;
                    var numerator = BigInteger.Pow(a.Num, Math.Abs(power));
                    var denominator = BigInteger.Pow(a.Den, Math.Abs(power));
                    return power < 0 ? new(denominator, numerator) : new(numerator, denominator);
                default: return null;
            }
        }
        try
        {
            if (!RationalSource(exactintCall.A) ||
                Evaluate(exactintCall.Args[2], null) is not { } lower ||
                Evaluate(exactintCall.Args[3], null) is not { } upper) return null;
            var primitive = Primitive(exactintCall.A, variable, scope, token);
            if (Evaluate(primitive, lower) is not { } from || Evaluate(primitive, upper) is not { } to) return null;
            var result = to + (-from);
            return result.Den.IsOne ? null : result.ToString();
        }
        catch (Exception e) when (e is MathError or FormatException or OverflowException) { return null; }
    }
}
