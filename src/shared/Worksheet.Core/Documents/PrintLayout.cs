namespace Worksheet.Core;

public readonly record struct MeasuredRegion(Guid Id, double X, double Y, double Width, double Height);
public readonly record struct PrintPlacement(Guid Id, int Page, double Left, double Top, double Scale);

public static class PrintLayout
{
    public static IReadOnlyList<PrintPlacement> Arrange(IEnumerable<MeasuredRegion> regions, double width, double height, double margin)
    {
        var rows = regions.OrderBy(r => r.Y).ThenBy(r => r.X).ThenBy(r => r.Id).ToArray();
        margin = Math.Min(margin, (Math.Min(width, height) - 1) / 2);
        double available = height - 2 * margin;
        double extent = rows.Select(r => r.X + r.Width).DefaultIfEmpty(1).Max();
        double scale = Math.Min(1, (width - 2 * margin) / Math.Max(1, extent));
        var result = new List<PrintPlacement>(rows.Length);
        int page = 0;
        double start = 0;
        foreach (var row in rows.GroupBy(r => r.Y))
        {
            double rowHeight = row.Max(r => r.Height);
            double y = row.Key * scale;
            if (y - start + rowHeight * scale > available)
            {
                if (result.Count != 0) page++;
                start = y;
            }
            double fit = Math.Min(scale, available / Math.Max(1, rowHeight));
            foreach (var item in row)
                result.Add(new(item.Id, page, margin + item.X * scale, margin + y - start, fit));
        }
        return result;
    }
}
