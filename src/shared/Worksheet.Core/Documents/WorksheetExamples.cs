namespace Worksheet.Core;

public sealed record WorksheetExample(string Title, string FileName);

public static class WorksheetExamples
{
    public static IReadOnlyList<WorksheetExample> All { get; } = Array.AsReadOnly<WorksheetExample>(
    [
        new("Pressure under load", "Pressure.sm"),
        new("Unit conversions", "UnitConversions.wmws"),
        new("Equation solving", "EquationSolving.wmws"),
        new("Integration and differentiation", "Calculus.wmws"),
        new("Piecewise functions", "PiecewiseFunctions.wmws"),
        new("Matrices and data plots", "MatrixDataPlots.wmws"),
        new("Oscillator dynamics", "Oscillator.wmws")
    ]);

    public static Sheet Open(WorksheetExample example)
    {
        using var data = typeof(WorksheetExamples).Assembly.GetManifestResourceStream("Examples." + example.FileName)
            ?? throw new FileNotFoundException($"The example '{example.Title}' is unavailable.");
        var template = SheetFile.Read(data, Path.GetExtension(example.FileName));
        // A new copy has independent document, editor and area identities, including when reopened immediately.
        var ids = template.Regions.ToDictionary(r => r.Id, _ => Guid.NewGuid());
        return template with
        {
            DocumentId = Guid.NewGuid(),
            Regions = template.Regions.Select(r => r with
            {
                Id = ids[r.Id], AreaId = r.AreaId is { } parent ? ids[parent] : null
            }).ToArray()
        };
    }
}
