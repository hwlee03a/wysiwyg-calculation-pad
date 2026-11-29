using Worksheet.Core.Graphing;
using static Program;

internal static class SurfaceChecks
{
    internal static void Pressure()
    {
        int calls = 0;
        var mesh = SurfaceMeshBuilder.Build((x, y) =>
        {
            calls++;
            return 2 * (1 - x * x - y * y);
        }, -1, 1, -1, 1, 65, 65);
        Require(calls == 4225 && mesh.Vertices.Count == 4225);
        Require(mesh.TriangleIndices.Count == 8192 * 3);
        Require(mesh.Vertices.Contains(new SurfacePoint(0, 0, 2)));
        Require(mesh.Vertices.Contains(new SurfacePoint(1, 0, 0)));
        Require(mesh.Vertices.Select(p => (p.X, p.Y)).Distinct().Count() == 4225);
        for (int i = 0; i < mesh.TriangleIndices.Count; i += 3)
        {
            var a = mesh.Vertices[mesh.TriangleIndices[i]];
            var b = mesh.Vertices[mesh.TriangleIndices[i + 1]];
            var c = mesh.Vertices[mesh.TriangleIndices[i + 2]];
            Require((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X) > 0);
        }
    }

    internal static void Holes()
    {
        foreach (double undefined in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            var cut = SurfaceMeshBuilder.Build((x, y) => x == 1 && y == 0 ? undefined : x + y, 0, 1, 0, 1, 2, 2);
            Require(cut.TriangleIndices.Count == 3 && cut.Vertices.Count == 3);
            Require(cut.Vertices.All(p => double.IsFinite(p.Z) && (p.X != 1 || p.Y != 0)));
            Require(cut.TriangleIndices.Order().SequenceEqual(new[] { 0, 1, 2 }));
        }
        var empty = SurfaceMeshBuilder.Build((x, y) => x == y ? 1 : double.NaN, 0, 1, 0, 1, 2, 2);
        Require(empty.TriangleIndices.Count == 0 && empty.Vertices.Count == 0);
    }

    internal static void InvalidInputs()
    {
        int calls = 0;
        double Sample(double x, double y) { calls++; return x + y; }
        Throws<ArgumentException>(() => SurfaceMeshBuilder.Build(Sample, 1, 1, 0, 1, 2, 2));
        Throws<ArgumentException>(() => SurfaceMeshBuilder.Build(Sample, 0, 1, 0, double.NaN, 2, 2));
        Throws<ArgumentException>(() => SurfaceMeshBuilder.Build(Sample, 0, 1, 0, 1, 2, 1));
        Throws<ArgumentException>(() => SurfaceMeshBuilder.Build(Sample, 0, 1, 0, 1, int.MaxValue, int.MaxValue));
        Require(calls == 0);
        var wide = SurfaceMeshBuilder.Build((x, y) => y, -double.MaxValue, double.MaxValue, 0, 1, 3, 2);
        Require(wide.Vertices.Select(p => p.X).Distinct().Order().SequenceEqual(new[] { -double.MaxValue, 0, double.MaxValue }));
    }

    internal static void Interruption()
    {
        using var source = new CancellationTokenSource();
        int calls = 0;
        Throws<OperationCanceledException>(() => SurfaceMeshBuilder.Build((x, y) =>
        {
            if (++calls == 3) source.Cancel();
            return x + y;
        }, 0, 1, 0, 1, 129, 129, source.Token));
        Require(calls < 129 * 129);
        Throws<OperationCanceledException>(() => SurfaceMeshBuilder.Build((x, y) => throw new InvalidOperationException(), 0, 1, 0, 1, 2, 2, source.Token));
        Throws<ArithmeticException>(() => SurfaceMeshBuilder.Build((x, y) => throw new ArithmeticException(), 0, 1, 0, 1, 2, 2));
    }
}
