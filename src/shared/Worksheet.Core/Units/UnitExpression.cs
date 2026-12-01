using System.Globalization;

namespace Worksheet.Core;

public static partial class UnitDisplay
{
    // SMath uses the same postfix division node for a unit quotient and a
    // stacked formula. Only the mathematical grouping belongs in a unit label.
    public static string FromExpression(Expr expression)
    {
        string source = WriteUnit(expression, 0);
        Resolve(source);
        return source;
    }

    private static string WriteUnit(Expr node, int minimum)
    {
        int precedence = 3;
        string source;
        switch (node.Op)
        {
            case "name": case "unit": case "variable":
                var unit = Catalog.Get(node.Text);
                if (unit.Constant) throw new MathError("Expected a unit, not a constant.");
                source = unit.Symbol;
                // White space in the conventional gallon name is a product
                // in a compound expression. The catalog IDs are unambiguous.
                source = source.Replace("US gal", "USgal").Replace("imp gal", "impgal");
                if (source.IndexOfAny(['·', '*', '/']) >= 0) precedence = 1;
                else if (source.IndexOfAny(['^', '²', '³', '⁴', '⁻']) >= 0) precedence = 2;
                break;
            case "number" when node.Text == "1":
                source = "1"; break;
            case "round": case "brace": case "square":
                source = "(" + WriteUnit(node.A, 0) + ")"; break;
            case "*":
                precedence = 1;
                source = WriteUnit(node.A, 1) + "·" + WriteUnit(node.B, 2); break;
            case "/": case "frac": case "skew":
                precedence = 1;
                source = WriteUnit(node.A, 1) + "/" + WriteUnit(node.B, 2); break;
            case "^":
                precedence = 2;
                int power = Exponent(node.B);
                string suffix = power switch
                {
                    -1 => "⁻¹", 2 => "²", 3 => "³", 4 => "⁴",
                    _ => "^" + power.ToString(CultureInfo.InvariantCulture)
                };
                source = WriteUnit(node.A, 3) + suffix; break;
            default: throw new MathError("Expected a product, quotient or power of units.");
        }
        return precedence < minimum ? "(" + source + ")" : source;
    }
}
