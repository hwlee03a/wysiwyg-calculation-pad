using System.Globalization;

namespace Worksheet.Core;

internal static class ImportedNumber
{
    internal static bool HasSettings(SMathDisplay? style) => style != null &&
        (style.Precision.HasValue || style.ExponentialThreshold.HasValue || style.TrailingZeros || style.SignificantDigits);

    internal static string Format(double value, SMathDisplay style)
    {
        var culture = CultureInfo.InvariantCulture;
        int precision = Math.Clamp(style.Precision ?? 6, 0, 15);
        int threshold = Math.Clamp(style.ExponentialThreshold ?? 6, 0, 308);
        int mantissaPlaces = style.SignificantDigits ? Math.Max(0, precision - 1) : precision;
        if (value == 0) return 0d.ToString("F" + (style.TrailingZeros ? mantissaPlaces : 0), culture);

        // Let the runtime round the normalized mantissa. This also works with
        // subnormal numbers, for which computing 10^exponent can underflow.
        string scientific = Math.Abs(value).ToString("E" + mantissaPlaces, culture);
        int split = scientific.IndexOf('E');
        string mantissa = scientific[..split];
        int exponent = int.Parse(scientific[(split + 1)..], culture);
        bool useExponent = Math.Abs(exponent) >= threshold;
        string fixedValue = "";
        if (!style.SignificantDigits)
        {
            fixedValue = Math.Abs(value).ToString("F" + precision, culture);
            if (exponent >= 0)
            {
                // Decimal-place rounding of 99999.5 still gives 99999.5,
                // even when independently rounding its mantissa gives 1E+5.
                int dot = fixedValue.IndexOf('.');
                int integerDigits = dot < 0 ? fixedValue.Length : dot;
                useExponent = integerDigits - 1 >= threshold;
            }
        }
        string sign = value < 0 ? "-" : "";
        if (useExponent)
        {
            if (!style.TrailingZeros) mantissa = TrimZeros(mantissa);
            return sign + mantissa + "E" + (exponent >= 0 ? "+" : "") + exponent.ToString(culture);
        }
        if (style.SignificantDigits)
        {
            string digits = mantissa.Replace(".", "");
            int point = exponent + 1;
            fixedValue = point <= 0 ? "0." + new string('0', -point) + digits
                : point >= digits.Length ? digits.PadRight(point, '0') : digits.Insert(point, ".");
        }
        if (!style.TrailingZeros) fixedValue = TrimZeros(fixedValue);
        return (fixedValue.Any(c => c is >= '1' and <= '9') ? sign : "") + fixedValue;
    }

    private static string TrimZeros(string number) =>
        number.Contains('.') ? number.TrimEnd('0').TrimEnd('.') : number;
}
