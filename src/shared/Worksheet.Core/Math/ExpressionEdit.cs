namespace Worksheet.Core;

public static class ExpressionEdit
{
    public static Expr At(Expr root, ReadOnlySpan<int> path)
    {
        foreach (int index in path) root = root.Args[index];
        return root;
    }

    public static Expr Replace(Expr root, ReadOnlySpan<int> path, Expr value)
    {
        if (path.IsEmpty) return value;
        var children = (Expr[])root.Args.Clone();
        int index = path[0];
        children[index] = Replace(children[index], path[1..], value);
        return root with { Args = children };
    }

    public static Expr Bind(Sheet sheet, Region region, ReadOnlySpan<int> path, Expr expression)
    {
        var variables = sheet.Ordered().TakeWhile(row => row.Id != region.Id)
            .Where(row => row.Kind == "Math" && row.Formula.Op == ":=")
            .Select(row => row.Formula.A.Text).ToHashSet();
        var definition = expression.Op == ":=" ? expression : region.Formula;
        if (definition.Op == ":=")
            foreach (var parameter in definition.A.Args) variables.Add(parameter.Text);

        Expr Visit(Expr node)
        {
            if (node.Op == "name")
            {
                if (!variables.Contains(node.Text) && Catalog.Lookup(node.Text) is { } unit)
                    return new("unit", unit.Id);
                return new("variable", node.Text);
            }
            return node with { Args = node.Args.Select(Visit).ToArray() };
        }

        if (expression.Op == ":=") return expression with { Args = [expression.A, Visit(expression.B)] };
        if (region.Formula.Op == ":=" && !path.IsEmpty && path[0] == 0) return expression;
        return Visit(expression);
    }
}
