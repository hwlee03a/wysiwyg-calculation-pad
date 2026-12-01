using System.Globalization;
using System.Text.RegularExpressions;

namespace Worksheet.Core;

public sealed class MathError(string message) : Exception(message);

public sealed record Expr(string Op, string Text, params Expr[] Args)
{
    public static Expr Num(string value) => new("number", value);
    public static Expr Name(string name) => new("name", name);
    public static Expr Bin(string op, Expr a, Expr b) => new(op, "", a, b);
    [System.Text.Json.Serialization.JsonIgnore]
    public Expr A => Args[0];
    [System.Text.Json.Serialization.JsonIgnore]
    public Expr B => Args[1];
    public string Source() => Op switch
    {
        "number" or "name" or "hole" => Text,
        "unit" => "@" + Text,
        "variable" => "$" + Text,
        "call" => Text + "(" + string.Join(", ", Args.Select(a => a.Source())) + ")",
        "round" => "(" + A.Source() + ")",
        "brace" => "{" + A.Source() + "}",
        "neg" => "-(" + A.Source() + ")",
        ":=" => A.Source() + " := " + B.Source(),
        _ => "(" + A.Source() + " " + (Op == "frac" ? "//" : Op) + " " + B.Source() + ")"
    };
}

public sealed class FormulaParser
{
    private static readonly Regex Lex = new(@"\G\s*(?:(?<n>(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?)|(?<id>[@$]?[\p{L}_°Ω%µ][\p{L}\p{Nd}_°₀-₉.ₜₕ]*)|(?<op>:=|//|[+\-*/^(){},=?]))", RegexOptions.CultureInvariant);
    private readonly List<(string Kind, string Value)> tokens = [];
    private int pos, depth;
    private string Current => pos < tokens.Count ? tokens[pos].Value : "";
    private FormulaParser(string source)
    {
        if (source.Length > 16384) throw new MathError("Expression exceeds the input size limit.");
        source = source.Trim().Replace('−', '-').Replace('×', '*').Replace('·', '*')
            .Replace("⁻¹", "^(-1)").Replace("²", "^2").Replace("³", "^3").Replace("⁴", "^4");
        for (int i = 0; i < source.Length;)
        {
            var m = Lex.Match(source, i);
            if (!m.Success) throw new MathError($"Unexpected character at column {i + 1}.");
            string kind = m.Groups["n"].Success ? "n" : m.Groups["id"].Success ? "id" : "op";
            tokens.Add((kind, m.Groups[kind].Value));
            i += m.Length;
            if (tokens.Count > 512) throw new MathError("Expression exceeds 512 tokens.");
        }
    }
    public static Expr Parse(string source)
    {
        var p = new FormulaParser(source);
        var result = p.Read(0);
        if (p.Take(":=")) result = Expr.Bin(":=", result, p.Read(0));
        p.Take("=");
        if (p.Current != "") throw new MathError($"Unexpected token '{p.Current}'.");
        return result;
    }
    private bool Take(string value)
    {
        if (Current != value) return false;
        pos++;
        return true;
    }
    private void Need(string value)
    {
        if (!Take(value)) throw new MathError($"Expected '{value}'.");
    }
    private Expr Read(int minimum)
    {
        if (++depth > 64) throw new MathError("Expression nesting exceeds 64 levels.");
        Expr left;
        if (Take("-")) left = new("neg", "", Read(30));
        else if (Take("+")) left = Read(30);
        else if (Current is "(" or "{")
        {
            bool round = Take("(");
            if (!round) Need("{");
            left = new(round ? "round" : "brace", "", Read(0));
            Need(round ? ")" : "}");
        }
        else if (Take("?")) left = new("hole", "?");
        else if (pos < tokens.Count && tokens[pos].Kind == "n") left = Expr.Num(tokens[pos++].Value);
        else if (pos < tokens.Count && tokens[pos].Kind == "id")
        {
            var name = tokens[pos++].Value;
            var kind = name[0] switch { '@' => "unit", '$' => "variable", _ => "name" };
            name = name.TrimStart('@', '$');
            if (kind != "unit" && Take("("))
            {
                var args = new List<Expr>();
                if (Current != ")") do { args.Add(Read(0)); } while (Take(","));
                Need(")");
                left = new("call", name, args.ToArray());
            }
            else left = new(kind, name);
        }
        else throw new MathError("Expected a number, name or expression.");
        while (true)
        {
            string op = Current;
            bool implicitProduct = pos < tokens.Count && (tokens[pos].Kind is "id" or "n" || op is "(" or "{");
            int precedence = op switch { "+" or "-" => 10, "*" or "/" or "//" => 20, "^" => 30, _ => implicitProduct ? 20 : -1 };
            if (precedence < minimum) break;
            if (implicitProduct) op = "*"; else pos++;
            left = Expr.Bin(op == "//" ? "frac" : op, left, Read(precedence + (op == "^" ? 0 : 1)));
        }
        depth--;
        return left;
    }
}
