using Worksheet.Core;

namespace Worksheet.Web;

public partial class App
{
    private void OpenResultUnit(Guid id)
    {
        DismissPaperEditor();
        Select(id);
    }

    private Task ChangeResultUnit(Guid id, string text)
    {
        var region = sheet.Regions.FirstOrDefault(r => r.Id == id);
        if (region == null || region.Unit == text) return Task.CompletedTask;
        var next = sheet.Replace(region with { Unit = text });
        if (answers.GetValueOrDefault(id)?.Value is not { } value) return Change(next);
        answers[id] = Calculation.Display(value, text);
        return Change(next, calculate: false);
    }
}
