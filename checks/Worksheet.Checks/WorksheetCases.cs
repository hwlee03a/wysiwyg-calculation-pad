using Worksheet.Core;
using System.IO.Compression;
using System.Text;
using static Program;

internal static class WorksheetCases
{
    public static Region MathRow(string formula, string unit = "", int y = 0, string mode = "Numeric") =>
        new() { Formula = FormulaParser.Parse(formula), Unit = unit, Y = y, Mode = mode };
    private static Answer[] Calculate(params Region[] regions)
    {
        var result = Calculation.Run(Sheet.Blank() with { Regions = regions });
        return regions.Select(r => result[r.Id]).ToArray();
    }
    public static void UnitsAndTemperatures()
    {
        foreach (var (source, target, expected) in new[]{
            ("1 kn","km/h","1.852 km/h"),("1 MPa","N/mm²","1 N/mm²"),("1 MPa","kN","(1000/m²) · kN"),
            ("1 L/min","m³/h","0.06 m³/h"),("1 cP","Pa·s","0.001 Pa·s"),("1 kWh","MJ","3.6 MJ"),
            ("32 °F","°C","0 °C"),("18 Δ°F","Δ°C","10 Δ°C"),("50 °F - 32 °F","Δ°C","10 Δ°C"),
            ("1 USgal","L","≈ 3.78541 L"),("1 impgal","L","4.54609 L"),("60 rpm","rev/s","1 rev/s"),
            ("2 kg * g₀","N","19.6133 N"),("ln(e)","","1"),("sqrt(9 m²)","m","3 m"),("1 GiB","MiB","1024 MiB"),("1 MB/s","Mbit/s","8 Mbit/s")})
        {
            var actual = Calculate(MathRow(source, target))[0];
            Require(actual.Display == expected, $"{source} in {target}: {actual.Display}");
        }
        Require(Calculate(MathRow("1 GiB + 2 rad"))[0].Failed);
        Require(Calculate(MathRow("5 °C + 2 °C"))[0].Failed);
        Require(Calculate(MathRow("1 m + 2 s"))[0].Failed);
        Require(Catalog.Find("h").Count(u => u.Symbol == "h") == 2);
    }
    public static void UnitAliases()
    {
        foreach (var (names, expected) in new[]
        {
            ("s sec secs second seconds", "1 s"), ("min mins minute minutes", "60 s"),
            ("h hr hrs hour hours", "3600 s"), ("d day days", "86400 s"),
            ("wk wks week weeks", "604800 s"), ("mo mos month months", "2 629 746 s"),
            ("yr yrs year years", "31 556 952 s")
        })
        {
            var spellings = names.Split(' ');
            foreach (var name in spellings)
            {
                Require(Calculate(MathRow("1 " + name, "sec"))[0].Display == expected, name);
                Require(UnitDisplay.Resolve(name).Id == spellings[0], name);
                Require(Catalog.Find(name).First().Id == spellings[0], name);
            }
        }

        foreach (var (source, target, expected) in new[]
        {
            ("1 yr", "months", "12 mo"), ("1 month", "days", "≈ 30.4369 d"),
            ("2 hours + 30 minutes", "mins", "150 min"), ("7 days", "weeks", "1 wk"),
            ("1 msec", "μs", "1000 µs"), ("1 foot", "inches", "12 in"),
            ("2 lbs", "ounces", "32 oz"), ("1 litre", "milliliters", "1000 mL"),
            ("60 miles/hour", "mph", "60 mph"), ("1 m/sec", "metres/hour", "3600 metres/hour")
        })
        {
            var actual = Calculate(MathRow(source, target))[0].Display;
            Require(actual == expected, $"{source} in {target}: {actual}");
        }

        var shadow = Calculate(MathRow("year := 7"), MathRow("year + 1", y: 1), MathRow("1 @year", "months", 2));
        Require(shadow[1].Display == "8" && shadow[2].Display == "12 mo");
    }
    public static void WorksheetOrder()
    {
        var rows = new[]{MathRow("a:=2"),MathRow("f(x):=a*x",y:10),MathRow("a:=5",y:20),
            MathRow("f(3)",y:30),MathRow("m:=5 kg",y:40),MathRow("2 @m","cm",50),MathRow("2 $m","kg",60)};
        var result = Calculate(rows);
        Require(result[3].Display == "6" && result[5].Display == "200 cm" && result[6].Display == "10 kg");
        var p = Calculate(MathRow("p(F,A):=F/A"), MathRow("area:=20 cm²", y: 10), MathRow("P:=p(2 kN,area)", y: 20),
            MathRow("P", "kN", 30), MathRow("P*area", "kN", 40));
        Require(p[3].Display == "(1000/m²) · kN" && p[4].Display == "2 kN");
        var blocked = Calculate(MathRow("x:=1"), MathRow("x:=1/0", y: 1), MathRow("x", y: 2), MathRow("2+2", y: 3));
        Require(blocked[1].Failed && blocked[2].Failed && blocked[3].Display == "4");
    }
    public static void EditExpression()
    {
        var prior = MathRow("m := 5 kg");
        var edited = MathRow("f(s) := m + s", y: 20);
        var later = MathRow("cm := 1", y: 40);
        var sheet = Sheet.Blank() with { Regions = [later, edited, prior] };
        var bound = ExpressionEdit.Bind(sheet, edited, [], edited.Formula);
        Require(bound.A == edited.Formula.A);
        Require(bound.B.A.Op == "variable" && bound.B.B.Op == "variable");
        var subtree = ExpressionEdit.Bind(sheet, edited, [1, 1], FormulaParser.Parse("2 cm"));
        Require(subtree.B.Op == "unit" && subtree.B.Text == Catalog.Get("cm").Id);
        var changed = ExpressionEdit.Replace(bound, [1, 1], subtree);
        Require(ExpressionEdit.At(changed, [1, 1]) == subtree && bound.B.B.Text == "s");
        var parameter = Expr.Name("kg");
        Require(ExpressionEdit.Bind(sheet, edited, [0, 0], parameter) == parameter);
    }
    public static void Symbolic()
    {
        var rows = new[]{MathRow("(x+1)^2",mode:"Expand"),MathRow("x^2-1",mode:"Factor"),MathRow("f(t):=t^2+1"),
            MathRow("f(x)",y:1,mode:"Differentiate"),MathRow("x/x",mode:"Simplify"),MathRow("x/3+x/6",mode:"Simplify")};
        var a = Calculate(rows);
        Require(a[0].Display == "x² + 2x + 1" && a[1].Display == "(x − 1)(x + 1)");
        Require(Calculate(MathRow("4*x²-y²", mode: "Factor"))[0].Display == "(2x − y)(2x + y)");
        Require(Calculate(MathRow("f(x):=f(x)"))[0].Failed);
        Require(Calculate(MathRow("g(x):=later*x"))[0].Failed);
        Require(a[3].Display == "2x" && a[4].Display.Contains('/') && a[5].Display == "1/2x");
    }
    public static void SurfaceAndFile()
    {
        var rows = new[]{MathRow("L:=1 @m"),MathRow("p₀:=2 MPa",y:20),MathRow("p(x,y):=p₀*(1-(x/L)^2-(y/L)^2)",y:40),
            MathRow("p(x,y)",y:60) with {Kind="Surface",Surface=new("-1","1","-1","1","m","m","MPa"),Camera=new(15,16,4,.5,0)},
            new Region{Kind="Note",Text="한글 메모",Y=300}};
        var sheet = Sheet.Blank() with { Regions = rows };
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wmws");
        try
        {
            SheetFile.Save(sheet, path);
            Sheet browserCopy;
            using (var desktopBytes = File.OpenRead(path))
            {
                browserCopy = SheetFile.Read(desktopBytes, ".WMWS");
                Require(desktopBytes.CanRead);
            }
            using var download = new MemoryStream();
            SheetFile.Write(browserCopy, download);
            File.WriteAllBytes(path, download.ToArray());
            var copy = SheetFile.Read(path);
            Require(copy.DocumentId == sheet.DocumentId && copy.Regions.Select(r => r.Id).SequenceEqual(rows.Select(r => r.Id)));
            Require(copy.Regions[3].Camera == rows[3].Camera && copy.Regions[3].Surface == rows[3].Surface && copy.Regions[4].Text == "한글 메모");
            var mesh = Calculation.Run(copy)[rows[3].Id].Mesh!;
            Require(mesh.TriangleIndices.Count == 8192 * 3 && mesh.Vertices.Single(v => v.X == 0 && v.Y == 0).Z == 2);
            var changed = copy.Replace(rows[1] with { Formula = FormulaParser.Parse("p₀:=3 MPa") });
            Require(Calculation.Run(changed)[rows[3].Id].Mesh!.Vertices.Single(v => v.X == 0 && v.Y == 0).Z == 3);
        }
        finally { File.Delete(path); }
    }
    public static void Import()
    {
        string xml = """
        <worksheet xmlns="http://smath.info/schemas/worksheet/1.0"><regions type="content">
          <region left="9" top="20"><math><input><e type="operand">area</e><e type="operand">20</e><e type="operand" style="unit">cm</e><e type="operand">2</e><e type="operator" args="2">^</e><e type="operator" args="2">*</e><e type="operator" args="2">:</e></input></math></region>
          <region left="9" top="80"><math><input><e type="operand">2</e><e type="operand" style="unit">kN</e><e type="operator" args="2">*</e><e type="operand">area</e><e type="operator" args="2">/</e></input><contract><e type="operand" style="unit">MPa</e></contract><result>obsolete</result></math></region>
          <region left="9" top="120"><text><p>면적</p></text></region>
          <region left="9" top="160"><plugin/></region>
        </regions></worksheet>
        """;
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var sm = Path.Combine(dir, "pressure.sm"); var smz = sm + "z";
            File.WriteAllText(sm, xml);
            using (var zip = ZipFile.Open(smz, ZipArchiveMode.Create)) zip.CreateEntryFromFile(sm, "sheet.sm");
            string lzw = Path.Combine(dir, "native.smz");
            File.WriteAllBytes(lzw, EncodeSmz(Encoding.UTF8.GetBytes(xml)));
            foreach (var file in new[] { sm, smz, lzw })
            {
                var s = SheetFile.Read(file);
                Require(s.Regions.Length == 4 && s.Regions[2].Text == "면적" && s.Regions[3].ImportedXml!.Contains("plugin"));
                Require(Calculation.Run(s)[s.Regions[1].Id].Display == "1 MPa");
                var edit = s.Replace(s.Regions[0] with { Formula = FormulaParser.Parse("area:=40 cm²") });
                Require(Calculation.Run(edit)[s.Regions[1].Id].Display == "0.5 MPa");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    // Independent encoder for a matched plain/compressed worksheet pair.
    private static byte[] EncodeSmz(byte[] xml)
    {
        var dict = Enumerable.Range(0, 256).ToDictionary(i => ((char)i).ToString(), i => i);
        var codes = new List<int>(); string word = "";
        foreach (byte b in xml)
        {
            string next = word + (char)b;
            if (dict.ContainsKey(next)) { word = next; continue; }
            codes.Add(dict[word]); if (dict.Count < 4096) dict.Add(next, dict.Count);
            word = ((char)b).ToString();
        }
        if (word != "") codes.Add(dict[word]);
        using var stream = new MemoryStream();
        for (int i = 0; i < codes.Count; i += 2)
        {
            int high = codes[i], low = i + 1 < codes.Count ? codes[i + 1] : 0;
            stream.WriteByte((byte)(high >> 4)); stream.WriteByte((byte)((high << 4) | (low >> 8)));
            if (i + 1 < codes.Count) stream.WriteByte((byte)low);
        }
        return stream.ToArray();
    }
}
