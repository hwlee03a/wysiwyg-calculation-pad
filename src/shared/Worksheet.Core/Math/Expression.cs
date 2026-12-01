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
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasBitOperation => Op == "xor" || Args.Any(child => child.HasBitOperation);
    internal static bool IsComparison(string op) => op is "==" or "!=" or "<" or "<=" or ">" or ">=";
    internal static int Precedence(string op) => op switch
    {
        ":=" => 0, "and" => 1, "==" or "!=" or "<" or "<=" or ">" or ">=" => 2, "xor" => 5, "+" or "-" => 10, "*" or "/" or "skew" or "frac" => 20,
        "neg" => 29, "^" => 30, _ => 40
    };
    public string Source() => Write(0);
    private string Write(int minimum)
    {
        // Imported postfix trees can store the sign inside a numeric literal.
        int precedence = Precedence(Op == "number" && Text.StartsWith('-') ? "neg" : Op);
        var source = Op switch
        {
            "number" or "name" or "hole" => Text,
            "unit" => "@" + Text,
            "variable" => "$" + Text,
            "call" => Text + "(" + string.Join(", ", Args.Select(a => a.Source())) + ")",
            "round" => "(" + A.Source() + ")",
            "square" => "[" + A.Source() + "]",
            "brace" => "{" + A.Source() + "}",
            "neg" => "-" + A.Write(precedence),
            ":=" => A.Source() + " := " + B.Source(),
            _ => A.Write(precedence + (Op == "^" ? 1 : 0)) + " " +
                (Op switch { "frac" => "//", "skew" => "///", "^" => "**", "xor" => "^", "and" => "&&", _ => Op }) + " " +
                B.Write(precedence + (Op == "^" ? 0 : 1))
        };
        return precedence < minimum ? "(" + source + ")" : source;
    }
}

public sealed class FormulaParser
{
    private static Regex Lexer(string identifier) => new(
        @"\G\s*(?:(?<n>(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?)|(?<id>[@$]?(?:" + identifier +
        @"))|(?<op>:=|&&|<=|>=|!=|==|///|//|\*\*|[+\-*/^(){}\[\],=<>?]))", RegexOptions.CultureInvariant);
    private static readonly Regex LegacyLex = Lexer(ScriptedName.Identifier);
    private static readonly Regex InteractiveLex = Lexer(ScriptedName.Pattern + "|" + ScriptedName.Identifier);
    private readonly bool interactive;
    private readonly List<(string Kind, string Value)> tokens = [];
    private int pos, depth;
    private string Current => pos < tokens.Count ? tokens[pos].Value : "";
    private FormulaParser(string source, bool interactive)
    {
        this.interactive = interactive;
        if (source.Length > 16384) throw new MathError("Expression exceeds the input size limit.");
        source = source.Trim().Replace('−', '-').Replace('×', '*').Replace('·', '*')
            .Replace("∧", "&&").Replace("≤", "<=").Replace("≥", ">=").Replace("≠", "!=")
            .Replace("⁻¹", "**(-1)").Replace("²", "**2").Replace("³", "**3").Replace("⁴", "**4");
        var lex = interactive ? InteractiveLex : LegacyLex;
        for (int i = 0; i < source.Length;)
        {
            var m = lex.Match(source, i);
            if (!m.Success) throw new MathError($"Unexpected character at column {i + 1}.");
            string kind = m.Groups["n"].Success ? "n" : m.Groups["id"].Success ? "id" : "op";
            tokens.Add((kind, m.Groups[kind].Value));
            i += m.Length;
            if (tokens.Count > 512) throw new MathError("Expression exceeds 512 tokens.");
        }
    }
    public static Expr Parse(string source) => Parse(source, false);
    public static Expr ParseInteractive(string source) => Parse(source, true);
    private static Expr Parse(string source, bool interactive)
    {
        var p = new FormulaParser(source, interactive);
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
        else if (Current is "(" or "[" or "{")
        {
            var opening = Current;
            pos++;
            left = new(opening switch { "(" => "round", "[" => "square", _ => "brace" }, "", Read(0));
            Need(opening switch { "(" => ")", "[" => "]", _ => "}" });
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
        Expr? previousComparisonOperand = null;
        while (true)
        {
            string op = Current;
            bool implicitProduct = pos < tokens.Count && (tokens[pos].Kind is "id" or "n" || op is "(" or "[" or "{");
            op = implicitProduct ? "*" : op switch
            {
                "&&" => "and", "=" when pos + 1 < tokens.Count => "==",
                "^" when interactive => "xor", "**" => "^", "//" => "frac", "///" => "skew", _ => op
            };
            int precedence = op is "+" or "-" or "*" or "/" or "frac" or "skew" or "^" or "xor" or "and" or "<" or "<=" or ">" or ">=" or "==" or "!="
                ? Expr.Precedence(op) : -1;
            if (precedence < minimum) break;
            if (!implicitProduct) pos++;
            var right = Read(precedence + (op == "^" ? 0 : 1));
            // In an interval test each comparison shares the preceding right operand.
            // 0 < x <= 5 means (0 < x) && (x <= 5), including when x is outside the interval.
            left = Expr.IsComparison(op) && previousComparisonOperand != null
                ? Expr.Bin("and", left, Expr.Bin(op, previousComparisonOperand, right))
                : Expr.Bin(op, left, right);
            previousComparisonOperand = Expr.IsComparison(op) ? right : null;
        }
        depth--;
        return left;
    }
}
