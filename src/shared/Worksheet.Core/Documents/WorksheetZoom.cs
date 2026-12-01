namespace Worksheet.Core;

public static class WorksheetZoom
{
    public const int Minimum = 25, Maximum = 400, Default = 100;
    public static IReadOnlyList<int> Presets { get; } = Array.AsReadOnly<int>([50, 75, Default, 125, 150]);
    public static bool IsValid(double percent) => percent is >= Minimum and <= Maximum;
}
