using Worksheet.Core;
using static Program;

internal static class MatrixChecks
{
    public static void Calculations()
    {
        string[] source = ["a := matrix(2,3,1,2,3,4,5,6)", "v := vec(1,0,1)", "a*v", "transpose(v)", "dot(transpose(v),v)",
            "sum(column(a,2))", "average(range(0 m, 30 cm, 10 cm))", "rows(a) + columns(a)", "at(a,2,3)",
            "transpose(a+a)-2*transpose(a)", "a*vec(1,2)", "at(a,0,1)", "dot(vec(1 m,1 s),vec(1,1))",
            "f(x) := x * v", "f(a)", "at(a,2,1)*2", "bad := matrix(2,3,0)", "sum(bad)", "vec(9)", "range(1,0,-0.25)", "measure(u) := sum(u)",
            "measure(v)+1", "at(piecewise(0,vec(1),vec(8)),1,1)", "solve(t==2,t)+solve(t==3,t)",
            "2*bracket(t**2==1,t,-2,2)", "fill(q) := 12 L/q", "flows := range(1 L/min,10 L/min,1 L/min)",
            "durations := map(fill,flows)", "at(durations,10,1)", "sines(u) := map(sin,u)", "sines(vec(0,0))", "map(unknown,v)"];
        var rows = source.Select((s,i) => new Region { Y=i*50, Formula=FormulaParser.ParseInteractive(s) }).ToArray();
        var sheet = Sheet.Blank() with { Regions = rows };
        using var memory = new MemoryStream();
        SheetFile.Write(sheet,memory);
        sheet = SheetFile.Read(memory,".wmws");
        var answers = Calculation.Run(sheet);
        Answer A(int i) => answers[rows[i].Id];
        Require(A(0).Matrix is { Rows:2, Columns:3 } && A(1).Matrix is { Rows:3, Columns:1 });
        Require(A(2).Matrix is { Rows:2, Columns:1 } av && av.Cells.Select(q => q.Value).SequenceEqual([4d,10d]));
        Require(A(3).Matrix is { Rows:1, Columns:3 } && A(4).Value?.Value == 2 && A(5).Value?.Value == 7);
        Require(A(6).Value is { } distance && Math.Abs(distance.Value-0.15)<1e-12 && distance.Dim == Catalog.Get("m").Dim);
        Require(A(7).Value?.Value == 5 && A(8).Value?.Value == 6);
        Require(A(9).Matrix is { Rows:3, Columns:2 } zeros && zeros.Cells.All(q => q.Value == 0));
        Require(A(10).Failed && A(11).Failed && A(12).Failed);
        Require(A(14).Matrix is {} mapped && mapped.Cells.Select(q => q.Value).SequenceEqual([4d,10d]));
        Require(A(15).Value?.Value == 8 && A(16).Failed && A(17).Failed);
        Require(A(18).Matrix is { Rows:1, Columns:1 } && A(19).Matrix is { Rows:5, Columns:1 } backwards && backwards.Cells[^1].Value == 0);
        Require(A(21).Value?.Value == 3 && A(22).Value?.Value == 8 && A(23).Value?.Value == 5);
        Require(A(24).Matrix is { Rows:2 } roots && Math.Abs(roots.Cells[0].Value+2)<1e-6 && Math.Abs(roots.Cells[1].Value-2)<1e-6);
        Require(A(27).Matrix is { Rows:10, Columns:1 } times && Math.Abs(times.Cells[0].Value-720)<1e-9);
        Require(A(28).Value is { } duration && duration.Dim == Catalog.Get("s").Dim && Math.Abs(duration.Value-72)<1e-9);
        Require(A(30).Matrix is { Rows:2 } sines && sines.Cells.All(q => q.Value == 0) && A(31).Failed);
        var chart = new Region { Kind="DataPlot", Y=9999, Plot=new() { Source="Vectors", X="flows", Y="durations" } };
        var graph = Calculation.Run(sheet with { Regions=[..rows,chart] })[chart.Id].Plot;
        Require(graph?.X.Length == 10 && Math.Abs(graph.Y[0]-720)<1e-9 && Math.Abs(graph.Y[^1]-72)<1e-9);
        var changed = sheet.Replace(rows[0] with { Formula = MatrixGrid.Replace(rows[0].Formula, MatrixGrid.Edit(rows[0].Formula.B,0,0,"10")) });
        Require(Calculation.Run(changed)[rows[2].Id].Matrix?.Cells[0].Value == 13);
    }

    public static void Tables()
    {
        var matrix = MatrixGrid.ReadTable("1\t2\t3\r\n4\t5\t6\r\n");
        var drafted = MatrixGrid.WithCellDrafts(matrix,["1","2","3","44","","6"]);
        Require(MatrixGrid.Csv(MatrixGrid.Resize(drafted,3,2)) == "1,2\r\n44,0\r\n0,0");
        Throws<MathError>(() => MatrixGrid.WithCellDrafts(matrix,["1","(","3","4","5","6"]));
        var resized = MatrixGrid.Resize(matrix,3,2);
        Require(MatrixGrid.Csv(resized) == "1,2\r\n4,5\r\n0,0");
        Require(MatrixGrid.Csv(MatrixGrid.Resize(resized,3,3)) == "1,2,0\r\n4,5,0\r\n0,0,0");
        var patched = MatrixGrid.Paste(matrix,1,1,MatrixGrid.ReadTable("-1,5\t\n2E3\t-3",decimalComma:true));
        Require(MatrixGrid.Csv(patched) == "1,2,3\r\n4,-1.5,0\r\n0,2000,-3");
        Throws<MathError>(() => MatrixGrid.ReadTable("1\t2\n3"));
        Throws<MathError>(() => MatrixGrid.ReadTable("1\t#VALUE!"));
        Throws<MathError>(() => MatrixGrid.ReadTable("1,000\t2"));
        Throws<MathError>(() => MatrixGrid.Resize(matrix,MatrixMath.MaxCells,2));
        Require(MatrixGrid.Csv(matrix) == "1,2,3\r\n4,5,6");
        var formulas = MatrixGrid.Edit(matrix,1,1,"log(8,2)");
        var csv = MatrixGrid.Csv(formulas);
        Require(csv.Contains("\"log(8, 2)\"") && MatrixGrid.Csv(MatrixGrid.ReadTable(csv,csv:true)) == csv);
        Require(!MatrixGrid.IsRange("42\r\n") && MatrixGrid.IsRange("1\n2") && MatrixGrid.IsRange("1\t2"));
    }
}
