using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Worksheet.Core;

namespace Worksheet.Wpf;

internal static class RegionContent
{
    private static readonly Brush WarningBackground = new SolidColorBrush(Color.FromRgb(248, 242, 236));
    private static readonly Brush WarningInk = new SolidColorBrush(Color.FromRgb(105, 74, 54));

    internal static TextBlock Text(string value, bool error = false) => new()
    {
        Text = value,
        TextWrapping = TextWrapping.Wrap,
        MaxWidth = 680,
        FontSize = 15,
        Padding = new Thickness(3),
        Foreground = error ? Brushes.Firebrick : Brushes.Black,
        VerticalAlignment = VerticalAlignment.Center
    };
    public static FrameworkElement Build(Region r, Answer? answer, Action<int[], bool>? select = null, int[]? path = null, Action<CameraState>? camera = null,Action? editUnit=null,
        Sheet? sheet = null, Action<int[], bool>? pickScript = null)
    {
        if (r.Kind == "Note") return Text(r.Text);
        if (r.Kind == "Picture")
        {
            try
            {
                using var bytes = new MemoryStream(Convert.FromBase64String(r.Text));
                var bmp = new BitmapImage(); bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = bytes; bmp.EndInit(); bmp.Freeze();
                return new Image { Source = bmp, Width = r.Width > 0 ? r.Width : bmp.Width, Height = r.Height > 0 ? r.Height : bmp.Height };
            }
            catch (Exception ex) when (ex is FormatException or IOException or NotSupportedException or ArgumentException)
            { return Text("Unable to display the imported picture.", true); }
        }
        var display = CellDisplay.For(r, answer);
        double warningWidth = display.HasWarning ? CellDisplay.WarningTextWidth(r, sheet) : 0;
        if (r.Kind == "Unsupported")
        {
            var unsupported = new StackPanel();
            AddDescription(unsupported, r.UnsupportedDescription, warningWidth);
            return WithDiagnostics(unsupported, display, warningWidth);
        }
        if (r.Kind == "Surface" && answer?.Mesh is { } mesh) return new SurfaceView(r, mesh, camera);
        var formula = MathView.Render(r.Formula, select, path,
            sheet == null ? null : ExpressionEdit.VisibleVariables(sheet, r).ToHashSet(StringComparer.Ordinal), pickScript);
        var row = MathView.Row(formula);
        if (display.Result.Length > 0)
        {
            row.Children.Add(MathView.Label(r.Mode == "Numeric" ? "  =  " : "  →  "));
            var value = Text(display.Result);
            value.FontFamily = new FontFamily("Cambria Math"); value.FontSize = 19;
            if(editUnit!=null && r.Mode=="Numeric")
            {
                value.ToolTip="Double-click to change the result unit";
                value.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount>=2){e.Handled=true;editUnit();}};
            }
            row.Children.Add(value);
        }
        bool bit = r.Formula.HasBitOperation;
        if (!bit && !display.HasWarning && r.Text.Length == 0) return row;

        var panel = new StackPanel();
        FrameworkElement content = panel;
        if (bit)
        {
            panel.Children.Add(new TextBlock { Text = "BIT_OPERATION", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.SaddleBrown });
            content = new Border
            {
                BorderBrush = Brushes.DarkGoldenrod, BorderThickness = new Thickness(1),
                Background = Brushes.LightYellow, Padding = new Thickness(4, 2, 4, 2), Child = panel
            };
        }
        panel.Children.Add(row);
        if (!display.HasWarning)
        {
            AddDescription(panel, r.Text, 680);
            return content;
        }
        var cell = bit ? new StackPanel { Children = { content } } : panel;
        AddDescription(cell, r.Text, warningWidth);
        return WithDiagnostics(cell, display, warningWidth);
    }

    private static void AddDescription(StackPanel panel, string text, double maxWidth)
    {
        if (text.Length == 0) return;
        var description = Text(text);
        description.MaxWidth = maxWidth;
        description.HorizontalAlignment = HorizontalAlignment.Left;
        panel.Children.Add(description);
    }

    private static Border WithDiagnostics(StackPanel panel, CellDisplay display, double maxWidth)
    {
        foreach (var message in new[] { display.Error, display.UnitWarning })
        {
            if (string.IsNullOrEmpty(message)) continue;
            var notice = Text(message);
            notice.FontSize = 12;
            notice.Foreground = WarningInk;
            notice.HorizontalAlignment = HorizontalAlignment.Left;
            notice.MaxWidth = Math.Min(256, maxWidth);
            panel.Children.Add(notice);
        }
        return new Border { Background = WarningBackground, Padding = new Thickness(3), Child = panel };
    }
}
