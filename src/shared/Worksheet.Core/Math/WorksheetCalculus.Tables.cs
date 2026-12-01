namespace Worksheet.Core;

public static partial class WorksheetCalculus
{
    private sealed partial class PrimitiveRules
    {
        // Each table entry is a primitive in u. Ratio checks the remaining
        // integrand against du/dx, including constant affine substitutions.
        private Expr? TableIntegral(Expr n)
        {
            if (n.Op == "*")
            {
                if ((WaveProduct(n.A, n.B) ?? WaveProduct(n.B, n.A) ??
                    LogProduct(n.A, n.B) ?? LogProduct(n.B, n.A)) is { } product) return product;
                return TableSubstitute(n.A, n.B) ?? TableSubstitute(n.B, n.A) ?? TableSubstitute(N(1), n);
            }
            if (n.Op == "/")
            {
                if (n.A.Op == "call" && n.A.Text == "ln" && n.A.Args.Length == 1 && Same(n.A.A, n.B))
                    return LogProduct(Pow(n.B, -1), n.A);
                return TableSubstitute(n.A, Div(N(1), n.B));
            }
            return TableSubstitute(N(1), n);
        }

        private Expr? TableSubstitute(Expr factor, Expr kernel)
        {
            Expr u, primitive;
            if (kernel.Op == "call" && kernel.Args.Length == 1 && kernel.Text is "sinh" or "cosh" or "tanh")
            {
                u = kernel.A;
                primitive = kernel.Text switch
                {
                    "sinh" => Call("cosh", u),
                    "cosh" => Call("sinh", u),
                    _ => Call("ln", Call("cosh", u))
                };
            }
            else if (Squared(kernel) is { Op: "call", Args.Length: 1, Text: "sin" or "cos" } wave)
            {
                u = wave.A;
                var harmonic = Div(Call("sin", Mul(N(2), u)), N(4));
                primitive = Add(Div(u, N(2)), wave.Text == "sin" ? Neg(harmonic) : harmonic);
            }
            else if (kernel.Op == "/" && Is(kernel.A, "1"))
            {
                var denominator = kernel.B;
                bool arcsine = denominator.Op == "call" && denominator.Text == "sqrt" && denominator.Args.Length == 1;
                var sum = arcsine ? denominator.A : denominator;
                if (sum.Op != (arcsine ? "-" : "+")) return null;
                Expr constant = sum.A, square = sum.B;
                if (!arcsine && Depends(constant)) (constant, square) = (square, constant);
                if (Depends(constant) || Squared(square) is not { } argument) return null;
                var c = new Evaluator(token).Value(constant, scope);
                if (c.Dim != default || c.InformationPower != 0 || c.Value <= 0) return null;
                u = argument;
                var scale = Is(constant, "1") ? N(1) : Call("sqrt", constant);
                primitive = Call(arcsine ? "asin" : "atan", Div(u, scale));
                if (!arcsine) primitive = Div(primitive, scale);
            }
            else return null;

            var derivative = Slope(u);
            if (derivative == null || Ratio(factor, derivative) is not { } ratio) return null;
            return Mul(ratio, primitive);
        }

        private static Expr? Squared(Expr n) =>
            n.Op == "^" && Integer(n.B, out int power) && power == 2 ? n.A :
            n.Op == "*" && Same(n.A, n.B) ? n.A : null;

        private Expr? WaveProduct(Expr exponential, Expr wave)
        {
            if (exponential is not { Op: "call", Text: "exp", Args.Length: 1 } ||
                wave is not { Op: "call", Text: "sin" or "cos", Args.Length: 1 }) return null;
            var a = Slope(exponential.A); var b = Slope(wave.A);
            if (a == null || b == null || Depends(a) || Depends(b)) return null;
            var denominator = Add(Pow(a, 2), Pow(b, 2));
            if (new Evaluator(token).Value(denominator, scope).Value == 0) return null;
            var other = Call(wave.Text == "sin" ? "cos" : "sin", wave.A);
            var harmonic = Mul(b, other);
            var numerator = Add(Mul(a, wave), wave.Text == "sin" ? Neg(harmonic) : harmonic);
            return Div(Mul(exponential, numerator), denominator);
        }

        private Expr? LogProduct(Expr power, Expr log)
        {
            if (log is not { Op: "call", Text: "ln", Args.Length: 1 }) return null;
            Expr u = log.A;
            int n = 1;
            if (!Same(power, u) && !(power.Op == "^" && Same(power.A, u) && Integer(power.B, out n))) return null;
            var derivative = Slope(u);
            if (derivative == null || Ratio(N(1), derivative) is not { } scale) return null;
            if (n == -1) return Mul(scale, Div(Pow(log, 2), N(2)));
            var k = N(n + 1);
            return Mul(scale, Mul(Div(Pow(u, n + 1), k), Add(log, Neg(Div(N(1), k)))));
        }
    }
}
