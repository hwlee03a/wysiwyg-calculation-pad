namespace Worksheet.Core;

public static class Substitution
{
    // A definition such as "20 cm²" should remain recognizable when substituted, even
    // when its stored numeric quantity is expressed in SI units.
    public static string Definition(Expr rhs, Quantity value, Region region)
    {
        if (region.Unit.Length == 0 && Literal(rhs) is { } literal) return literal;
        var answer = Calculation.Display(value, region);
        return answer.Failed ? UnitDisplay.Format(value, "") : answer.Display;
    }

    private static string? Literal(Expr node)
    {
        if (node.Op == "number") return node.Text;
        if (node.Op is "round" or "square" or "brace") return Literal(node.A);
        if (node.Op == "neg" && Literal(node.A) is { } literal) return "−" + literal;
        if (node.Op == "*" && Literal(node.A) is { } number && UnitSyntax(node.B))
        {
            try { return number + " " + UnitDisplay.FromExpression(node.B); }
            catch (MathError) { return null; }
        }
        return null;
    }

    // Names from the interactive editor have already been bound; imported or legacy
    // unresolved names can shadow units and should use their computed value instead.
    private static bool UnitSyntax(Expr node) => node.Op switch
    {
        "unit" => true,
        "round" or "square" or "brace" => UnitSyntax(node.A),
        "^" => UnitSyntax(node.A) && (node.B.Op == "number" || node.B.Op == "neg" && node.B.A.Op == "number"),
        "*" or "/" or "frac" or "skew" => UnitSyntax(node.A) && UnitSyntax(node.B),
        _ => false
    };

    private readonly record struct Term(string Text, int Precedence = 100)
    {
        public string At(int precedence) => Precedence < precedence ? "(" + Text + ")" : Text;
    }

    private static Term ValueText(string text)
    {
        int precedence = text.Contains(' ') || text.Contains('/') ? Expr.Precedence("*") :
            text.StartsWith('-') || text.StartsWith('−') ? Expr.Precedence("neg") : 100;
        return new(text, precedence);
    }

    public static string? Step(Expr n, Scope scope)
    {
        int budget = 1200;
        bool changed = false;
        Term Render(Expr node, Scope environment, IReadOnlyDictionary<string, Term> parameters, HashSet<string> bound, int depth)
        {
            if (--budget < 0 || depth > 60) throw new MathError("Substitution display limit exceeded.");
            if (node.Op is "variable" or "name")
            {
                if (bound.Contains(node.Text)) return new(node.Text);
                if (parameters.TryGetValue(node.Text, out var actual)) return actual;
                if (environment.Items.TryGetValue(node.Text, out var binding))
                {
                    if (binding.Value is { } q)
                    {
                        changed = true;
                        return ValueText(binding.Substitution ?? UnitDisplay.Format(q, ""));
                    }
                    if (binding.Matrix is { } matrix)
                    {
                        changed = true;
                        return new(matrix.Format().ReplaceLineEndings(" "));
                    }
                }
                return new(node.Text);
            }
            if (node.Op == "unit") return new(Catalog.Get(node.Text).Symbol);
            if (node.Op == "number") return ValueText(node.Text);
            if (node.Op == "hole") return new("□");
            if (node.Op == ":=")
            {
                var local = new HashSet<string>(bound);
                if (node.A.Op == "call") local.UnionWith(node.A.Args.Select(a => a.Text));
                return Render(node.B, environment, parameters, local, depth + 1);
            }
            var args = new Term[node.Args.Length];
            for (int i = 0; i < args.Length; i++)
            {
                var local = new HashSet<string>(bound);
                if (!environment.Items.ContainsKey(node.Text))
                    local.UnionWith(AdvancedEvaluation.Locals(node, i));
                args[i] = Render(node.Args[i], environment, parameters, local, depth + 1);
            }
            if (node.Op == "call" && environment.Items.TryGetValue(node.Text, out var entry) &&
                entry.Function is { } f && f.Parameters.Length == args.Length)
            {
                changed = true;
                var values = f.Parameters.Zip(args).ToDictionary(pair => pair.First, pair => pair.Second);
                return Render(f.Body, f.Closure, values, [], depth + 1);
            }
            var result = node.Op switch
            {
                "call" => new Term(node.Text + "(" + string.Join(", ", args.Select(a => a.Text)) + ")"),
                "round" => new Term("(" + args[0].Text + ")"),
                "square" => new Term("[" + args[0].Text + "]"),
                "brace" => new Term("{" + args[0].Text + "}"),
                "neg" => new Term("−" + args[0].At(Expr.Precedence("neg")), Expr.Precedence("neg")),
                "*" when UnitSyntax(node.B) => new Term(args[0].At(Expr.Precedence("*")) + " " + args[1].Text, Expr.Precedence("*")),
                _ when args.Length == 2 => Binary(node.Op, args[0], args[1]),
                _ => new Term(node.Op + "(" + string.Join(", ", args.Select(a => a.Text)) + ")")
            };
            if (result.Text.Length > 4096) throw new MathError("Substitution display limit exceeded.");
            return result;
        }
        try
        {
            var result = Render(n, scope, new Dictionary<string, Term>(), [], 0);
            return changed ? result.Text : null;
        }
        catch (Exception e) when (e is MathError or OverflowException) { return null; }
    }

    private static Term Binary(string op, Term left, Term right)
    {
        int precedence = Expr.Precedence(op);
        string symbol = op switch
        {
            "*" => "×",
            "frac" or "skew" => "/",
            "-" => "−",
            "xor" => "XOR", "and" => "∧",
            _ => op
        };
        return new(left.At(precedence + (op == "^" ? 1 : 0)) + " " + symbol + " " +
            right.At(precedence + (op == "^" ? 0 : 1)), precedence);
    }
}
