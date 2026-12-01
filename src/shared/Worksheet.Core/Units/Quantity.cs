using System.Globalization;
using Worksheet.Core.Units;

namespace Worksheet.Core;

public readonly record struct Quantity
{
    public double Value { get; }
    public Dimension Dim { get; }
    public bool Absolute { get; }
    public int InformationPower { get; }
    public string? Preferred { get; }
    public Quantity(double value, Dimension dim = default, bool absolute = false, int informationPower = 0, string? preferred = null)
    {
        if (!double.IsFinite(value)) throw new MathError("The result is outside the finite real domain.");
        Value = value;
        Dim = dim;
        Absolute = absolute;
        InformationPower = informationPower;
        Preferred = preferred;
    }
    public Quantity Add(Quantity b, bool subtract)
    {
        if (InformationPower != b.InformationPower) throw new MathError("Incompatible information units.");
        if (Dim != b.Dim) throw new MathError($"Incompatible dimensions: {Catalog.DimensionText(Dim)} and {Catalog.DimensionText(b.Dim)}.");
        if ((!subtract && Absolute && b.Absolute) || (subtract && !Absolute && b.Absolute))
            throw new MathError("This operation is undefined for absolute temperatures.");
        return new(Value + (subtract ? -b.Value : b.Value), Dim, subtract ? Absolute && !b.Absolute : Absolute || b.Absolute, InformationPower, Preferred);
    }
    public Quantity Product(Quantity b, bool divide)
    {
        if (Absolute || b.Absolute) throw new MathError("Use a temperature interval in products.");
        if (divide) return new(Value / b.Value, Dim / b.Dim, false, checked(InformationPower - b.InformationPower), b.Dim == default ? Preferred : null);
        string? preferred = Dim == default ? b.Preferred : b.Dim == default ? Preferred : null;
        var force = Catalog.Get("N").Dim;
        if ((Dim == force && b.Dim == Dimension.LengthBase) || (b.Dim == force && Dim == Dimension.LengthBase)) preferred = "N·m";
        return new(Value * b.Value, Dim * b.Dim, false, checked(InformationPower + b.InformationPower), preferred);
    }
    public Quantity Power(Quantity b)
    {
        if (Absolute || b.Dim != default || b.InformationPower != 0) throw new MathError("A power requires a dimensionless exponent and a linear base.");
        if ((Dim != default || InformationPower != 0) && (b.Value != Math.Truncate(b.Value) || Math.Abs(b.Value) > int.MaxValue))
            throw new MathError("A dimensioned base requires an integer exponent.");
        return new(Math.Pow(Value, b.Value), Dim == default ? default : Dim.Pow((int)b.Value), false, checked(InformationPower * (int)b.Value));
    }
    public Quantity Sqrt()
    {
        var p = Catalog.Powers(Dim);
        if (Absolute || InformationPower % 2 != 0 || p.Any(i => i % 2 != 0)) throw new MathError("Square root requires even dimension exponents.");
        return new(Math.Sqrt(Value), new(p[0] / 2, p[1] / 2, p[2] / 2, p[3] / 2, p[4] / 2, p[5] / 2, p[6] / 2), false, InformationPower / 2);
    }
    public static double Scalar(Quantity q) => q.Dim == default && q.InformationPower == 0 ? q.Value : throw new MathError("Expected a dimensionless argument.");
}

