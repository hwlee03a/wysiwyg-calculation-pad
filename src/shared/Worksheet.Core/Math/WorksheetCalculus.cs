using System.Globalization;

namespace Worksheet.Core;

public static partial class WorksheetCalculus
{
    private static Expr N(int n) => Expr.Num(n.ToString(CultureInfo.InvariantCulture));
    private static bool Is(Expr e, string value) => e.Op == "number" && e.Text == value;
    private static Expr Neg(Expr a) => Is(a, "0") ? a : a.Op == "neg" ? a.A : new("neg", "", a);
    private static Expr Add(Expr a, Expr b) => Is(a, "0") ? b : Is(b, "0") ? a : Expr.Bin("+", a, b);
    private static Expr Mul(Expr a, Expr b) => Is(a, "0") || Is(b, "0") ? N(0) :
        Is(a, "1") ? b : Is(b, "1") ? a : Expr.Bin("*", a, b);
    private static Expr Div(Expr a, Expr b) => Is(b, "1") ? a : Expr.Bin("/", a, b);
    private static Expr Pow(Expr a, int p) => p switch { 0 => N(1), 1 => a, _ => Expr.Bin("^", a, N(p)) };

    public static Expr Primitive(Expr integrand, string variable, Scope scope, CancellationToken token) =>
        new PrimitiveRules(variable, scope, token).Apply(integrand);

    private sealed partial class PrimitiveRules(string variable, Scope scope, CancellationToken token)
    {
        private int remaining = 18000;
        private readonly Expr x = new("variable", variable);

        private void Step()
        {
            token.ThrowIfCancellationRequested();
            if (--remaining < 0) throw new MathError("Symbolic integration limit exceeded.");
        }
        private bool IsVariable(Expr n) => n.Op is "name" or "variable" && n.Text == variable;
        private bool Depends(Expr n)
        {
            Step();
            return IsVariable(n) || n.Args.Any(Depends);
        }
        private static bool Integer(Expr e, out int n)
        {
            if (e.Op == "neg" && Integer(e.A, out n)) { n = -n; return true; }
            n = 0;
            return e.Op == "number" && int.TryParse(e.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)
                && n is >= -1000 and <= 1000;
        }
        private Expr Call(string name, Expr arg)
        {
            if (scope.Items.ContainsKey(name)) throw new MathError($"The primitive requires the built-in function '{name}'.");
            return new("call", name, arg);
        }
        // Derivatives here are used only to verify a substitution, never guessed numerically.
        private Expr? Slope(Expr n)
        {
            Step();
            if (!Depends(n)) return N(0);
            if (IsVariable(n)) return N(1);
            var a = Slope(n.A);
            if (a == null) return null;
            if (n.Op == "neg") return Neg(a);
            if (n.Op == "call" && n.Args.Length == 1 && !scope.Items.ContainsKey(n.Text))
                return n.Text switch
                {
                    "sin" => Mul(Call("cos", n.A), a),
                    "cos" => Neg(Mul(Call("sin", n.A), a)),
                    "exp" => Mul(n, a),
                    "ln" => Div(a, n.A),
                    _ => null
                };
            if (n.Args.Length != 2) return null;
            var b = Slope(n.B);
            if (b == null) return null;
            return n.Op switch
            {
                "+" => Add(a, b),
                "-" => Add(a, Neg(b)),
                "*" => Add(Mul(a, n.B), Mul(n.A, b)),
                "/" when Is(b, "0") => Div(a, n.B),
                "^" when Integer(n.B, out int power) => Mul(N(power), Mul(Pow(n.A, power - 1), a)),
                _ => null
            };
        }

        private static bool Same(Expr a, Expr b) =>
            a.Op == b.Op && a.Text == b.Text && a.Args.Length == b.Args.Length &&
            a.Args.Zip(b.Args).All(pair => Same(pair.First, pair.Second));

        // Separate the factors constant in x and compare the remaining products without
        // division by a variable expression (which could add a spurious hole in the result).
        private Expr? Ratio(Expr numerator, Expr denominator)
        {
            Expr Collect(Expr n, List<Expr> factors)
            {
                Step();
                if (n.Op == "*") return Mul(Collect(n.A, factors), Collect(n.B, factors));
                if (n.Op == "neg") return Neg(Collect(n.A, factors));
                if (!Depends(n)) return n;
                factors.Add(n);
                return N(1);
            }
            var top = new List<Expr>(); var bottom = new List<Expr>();
            var scale = Collect(numerator, top); var divisor = Collect(denominator, bottom);
            if (Is(divisor, "0") || top.Count != bottom.Count) return null;
            foreach (var term in bottom)
            {
                int i = top.FindIndex(f => Same(f, term));
                if (i < 0) return null;
                top.RemoveAt(i);
            }
            // A bound coefficient of zero makes substitution invalid.
            try { if (new Evaluator(token).Value(divisor, scope).Value == 0) return null; }
            catch (MathError) { return null; }
            return Div(scale, divisor);
        }

