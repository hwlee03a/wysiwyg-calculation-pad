using System.Collections.Immutable;
using System.Globalization;

namespace Worksheet.Core;

public record Binding(Quantity? Value = null, Function? Function = null, string? Error = null, MatrixValue? Matrix = null, string? Substitution = null);
public record Function(string[] Parameters, Expr Body, Scope Closure);
public sealed record Scope(ImmutableDictionary<string, Binding> Items)
{
    public static Scope Empty { get; } = new(ImmutableDictionary<string, Binding>.Empty);
    public Scope Set(string name, Binding value) => new(Items.SetItem(name, value));
}

public sealed class Evaluator(CancellationToken cancel = default)
{
    private int steps;
    private void Step(int depth)
    {
        cancel.ThrowIfCancellationRequested();
        if (++steps > 150000 || depth > 256) throw new MathError("Expression evaluation limit exceeded.");
    }
    public static void CheckFunction(Expr n, string[] parameters, Scope closure, string name)
    {
        if (n.Op == "hole") throw new MathError("Incomplete function body.");
        if (n.Op == ":=") throw new MathError("Nested definitions are unsupported.");
        if (n.Op is "name" or "variable" && !parameters.Contains(n.Text))
        {
            if (closure.Items.TryGetValue(n.Text, out var binding))
            {
                if (binding.Value == null && binding.Matrix == null) throw new MathError(binding.Error ?? $"Expected a value for '{n.Text}'.");
            }
            else if (n.Op == "variable" || Catalog.Lookup(n.Text) == null) throw new MathError($"Undefined variable '{n.Text}'.");
        }
        if (n.Op == "call")
        {
            if (n.Text == name) throw new MathError("Recursive calls are unsupported.");
            if (closure.Items.TryGetValue(n.Text, out var binding))
            {
                if (binding.Function?.Parameters.Length != n.Args.Length) throw new MathError(binding.Error ?? $"Invalid call to '{n.Text}'.");
            }
            else if (!Elementary(n.Text, n.Args.Length) && !AdvancedEvaluation.Accepts(n.Text, n.Args.Length) &&
                !MatrixMath.Accepts(n.Text, n.Args.Length))
                throw new MathError($"Unknown function or wrong argument count: {n.Text}.");
        }
        for (int i = 0; i < n.Args.Length; i++)
        {
            var child = n.Args[i];
            bool builtIn = n.Op == "call" && !closure.Items.ContainsKey(n.Text);
            if (builtIn && n.Text == "map" && i == 0)
            {
                if (child.Text == name) throw new MathError("Recursive calls are unsupported.");
                MatrixMath.MapFunction(child, closure);
                continue;
            }
            var locals = builtIn ? AdvancedEvaluation.Locals(n, i) : [];
            var visible = locals.Any() ? parameters.Concat(locals).Distinct().ToArray() : parameters;
            // These vec nodes are lists of expressions, including empty constraint lists.
            if (builtIn && child.Op == "call" && child.Text == "vec" &&
                (n.Text == "system" || n.Text == "minimize" && i >= 1 || n.Text == "ode" && i is 0 or 2 or 3))
            {
                foreach (var entry in child.Args) CheckFunction(entry, visible, closure, name);
            }
            else CheckFunction(child, visible, closure, name);
        }
    }
    internal static bool Elementary(string name, int count) => count == 1 && name is
        "sin" or "cos" or "tan" or "asin" or "acos" or "atan" or "asinh" or "sinh" or "cosh" or "tanh" or "abs" or
        "exp" or "sqrt" or "ln" or "log" || count == 2 && name == "log";

    private static int BitOperand(Quantity q)
    {
        if (q.Dim != default || q.InformationPower != 0 || q.Absolute || q.Value != Math.Truncate(q.Value) || q.Value < int.MinValue || q.Value > int.MaxValue)
            throw new MathError("XOR requires dimensionless signed 32-bit integers.");
        return (int)q.Value;
    }

