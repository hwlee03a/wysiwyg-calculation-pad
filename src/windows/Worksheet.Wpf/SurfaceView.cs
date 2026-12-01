using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Worksheet.Core;
using Worksheet.Core.Graphing;

namespace Worksheet.Wpf;

internal sealed class SurfaceView : Grid
{
    private readonly Viewport3D viewport = new();
    private readonly OrthographicCamera camera = new();
    private CameraState state;
    private readonly Action<CameraState>? changed;
    private Point? last;
    public SurfaceView(Region region, SurfaceMesh surface, Action<CameraState>? changed = null)
    {
        this.changed = changed; state = region.Camera;
        Background = Brushes.WhiteSmoke; Width = region.Width > 80 ? region.Width : 390; Height = region.Height > 80 ? region.Height : 255;
        var vertices = surface.Vertices;
        double xmin = vertices.Min(p => p.X), xmax = vertices.Max(p => p.X), ymin = vertices.Min(p => p.Y), ymax = vertices.Max(p => p.Y),
            zmin = vertices.Min(p => p.Z), zmax = vertices.Max(p => p.Z);
        static double Scale(double v, double min, double max) => max == min ? 0 : 2 * ((v - min) / (max - min)) - 1;
        var geometry = new MeshGeometry3D();
        foreach (var v in vertices) geometry.Positions.Add(new Point3D(Scale(v.X, xmin, xmax), Scale(v.Y, ymin, ymax), Scale(v.Z, zmin, zmax) * .72));
        geometry.TriangleIndices = new Int32Collection(surface.TriangleIndices);
        geometry.Freeze();
        var material = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(42, 138, 159)));
        var group = new Model3DGroup();
        group.Children.Add(new AmbientLight(Color.FromRgb(100, 100, 100)));
        group.Children.Add(new DirectionalLight(Colors.White, new(-1, 1, -2)));
        group.Children.Add(new GeometryModel3D(geometry, material) { BackMaterial = material });
        // Thin square-section rods identify the three axes at the lower corner.
        void Axis(Vector3D direction, Vector3D side, Color color)
        {
            var origin = new Point3D(-1, -1, -.72);
            var normal = Vector3D.CrossProduct(direction, side); normal.Normalize(); normal *= .008;
            var rod = new MeshGeometry3D();
            foreach (var p in new[] { origin, origin + direction })
                foreach (var offset in new[] { side + normal, side - normal, -side - normal, -side + normal }) rod.Positions.Add(p + offset);
            for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; foreach (var index in new[] { i, j, j + 4, i, j + 4, i + 4 }) rod.TriangleIndices.Add(index); }
            var brush = new DiffuseMaterial(new SolidColorBrush(color));
            group.Children.Add(new GeometryModel3D(rod, brush) { BackMaterial = brush });
        }
        Axis(new(2, 0, 0), new(0, .008, 0), Colors.Firebrick);
        Axis(new(0, 2, 0), new(.008, 0, 0), Colors.DarkGreen);
        Axis(new(0, 0, 1.44), new(.008, 0, 0), Colors.Navy);
        viewport.Children.Add(new ModelVisual3D { Content = group });
        viewport.Camera = camera; Children.Add(viewport); SetCamera();
        var s = region.Surface;
        string Range(string id,double min,double max,string source,string display)
        {
            min=UnitDisplay.AxisValue(min,source,display);
            max=UnitDisplay.AxisValue(max,source,display);
            string label=display.Length==0?source:display;
            return FormattableString.Invariant($"{id}  {min:G4} … {max:G4} {label}");
        }
        var axes = new TextBlock
        {
            Text = string.Join("    ", Range("X", xmin, xmax, s.XUnit,s.XDisplay), Range("Y", ymin, ymax, s.YUnit,s.YDisplay), Range("Z", zmin, zmax, s.ZUnit,s.ZDisplay)),
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Padding = new Thickness(5),
            Background = Brushes.White,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false
        };
        Children.Add(axes);
        if (changed == null) return;
        ToolTip = "Drag to rotate · Shift-drag to pan · Scroll to zoom · Double-click to fit";
        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) { state = new(); SetCamera(); changed(state); }
            else { last = e.GetPosition(this); CaptureMouse(); }
            e.Handled = true;
        };
        MouseMove += (_, e) =>
        {
            if (last is not { } p || !IsMouseCaptured) return;
            var next = e.GetPosition(this); var delta = next - p; last = next;
            state = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)
                ? state with { PanX = state.PanX - delta.X * state.Width / ActualWidth, PanY = state.PanY + delta.Y * state.Width / ActualWidth }
                : state with { Yaw = state.Yaw + delta.X * .6, Pitch = Math.Clamp(state.Pitch + delta.Y * .5, -85, 85) };
            SetCamera();
        };
        MouseLeftButtonUp += (_, e) => { if (last != null) { last = null; ReleaseMouseCapture(); changed(state); e.Handled = true; } };
        MouseWheel += (_, e) => { state = state with { Width = Math.Clamp(state.Width * Math.Pow(.88, e.Delta / 120d), .3, 40) }; SetCamera(); changed(state); e.Handled = true; };
    }
    private void SetCamera()
    {
        double yaw = state.Yaw * Math.PI / 180, pitch = state.Pitch * Math.PI / 180;
        var eye = new Vector3D(Math.Cos(pitch) * Math.Cos(yaw), Math.Cos(pitch) * Math.Sin(yaw), Math.Sin(pitch));
        var right = new Vector3D(-Math.Sin(yaw), Math.Cos(yaw), 0);
        var up = Vector3D.CrossProduct(eye, right);
        var center = new Point3D() + state.PanX * right + state.PanY * up;
        camera.Position = center + 6 * eye; camera.LookDirection = -6 * eye; camera.UpDirection = up; camera.Width = state.Width;
    }
}
