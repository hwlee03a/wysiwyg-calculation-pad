using System.Globalization;
using Worksheet.Core.Units;

namespace Worksheet.Core;

public record Unit(string Id, string Symbol, string Name, double Scale, Dimension Dim, double Offset = 0, bool Absolute = false, bool Constant = false, string Aliases = "", int InformationPower = 0)
{
    public override string ToString() => $"{Symbol} · {Name} · {(Constant ? "Constant" : "Unit")} · {(Constant ? Scale.ToString("G7", CultureInfo.InvariantCulture) + " " : "")}{Catalog.DimensionText(Dim)}";
}

public static class Catalog
{
    private static readonly Dictionary<string, Unit> units = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Unit> aliases = new(StringComparer.Ordinal);
    public static IReadOnlyCollection<Unit> All => units.Values;
    public static Unit? Lookup(string name) => units.GetValueOrDefault(name) ?? aliases.GetValueOrDefault(name);
    public static Unit Get(string name) => Lookup(name) ?? throw new MathError($"Unknown unit or constant '{name}'.");
    public static IEnumerable<Unit> Find(string prefix) => All.Where(u => u.Symbol.StartsWith(prefix, StringComparison.Ordinal) || u.Id.StartsWith(prefix, StringComparison.Ordinal) || u.Aliases.Split('|').Any(a => a.StartsWith(prefix, StringComparison.Ordinal)))
        .OrderBy(u => u.Symbol == prefix ? 0 : u.Aliases.Split('|').Contains(prefix) ? 1 : 2);
    public static int[] Powers(Dimension d) => [d.Length, d.Mass, d.Time, d.Current, d.Temperature, d.Amount, d.LuminousIntensity];
    public static string DimensionText(Dimension d)
    {
        string[] names = ["m", "kg", "s", "A", "K", "mol", "cd"];
        var pos = new List<string>(); var neg = new List<string>();
        var exponents = Powers(d);
        for (int i = 0; i < 7; i++)
        {
            long n = exponents[i];
            if (n == 0) continue;
            string suffix = Math.Abs(n) switch { 1 => "", 2 => "²", 3 => "³", 4 => "⁴", var v => "^" + v };
            (n > 0 ? pos : neg).Add(names[i] + suffix);
        }
        string top = pos.Count == 0 ? "1" : string.Join("·", pos);
        if (neg.Count == 0) return top;
        return top + "/" + (neg.Count == 1 ? neg[0] : "(" + string.Join("·", neg) + ")");
    }
    static Catalog()
    {
        using var stream = typeof(Catalog).Assembly.GetManifestResourceStream("Worksheet.Core.Units.catalog.tsv")!;
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith('#') || line.Length == 0) continue;
            var f = line.Split('\t');
            var d = f[4].Split(',').Select(int.Parse).ToArray();
            var u = new Unit(f[0], f[1], f[2], double.Parse(f[3], CultureInfo.InvariantCulture),
                new(d[0], d[1], d[2], d[3], d[4], d[5], d[6]), double.Parse(f[5], CultureInfo.InvariantCulture), f[6] == "absolute", f[6] == "constant", f[7], int.Parse(f[8]));
            units.Add(u.Id, u);
            foreach (var a in u.Aliases.Split('|', StringSplitOptions.RemoveEmptyEntries)) aliases.TryAdd(a, u);
            aliases.TryAdd(u.Symbol, u);
        }
    }
}
