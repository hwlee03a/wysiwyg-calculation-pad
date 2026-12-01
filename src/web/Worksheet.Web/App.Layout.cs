using System.Globalization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Worksheet.Core;

namespace Worksheet.Web;

public partial class App
{
    private string ZoomChoice => customZoom ? "custom" : N(zoom);

    private void SelectZoom(string? choice)
    {
        customZoom = choice == "custom";
        if (!customZoom && int.TryParse(choice, out var preset) && WorksheetZoom.Presets.Contains(preset))
            zoom = preset;
        zoomDraft = N(zoom);
    }

    private void TypeZoom(string? text)
    {
        zoomDraft = text ?? "";
    }

    private void CommitZoom()
    {
        if (double.TryParse(zoomDraft, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            WorksheetZoom.IsValid(value)) zoom = Math.Round(value, 2);
        zoomDraft = N(zoom);
    }

    private void ZoomKey(KeyboardEventArgs e)
    {
        if (e.Key == "Enter") CommitZoom();
        else if (e.Key == "Escape") zoomDraft = N(zoom);
    }

    private async Task ResetLayout()
    {
        SelectZoom(WorksheetZoom.Default.ToString(CultureInfo.InvariantCulture));
        await JS.InvokeVoidAsync("worksheetPage.resetSidebar", paper);
    }
}