        // Integral kernel F'(u) and a primitive F(u).
        private bool Kernel(Expr n, out Expr u, out Expr primitive)
        {
            u = n; primitive = n;
            if (n.Op == "^" && Integer(n.B, out int k))
            {
                u = n.A; primitive = k == -1 ? Call("ln", Call("abs", u)) : Div(Pow(u, k + 1), N(k + 1));
                return true;
            }
            if (n.Op == "^" && !Depends(n.B))
            {
                var exponent = new Evaluator(token).Value(n.B, scope);
                double power = Quantity.Scalar(exponent);
                u = n.A;
                var next = Add(n.B, N(1));
                primitive = power == -1 ? Call("ln", Call("abs", u)) : Div(Expr.Bin("^", u, next), next);
                return true;
            }
            if (n.Op == "^" && !Depends(n.A))
            {
                var basis = Quantity.Scalar(new Evaluator(token).Value(n.A, scope));
                if (basis <= 0 || basis == 1) return false;
                u = n.B;
                primitive = Div(n, Call("ln", n.A));
                return true;
            }
            if (n.Op == "/" && Is(n.A, "1"))
            { u = n.B; primitive = Call("ln", Call("abs", u)); return true; }
            if (n.Op != "call" || n.Args.Length != 1 || scope.Items.ContainsKey(n.Text)) return false;
            u = n.A;
            switch (n.Text)
            {
                case "sin": primitive = Neg(Call("cos", u)); break;
                case "cos": primitive = Call("sin", u); break;
                case "exp": primitive = n; break;
                case "tan": primitive = Neg(Call("ln", Call("abs", Call("cos", u)))); break;
                case "sqrt": primitive = Div(Mul(N(2), Mul(u, n)), N(3)); break;
                case "ln": primitive = Add(Mul(u, n), Neg(u)); break;
                case "abs": primitive = Div(Mul(u, n), N(2)); break;
                default: return false;
            }
            return true;
        }
        private Expr? Substitute(Expr factor, Expr kernel)
        {
            if (!Kernel(kernel, out var inner, out var primitive)) return null;
            var derivative = Slope(inner);
            if (derivative == null) return null;
            var ratio = Ratio(factor, derivative);
            return ratio == null ? null : Mul(ratio, primitive);
        }
        private Expr? Parts(Expr poly, Expr wave)
        {
            int degree = 1;
            if (!IsVariable(poly) && !(poly.Op == "^" && IsVariable(poly.A) && Integer(poly.B, out degree))) return null;
            if (degree is < 1 or > 12 || wave.Op != "call" || wave.Text is not ("exp" or "sin" or "cos") ||
                scope.Items.ContainsKey(wave.Text) || wave.Args.Length != 1) return null;
            var slope = Slope(wave.A);
            if (slope == null || Ratio(N(1), slope) is not { } scale) return null;
            Expr Repeat(int power, string function)
            {
                Step();
                var next = function switch { "sin" => "cos", "cos" => "sin", _ => "exp" };
                var coefficient = function == "sin" ? Neg(scale) : scale;
                var product = Mul(Pow(x, power), Call(next, wave.A));
                return Mul(coefficient, power == 0 ? product : Add(product, Neg(Mul(N(power), Repeat(power - 1, next)))));
            }
            return Repeat(degree, wave.Text);
        }

        // A bounded coefficient expansion also covers products such as x*(x+1).
        private SortedDictionary<int, Expr>? Polynomial(Expr n)
        {
            Step();
            if (IsVariable(n)) return new() { [1] = N(1) };
            if (!Depends(n)) return new() { [0] = n };
            if (n.Op == "^" && IsVariable(n.A) && Integer(n.B, out int k) && k is >= 0 and <= 32)
                return new() { [k] = N(1) };
            if (n.Op is not ("+" or "-" or "*")) return null;
            var a = Polynomial(n.A);
            var b = Polynomial(n.B);
            if (a == null || b == null) return null;
            var terms = new SortedDictionary<int, Expr>();
            void Insert(int degree, Expr e)
            {
                Step();
                terms[degree] = terms.TryGetValue(degree, out var old) ? Add(old, e) : e;
            }
            if (n.Op == "*")
            {
                foreach (var (i, p) in a)
                    foreach (var (j, q) in b)
                    {
                        if (i + j > 32) return null;
                        Insert(i + j, Mul(p, q));
                    }
            }
            else
            {
                foreach (var (i, p) in a) Insert(i, p);
                foreach (var (i, p) in b) Insert(i, n.Op == "-" ? Neg(p) : p);
            }
            return terms;
        }

        public Expr Apply(Expr source) => IntegrateNode(SymbolicFunctions.Expand(source, scope, token));
        private Expr IntegrateNode(Expr n)
        {
            Step();
            if (!Depends(n)) return Mul(n, x);
            if (IsVariable(n)) return Div(Pow(x, 2), N(2));
            if (TableIntegral(n) is { } table) return table;
            switch (n.Op)
            {
                case "+": return Add(IntegrateNode(n.A), IntegrateNode(n.B));
                case "-": return Add(IntegrateNode(n.A), Neg(IntegrateNode(n.B)));
                case "neg": return Neg(IntegrateNode(n.A));
                case "*":
                    if (!Depends(n.A)) return Mul(n.A, IntegrateNode(n.B));
                    if (!Depends(n.B)) return Mul(n.B, IntegrateNode(n.A));
                    if ((Substitute(n.A, n.B) ?? Substitute(n.B, n.A) ?? Parts(n.A, n.B) ?? Parts(n.B, n.A)) is { } product)
                        return product;
                    break;
                case "/":
                    if (!Depends(n.B)) return Div(IntegrateNode(n.A), n.B);
                    if (Substitute(n.A, Div(N(1), n.B)) is { } quotient) return quotient;
                    break;
            }
            if (Substitute(N(1), n) is { } result) return result;
            if (Polynomial(n) is { } terms)
                return terms.Aggregate(N(0), (sum, term) => Add(sum, Div(Mul(term.Value, Pow(x, term.Key + 1)), N(term.Key + 1))));
            throw new MathError("No supported analytic primitive for this integrand.");
        }
    }
}
