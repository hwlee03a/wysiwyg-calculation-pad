using System.Text.RegularExpressions;

namespace Worksheet.Core;

// A scripted name is one binding key. An absent upper slot differs from an empty one.
public sealed record ScriptedName(string Base, string? Upper, string Lower, string Tail = "")
{
    internal const string Identifier = @"[\p{L}_°Ω%µ][\p{L}\p{Nd}_°₀-₉.ₜₕ]*";
    private const string Segment = @"[\p{L}\p{Nd}_°₀-₉.ₜₕ]*";
    internal const string Pattern = "(?<base>" + Identifier + @")(?:\^\{(?<upper>" + Segment +
        @")\})?_\{(?<lower>" + Segment + @")\}(?<tail>" + Segment + ")";
    private static readonly Regex FullName = new(@"\A" + Pattern + @"\z", RegexOptions.CultureInvariant);
    public string Key => Base + (Upper == null ? "" : "^{" + Upper + "}") + "_{" + Lower + "}" + Tail;

    public static bool TryParse(string key, out ScriptedName name)
    {
        var m = FullName.Match(key);
        if (!m.Success) { name = null!; return false; }
        name = new(m.Groups["base"].Value, m.Groups["upper"].Success ? m.Groups["upper"].Value : null,
            m.Groups["lower"].Value, m.Groups["tail"].Value);
        return true;
    }
}
