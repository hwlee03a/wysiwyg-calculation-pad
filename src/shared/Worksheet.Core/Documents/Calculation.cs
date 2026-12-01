using Worksheet.Core.Graphing;
using System.Globalization;

namespace Worksheet.Core;

public record Answer(string Display = "", bool Failed = false, Quantity? Value = null, SurfaceMesh? Mesh = null,
    string? Warning = null, DataPlotData? Plot = null, MatrixValue? Matrix = null, Expr? Primitive = null);
public static class Calculation
{
    public static Dictionary<Guid, Answer> Run(Sheet sheet, CancellationToken token = default)
    {
        var output = new Dictionary<Guid, Answer>();
        var scope = Scope.Empty;
        foreach (var r in sheet.Ordered())
        {
            token.ThrowIfCancellationRequested();
            var n = r.Formula;
            string? defining = null;
            try
            {
                if (r.Kind == "Unsupported") throw new MathError(r.Text);
                if (r.Kind == "Surface") { output[r.Id] = new(Mesh: Sample(r, scope, token)); continue; }
                if (r.Kind == "DataPlot") { output[r.Id] = new(Plot: DataPlots.Calculate(r, scope, token)); continue; }
                if (r.Kind != "Math") continue;
                if (n.Op == ":=")
                {
                    if (n.A.Op is not ("name" or "variable" or "call")) throw new MathError("The left side must be a variable or function.");
                    defining = n.A.Text;
                    if (n.A.Op == "call")
                    {
                        var args = n.A.Args.Select(a => a.Text).ToArray();
                        if (n.A.Args.Any(a => a.Op is not ("name" or "variable")) || args.Distinct().Count() != args.Length) throw new MathError("Use distinct parameter names.");
                        var closure = scope.Set(defining, new(Error: "Recursive calls are unsupported."));
                        Evaluator.CheckFunction(n.B, args, closure, defining);
                        scope = scope.Set(defining, new(Function: new(args, n.B, closure)));
                        output[r.Id] = new();
                        continue;
                    }
                }
                else if (r.Mode != "Numeric")
                {
                    output[r.Id] = new(Symbolics.Run(n, r.Mode, r.Variable, scope, token));
                    continue;
                }
                var expression = defining == null ? n : n.B;
                if (expression.Op == "call" && expression.Text == "primitive" && !scope.Items.ContainsKey("primitive") && defining == null)
                {
                    var primitive = AdvancedEvaluation.Antiderivative(expression, scope, token);
                    output[r.Id] = new(primitive.Source().Replace("$", "").Replace("@", "") + " + C", Primitive: primitive);
                    continue;
                }
                if (!MatrixMath.TryEvaluate(expression, scope, token, out var matrix, out var scalar))
                    scalar = new Evaluator(token).Value(expression, scope);
                var previous = scope;
                if (defining != null)
                {
                    var binding = matrix != null ? new Binding(Matrix: matrix) :
                        new Binding(scalar, Substitution: Substitution.Definition(expression, scalar!.Value, r));
                    scope = scope.Set(defining, binding);
                    defining = null; // A display error must not invalidate the binding.
                }
                Answer answer;
                if (matrix == null) answer = Display(scalar!.Value, r);
                else
                {
                    var display = SolverNotation.MethodFor(n) != null && !previous.Items.ContainsKey(n.Text)
                        ? SolverNotation.FormatRoots(r, matrix) : matrix.Format(r.Unit, r.ResultFormat, r.Digits);
                    answer = new(display, Matrix: matrix);
                }
                if (matrix != null && expression.Op == "call" && expression.Text == "minimize" && !previous.Items.ContainsKey("minimize"))
                {
                    var minimum = AdvancedEvaluation.ObjectiveAt(expression, matrix, previous, token);
                    answer = answer with { Display = answer.Display + "\nMinimum value = " + UnitDisplay.Format(minimum, "", null, r.ResultFormat, r.Digits) };
                }
                if (!answer.Failed && r.ResultFormat == "General" && r.Digits == 6 && r.Unit.Length == 0 &&
                    expression.Op == "call" && expression.Text == "exactint" &&
                    WorksheetCalculus.ExactFraction(expression, previous, token) is { } fraction)
                    answer = answer with { Display = fraction };
                if (r.ShowSubstitution && !answer.Failed && Substitution.Step(expression, previous) is { } step)
                    answer = answer with { Display = step + " = " + answer.Display };
                output[r.Id] = answer;
            }
            catch (Exception ex) when (ex is MathError or OverflowException or ArgumentException or FormatException)
            {
                if (defining != null) scope = scope.Set(defining, new(Error: ex.Message));
                if (r.Kind == "Unsupported" && n.Op == ":=") scope = scope.Set(n.A.Text, new(Error: r.Text));
                output[r.Id] = new(ex.Message, true);
            }
        }
        return output;
    }
    public static Answer Display(Quantity value, Region region)
    {
        var answer = Display(value, region.Unit, region.ImportDisplay, region.ResultFormat, region.Digits);
        if (!answer.Failed || region.ImportDisplay?.UnitExpression == null) return answer;
        return Display(value, "", region.ImportDisplay, region.ResultFormat, region.Digits) with { Warning = answer.Display };
    }
    public static Answer Display(Quantity value, string unit, SMathDisplay? style = null, string format = "General", int digits = 6)
    {
        try { return new(UnitDisplay.Format(value, unit, style, format, digits), Value: value); }
        catch (Exception e) when (e is MathError or OverflowException) { return new(e.Message, true, value); }
    }
    private static SurfaceMesh Sample(Region r, Scope scope, CancellationToken token)
    {
        var s = r.Surface;
        var xu = UnitDisplay.Resolve(s.XUnit); var yu = UnitDisplay.Resolve(s.YUnit); var zu = UnitDisplay.Resolve(s.ZUnit);
        Quantity Axis(double value, Unit unit) => new(value * unit.Scale + unit.Offset, unit.Dim, unit.Absolute, unit.InformationPower);
        double Bound(string input, Unit u)
        {
            var q = new Evaluator(token).Value(FormulaParser.Parse(input), scope);
            if (q.Dim == default && q.InformationPower == 0) return q.Value;
            if (q.Dim != u.Dim || q.Absolute != u.Absolute || q.InformationPower != u.InformationPower) throw new MathError("Axis bound has incompatible units.");
            return (q.Value - u.Offset) / u.Scale;
        }
        string? failure = null;
        double Height(double x, double y)
        {
            var local = scope.Set("x", new(Axis(x, xu))).Set("y", new(Axis(y, yu)));
            try
            {
                var q = new Evaluator(token).Value(r.Formula, local);
                if (q.Dim != zu.Dim || q.Absolute != zu.Absolute || q.InformationPower != zu.InformationPower) throw new MathError("Choose a Z axis unit matching the surface value.");
                return (q.Value - zu.Offset) / zu.Scale;
            }
            catch (MathError e) { failure = e.Message; return double.NaN; }
        }
        var mesh = SurfaceMeshBuilder.Build(Height, Bound(s.XMin, xu), Bound(s.XMax, xu), Bound(s.YMin, yu), Bound(s.YMax, yu), s.Samples, s.Samples, token);
        if (mesh.Vertices.Count == 0) throw new MathError(failure ?? "No drawable surface.");
        return mesh;
    }
}
