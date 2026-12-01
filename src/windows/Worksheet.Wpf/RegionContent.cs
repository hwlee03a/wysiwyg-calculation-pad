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
        Sheet? sheet = null, Action<int[], bool>? pickScript = null, Action? toggleArea = null)
    {
        if (r.Kind == "Area")
        {
            string action = r.Collapsed ? "Expand area" : "Collapse area";
            var label = new TextBlock { Text = (r.Collapsed ? "▸ " : "▾ ") + r.Text, FontSize = 12, FontWeight = FontWeights.SemiBold };
            if (toggleArea == null) return label;
            var toggle = new Button { Content = label, Height = AreaLayout.HeaderHeight - 2, Padding = new Thickness(4,0,4,0),
                BorderThickness = new Thickness(0), Background = Brushes.Transparent, ToolTip = action };
            System.Windows.Automation.AutomationProperties.SetName(toggle, action);
            toggle.Click += (_, e) => { e.Handled = true; toggleArea(); };
            return toggle;
        }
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
        if (r.Kind == "DataPlot")
            return answer?.Plot is { } plot ? new DataPlotView(r, plot, camera) : Text(answer?.Display ?? "Calculating plot…", answer?.Failed == true);
        if (r.Kind == "Surface" && answer?.Mesh is { } mesh) return new SurfaceView(r, mesh, camera);
        var solver = SolverNotation.For(r, sheet);
        var formula = MathView.Render(r.Formula, select, path,
            sheet == null ? null : ExpressionEdit.VisibleVariables(sheet, r).ToHashSet(StringComparer.Ordinal), pickScript, solver);
        FrameworkElement? result = null;
        if (display.Result.Length > 0)
        {
            var value = Text(display.Result);
            if (solver != null) value.MaxWidth = 384;
            value.FontFamily = new FontFamily("Cambria Math"); value.FontSize = 19;
            if(editUnit!=null && r.Mode=="Numeric")
            {
                value.ToolTip="Double-click to change the result unit";
                value.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount>=2){e.Handled=true;editUnit();}};
            }
            result = answer?.Primitive is { } primitive
                ? MathView.Row(MathView.Render(primitive), MathView.Label(" + C")) : value;
        }
        FrameworkElement row = solver != null ? MathView.SolverLine(formula, result)
            : result == null ? formula : MathView.Row(formula, MathView.Label(r.Mode == "Numeric" ? "  =  " : "  →  "), result);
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
        var hint = answer?.Failed == true ? AdvancedToolsForm.SolverHint(r.Formula, display.Error) : null;
        return WithDiagnostics(cell, display, warningWidth, hint);
    }

    private static void AddDescription(StackPanel panel, string text, double maxWidth)
    {
        if (text.Length == 0) return;
        var description = Text(text);
        description.MaxWidth = maxWidth;
        description.HorizontalAlignment = HorizontalAlignment.Left;
        panel.Children.Add(description);
    }

    private static Border WithDiagnostics(StackPanel panel, CellDisplay display, double maxWidth, string? hint = null)
    {
        var notice = Text(display.WarningText);
        notice.FontSize = 12;
        notice.Foreground = WarningInk;
        notice.HorizontalAlignment = hint == null ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        notice.MaxWidth = maxWidth;
        notice.TextWrapping = TextWrapping.NoWrap;
        notice.TextTrimming = TextTrimming.CharacterEllipsis;
        notice.ToolTip = hint == null ? display.WarningText : display.WarningText + "\n" + hint;
        panel.Children.Add(notice);
        return new Border { Background = WarningBackground, Padding = new Thickness(3), Child = panel };
    }
}
