namespace Worksheet.Core.Units;

/// <summary>Rational exponents of the seven SI base dimensions.</summary>
public readonly record struct Dimension(
    UnitPower Length,
    UnitPower Mass,
    UnitPower Time,
    UnitPower Current,
    UnitPower Temperature,
    UnitPower Amount,
    UnitPower LuminousIntensity)
{
    public static Dimension Dimensionless => default;

    public static Dimension LengthBase { get; } = new(1, 0, 0, 0, 0, 0, 0);
    public static Dimension MassBase { get; } = new(0, 1, 0, 0, 0, 0, 0);
    public static Dimension TimeBase { get; } = new(0, 0, 1, 0, 0, 0, 0);
    public static Dimension CurrentBase { get; } = new(0, 0, 0, 1, 0, 0, 0);
    public static Dimension TemperatureBase { get; } = new(0, 0, 0, 0, 1, 0, 0);
    public static Dimension AmountBase { get; } = new(0, 0, 0, 0, 0, 1, 0);
    public static Dimension LuminousIntensityBase { get; } = new(0, 0, 0, 0, 0, 0, 1);

    public static Dimension operator *(Dimension left, Dimension right) => checked(new Dimension(
        left.Length + right.Length,
        left.Mass + right.Mass,
        left.Time + right.Time,
        left.Current + right.Current,
        left.Temperature + right.Temperature,
        left.Amount + right.Amount,
        left.LuminousIntensity + right.LuminousIntensity));

    public static Dimension operator /(Dimension left, Dimension right) => checked(new Dimension(
        left.Length - right.Length,
        left.Mass - right.Mass,
        left.Time - right.Time,
        left.Current - right.Current,
        left.Temperature - right.Temperature,
        left.Amount - right.Amount,
        left.LuminousIntensity - right.LuminousIntensity));

    public Dimension Pow(int exponent) => Pow((UnitPower)exponent);

    public Dimension Pow(UnitPower exponent) => checked(new Dimension(
        Length * exponent,
        Mass * exponent,
        Time * exponent,
        Current * exponent,
        Temperature * exponent,
        Amount * exponent,
        LuminousIntensity * exponent));
}