public static partial class UnitDisplay
{
    public static Unit Resolve(string text)
    {
        try { var direct = Catalog.Get(text); if (!direct.Constant) return direct; }
        catch (MathError) { }
        var expr = FormulaParser.Parse(text);
        Quantity Visit(Expr n)
        {
            if (n.Op is "brace" or "round" or "square") return Visit(n.A);
            if (n.Op == "number" && n.Text == "1") return new(1);
            if (n.Op == "^") return Visit(n.A).Power(new(Exponent(n.B)));
            if (n.Op is "*" or "/" or "frac" or "skew") return Visit(n.A).Product(Visit(n.B), n.Op != "*");
            if (n.Op is "name" or "unit")
            {
                var u = Catalog.Get(n.Text);
                if (!u.Constant && u.Offset == 0) return new(u.Scale, u.Dim, false, u.InformationPower);
            }
            throw new MathError("Expected a linear unit expression.");
        }
        var q = Visit(expr);
        return new(text, text, text, q.Value, q.Dim, InformationPower: q.InformationPower);
    }
    private static int Exponent(Expr n) => n.Op switch
    {
        "round" or "brace" => Exponent(n.A),
        "neg" => checked(-Exponent(n.A)),
        "number" when int.TryParse(n.Text, out var i) => i,
        _ => throw new MathError("Expected an integer unit exponent.")
    };
    public static double AxisValue(double value,string source,string target)
    {
        if(target.Length==0)return value;
        var from=Resolve(source);var to=Resolve(target);
        if(from.Dim!=to.Dim || from.Absolute!=to.Absolute || from.InformationPower!=to.InformationPower)
            throw new MathError($"Axis units {source} and {target} are incompatible.");
        return (value*from.Scale + (from.Offset-to.Offset))/to.Scale;
    }
    public static string Format(Quantity q, string requested, SMathDisplay? style = null, string format = "General", int digits = 6)
    {
        Unit u;
        if (string.IsNullOrWhiteSpace(requested))
        {
            string[] defaults = ["Pa", "N", "J", "W", "V", "Ω", "C", "Wb", "T", "Hz", "m", "kg", "s", "A", "mol", "cd"];
            if (q.Preferred != null && q.InformationPower == 0 && Catalog.Lookup(q.Preferred) is { } preferred && preferred.Dim == q.Dim) u = preferred;
            else if (q.InformationPower == 1 && q.Dim == default) u = Catalog.Get("bit");
            else if (q.InformationPower != 0)
            {
                string bits = q.InformationPower == 1 ? "bit" : "bit^" + q.InformationPower;
                string si = Catalog.DimensionText(q.Dim);
                string label = si == "1" ? bits : si.StartsWith("1/") ? bits + si[1..] : bits + "·" + si;
                u = new(label, label, label, 1, q.Dim, InformationPower: q.InformationPower);
            }
            else if (q.Dim == Dimension.TemperatureBase) u = Catalog.Get(q.Absolute ? "K" : "ΔK");
            else u = defaults.Select(Catalog.Get).FirstOrDefault(x => x.Dim == q.Dim) ?? new("", q.Dim == default ? "" : Catalog.DimensionText(q.Dim), "", 1, q.Dim);
        }
        else u = Resolve(requested.Trim());
        if (requested.Trim().Length > 0 && q.InformationPower != u.InformationPower)
            throw new MathError("Choose compatible information units.");
        if (q.Absolute != u.Absolute) throw new MathError("Choose a compatible absolute temperature or interval.");
        var residual = q.Dim / u.Dim;
        double value = (q.Value - u.Offset) / u.Scale;
        if (!double.IsFinite(value)) throw new MathError("Value exceeds display range.");
        string number = format switch
        {
            "Fixed" => value.ToString("F" + digits, CultureInfo.InvariantCulture),
            "Scientific" => value.ToString("E" + digits, CultureInfo.InvariantCulture),
            "Engineering" => EngineeringNumber(value, digits),
            "General" when digits != 6 => value.ToString("G" + Math.Clamp(digits, 1, 15), CultureInfo.InvariantCulture),
            "General" when ImportedNumber.HasSettings(style) => ImportedNumber.Format(value, style!),
            "General" => DefaultNumber(value, residual == default),
            _ => throw new MathError("Choose General, Fixed, Scientific or Engineering format.")
        };
        if (residual == default) return (number + " " + u.Symbol).Trim();
        string symbol = Catalog.DimensionText(residual);
        return (symbol.StartsWith("1/") ? "(" + number + symbol[1..] + ")" : "(" + number + " " + symbol + ")") + " · " + u.Symbol;
    }
    private static string EngineeringNumber(double value, int digits)
    {
        // Splitting the scientific representation also handles subnormal values.
        var parts = value.ToString("E16", CultureInfo.InvariantCulture).Split('E');
        int exponent = int.Parse(parts[1], CultureInfo.InvariantCulture);
        int remainder = (exponent % 3 + 3) % 3;
        double mantissa = double.Parse(parts[0], CultureInfo.InvariantCulture) * Math.Pow(10, remainder);
        exponent -= remainder;
        if (Math.Abs(Math.Round(mantissa, digits)) >= 1000)
        {
            mantissa /= 1000;
            exponent += 3;
        }
        return mantissa.ToString("F" + digits, CultureInfo.InvariantCulture) + "E" +
            exponent.ToString("+0;-0;+0", CultureInfo.InvariantCulture);
    }

    private static string DefaultNumber(double value, bool markRounding)
    {
        if (Math.Abs(value) is >= 1e6 and < 1e12 && Math.Truncate(value) == value)
            return value.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ' ');
        string number = value.ToString("G6", CultureInfo.InvariantCulture);
        double rounded = double.Parse(number, CultureInfo.InvariantCulture);
        return markRounding && Math.Abs(rounded - value) > Math.Abs(value) * 2e-15 ? "≈ " + number : number;
    }
}
