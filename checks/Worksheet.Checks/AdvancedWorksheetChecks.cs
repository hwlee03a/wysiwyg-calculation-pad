using Worksheet.Core;
using static Program;

internal static class AdvancedWorksheetChecks
{
    public static void Run()
    {
        Require(ExpressionEdit.Insert("?", 0, 1, "α").Source == "α");
        var sheet = Sheet.Blank();
        Region Add(string source, bool substitution = false, string format = "General", int digits = 6)
        {
            var row = new Region { Y = sheet.Regions.Length * 50, ShowSubstitution = substitution, ResultFormat = format, Digits = digits };
            row = row with { Formula = ExpressionEdit.Bind(sheet, row, [], FormulaParser.ParseInteractive(source)) };
            sheet = sheet with { Regions = [.. sheet.Regions, row] };
            return row;
        }

        Add("force := 2 kN");
        Add("area := 20 cm²");
        var pressure = Add("force/area", true);
        var outside = Add("piecewise(0 < -3 <= 5, 10, 20)");
        var inside = Add("1 < 3 <= 4 < 5");
        var guard = Add("0 < -1 && sqrt(-1) > 0");
        var lazy = Add("piecewise(1 < 2, 7, 1/0)");
        Add("clip(x) := piecewise(x < 0, -x, x < 5, x, 5)");
        var clip = Add("clip(-3)+clip(4)+clip(7)");
        var mismatch = Add("1 m <= 1 s");
        var eq = Add("solve(t**4 - 5*t**2 + 4 = 0, t)");
        Add("coef := 9");
        Add("balance(z) := z*z - coef");
        Add("coef := 16");
        var namedRoots = Add("solve(balance(t),t)");
        var shownSteps = Add("solve(t*t=coef,t)", substitution:true, format:"Fixed", digits:2);
        var guess = Add("newton(exp(x)+1,x,0)");
        var fallback = Add("bracket(cos(x)-x,x,0,1)");
        var sys = Add("system(vec(x+y==3,x-y==1),vec(x,y),vec(0,0))");
        var opt = Add("minimize(x*x+y*y,vec(x,y),vec(0,0),vec(),vec(),vec(x+y >= 2),vec())");
        var interval = Add("minimize(x*x,vec(x),vec(1),vec(),vec(),vec((2 <= x <= 3)),vec())");
        Add("trajectory := ode(vec(v,-x),t,vec(x,v),vec(1,0),0,π,12)");
        var ode = Add("at(trajectory,13,2)");
        Add("displacement(duration) := integral(3*t,t,0,duration)");
        var i = Add("displacement(2)");
        var fraction = Add("exactint(x*x,x,0,1)");
        var prim = Add("primitive(t*sin(t),t)");
        var diff = Add("ndiff(t*t,t,3 m)");
        var fmt = Add("2/3=", format:"Fixed", digits:3);
        var eng = Add("999999.99", format:"Engineering", digits:2);
        var last = Add("3+4=");
        Add("solve(a,b) := vec(a,b)");
        var custom = Add("solve(7,3)");
        using var stream = new MemoryStream();
        SheetFile.Write(sheet, stream);
        var result = Calculation.Run(SheetFile.Read(stream, ".wmws"));
        Answer A(Region r) => result[r.Id];
        void Near(Region r, double expected, double tolerance = 1e-6) =>
            Require(A(r).Value is { } value && Math.Abs(value.Value - expected) < tolerance, r.Formula.Source() + " gave " + A(r).Display);
        Require(A(pressure).Display.Contains("2 kN / (20 cm²) = "));
        Near(outside,20); Near(inside,1); Near(guard,0);
        Near(lazy,7); Near(clip,12); Require(A(mismatch).Failed);
        Require(A(eq).Matrix is { Rows: 4 } roots && roots.Cells.Select(q => Math.Round(q.Value, 8)).SequenceEqual([-2d,-1,1,2]));
        Require(A(eq).Display == "{ -2, -1, 1, 2 }" && SolverNotation.For(eq, sheet) is { ShowEqualsZero: false });
        Require(SolverNotation.For(namedRoots, sheet) is { Method: "Automatic", ShowEqualsZero: true });
        Require(A(shownSteps).Display.Contains("16") && A(shownSteps).Display.EndsWith("{ -4.00, 4.00 }"));
        Require(SolverNotation.For(custom, sheet) == null && A(custom).Display.StartsWith("[ 7 ]"));
        Require(A(namedRoots).Matrix is { Rows: 2 } both && both.Cells.Select(q => q.Value).SequenceEqual([-3d, 3]));
        Require(A(guess).Failed && A(guess).Display.Contains("Graph")); Near(fallback,.7390851332);
        Require(A(sys).Matrix is { Rows: 2 } pair && Math.Abs(pair[0,0].Value-2) < 1e-7 && Math.Abs(pair[1,0].Value-1) < 1e-7);
        Require(A(opt).Matrix is { Rows: 2 } minimum && minimum.Cells.All(q => Math.Abs(q.Value-1) < 1e-5), A(opt).Display);
        Require(A(interval).Matrix is { Rows: 1 } constrained && Math.Abs(constrained[0,0].Value - 2) < 1e-5, A(interval).Display);
        Require(A(opt).Display.Contains("Minimum value = ") && A(fraction).Display == "1/3");
        Near(ode,-1); Near(i,6); Require(A(prim).Display.EndsWith("+ C"));
        Near(diff,6); Require(A(diff).Value?.Dim == Catalog.Get("m").Dim); Near(last,7);
        Require(A(fmt).Display == "0.667" && A(eng).Display == "1.00E+6");

        var integral = new Region { Formula = FormulaParser.ParseInteractive("integral(?,?,0,2)") };
        var body = ExpressionEdit.Bind(sheet, integral, [0], Expr.Name("t"));
        integral = integral with { Formula = ExpressionEdit.Replace(integral.Formula, [0], body) };
        var variable = ExpressionEdit.Bind(sheet, integral, [1], Expr.Name("t"));
        integral = integral with { Formula = ExpressionEdit.Replace(integral.Formula, [1], variable) };
        Require(variable.Op == "variable" && Calculation.Run(Sheet.Blank() with { Regions = [integral] })[integral.Id].Value?.Value == 2);
    }
}
