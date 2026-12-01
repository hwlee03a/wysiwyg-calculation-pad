using System.Globalization;

namespace Worksheet.Core;

internal static class SymbolicFunctions
{
    private static Expr Captured(Quantity value)
    {
        var result = value.ExactFraction?.ToExpression() ?? Expr.Num(value.Value.ToString("R", CultureInfo.InvariantCulture));
        if (value.Absolute) return Expr.Bin("*", result, new("unit", Catalog.Get("K").Id));
        string[] symbols = ["m", "kg", "s", "A", "ΔK", "mol", "cd", "bit"];
        Units.UnitPower[] powers = [.. Catalog.Powers(value.Dim), value.InformationPower];
        for (int i = 0; i < powers.Length; i++)
        {
            if (powers[i] == 0) continue;
            Expr unit = new("unit", Catalog.Get(symbols[i]).Id);
            if (powers[i] != 1) unit = Expr.Bin("^", unit, powers[i].ToExpression());
            result = Expr.Bin("*", result, unit);
        }
        return result;
    }
    public static Expr Expand(Expr expression, Scope scope, CancellationToken token)
    {
        int budget = 18000;
        Expr Normalize(Expr n, int depth, Scope environment, Dictionary<string, Expr>? arguments)
        {
            token.ThrowIfCancellationRequested();
            if (--budget < 0 || depth > 80) throw new MathError("Symbolic function expansion limit exceeded.");
            if (n.Op is "round" or "square" or "brace") return Normalize(n.A, depth + 1, environment, arguments);
            if (n.Op == "hole") throw new MathError("Incomplete expression.");
            if (arguments != null && n.Op is "name" or "variable")
            {
                if (arguments.TryGetValue(n.Text, out var parameter)) return parameter;
                if (environment.Items.TryGetValue(n.Text, out var captured))
                    return Captured(captured.Value ?? throw new MathError(captured.Error ?? "Expected a captured scalar value."));
                if (n.Op == "name" && Catalog.Lookup(n.Text) is { } unit) return new("unit", unit.Id);
                throw new MathError($"Undefined captured variable '{n.Text}'.");
            }
            if (arguments != null && n.Op == "call" && !environment.Items.ContainsKey(n.Text) &&
                n.Args.Where((_, i) => AdvancedEvaluation.DeclaresAt(n.Text, i)).Any())
                throw new MathError("Symbolic expansion of nested local variables is unsupported.");
            var args = n.Args.Select(a => Normalize(a, depth + 1, environment, arguments)).ToArray();
            if (n.Op == "call" && environment.Items.TryGetValue(n.Text, out var definition))
            {
                var function = definition.Function ?? throw new MathError(definition.Error ?? $"'{n.Text}' is not a function.");
                if (function.Parameters.Length != args.Length) throw new MathError("Incorrect function argument count.");
                var bound = function.Parameters.Zip(args).ToDictionary(pair => pair.First, pair => pair.Second);
                return Normalize(function.Body, depth + 1, function.Closure, bound);
            }
            if (n.Op == "call" && arguments != null && scope.Items.ContainsKey(n.Text))
                throw new MathError($"Symbolic expansion requires the captured built-in function '{n.Text}'.");
            return n with { Op = n.Op is "frac" or "skew" ? "/" : n.Op, Args = args };
        }
        return Normalize(expression, 0, scope, null);
    }
}
