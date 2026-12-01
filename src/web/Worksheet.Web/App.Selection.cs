using Microsoft.JSInterop;

namespace Worksheet.Web;

public partial class App
{
    private readonly HashSet<Guid> additionalSelection = [];

    private bool IsSelected(Guid id) => selected == id || additionalSelection.Contains(id);
    private Guid[] SelectionIds() => sheet.Regions.Where(r => IsSelected(r.Id)).Select(r => r.Id).ToArray();
    private void ClearGroupSelection() => additionalSelection.Clear();
    private void PruneGroupSelection()
    {
        var existing = sheet.Regions.Where(Layout.IsVisible).Select(r => r.Id).ToHashSet();
        additionalSelection.IntersectWith(existing);
        if (selected is { } current && !existing.Contains(current)) selected = null;
        selected ??= sheet.Regions.FirstOrDefault(r => additionalSelection.Contains(r.Id))?.Id;
        if (selected is { } primary) additionalSelection.Remove(primary);
    }

    private void SetGroupSelection(IEnumerable<Guid> ids, Guid? primary = null)
    {
        var wanted = ids.ToHashSet();
        var valid = sheet.Regions.Where(r => wanted.Contains(r.Id)).Select(r => r.Id).ToArray();
        var previous = selected;
        selected = primary is { } requested && valid.Contains(requested) ? requested :
            previous is { } current && valid.Contains(current) ? current : valid.Length > 0 ? valid[0] : null;
        additionalSelection.Clear();
        additionalSelection.UnionWith(valid);
        if (selected is { } first) additionalSelection.Remove(first);
        if (previous != selected || additionalSelection.Count != 0) { pendingPath = null; pendingScript = null; }
    }

    [JSInvokable]
    public void SelectCells(Guid documentId, Guid[] ids)
    {
        if (documentId != sheet.DocumentId) return;
        DismissPaperEditor();
        SetGroupSelection(ids);
        StateHasChanged();
    }

    [JSInvokable]
    public void ToggleCell(Guid documentId, Guid id)
    {
        if (documentId != sheet.DocumentId || !sheet.Regions.Any(r => r.Id == id)) return;
        DismissPaperEditor();
        var ids = SelectionIds().ToHashSet();
        if (!ids.Remove(id)) ids.Add(id);
        SetGroupSelection(ids, ids.Contains(id) ? id : null);
        StateHasChanged();
    }

    [JSInvokable]
    public async Task MoveSelection(Guid documentId, Guid[] ids, Guid anchor, double dx, double dy)
    {
        if (documentId != sheet.DocumentId || !double.IsFinite(dx) || !double.IsFinite(dy)) return;
        var wanted = ids.ToHashSet();
        var moving = sheet.Regions.Where(r => wanted.Contains(r.Id)).ToArray();
        var origin = moving.FirstOrDefault(r => r.Id == anchor);
        if (origin == null || moving.Length != wanted.Count) return;
        DismissPaperEditor();
        SetGroupSelection(ids, selected is { } primary && wanted.Contains(primary) ? primary : anchor);

        // Snap the dragged cell once. Clamping that shared displacement keeps the
        // original distances between cells, including off-grid imported coordinates.
        static double Displacement(double distance, double origin, double minimum, double maximum) =>
            distance == 0 ? 0 : Math.Clamp(Math.Floor((origin + distance) / 4 + .5) * 4 - origin, -minimum, 1_000_000 - maximum);
        dx = Displacement(dx, origin.X, moving.Min(r => r.X), moving.Max(r => r.X));
        dy = Layout.LogicalY(Layout.DisplayY(origin.Y) + dy) - origin.Y;
        dy = Displacement(dy, origin.Y, moving.Min(r => r.Y), moving.Max(r => r.Y));
        if (dx != 0 || dy != 0)
        {
            var next = Worksheet.Core.AreaEditing.Move(sheet, wanted, dx, dy);
            var change = Change(next);
            StateHasChanged();
            await change;
        }
        StateHasChanged();
    }
}
