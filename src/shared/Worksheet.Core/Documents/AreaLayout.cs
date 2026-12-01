namespace Worksheet.Core;

// Worksheet coordinates always describe the expanded page. Only its presentation is folded.
public sealed class AreaLayout
{
    public const double HeaderHeight = 18;
    private readonly Dictionary<Guid, Region> areas;
    private readonly HashSet<Guid> hidden = [];
    private readonly List<(double Start, double End, double Offset)> folds = [];

    public AreaLayout(Sheet sheet)
    {
        areas = sheet.Regions.Where(r => r.Kind == "Area").ToDictionary(r => r.Id);
        if (areas.Count == 0 && !sheet.Regions.Any(r => r.AreaId != null)) return;
        var checkedAreas = new HashSet<Guid>();
        foreach (var area in areas.Values)
        {
            var chain = new Stack<Region>();
            var parent = area;
            while (!checkedAreas.Contains(parent.Id))
            {
                chain.Push(parent);
                if (chain.Count > 80) throw new InvalidDataException("Invalid worksheet area nesting.");
                if (parent.AreaId is not { } id) break;
                if (!areas.TryGetValue(id, out parent!)) throw new InvalidDataException("Missing parent area.");
            }
            while (chain.TryPop(out var current))
            {
                if (current.AreaId is { } id && (hidden.Contains(id) || areas[id].Collapsed)) hidden.Add(current.Id);
                checkedAreas.Add(current.Id);
            }
        }
        foreach (var region in sheet.Regions)
        {
            if (region.AreaId is not { } id) continue;
            if (!areas.TryGetValue(id, out var parent)) throw new InvalidDataException("Missing parent area.");
            if (parent.Collapsed || hidden.Contains(id)) hidden.Add(region.Id);
        }
        // When a free-positioned header has been moved over other visible cells, leave their space intact.
        var occupied = sheet.Regions.Where(IsVisible).Select(r => r.Y).Order().ToArray();
        double offset = 0;
        foreach (var area in areas.Values.Where(a => a.Collapsed && IsVisible(a)).OrderBy(a => a.Y))
        {
            double start = area.Y + HeaderHeight, end = area.Y + area.Height;
            int index = Array.BinarySearch(occupied, start);
            if (index < 0) index = ~index;
            if (index < occupied.Length && occupied[index] < end) continue;
            if (folds.Count > 0) start = Math.Max(start, folds[^1].End);
            if (end <= start) continue;
            folds.Add((start, end, offset));
            offset += end - start;
        }
    }

    public bool IsVisible(Region region) => !hidden.Contains(region.Id) &&
        !(region.AreaId is { } id && areas.TryGetValue(id, out var parent) && (parent.Collapsed || hidden.Contains(id)));

    public double DisplayY(double logicalY)
    {
        double removed = 0;
        foreach (var fold in folds)
        {
            if (logicalY <= fold.Start) break;
            removed = fold.Offset + Math.Min(logicalY, fold.End) - fold.Start;
        }
        return logicalY - removed;
    }

    public double LogicalY(double displayY)
    {
        double removed = 0;
        foreach (var fold in folds)
        {
            if (displayY < fold.Start - fold.Offset) break;
            removed = fold.Offset + fold.End - fold.Start;
        }
        return displayY + removed;
    }

    public Guid? ContainingArea(double y, ISet<Guid>? excluded = null) =>
        areas.Values.Where(a => !a.Collapsed && IsVisible(a) && excluded?.Contains(a.Id) != true &&
            y >= a.Y + HeaderHeight && y < a.Y + a.Height)
            .OrderByDescending(a => a.Y).ThenBy(a => a.Height).Select(a => (Guid?)a.Id).FirstOrDefault();
}
