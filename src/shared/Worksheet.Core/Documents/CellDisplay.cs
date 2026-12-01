namespace Worksheet.Core;

public readonly record struct CellDisplay(string Result, string? Error, string? UnitWarning)
{
    public bool HasWarning => Error != null || UnitWarning != null;

    public string WarningText => string.Join(" · ", new[] { Error, UnitWarning }.Where(s => !string.IsNullOrEmpty(s)))
        .ReplaceLineEndings(" ");

    // Fit the footer inside the imported cell and leave same-row notes at their saved coordinates.
    public static double WarningTextWidth(Region region, Sheet? sheet)
    {
        double width = region.Width > 0 ? Math.Min(region.Width, 680) : 680;
        if (sheet != null)
        {
            foreach (var note in sheet.Regions)
                if (note.Kind == "Note" && note.X > region.X && note.Y < region.Y + Math.Max(48, region.Height)
                    && note.Y + Math.Max(24, note.Height) > region.Y)
                    width = Math.Min(width, note.X - region.X);
        }
        return Math.Max(1, width - 16); // Leave room for the card's padding, border and WPF handle.
    }

    public static CellDisplay For(Region region, Answer? answer)
    {
        string? error = region.Kind == "Unsupported" ? region.Text : answer?.Failed == true ? answer.Display : null;
        string? unitWarning = region.ImportDisplay?.UnitWarning ?? answer?.Warning;
        if (unitWarning != null && region.ImportDisplay?.RequestedUnit is { Length: > 0 } unit)
            unitWarning = $"Requested unit “{unit}”. {unitWarning}";

        string result = "";
        if (answer != null && region.ShouldShowResult(answer))
        {
            if (!answer.Failed) result = answer.Display;
            else if (answer.Value is { } value)
            {
                // Keep the result-unit editor available when only the requested conversion failed.
                var automatic = Calculation.Display(value, "", region.ImportDisplay);
                if (!automatic.Failed) result = automatic.Display;
            }
        }
        return new(result, error, unitWarning);
    }
}
