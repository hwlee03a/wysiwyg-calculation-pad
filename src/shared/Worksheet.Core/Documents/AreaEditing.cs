namespace Worksheet.Core;

public static class AreaEditing
{
    // Include the contents of a selected area even when an inner area is collapsed.
    public static HashSet<Guid> WithContents(Sheet sheet, IEnumerable<Guid> ids)
    {
        var selected = ids.ToHashSet();
        var children = sheet.Regions.Where(r => r.AreaId.HasValue).ToLookup(r => r.AreaId!.Value);
        var pending = new Stack<Guid>(selected);
        while (pending.TryPop(out var id))
            foreach (var child in children[id])
                if (selected.Add(child.Id)) pending.Push(child.Id);
        return selected;
    }

    public static Sheet Group(Sheet sheet, double start, double end, Guid? parent, out Region area)
    {
        if (!double.IsFinite(start) || !double.IsFinite(end) || start < 0 || end <= start || end > 1_000_000)
            throw new InvalidDataException("Choose an end position below the start of the area.");
        var siblings = sheet.Regions.Where(r => r.AreaId == parent).OrderBy(r => r.Y).ToArray();
        foreach (var row in siblings)
        {
            if (row.Kind == "Area" && row.Y < start && start < row.Y + row.Height)
                throw new InvalidDataException("Start the new area outside the existing area, or inside its contents.");
            if (row.Y >= start && row.Y < end)
                end = Math.Max(end, row.Y + Math.Max(row.Height, row.Kind == "Area" ? AreaLayout.HeaderHeight : 24));
        }
        var parents = sheet.Regions.Where(r => r.Kind == "Area").ToDictionary(r => r.Id);
        var ancestors = new HashSet<Guid>();
        for (var id = parent; id != null; id = parents[id.Value].AreaId) ancestors.Add(id.Value);
        if (parent is { } p && (start < parents[p].Y + AreaLayout.HeaderHeight || end > parents[p].Y + parents[p].Height))
            throw new InvalidDataException("Keep the new area inside its parent.");
        const double gap = 8;
        double extra = AreaLayout.HeaderHeight + gap;
        area = new Region { Kind = "Area", Text = "Area", X = 0, Y = start, Height = end - start + extra, AreaId = parent };
        Guid areaId = area.Id;
        var rows = sheet.Regions.Select(r =>
        {
            if (ancestors.Contains(r.Id)) return r with { Height = r.Height + extra };
            if (r.Y < start) return r;
            if (r.Y >= end) return r with { Y = r.Y + extra };
            return r with { Y = r.Y + AreaLayout.HeaderHeight, AreaId = r.AreaId == parent ? areaId : r.AreaId };
        });
        var next = sheet with { SchemaVersion = 2, Regions = [.. rows, area] };
        SheetFile.Validate(next);
        return next;
    }

    public static Sheet Append(Sheet sheet, Guid areaId, Region child)
    {
        var areas = sheet.Regions.Where(r => r.Kind == "Area").ToDictionary(r => r.Id);
        var area = areas[areaId];
        var ancestors = new HashSet<Guid> { areaId };
        for (var id = area.AreaId; id != null; id = areas[id.Value].AreaId) ancestors.Add(id.Value);
        double end = area.Y + area.Height;
        double y = sheet.Regions.Where(r => r.AreaId == areaId)
            .Select(r => r.Y + Math.Max(r.Height, r.Kind is "Surface" or "DataPlot" ? 275 : 40) + 8)
            .DefaultIfEmpty(area.Y + AreaLayout.HeaderHeight + 4).Max();
        double growth = Math.Max(0, y + (child.Kind is "Surface" or "DataPlot" ? 275 : 40) + 8 - end);
        var rows = sheet.Regions.Select(r =>
        {
            if (ancestors.Contains(r.Id)) return r with { Height = r.Height + growth, Collapsed = false };
            return growth > 0 && r.Y >= end ? r with { Y = r.Y + growth } : r;
        });
        var next = sheet with { Regions = [.. rows, child with { AreaId = area.Id, X = area.X + 24, Y = y }] };
        SheetFile.Validate(next);
        return next;
    }

    // Removing a boundary keeps its calculations and promotes children to the enclosing area.
    public static Sheet Remove(Sheet sheet, HashSet<Guid> deleted)
    {
        var removedAreas = sheet.Regions.Where(r => r.Kind == "Area" && deleted.Contains(r.Id)).ToDictionary(r => r.Id);
        return sheet with { Regions = sheet.Regions.Where(r => !deleted.Contains(r.Id)).Select(r =>
        {
            var parent = r.AreaId;
            while (parent is { } id && removedAreas.TryGetValue(id, out var area)) parent = area.AreaId;
            return parent == r.AreaId ? r : r with { AreaId = parent };
        }).ToArray() };
    }

    public static Region[] Copy(Sheet sheet, Region root)
    {
        var ids = WithContents(sheet, [root.Id]);
        return [root with { AreaId = null }, .. sheet.Regions.Where(r => r.Id != root.Id && ids.Contains(r.Id))];
    }

    public static Sheet Paste(Sheet sheet, Region[] fragment, double x, double y, out Region pasted)
    {
        var root = fragment[0];
        var ids = fragment.ToDictionary(r => r.Id, _ => Guid.NewGuid());
        var parent = new AreaLayout(sheet).ContainingArea(y);
        double dx = Math.Max(-fragment.Min(r => r.X), x - root.X);
        double dy = Math.Max(-fragment.Min(r => r.Y), y - root.Y);
        var rows = fragment.Select(r => r with { Id = ids[r.Id], X = r.X + dx, Y = r.Y + dy,
            AreaId = r.AreaId is { } id ? ids[id] : parent }).ToArray();
        pasted = rows[0];
        var next = sheet with { SchemaVersion = root.Kind == "Area" ? 2 : sheet.SchemaVersion, Regions = [.. sheet.Regions, .. rows] };
        SheetFile.Validate(next);
        return next;
    }

    public static Sheet Move(Sheet sheet, HashSet<Guid> selection, double dx, double dy)
    {
        var ids = WithContents(sheet, selection);
        var moving = sheet.Regions.Where(r => ids.Contains(r.Id)).ToArray();
        dx = Math.Clamp(dx, -moving.Min(r => r.X), 1_000_000 - moving.Max(r => r.X));
        dy = Math.Clamp(dy, -moving.Min(r => r.Y), 1_000_000 - moving.Max(r => r.Y));
        var layout = new AreaLayout(sheet);
        return sheet with { Regions = sheet.Regions.Select(r =>
        {
            if (!ids.Contains(r.Id)) return r;
            var parent = r.AreaId;
            if (dy != 0 && !(parent is { } id && ids.Contains(id)))
                parent = layout.ContainingArea(r.Y + dy, ids);
            return r with { X = r.X + dx, Y = r.Y + dy, AreaId = parent };
        }).ToArray() };
    }
}
