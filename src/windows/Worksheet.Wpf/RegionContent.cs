using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Worksheet.Core;

namespace Worksheet.Wpf;

internal static class RegionContent
{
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
    public static FrameworkElement Build(Region r, Answer? answer, Action<int[], bool>? select = null, int[]? path = null, Action<CameraState>? camera = null,Action? editUnit=null)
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
        if (r.Kind == "Unsupported") return Text(r.Text, true);
        if (r.Kind == "Surface" && answer?.Mesh is { } mesh) return new SurfaceView(r, mesh, camera);
        var formula = MathView.Render(r.Formula, select, path);
        var row = MathView.Row(formula);
        if (answer != null && answer.Display.Length != 0)
        {
            row.Children.Add(MathView.Label(r.Mode == "Numeric" ? "  =  " : "  →  "));
            var value = Text(answer.Display, answer.Failed);
            if (!answer.Failed) { value.FontFamily = new FontFamily("Cambria Math"); value.FontSize = 19; }
            if(editUnit!=null && r.Mode=="Numeric")
            {
                value.ToolTip="Double-click to change the result unit";
                value.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount>=2){e.Handled=true;editUnit();}};
            }
            row.Children.Add(value);
        }
        if (r.Text.Length == 0) return row;
        var panel = new StackPanel(); panel.Children.Add(row); panel.Children.Add(Text(r.Text)); return panel;
    }
}
