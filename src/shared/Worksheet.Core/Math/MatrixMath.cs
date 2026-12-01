namespace Worksheet.Core;

public sealed record MatrixValue(int Rows, int Columns, Quantity[] Cells)
{
    public Quantity this[int row, int column] => Cells[row * Columns + column];
    public string Format(string unit = "", string format = "General", int digits = 6)
    {
        var lines = new List<string>();
        for (int r = 0; r < Math.Min(Rows, MatrixGrid.PreviewRows); r++)
        {
            var parts = Enumerable.Range(0, Math.Min(Columns, MatrixGrid.PreviewColumns))
                .Select(c => UnitDisplay.Format(this[r,c], unit, null, format, digits)).ToList();
            if (Columns > MatrixGrid.PreviewColumns) parts.Add("…");
            lines.Add("[ " + string.Join("   ", parts) + " ]");
        }
        if (Rows > MatrixGrid.PreviewRows) lines.Add($"… ({Rows} × {Columns})");
        return string.Join("\n", lines);
    }
}

public static class MatrixMath
{
    public const int MaxCells = 10000;
    public static void CheckSize(int rows, int columns)
    {
        if (rows < 1 || columns < 1 || (long)rows * columns > MaxCells)
            throw new MathError($"A matrix needs positive dimensions and at most {MaxCells} cells.");
    }

    public static bool IsFunction(string name) => name is "matrix" or "vec" or "range" or "transpose" or "dot" or "at" or
        "rows" or "columns" or "column" or "average" or "sum" or "map";

    public static bool Accepts(string name, int count) => name switch
    {
        "matrix" => count >= 3, "vec" => count >= 1, "range" => count is 2 or 3,
        "dot" or "column" or "map" => count == 2, "at" => count == 3,
        "transpose" or "rows" or "columns" or "average" or "sum" => count == 1, _ => false
    };

    internal static string MapFunction(Expr selector, Scope scope)
    {
        string name = selector.Text;
        if (selector.Op is not ("name" or "variable") ||
            (scope.Items.TryGetValue(name, out var b) ? b.Function?.Parameters.Length != 1 : !Evaluator.Elementary(name, 1)))
            throw new MathError("map expects the name of a one-argument scalar function.");
        return name;
    }

    public static bool MayReturnMatrix(Expr node, Scope scope)
    {
        if (node.Op is "name" or "variable") return scope.Items.TryGetValue(node.Text, out var binding) && binding.Matrix != null;
        if (node.Op == "call")
        {
            if (scope.Items.TryGetValue(node.Text, out var b))
                return b.Function is { } f && (node.Args.Any(a => MayReturnMatrix(a, scope)) || MayReturnMatrix(f.Body, f.Closure));
            if (node.Text == "piecewise") return node.Args.Where((_, i) => i % 2 == 1 || i == node.Args.Length - 1)
                .Any(a => MayReturnMatrix(a, scope));
            return node.Text is "matrix" or "vec" or "range" or "transpose" or "column" or "ode" or "system" or "minimize" or "solve" or "bracket" or "map";
        }
        return node.Op is "round" or "square" or "brace" or "neg" or "+" or "-" or "*" or "/" or "skew" or "frac" &&
            node.Args.Any(a => MayReturnMatrix(a, scope));
    }

