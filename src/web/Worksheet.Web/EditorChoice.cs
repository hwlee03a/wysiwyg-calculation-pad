using System.Text.RegularExpressions;
using Worksheet.Core;

namespace Worksheet.Web;

internal record EditorChoice(string Name, Unit? Unit)
{
    // Include the binding sigil when replacing an explicitly selected symbol.
    static readonly Regex Prefix = new(@"[@$]?[\p{L}_°Ω%µ][\p{L}\p{Nd}_°₀-₉.ₜₕ]*$", RegexOptions.CultureInvariant);
    static readonly Regex Suffix = new(@"^[\p{L}\p{Nd}_°₀-₉.ₜₕ]*", RegexOptions.CultureInvariant);
    public static (int Start, int Length, string Prefix) Token(string source, int caret)
    {
        var match = Prefix.Match(source[..caret]);
        return match.Success ? (match.Index, match.Length + Suffix.Match(source[caret..]).Length, match.Value.TrimStart('@', '$'))
            : (caret, 0, "");
    }
}
