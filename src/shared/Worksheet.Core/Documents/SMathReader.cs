using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace Worksheet.Core;

public static class SMathReader
{
    internal const int Limit = 32 * 1024 * 1024;
    public static Sheet Read(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > Limit) throw new InvalidDataException("SMath file exceeds 32 MiB.");
        return Read(file, Path.GetExtension(path));
    }

    internal static Sheet Read(Stream file, string extension)
    {
        int a = file.ReadByte(), b = file.ReadByte(); file.Position = 0;
        if (a == 0x50 && b == 0x4b)
        {
            using var zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
            var files = zip.Entries.Where(e => e.Name.EndsWith(".sm", StringComparison.OrdinalIgnoreCase)).ToList();
            if (files.Count == 0) files = zip.Entries.Where(e => e.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)).ToList();
            if (files.Count != 1 || files[0].Length > Limit) throw new InvalidDataException("Expected one worksheet in the SMath archive.");
            using var xml = files[0].Open();
            return ReadCompressedXml(xml);
        }
        if (a == 0x1f && b == 0x8b)
        {
            using var gzip = new GZipStream(file, CompressionMode.Decompress, leaveOpen: true);
            return ReadCompressedXml(gzip);
        }
        if (a == 0x78 && ((a << 8) + b) % 31 == 0)
        {
            using var zlib = new ZLibStream(file, CompressionMode.Decompress, leaveOpen: true);
            return ReadCompressedXml(zlib);
        }
        if (extension.Equals(".smz", StringComparison.OrdinalIgnoreCase) && a < 16)
        {
            using var expanded = SMathCompression.Decode(file, Limit);
            return ReadXml(expanded);
        }
        return ReadXml(file);
    }
    private static Sheet ReadCompressedXml(Stream compressed)
    {
        using var expanded = new MemoryStream();
        var buffer = new byte[81920];
        int count;
        while ((count = compressed.Read(buffer)) > 0)
        {
            if (expanded.Length + count > Limit) throw new InvalidDataException("Expanded SMath file exceeds 32 MiB.");
            expanded.Write(buffer, 0, count);
        }
        expanded.Position = 0;
        return ReadXml(expanded);
    }

    private static Sheet ReadXml(Stream stream)
    {
        using var reader = XmlReader.Create(stream, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = Limit });
        var root = XDocument.Load(reader).Root;
        var settings = root == null ? null : Child(root, "settings");
        var format = ReadFormat(settings == null ? null : Child(settings, "calculation"), null);
        if (root?.Name.LocalName == "worksheet") root = root.Elements().FirstOrDefault(e => e.Name.LocalName == "regions" && ((string?)e.Attribute("type") is null or "content"));
        if (root?.Name.LocalName != "regions") throw new InvalidDataException("Unrecognized SMath worksheet.");
        var regions = new List<Region>();
        foreach (var e in root.Elements().Where(e => e.Name.LocalName == "region"))
            AddRegion(e, format, null, regions, 0);
        var sheet = Sheet.Blank() with { Regions = regions.ToArray(), SchemaVersion = regions.Any(r => r.Kind == "Area") ? 2 : 1 };
        SheetFile.Validate(sheet);
        return sheet;
    }
    private static XElement? Child(XElement e, string tag) => e.Elements().FirstOrDefault(x => x.Name.LocalName == tag);
    private static XElement? English(XElement e, string tag) => e.Elements().Where(x => x.Name.LocalName == tag)
        .OrderByDescending(x => (string?)x.Attribute("lang") == "eng").FirstOrDefault();
    private static string Paragraphs(XElement? e)
    {
        if (e == null) return "";
        var content = Child(e, "content") ?? e;
        if (!content.HasElements) return content.Value;
        return string.Join("\n", content.Elements().Select(paragraph =>
            string.Concat(paragraph.DescendantNodes().Select(n => n switch
            {
                XText text => text.Value,
                XElement lineBreak when lineBreak.Name.LocalName == "br" => "\n",
                _ => ""
            }))));
    }
    // Older native files also retain the complete SMath region, including its author's description.
    internal static string SavedDescription(string xml)
    {
        if (!xml.Contains("description", StringComparison.Ordinal)) return "";
        try
        {
            using var input = new StringReader(xml);
            using var reader = XmlReader.Create(input, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = Limit });
            var region = XElement.Load(reader);
            return Child(region, "math") is { } math ? Paragraphs(English(math, "description")) : "";
        }
        catch (XmlException) { return ""; }
    }
    private static SMathDisplay ReadFormat(XElement? settings, XElement? math, SMathDisplay? defaults = null)
    {
        string? Setting(string local, string global) =>
            (string?)math?.Attribute(local) ?? (settings == null ? null : Child(settings, global)?.Value);
        int? Number(string local, string global, int max, int? fallback) =>
            int.TryParse(Setting(local, global), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) &&
            value >= 0 && value <= max ? value : fallback;
        bool Flag(string name, bool fallback) =>
            bool.TryParse(Setting(name, name), out bool value) ? value : fallback;
        return new()
        {
            Precision = Number("decimalPlaces", "precision", 15, defaults?.Precision),
            ExponentialThreshold = Number("exponentialThreshold", "exponentialThreshold", 308, defaults?.ExponentialThreshold),
            SignificantDigits = Flag("significantDigitsMode", defaults?.SignificantDigits ?? false),
            TrailingZeros = Flag("trailingZeros", defaults?.TrailingZeros ?? false),
            ResultAction = math != null && Child(math, "result") is { } result ? (string?)result.Attribute("action") ?? "" : null
        };
    }

    private static bool Flag(XElement marker, string attribute) =>
        (string?)marker.Attribute(attribute) is "true" or "1" or "True";
    private static double Coordinate(XElement e, string key) =>
        double.Parse((string?)e.Attribute(key) ?? "0", CultureInfo.InvariantCulture);

    private static void AddRegion(XElement e, SMathDisplay defaults, Guid? parent, List<Region> rows, int depth, Guid? preserveId = null)
    {
        if (depth > 80 || rows.Count >= 10000) throw new InvalidDataException("Worksheet area nesting or region count exceeds the supported limit.");
        if (Child(e, "area") is not { } marker)
        {
            rows.Add(ConvertRegion(e, defaults) with { AreaId = parent });
            return;
        }
        if (Flag(marker, "terminator")) return;
        var children = e.Elements().Where(x => x.Name.LocalName == "region").ToArray();
        var end = children.LastOrDefault(x => Child(x, "area") is { } a && Flag(a, "terminator"));
        double top = Coordinate(e, "top");
        var area = new Region
        {
            Id = preserveId ?? Guid.NewGuid(), Kind = "Area", X = Coordinate(e, "left"), Y = top,
            AreaId = parent, Collapsed = Flag(marker, "collapsed"),
            Text = (string?)marker.Attribute("name") ?? (string?)marker.Attribute("title") ?? "Area"
        };
        int index = rows.Count;
        rows.Add(area);
        foreach (var child in children) AddRegion(child, defaults, area.Id, rows, depth + 1);
        double bottom = end != null ? Coordinate(end, "top") : rows.Skip(index + 1).Select(r => r.Y + Math.Max(24, r.Height)).DefaultIfEmpty(top + 60).Max();
        rows[index] = area with { Height = Math.Max(AreaLayout.HeaderHeight, bottom - top) };
    }

    // Releases before area support retained the entire SMath region as raw XML.
    internal static List<Region>? RecoverArea(Region prior)
    {
        if (prior.ImportedXml is not { } xml || !xml.Contains("area", StringComparison.Ordinal)) return null;
        try
        {
            using var input = new StringReader(xml);
            using var reader = XmlReader.Create(input, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = Limit });
            var root = XElement.Load(reader);
            if (Child(root, "area") is not { } marker || Flag(marker, "terminator")) return null;
            var rows = new List<Region>();
            AddRegion(root, prior.ImportDisplay ?? new(), prior.AreaId, rows, 0, prior.Id);
            double dx = prior.X - rows[0].X, dy = prior.Y - rows[0].Y;
            if (dx != 0 || dy != 0)
                for (int i = 0; i < rows.Count; i++) rows[i] = rows[i] with { X = Math.Max(0, rows[i].X + dx), Y = Math.Max(0, rows[i].Y + dy) };
            return rows;
        }
        catch (XmlException) { return null; }
    }

    private static Region ConvertRegion(XElement e, SMathDisplay defaults)
    {
        double Coordinate(string name) => double.Parse((string?)e.Attribute(name) ?? "0", CultureInfo.InvariantCulture);
        var r = new Region { X = Coordinate("left"), Y = Coordinate("top"), Width = Coordinate("width"), Height = Coordinate("height"), ImportedXml = e.ToString(SaveOptions.DisableFormatting) };
        if (English(e, "text") is { } note) return r with { Kind = "Note", Text = Paragraphs(note) };
        if (Child(e, "picture") is { } picture && Child(picture, "raw") is { } raw && (string?)raw.Attribute("format") == "png")
            return r with { Kind = "Picture", Text = raw.Value };
        if (Child(e, "math") is { } math && Child(math, "input") is { } input)
        {
            var display = ReadFormat(null, math, defaults);
            try
            {
                r = r with { Formula = Postfix(input), Text = Paragraphs(English(math, "description")), ImportDisplay = display };
            }
            catch (Exception ex) when (ex is MathError or InvalidDataException)
            {
                // Retain the name of a failed definition so its dependents receive the same diagnostic.
                return r with
                {
                    Kind = "Unsupported", Text = ex.Message, Formula = FailedDefinition(input, r.Formula),
                    UnsupportedDescription = Paragraphs(English(math, "description")),
                    ImportDisplay = display
                };
            }

            var contract = Child(math, "contract") ?? Child(math, "unit");
            if (contract == null || !contract.HasElements) return r;
            string requestedText = string.Join(" ", contract.Elements().Select(token => token.Value));
            try
            {
                var expression = Postfix(contract);
                return r with
                {
                    Unit = UnitDisplay.FromExpression(expression),
                    ImportDisplay = display with { UnitExpression = expression, RequestedUnit = requestedText }
                };
            }
            catch (Exception ex) when (ex is MathError or InvalidDataException or OverflowException or ArgumentException or FormatException)
            {
                return r with
                {
                    ImportDisplay = display with
                    {
                        RequestedUnit = requestedText, UnitWarning = $"Could not use the requested unit: {ex.Message}"
                    }
                };
            }
        }
        return r with { Kind = "Unsupported", Text = $"Unsupported SMath region: {e.Elements().FirstOrDefault()?.Name.LocalName}." };
    }
    private static Expr FailedDefinition(XElement input, Expr fallback)
    {
        var tokens = input.Elements().ToArray();
        if (tokens.Length < 2 || (string?)tokens[^1].Attribute("type") != "operator" || tokens[^1].Value != ":" ||
            (string?)tokens[0].Attribute("type") != "operand") return fallback;
        // A function definition starts with its parameters followed by its function token.
        int count = 0;
        while (count < tokens.Length && (string?)tokens[count].Attribute("type") == "operand") count++;
        var lhs = Expr.Name(tokens[0].Value);
        if (count < tokens.Length && (string?)tokens[count].Attribute("type") == "function" &&
            int.TryParse((string?)tokens[count].Attribute("args"), out int arity) && arity == count && arity <= 32)
            lhs = new("call", tokens[count].Value, tokens.Take(count).Select(t => Expr.Name(t.Value)).ToArray());
        return Expr.Bin(":=", lhs, new("hole", "?"));
    }

    private static Expr Postfix(XElement container)
    {
        var stack = new Stack<Expr>();
        foreach (var token in container.Elements())
        {
            string type = (string?)token.Attribute("type") ?? "", val = token.Value;
            if (type == "operand")
            {
                string? style = (string?)token.Attribute("style");
                if (style == "string") throw new MathError("SMath string expressions are unsupported.");
                if (style == "unit" || val.StartsWith('\''))
                    stack.Push(new("unit", Catalog.Get(val.TrimStart('\'')).Id));
                else if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) stack.Push(Expr.Num(val));
                else stack.Push(val is "π" or "pi" or "e" ? new("unit", Catalog.Get(val).Id) : new("variable", val));
                continue;
            }
            string? declared = (string?)token.Attribute("args");
            int count;
            if (type == "bracket" && val == "(" && declared == null) count = 1;
            else if (!int.TryParse(declared, NumberStyles.Integer, CultureInfo.InvariantCulture, out count))
                throw new MathError("Invalid SMath operand count.");
            if (count < 1 || count > 32 || count > stack.Count || (type == "bracket" && count != 1))
                throw new MathError("Invalid SMath operand count.");
            var args = new Expr[count];
            for (int i = count - 1; i >= 0; i--) args[i] = stack.Pop();
            if (type == "function") stack.Push(new("call", val, args));
            else if (type == "bracket") stack.Push(new(val switch { "[" => "square", "{" => "brace", _ => "round" }, "", args));
            else if (type == "operator" && val == "-" && count == 1) stack.Push(new("neg", "", args));
            else if (type == "operator" && count == 2 && val is "+" or "-" or "*" or "/" or "^" or ":")
                stack.Push(Expr.Bin(val switch { ":" => ":=", "/" => "frac", _ => val }, args[0], args[1]));
            else throw new MathError($"Unsupported SMath operation '{val}'.");
        }
        if (stack.Count != 1) throw new MathError("Invalid SMath expression.");
        var expression = stack.Pop();
        SheetFile.ValidateExpression(expression);
        return expression;
    }
}
