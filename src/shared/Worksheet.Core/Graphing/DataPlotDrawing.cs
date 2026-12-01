using System.Globalization;

namespace Worksheet.Core;

public readonly record struct PlotPoint(double X, double Y);
public sealed record PlotLine(PlotPoint A, PlotPoint B, string Color, double Width);
public sealed record PlotDot(PlotPoint Point, string Color);
public sealed record PlotText(PlotPoint Point, string Label);
public sealed class DataPlotDrawing
{
    public const int Width = 390, Height = 250;
    public List<PlotLine> Lines { get; } = [];
    public List<PlotDot> Dots { get; } = [];
    public List<PlotText> Labels { get; } = [];
    private const string Ink = "#286b83", Axis = "#5e6b71";

    public static DataPlotDrawing Build(DataPlotData d, DataPlotSettings settings, CameraState camera)
    {
        var scene = new DataPlotDrawing();
        var (xmin, xmax) = (d.X.Min(), d.X.Max()); var (ymin, ymax) = (d.Y.Min(), d.Y.Max());
        var (zmin, zmax) = d.Z == null ? (0d, 0d) : (d.Z.Min(), d.Z.Max());
        var (cmin, cmax) = d.Color == null ? (0d, 0d) : (d.Color.Min(), d.Color.Max());
        double bottom = d.Color == null ? 202 : 178;
        double yaw = camera.Yaw * Math.PI / 180, pitch = camera.Pitch * Math.PI / 180;
        double cy = Math.Cos(yaw), sy = Math.Sin(yaw), cp = Math.Cos(pitch), sp = Math.Sin(pitch);
        PlotPoint Project(double x, double y, double z)
        {
            if (d.Z == null) return new(32 + x * 338, bottom - y * (bottom - 22));
            double a = 2 * x - 1, b = 2 * y - 1, h = (2 * z - 1) * .7, scale = (bottom - 10) / 3.6;
            return new(Width * .5 + (-sy * a + cy * b) * scale, bottom * .52 - (-sp * cy * a - sp * sy * b + cp * h) * scale);
        }
        void AxisLine(double x, double y, double z, string label)
        {
            var end = Project(x, y, z);
            scene.Lines.Add(new(Project(0, 0, 0), end, Axis, 1));
            scene.Labels.Add(new(new(end.X + 3, end.Y - 3), label));
        }
        AxisLine(1, 0, 0, "X"); AxisLine(0, 1, 0, "Y"); if (d.Z != null) AxisLine(0, 0, 1, "Z");
        var palette = Enumerable.Range(0, 32).Select(i => ColorAt(settings.Palette, i / 31d)).ToArray();
        PlotPoint previous = default;
        for (int i = 0; i < d.X.Length; i++)
        {
            var point = Project(Fraction(d.X[i], xmin, xmax), Fraction(d.Y[i], ymin, ymax), d.Z == null ? 0 : Fraction(d.Z[i], zmin, zmax));
            string color = d.Color == null ? Ink : palette[(int)Math.Round(Fraction(d.Color[i], cmin, cmax) * 31)];
            if (i > 0 && settings.Style != "Points") scene.Lines.Add(new(previous, point, color, 1.5));
            if (settings.Style != "Line" || d.X.Length == 1) scene.Dots.Add(new(point, color));
            previous = point;
        }
        static string Range(string axis, double min, double max, string unit) =>
            FormattableString.Invariant($"{axis} {min:G4} … {max:G4} {unit}").TrimEnd();
        var ranges = new List<string> { Range("X", xmin, xmax, d.Units[0]), Range("Y", ymin, ymax, d.Units[1]) };
        if (d.Z != null) ranges.Add(Range("Z", zmin, zmax, d.Units[2]));
        for (int i = 0; i < ranges.Count; i++) scene.Labels.Add(new(new(12 + i * 126, bottom + 20), ranges[i]));
        if (d.Color != null)
        {
            for (int i = 0; i < 32; i++) scene.Lines.Add(new(new(12 + i * 3, 225), new(15 + i * 3, 225), palette[i], 8));
            scene.Labels.Add(new(new(115, 228), Range($"Color ({settings.Palette})", cmin, cmax, d.Units[3])));
        }
        return scene;
    }

    private static double Fraction(double value, double min, double max)
    {
        if (min == max) return .5;
        var span = max - min;
        return Math.Clamp(double.IsFinite(span) ? (value - min) / span : (value / 2 - min / 2) / (max / 2 - min / 2), 0, 1);
    }

    private static string ColorAt(string palette, double f)
    {
        int[] stops = palette switch
        {
            "Heat" => [0x33134e, 0xa92a57, 0xf58039, 0xffec82],
            "CoolWarm" => [0x365ac0, 0xaac3ef, 0xefbbab, 0xb8213c],
            _ => [0x440154, 0x31688e, 0x35b779, 0xfde725]
        };
        double position = f * (stops.Length - 1);
        int k = Math.Min((int)position, stops.Length - 2);
        int Channel(int shift)
        {
            int first = stops[k] >> shift & 255, last = stops[k + 1] >> shift & 255;
            return (int)Math.Round(first + (last - first) * (position - k));
        }
        return $"#{Channel(16):X2}{Channel(8):X2}{Channel(0):X2}";
    }
}
