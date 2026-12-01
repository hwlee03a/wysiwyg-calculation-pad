using System;
using System.Collections.Generic;
using System.Threading;

namespace Worksheet.Core.Graphing;

public readonly record struct SurfacePoint(double X, double Y, double Z);

public sealed class SurfaceMesh
{
    internal SurfaceMesh(List<SurfacePoint> vertices, List<int> triangleIndices)
    {
        Vertices = vertices.AsReadOnly();
        TriangleIndices = triangleIndices.AsReadOnly();
    }

    public IReadOnlyList<SurfacePoint> Vertices { get; }

    public IReadOnlyList<int> TriangleIndices { get; }
}

public static class SurfaceMeshBuilder
{
    private const int MaxSampleCount = 262_144;

    /// <summary>
    /// Samples a surface on an evenly spaced grid with up to 262,144 points.
    /// Return a nonfinite value for an undefined sample.
    /// </summary>
    public static SurfaceMesh Build(
        Func<double, double, double> evaluator,
        double xMin,
        double xMax,
        double yMin,
        double yMax,
        int nx,
        int ny,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        ValidateRange(xMin, xMax, nameof(xMin), nameof(xMax));
        ValidateRange(yMin, yMax, nameof(yMin), nameof(yMax));
        ArgumentOutOfRangeException.ThrowIfLessThan(nx, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(ny, 2);
        if ((long)nx * ny > MaxSampleCount)
        {
            throw new ArgumentException("The grid cannot exceed 262,144 samples.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        double[] xs = CreateCoordinates(xMin, xMax, nx, cancellationToken);
        double[] ys = CreateCoordinates(yMin, yMax, ny, cancellationToken);
        double[] zs = new double[nx * ny];
        for (int row = 0; row < ny; row++)
        {
            for (int column = 0; column < nx; column++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                zs[row * nx + column] = evaluator(xs[column], ys[row]);
            }
        }

        // These flags mark samples used by a face until they are replaced with vertex indices.
        const int Referenced = -1;
        int[] vertexIndices = new int[zs.Length];
        List<int> triangleIndices = [];
        for (int row = 0; row < ny - 1; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ys[row] == ys[row + 1])
            {
                continue;
            }

            for (int column = 0; column < nx - 1; column++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (xs[column] == xs[column + 1])
                {
                    continue;
                }

                int lowerLeft = row * nx + column;
                int lowerRight = lowerLeft + 1;
                int upperLeft = lowerLeft + nx;
                int upperRight = upperLeft + 1;

                // Both faces share the lower-left to upper-right diagonal and face positive Z.
                AddTriangle(lowerLeft, lowerRight, upperRight);
                AddTriangle(lowerLeft, upperRight, upperLeft);
            }
        }

        List<SurfacePoint> vertices = [];
        for (int index = 0; index < zs.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (vertexIndices[index] == Referenced)
            {
                vertexIndices[index] = vertices.Count;
                vertices.Add(new SurfacePoint(xs[index % nx], ys[index / nx], zs[index]));
            }
        }

        for (int index = 0; index < triangleIndices.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            triangleIndices[index] = vertexIndices[triangleIndices[index]];
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SurfaceMesh(vertices, triangleIndices);

        void AddTriangle(int first, int second, int third)
        {
            if (double.IsFinite(zs[first]) && double.IsFinite(zs[second]) && double.IsFinite(zs[third]))
            {
                triangleIndices.Add(first);
                triangleIndices.Add(second);
                triangleIndices.Add(third);
                vertexIndices[first] = Referenced;
                vertexIndices[second] = Referenced;
                vertexIndices[third] = Referenced;
            }
        }
    }

    private static void ValidateRange(double minimum, double maximum, string minimumName, string maximumName)
    {
        if (!double.IsFinite(minimum))
        {
            throw new ArgumentOutOfRangeException(minimumName, minimum, "The minimum must be finite.");
        }

        if (!double.IsFinite(maximum) || maximum <= minimum)
        {
            throw new ArgumentOutOfRangeException(maximumName, maximum, "The maximum must be finite and greater than the minimum.");
        }
    }

    private static double[] CreateCoordinates(double minimum, double maximum, int count, CancellationToken cancellationToken)
    {
        double[] coordinates = new double[count];
        coordinates[0] = minimum;
        coordinates[^1] = maximum;

        double span = maximum - minimum;
        for (int index = 1; index < count - 1; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            double fraction = (double)index / (count - 1);

            // Weighted endpoints avoid overflow when the full span exceeds the finite range.
            double coordinate = double.IsFinite(span)
                ? Math.FusedMultiplyAdd(span, fraction, minimum)
                : (1 - fraction) * minimum + fraction * maximum;
            coordinates[index] = Math.Clamp(coordinate, minimum, maximum);
        }

        return coordinates;
    }
}
