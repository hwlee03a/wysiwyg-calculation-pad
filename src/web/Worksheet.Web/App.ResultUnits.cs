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
        if (region == null) return Task.CompletedTask;
        var updated = region.WithUnit(text);
        if (region == updated) return Task.CompletedTask;
        var next = sheet.Replace(updated);
        if (updated.ShowSubstitution || MatrixGrid.Body(updated.Formula) is { Op: "call", Text: "exactint" } || answers.GetValueOrDefault(id)?.Value is not { } value) return Change(next);
        answers[id] = Calculation.Display(value, updated);
        return Change(next, calculate: false);
    }
}
