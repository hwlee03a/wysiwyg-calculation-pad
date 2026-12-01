namespace Worksheet.Core;

// Presentation for a worksheet cell whose result is the solution of one equation.
public sealed record SolverNotation(string Method, bool ShowEqualsZero)
{
    internal static string? MethodFor(Expr call) => call.Op == "call" && AdvancedEvaluation.Accepts(call.Text, call.Args.Length)
        ? call.Text switch { "solve" => "Automatic", "newton" => "Newton", "bracket" => "Bracketed", _ => null } : null;

    public static SolverNotation? For(Region region, Sheet? sheet)
    {
        var call = region.Formula;
        if (region.Kind != "Math" || region.Mode != "Numeric" || MethodFor(call) is not { } method) return null;

        // A preceding definition can give a built-in function name a different meaning.
        if (sheet != null && sheet.Ordered().TakeWhile(r => r.Id != region.Id)
            .Any(r => r.Kind is "Math" or "Unsupported" && r.Formula.Op == ":=" && r.Formula.A.Text == call.Text))
            return null;

        var equation = call.A;
        while (equation.Op is "round" or "square" or "brace") equation = equation.A;
        return new(method, !Expr.IsComparison(equation.Op) && equation.Op is not ("and" or "hole"));
    }

    internal static string FormatRoots(Region region, MatrixValue roots)
    {
        var values = roots.Cells.Take(MatrixGrid.PreviewRows)
            .Select(q => UnitDisplay.Format(q, region.Unit, null, region.ResultFormat, region.Digits));
        if (roots.Rows > MatrixGrid.PreviewRows) values = values.Append("…");
        return "{ " + string.Join(", ", values) + " }";
    }
}
