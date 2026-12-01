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
        double margin = sheet.Page.Margin;
        var output = new FixedDocument();
        output.DocumentPaginator.PageSize = new(width, height);
        var areaLayout = new AreaLayout(sheet);
        var items = sheet.Ordered().Where(areaLayout.IsVisible).Select(r =>
        {
            FrameworkElement visual = RegionContent.Build(r, answers.GetValueOrDefault(r.Id), sheet: sheet);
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
        var measures = items.Select(item => new MeasuredRegion(item.region.Id, item.region.X, areaLayout.DisplayY(item.region.Y),
            item.visual.DesiredSize.Width, item.visual.DesiredSize.Height));
        var visuals = items.ToDictionary(item => item.region.Id, item => item.visual);
        FixedPage NewPage()
        {
            var page = new FixedPage { Width = width, Height = height, Background = Brushes.White };
            var part = new PageContent();
            ((IAddChild)part).AddChild(page);
            output.Pages.Add(part);
            return page;
        }
        var current = NewPage();
        foreach (var placement in PrintLayout.Arrange(measures, width, height, margin))
        {
            if (placement.Page >= output.Pages.Count) current = NewPage();
            var visual = visuals[placement.Id];
            visual.LayoutTransform = new ScaleTransform(placement.Scale, placement.Scale);
            FixedPage.SetLeft(visual, placement.Left);
            FixedPage.SetTop(visual, placement.Top);
            current.Children.Add(visual);
        }
        return output;
    }
}
