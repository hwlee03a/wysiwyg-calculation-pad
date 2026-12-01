using System.Text.RegularExpressions;

namespace Worksheet.Core;

public readonly record struct SourceSelection(string Source, int Start, int Length);

public static partial class ExpressionEdit
{
    private static readonly Regex EditToken = new(@"[@$]?(?:" + ScriptedName.Pattern + "|" + ScriptedName.Identifier +
        @")|(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?|[^\s]", RegexOptions.CultureInvariant);

    private static readonly Regex CompletionPrefix = new(@"[@$]?" + ScriptedName.Identifier + @"\z", RegexOptions.CultureInvariant);

    public static (int Start, int Length, string Prefix) CompletionToken(string source, int caret)
    {
        if ((uint)caret > (uint)source.Length) throw new ArgumentOutOfRangeException(nameof(caret));
        var prefix = CompletionPrefix.Match(source[..caret]);
        if (!prefix.Success) return (caret, 0, "");
        // Lex from the start of the prefix so a replacement includes existing
        // name scripts and the baseline tail, even when editing inside the base.
        var token = EditToken.Match(source, prefix.Index);
        return (prefix.Index, token.Length, prefix.Value.TrimStart('@', '$'));
    }

    private static int OperandStart(string source, int end)
    {
        var tokens = EditToken.Matches(source[..end]);
        if (tokens.Count == 0 || tokens[^1].Index + tokens[^1].Length != end) return end;
        var last = tokens[^1];
        if (last.Value is ")" or "]" or "}")
        {
            var closing = last.Value;
            var opening = closing switch { ")" => "(", "]" => "[", _ => "{" };
            int depth = 0;
            for (int i = tokens.Count - 1; i >= 0; i--)
            {
                if (tokens[i].Value == closing) depth++;
                if (tokens[i].Value == opening && --depth == 0)
                {
                    if (opening == "(" && i > 0 && Regex.IsMatch(tokens[i - 1].Value, @"^[$\p{L}_]"))
                        return tokens[i - 1].Index;
                    return tokens[i].Index;
                }
            }
            return end;
        }
        return last.Value is "+" or "-" or "*" or "/" or "^" or ":" or "=" or "," or "(" or "[" or "{" ? end : last.Index;
    }

    public const string GreekLetters = "αβγδεζηθικλμνξοπρστυφχψωΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩ";

    public static SourceSelection Insert(string source, int start, int length, string command)
    {
        if (start < 0 || length < 0 || start > source.Length - length)
            throw new ArgumentOutOfRangeException(nameof(start));
        if (command.Length == 1 && GreekLetters.Contains(command, StringComparison.Ordinal))
        {
            if (source == "?") { start = 0; length = 1; }
            return new(source.Remove(start, length).Insert(start, command), start, 1);
        }
        if (length == 0)
        {
            int end = start;
            start = OperandStart(source, end);
            length = end - start;
        }
        string operand = length == 0 ? "?" : source.Substring(start, length);
        SourceSelection Result(string replacement, int focus, int count) =>
            new(source.Remove(start, length).Insert(start, replacement), start + focus, count);

        if (command is "sub" or "scripts")
        {
            if (operand == "?") operand = "x";
            if (operand.StartsWith('@')) operand = operand[1..];
            string key = operand.TrimStart('$');
            var name = ScriptedName.TryParse(key, out var existing) ? existing : new ScriptedName(key, null, "");
            if (!Regex.IsMatch(name.Base, @"\A" + ScriptedName.Identifier + @"\z"))
                throw new MathError("Select a variable name for a name script.");
            name = name with { Upper = command == "scripts" ? name.Upper ?? "" : name.Upper };
            string prefix = operand.StartsWith('$') ? "$" : "";
            string text = prefix + name.Key;
            bool upper = command == "scripts";
            int slot = text.IndexOf(upper ? "^{" : "_{", StringComparison.Ordinal) + 2;
            return Result(text, slot, (upper ? name.Upper! : name.Lower).Length);
        }
        if (command == "sqrt")
            return Result($"sqrt({operand})", 5, operand.Length);
        if (command == "log")
        {
            string call = $"log({operand}, ?)";
            return operand == "?" ? Result(call, 4, 1) : Result(call, call.Length - 2, 1);
        }
        if (command is "round" or "square" or "brace")
        {
            var (open, close) = command switch { "round" => ("(", ")"), "square" => ("[", "]"), _ => ("{", "}") };
            return Result(open + operand + close, 1, operand.Length);
        }
        var operation = command switch
        {
            "^" => "**", "/" => "/", "skew" => "///", "frac" => "//",
            _ => throw new ArgumentException("Unknown insertion command.", nameof(command))
        };
        var selected = FormulaParser.ParseInteractive(operand);
        if (command != "^" && selected.Op is "/" or "skew" or "frac")
        {
            string changed = (selected with { Op = command }).Source();
            return Result(changed, 0, changed.Length);
        }
        if (selected.Args.Length > 0 && selected.Op is not ("call" or "round" or "square" or "brace"))
            operand = "(" + operand + ")";
        string replacement = operand + operation + "?";
        return operand == "?" ? Result(replacement, 0, 1) : Result(replacement, replacement.Length - 1, 1);
    }
}
