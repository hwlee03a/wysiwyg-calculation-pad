using System.Globalization;
using Worksheet.Core.Units;

namespace Worksheet.Core;

public readonly record struct Quantity
{
    public double Value { get; }
    public Dimension Dim { get; }
    public bool Absolute { get; }
    public UnitPower InformationPower { get; }
    public string? Preferred { get; }
    public Quantity(double value, Dimension dim = default, bool absolute = false, UnitPower informationPower = default, string? preferred = null)
    {
        if (!double.IsFinite(value)) throw new MathError("The result is outside the finite real domain.");
        Value = value;
        Dim = dim;
        Absolute = absolute;
        InformationPower = informationPower;
        Preferred = preferred;
    }
    // Keep ratios such as 1/3 through arithmetic and variable bindings. Inferring
    // a numerator/denominator from a floating-point approximation could assign a
    // fictitious unit to an irrational exponent, or a real odd root to a negative base.
    internal UnitPower? ExactFraction { get; private init; }
    private UnitPower? KnownRatio => ExactFraction ?? (Value is >= int.MinValue and <= int.MaxValue &&
        Value == Math.Truncate(Value) ? (UnitPower?)(int)Value : null);

    internal static Quantity FromLiteral(Expr n)
    {
        var quantity = new Quantity(double.Parse(n.Text, CultureInfo.InvariantCulture));
        return quantity.Value == Math.Truncate(quantity.Value) ? quantity :
            quantity with { ExactFraction = UnitPower.Literal(n) };
    }

    internal Quantity Negated() => new Quantity(-Value, Dim, Absolute, InformationPower, Preferred)
        with { ExactFraction = ExactFraction is { Numerator: > int.MinValue } f ? 0 - f : null };

    private Quantity KeepRatio(Quantity right, Quantity result, char operation)
    {
        if (result.Dim != default || result.InformationPower != 0 || result.Value == Math.Truncate(result.Value) ||
            KnownRatio is not { } a || right.KnownRatio is not { } b || operation == '/' && b.Numerator == 0)
            return result;
        try
        {
            return result with { ExactFraction = operation switch
            {
                '+' => a + b, '-' => a - b, '*' => a * b, '/' => a / b,
                _ => throw new InvalidOperationException()
            } };
        }
        catch (OverflowException) { return result; } // Scalar arithmetic still uses the full double range.
    }

    public Quantity Add(Quantity b, bool subtract)
    {
        if (InformationPower != b.InformationPower) throw new MathError("Incompatible information units.");
        if (Dim != b.Dim) throw new MathError($"Incompatible dimensions: {Catalog.DimensionText(Dim)} and {Catalog.DimensionText(b.Dim)}.");
        if ((!subtract && Absolute && b.Absolute) || (subtract && !Absolute && b.Absolute))
            throw new MathError("This operation is undefined for absolute temperatures.");
        return KeepRatio(b, new(Value + (subtract ? -b.Value : b.Value), Dim, subtract ? Absolute && !b.Absolute : Absolute || b.Absolute, InformationPower, Preferred), subtract ? '-' : '+');
    }
    public Quantity Product(Quantity b, bool divide)
    {
        if (Absolute || b.Absolute) throw new MathError("Use a temperature interval in products.");
        if (divide) return KeepRatio(b, new(Value / b.Value, Dim / b.Dim, false, InformationPower - b.InformationPower, b.Dim == default ? Preferred : null), '/');
        string? preferred = Dim == default ? b.Preferred : b.Dim == default ? Preferred : null;
        var force = Catalog.Get("N").Dim;
        if ((Dim == force && b.Dim == Dimension.LengthBase) || (b.Dim == force && Dim == Dimension.LengthBase)) preferred = "N·m";
        return KeepRatio(b, new(Value * b.Value, Dim * b.Dim, false, InformationPower + b.InformationPower, preferred), '*');
    }
    public Quantity Power(Quantity b)
    {
        if (Absolute || b.Absolute || b.Dim != default || b.InformationPower != 0)
            throw new MathError("A power requires a dimensionless exponent and a linear base.");
        bool integer = b.Value == Math.Truncate(b.Value);
        if (Dim == default && InformationPower == 0 && (Value >= 0 || integer))
            return new(Math.Pow(Value, b.Value));
        return Power(b.KnownRatio ?? UnitPower.FromValue(b.Value));
    }

    internal Quantity Power(UnitPower exponent)
    {
        if (Absolute) throw new MathError("Use a temperature interval in powers.");
        double magnitude = exponent is { Numerator: 1, Denominator: 2 }
            ? Math.Sqrt(Math.Abs(Value)) : Math.Pow(Math.Abs(Value), exponent.Value);
        if (Value < 0)
        {
            if (exponent.Denominator % 2 == 0) throw new MathError("An even root of a negative value is outside the real domain.");
            if (exponent.Numerator % 2 != 0) magnitude = -magnitude;
        }
        return new(magnitude, Dim.Pow(exponent), false, InformationPower * exponent);
    }

    public Quantity Sqrt() => Power(new UnitPower(1, 2));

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
            if (n.Op == "^") return Visit(n.A).Power(Exponent(n.B));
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
    private static UnitPower Exponent(Expr n) => UnitPower.Literal(n) ??
        throw new MathError("Expected a numeric unit exponent such as 2 or (3/2).");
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
                string bits = q.InformationPower.InformationUnit();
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
