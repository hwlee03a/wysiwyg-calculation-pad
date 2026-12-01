using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Worksheet.Core;

namespace Worksheet.Wpf;

internal sealed class DataPlotView : Image
{
    private readonly DataPlotData data;
    private readonly DataPlotSettings settings;
    private CameraState camera;
    private readonly Dictionary<string, SolidColorBrush> colors = [];
    private readonly Dictionary<(string, double), Pen> pens = [];
    public DataPlotView(Region region, DataPlotData data, Action<CameraState>? changed)
    {
        this.data = data;
        settings = region.Plot;
        camera = region.Camera;
        Width = region.Width > 80 ? region.Width : DataPlotDrawing.Width;
        Height = region.Height > 80 ? region.Height : DataPlotDrawing.Height;
        Stretch = Stretch.Uniform;
        RenderPlot();
        if (data.Z == null || changed == null) return;
        Cursor = Cursors.Hand;
        ToolTip = "Drag to rotate · Double-click to reset";
        Point? start = null;
        var initial = camera;
        MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (e.ClickCount == 2) { camera = new CameraState(); RenderPlot(); changed(camera); return; }
            start = e.GetPosition(this); initial = camera; CaptureMouse();
        };
        MouseMove += (_, e) =>
        {
            if (start is not { } p || !IsMouseCaptured) return;
            var delta = e.GetPosition(this) - p;
            camera = initial with { Yaw = initial.Yaw + delta.X * .6, Pitch = Math.Clamp(initial.Pitch + delta.Y * .5, -85, 85) };
            RenderPlot();
        };
        MouseLeftButtonUp += (_, e) =>
        {
            if (start == null) return;
            start = null; ReleaseMouseCapture(); e.Handled = true;
            if (camera != initial) changed(camera);
        };
        LostMouseCapture += (_, _) =>
        {
            if (start == null) return;
            start = null; camera = initial; RenderPlot();
        };
    }

    private SolidColorBrush Brush(string color)
    {
        if (colors.TryGetValue(color, out var existing)) return existing;
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze(); colors.Add(color, brush);
        return brush;
    }
    private void RenderPlot()
    {
        var scene = DataPlotDrawing.Build(data, settings, camera);
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            var bounds = new Rect(0, 0, DataPlotDrawing.Width, DataPlotDrawing.Height);
            drawing.ClipGeometry = new RectangleGeometry(bounds);
            dc.DrawRectangle(Brush("#fafcfc"), null, bounds);
            foreach (var line in scene.Lines)
            {
                var key = (line.Color, line.Width);
                if (!pens.TryGetValue(key, out var pen)) { pen = new(Brush(line.Color), line.Width); pen.Freeze(); pens.Add(key, pen); }
                dc.DrawLine(pen, new Point(line.A.X, line.A.Y), new Point(line.B.X, line.B.Y));
            }
            foreach (var dot in scene.Dots) dc.DrawEllipse(Brush(dot.Color), null, new(dot.Point.X, dot.Point.Y), 2, 2);
            foreach (var text in scene.Labels)
            {
                var formatted = new FormattedText(text.Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 10, Brush("#23353d"), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(formatted, new(text.Point.X, text.Point.Y - formatted.Baseline));
            }
        }
        var image = new DrawingImage(drawing); image.Freeze(); Source = image;
    }
}
