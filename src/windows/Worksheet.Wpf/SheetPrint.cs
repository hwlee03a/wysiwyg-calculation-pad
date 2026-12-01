using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Worksheet.Core;

namespace Worksheet.Wpf;

internal static class SheetPrint
{
    public static FixedDocument Pages(Sheet sheet, IReadOnlyDictionary<Guid, Answer> answers, double width, double height)
    {
        double margin = Math.Min(sheet.Page.Margin, (Math.Min(width, height) - 1) / 2);
        var output = new FixedDocument();
        output.DocumentPaginator.PageSize = new(width, height);
        var items = sheet.Ordered().Select(r =>
        {
            FrameworkElement visual = RegionContent.Build(r, answers.GetValueOrDefault(r.Id));
            visual.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (r.Kind == "Surface" && visual is SurfaceView)
            {
                // WPF's print pipeline cannot serialize a live 3D viewport.
                var size = visual.DesiredSize;
                visual.Arrange(new Rect(size)); visual.UpdateLayout();
                var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width * 2), (int)Math.Ceiling(size.Height * 2), 192, 192, PixelFormats.Pbgra32);
                bitmap.Render(visual); bitmap.Freeze();
                visual = new Image { Width = size.Width, Height = size.Height, Source = bitmap };
                visual.Measure(size);
            }
            return (region: r, visual);
        }).ToList();
        double wide = items.Select(i => i.region.X + i.visual.DesiredSize.Width).DefaultIfEmpty(1).Max();
        double scale = Math.Min(1, (width - margin * 2) / Math.Max(1, wide));
        var page = new FixedPage { Width = width, Height = height, Background = Brushes.White };
        void Finish()
        {
            var part = new PageContent(); ((IAddChild)part).AddChild(page); output.Pages.Add(part);
            page = new FixedPage { Width = width, Height = height, Background = Brushes.White };
        }
        double start = 0, available = height - margin * 2;
        foreach (var row in items.GroupBy(i => i.region.Y))
        {
            double y = row.Key * scale, rowHeight = row.Max(i => i.visual.DesiredSize.Height) * scale;
            if (page.Children.Count != 0 && y - start + rowHeight > available) { Finish(); start = y; }
            if (y - start + rowHeight > available) start = y;
            double fit = Math.Min(scale, available / Math.Max(1, row.Max(i => i.visual.DesiredSize.Height)));
            foreach (var (r, v) in row)
            {
                v.LayoutTransform = new ScaleTransform(fit, fit); FixedPage.SetLeft(v, margin + r.X * scale); FixedPage.SetTop(v, margin + y - start);
                page.Children.Add(v);
            }
        }
        Finish(); return output;
    }
}