    public static bool TryEvaluate(Expr expr, Scope scope, CancellationToken token, out MatrixValue? matrix, out Quantity? scalar)
    {
        matrix = null;
        scalar = null;
        token.ThrowIfCancellationRequested();
        if (expr.Op == "call" && scope.Items.TryGetValue(expr.Text, out var localBinding))
        {
            if (localBinding.Function is not { } f || !MayReturnMatrix(expr, scope)) return false;
            if (f.Parameters.Length != expr.Args.Length) throw new MathError($"'{expr.Text}' expects {f.Parameters.Length} arguments.");
            var local = f.Closure;
            var evaluator = new Evaluator(token);
            for (int index = 0; index < expr.Args.Length; index++)
            {
                var arg = expr.Args[index];
                TryEvaluate(arg, scope, token, out var arrayArg, out var scalarArg);
                local = local.Set(f.Parameters[index], arrayArg != null ? new(Matrix: arrayArg) : new(scalarArg ?? evaluator.Value(arg,scope)));
            }
            if (!TryEvaluate(f.Body, local, token, out matrix, out scalar)) scalar = evaluator.Value(f.Body, local);
            return true;
        }
        if (expr.Op == "call" && AdvancedEvaluation.TryNumeric(expr, scope, token, out matrix, out scalar)) return true;
        if (expr.Op is "variable" or "name")
        {
            if (scope.Items.TryGetValue(expr.Text, out var b)) matrix = b.Matrix;
            return matrix != null;
        }
        if (expr.Op is "round" or "square" or "brace") return TryEvaluate(expr.A, scope, token, out matrix, out scalar);
        if (expr.Op == "call" && IsFunction(expr.Text) && !scope.Items.ContainsKey(expr.Text))
        {
            var evaluator = new Evaluator(token);
            Quantity Number(Expr node) => evaluator.Value(node, scope);
            MatrixValue ArrayArg(int index) => TryEvaluate(expr.Args[index], scope, token, out var value, out _) && value != null
                ? value : throw new MathError($"{expr.Text} expects a matrix or vector.");
            int Index(Expr node)
            {
                double value = Quantity.Scalar(Number(node));
                if (value != Math.Truncate(value) || value < 1 || value > int.MaxValue)
                    throw new MathError("Matrix dimensions and one-based indexes must be positive integers.");
                return (int)value;
            }
            int arity = expr.Args.Length;
            switch (expr.Text)
            {
                case "matrix" when arity >= 2:
                    int rows = Index(expr.A), columns = Index(expr.B);
                    CheckSize(rows, columns);
                    if (arity - 2 != rows * columns) throw new MathError("Matrix dimensions do not match the number of cells.");
                    matrix = new(rows, columns, expr.Args.Skip(2).Select(Number).ToArray());
                    return true;
                case "vec" when arity > 0:
                    CheckSize(arity, 1);
                    matrix = new(arity, 1, expr.Args.Select(Number).ToArray());
                    return true;
                case "range" when arity is 2 or 3:
                    var start = Number(expr.A);
                    var end = Number(expr.B);
                    var step = arity == 3 ? Number(expr.Args[2]) : new Quantity(1, start.Dim, informationPower: start.InformationPower);
                    var distance = end.Add(start, true);
                    if (step.Absolute || start.Absolute != end.Absolute || step.Dim != distance.Dim || step.InformationPower != distance.InformationPower)
                        throw new MathError("Range endpoints and step require compatible units.");
                    double intervals = distance.Value / step.Value;
                    if (!double.IsFinite(intervals) || intervals < 0 || intervals >= MaxCells)
                        throw new MathError("Range requires a nonzero step toward its end and at most 10000 values.");
                    int length = (int)Math.Floor(intervals + 4 * Math.Abs(Math.BitIncrement(intervals) - intervals)) + 1;
                    matrix = Build(length, 1, (r,c) => start.Add(step.Product(new(r), false), false), token);
                    return true;
                case "rows" when arity == 1: scalar = new(ArrayArg(0).Rows); return true;
                case "columns" when arity == 1: scalar = new(ArrayArg(0).Columns); return true;
                case "transpose" when arity == 1:
                    var t = ArrayArg(0);
                    matrix = Build(t.Columns, t.Rows, (r,c) => t[c,r], token); return true;
                case "at" when arity == 3:
                    var a = ArrayArg(0);
                    int row = Index(expr.B), col = Index(expr.Args[2]);
                    if (row > a.Rows || col > a.Columns) throw new MathError("Matrix index is outside the array.");
                    scalar = a[row - 1,col - 1]; return true;
                case "column" when arity == 2:
                    var m = ArrayArg(0); int i = Index(expr.B);
                    if (i > m.Columns) throw new MathError("Column index is outside the array.");
                    matrix = Build(m.Rows, 1, (r,c) => m[r,i-1], token); return true;
                case "map" when arity == 2:
                    string function = MapFunction(expr.A, scope);
                    var table = ArrayArg(1);
                    // This internal parameter cannot occur in a parsed worksheet name.
                    const string item = "\u0001matrixItem";
                    var call = new Expr("call",function,new Expr("variable",item));
                    matrix = Build(table.Rows, table.Columns, (r,c) =>
                        evaluator.Value(call, scope.Set(item,new(table[r,c]))), token);
                    return true;
                case "average" or "sum" when arity == 1:
                    var list = ArrayArg(0).Cells;
                    var first = list[0];
                    if (expr.Text == "average" && first.Absolute)
                    {
                        if (list.Any(q => !q.Absolute || q.Dim != first.Dim || q.InformationPower != first.InformationPower))
                            throw new MathError("A temperature average needs compatible absolute temperatures.");
                        scalar = new(list.Average(q => q.Value), first.Dim, true, first.InformationPower);
                        return true;
                    }
                    var total = list.Aggregate((l,r) => l.Add(r, false));
                    scalar = expr.Text == "average" ? total.Product(new(list.Length), true) : total;
                    return true;
                case "dot" when arity == 2:
                    var v = ArrayArg(0); var w = ArrayArg(1);
                    if (v.Rows != 1 && v.Columns != 1 || w.Rows != 1 && w.Columns != 1 || v.Cells.Length != w.Cells.Length)
                        throw new MathError("Dot product requires two vectors of equal length.");
                    scalar = Dot(v.Cells.Length, k => v.Cells[k].Product(w.Cells[k], false), token); return true;
                default: throw new MathError($"Wrong argument count for {expr.Text}.");
            }
        }
        if (expr.Op is not ("neg" or "+" or "-" or "*" or "/" or "frac" or "skew")) return false;
        if (!MayReturnMatrix(expr, scope)) return false;
        TryEvaluate(expr.A, scope, token, out var left, out var leftScalar);
        if (expr.Op == "neg")
        {
            if (left == null)
            {
                if (leftScalar is not { } q) return false;
                scalar = new(-q.Value, q.Dim, q.Absolute, q.InformationPower, q.Preferred);
                return true;
            }
            matrix = Build(left.Rows, left.Columns, (r,c) => left[r,c].Product(new(-1), false), token);
            return true;
        }
        TryEvaluate(expr.B, scope, token, out var right, out var rightScalar);
        if (left == null && right == null)
        {
            if (leftScalar == null && rightScalar == null) return false;
            // Reuse scalar arithmetic (including offset-temperature literals) without
            // running a one-root solver or a scalar piecewise branch a second time.
            var cached = scope;
            Expr Reuse(Expr original, Quantity? result)
            {
                if (result is not { } q) return original;
                string name = Guid.NewGuid().ToString();
                cached = cached.Set(name,new(q));
                return new("variable",name);
            }
            var operation = Expr.Bin(expr.Op,Reuse(expr.A,leftScalar),Reuse(expr.B,rightScalar));
            scalar = new Evaluator(token).Value(operation,cached);
            return true;
        }
        if (left != null && right != null)
        {
            if (expr.Op == "*")
            {
                if (left.Columns != right.Rows) throw new MathError("Matrix multiplication requires matching inner dimensions.");
                matrix = Build(left.Rows, right.Columns, (r,c) => Dot(left.Columns, k => left[r,k].Product(right[k,c], false), token), token);
            }
            else if (expr.Op is "+" or "-")
            {
                if (left.Rows != right.Rows || left.Columns != right.Columns) throw new MathError("Matrix addition and subtraction require the same shape.");
                matrix = Build(left.Rows, left.Columns, (r,c) => left[r,c].Add(right[r,c], expr.Op == "-"), token);
            }
            else throw new MathError("Division by a matrix is unsupported.");
            return true;
        }
        bool divide = expr.Op is "/" or "frac" or "skew";
        if (expr.Op != "*" && !(left != null && divide)) throw new MathError("Use scalar multiplication or divide a matrix by a scalar.");
        var array = left ?? right!;
        var factor = (left == null ? leftScalar : rightScalar) ?? new Evaluator(token).Value(left == null ? expr.A : expr.B, scope);
        matrix = Build(array.Rows, array.Columns, (r,c) => array[r,c].Product(factor, divide), token);
        return true;
    }
    private static Quantity Dot(int count, Func<int,Quantity> product, CancellationToken token)
    {
        var sum = product(0);
        for (int k = 1; k < count; k++) { token.ThrowIfCancellationRequested(); sum = sum.Add(product(k), false); }
        return sum;
    }
    private static MatrixValue Build(int rows, int columns, Func<int,int,Quantity> element, CancellationToken token)
    {
        CheckSize(rows, columns);
        var cells = new Quantity[rows * columns];
        for (int r = 0; r < rows; r++)
        {
            token.ThrowIfCancellationRequested();
            for (int c = 0; c < columns; c++) cells[r * columns + c] = element(r,c);
        }
        return new(rows, columns, cells);
    }
}
