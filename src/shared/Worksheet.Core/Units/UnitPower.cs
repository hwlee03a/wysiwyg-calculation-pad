using System.Globalization;

namespace Worksheet.Core.Units;

/// <summary>A reduced rational exponent. The default value represents zero.</summary>
public readonly record struct UnitPower
{
    public int Numerator { get; }
    private readonly int denominatorMinusOne;
    public int Denominator => denominatorMinusOne + 1;
    public double Value => (double)Numerator / Denominator;

    public UnitPower(int numerator, int denominator) : this((long)numerator, denominator) { }

    private UnitPower(long numerator, long denominator)
    {
        if (denominator == 0) throw new MathError("A unit exponent cannot have a zero denominator.");
        if (numerator == 0) { this = default; return; }
        if (denominator < 0) { numerator = -numerator; denominator = -denominator; }
        if (denominator != 1)
        {
            long a = Math.Abs(numerator), b = denominator;
            while (b != 0) (a, b) = (b, a % b);
            numerator /= a;
            denominator /= a;
        }
        Numerator = checked((int)numerator);
        denominatorMinusOne = checked((int)denominator) - 1;
    }

    public static implicit operator UnitPower(int n) => new(n, 1);
    public static UnitPower operator +(UnitPower a, UnitPower b) => new(
        (long)a.Numerator * b.Denominator + (long)b.Numerator * a.Denominator, (long)a.Denominator * b.Denominator);
    public static UnitPower operator -(UnitPower a, UnitPower b) => new(
        (long)a.Numerator * b.Denominator - (long)b.Numerator * a.Denominator, (long)a.Denominator * b.Denominator);
    public static UnitPower operator *(UnitPower a, UnitPower b) => new(
        (long)a.Numerator * b.Numerator, (long)a.Denominator * b.Denominator);
    public static UnitPower operator /(UnitPower a, UnitPower b) => new(
        (long)a.Numerator * b.Denominator, (long)a.Denominator * b.Numerator);

    internal static UnitPower? Literal(Expr n)
    {
        switch (n.Op)
        {
            case "round": case "square": case "brace": return Literal(n.A);
            case "neg": return 0 - Literal(n.A);
            case "/": case "frac": case "skew": return Literal(n.A) / Literal(n.B);
            case "number":
                if (int.TryParse(n.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int integer)) return integer;
                try
                {
                    var r = Rational.Parse(n.Text);
                    if (r.Num >= int.MinValue && r.Num <= int.MaxValue && r.Den <= int.MaxValue)
                        return new UnitPower((int)r.Num, (int)r.Den);
                }
                catch (MathError) { /* This literal exceeds the exact coefficient range. */ }
                return null;
            default: return null;
        }
    }

    internal static UnitPower FromValue(double value) => value == Math.Truncate(value) ? checked((int)value)
        : Literal(Expr.Num(value.ToString("R", CultureInfo.InvariantCulture))) ??
          throw new MathError("This power requires a representable rational exponent.");

    internal Expr ToExpression()
    {
        var numerator = Expr.Num(Numerator.ToString(CultureInfo.InvariantCulture));
        return Denominator == 1 ? numerator : Expr.Bin("/", numerator, Expr.Num(Denominator.ToString(CultureInfo.InvariantCulture)));
    }

    public override string ToString() => Denominator == 1
        ? Numerator.ToString(CultureInfo.InvariantCulture)
        : FormattableString.Invariant($"{Numerator}/{Denominator}");

    internal string InformationUnit() => Denominator == 1 && Numerator != 1
        ? "bit^" + ToString() : "bit" + Suffix();

    internal string Suffix(bool magnitude = false)
    {
        long n = magnitude ? Math.Abs((long)Numerator) : Numerator;
        if (Denominator != 1) return FormattableString.Invariant($"^({n}/{Denominator})");
        return n switch { 1 => "", -1 => "⁻¹", 2 => "²", 3 => "³", 4 => "⁴", _ => FormattableString.Invariant($"^{n}") };
    }
}