    public Quantity Value(Expr n, Scope env, int depth = 0)
    {
        Step(depth);
        Quantity Child(Expr e) => Value(e, env, depth + 1);
        if (n.Op == "number") return new(double.Parse(n.Text, CultureInfo.InvariantCulture));
        if (n.Op is "round" or "square" or "brace") return Child(n.A);
        if (n.Op is "name" or "unit" or "variable")
        {
            if (n.Op != "unit" && env.Items.TryGetValue(n.Text, out var b))
                return b.Value ?? throw new MathError(b.Error is { } error ? $"Blocked by {n.Text}: {error}" : $"Function '{n.Text}' needs arguments.");
            if (n.Op == "variable") throw new MathError($"Undefined variable '{n.Text}'.");
            Unit u;
            try { u = Catalog.Get(n.Text); } catch (MathError) { throw new MathError($"Undefined name '{n.Text}'."); }
            if (u.Offset != 0) throw new MathError("Attach the temperature unit to a number.");
            return new(u.Scale, u.Dim, false, u.InformationPower, u.Symbol == "N·m" ? "N·m" : null);
        }
        if (n.Op == "call")
        {
            if (MatrixMath.TryEvaluate(n, env, cancel, out var matrix, out var result))
                return result ?? throw new MathError($"Expected a scalar. Select an element of the {matrix!.Rows} × {matrix.Columns} matrix.");
            var args = n.Args.Select(Child).ToArray();
            if (env.Items.TryGetValue(n.Text, out var b))
            {
                var f = b.Function ?? throw new MathError(b.Error ?? $"'{n.Text}' is not a function.");
                if (f.Parameters.Length != args.Length) throw new MathError($"'{n.Text}' expects {f.Parameters.Length} arguments.");
                var local = f.Closure;
                for (int i = 0; i < args.Length; i++) local = local.Set(f.Parameters[i], new(args[i]));
                return Value(f.Body, local, depth + 1);
            }
            if (args.Length == 1 && n.Text == "sqrt") return args[0].Sqrt();
            if (args.Length == 1 && n.Text == "abs") return new(Math.Abs(args[0].Value), args[0].Dim, args[0].Absolute, args[0].InformationPower, args[0].Preferred);
            var a = args.Select(Quantity.Scalar).ToArray();
            double v = (n.Text, a.Length) switch
            {
                ("sin", 1) => Math.Sin(a[0]),
                ("cos", 1) => Math.Cos(a[0]),
                ("tan", 1) => Math.Tan(a[0]),
                ("asin", 1) => Math.Asin(a[0]),
                ("acos", 1) => Math.Acos(a[0]),
                ("atan", 1) => Math.Atan(a[0]),
                ("asinh", 1) => Math.Asinh(a[0]),
                ("sinh", 1) => Math.Sinh(a[0]),
                ("cosh", 1) => Math.Cosh(a[0]),
                ("tanh", 1) => Math.Tanh(a[0]),
                ("exp", 1) => Math.Exp(a[0]),
                ("ln", 1) => Math.Log(a[0]),
                ("log", 1) => Math.Log10(a[0]),
                ("log", 2) => Math.Log(a[0], a[1]),
                _ => throw new MathError($"Unknown function or wrong argument count: {n.Text}.")
            };
            return new(v);
        }
        if (n.Op == "hole") throw new MathError("Incomplete expression.");
        var left = Child(n.A);
        if (n.Op == "and") return new(Quantity.Scalar(left) != 0 && Quantity.Scalar(Child(n.B)) != 0 ? 1 : 0);
        if (n.Op == "neg") return new(-left.Value, left.Dim, left.Absolute, left.InformationPower, left.Preferred);
        if (n.Op == "*" && n.B.Op is "unit" or "name" && (n.B.Op == "unit" || !env.Items.ContainsKey(n.B.Text)) &&
            Catalog.Lookup(n.B.Text) is { Absolute: true } t && left.Dim == default)
            return new(left.Value * t.Scale + t.Offset, t.Dim, true);
        var right = Child(n.B);
        if (n.Op is "==" or "!=" or "<" or "<=" or ">" or ">=")
        {
            if (left.Dim != right.Dim || left.InformationPower != right.InformationPower || left.Absolute != right.Absolute)
                throw new MathError("Compare quantities with compatible units and temperature roles.");
            bool truth = n.Op switch
            {
                "==" => left.Value == right.Value, "!=" => left.Value != right.Value,
                "<" => left.Value < right.Value, "<=" => left.Value <= right.Value,
                ">" => left.Value > right.Value, _ => left.Value >= right.Value
            };
            return new(truth ? 1 : 0);
        }
        return n.Op switch
        {
            "+" => left.Add(right, false),
            "-" => left.Add(right, true),
            "*" => left.Product(right, false),
            "/" or "skew" or "frac" => left.Product(right, true),
            "^" => left.Power(right),
            "xor" => new(BitOperand(left) ^ BitOperand(right)),
            _ => throw new MathError("Expected a value expression.")
        };
    }
}
