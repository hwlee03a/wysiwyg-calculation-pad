using System.Xml.Linq;
using Worksheet.Core;
using static Program;

internal static class AreaChecks
{
    private static Sheet Example() => SheetFile.Read(Path.Combine(AppContext.BaseDirectory, "Fixtures", "areas.sm"));
    private static Region At(Sheet sheet, double y) => sheet.Regions.Single(r => r.Y == y);
    private static Sheet Toggle(Sheet sheet, double y, bool collapsed) => sheet.Replace(At(sheet, y) with { Collapsed = collapsed });

    private static Sheet Reopen(Sheet sheet)
    {
        using var stream = new MemoryStream();
        SheetFile.Write(sheet, stream);
        return SheetFile.Read(stream, ".wmws");
    }

    public static void Import()
    {
        var sheet = Example();
        Require(sheet.SchemaVersion == 2 && sheet.Regions.Length == 8 && sheet.Regions.All(r => r.Kind != "Unsupported"));
        var outer = At(sheet, 100);
        var inner = At(sheet, 200);
        Require(outer.Kind == "Area" && outer.AreaId == null && outer.X == 24 && outer.Height == 300 && !outer.Collapsed);
        Require(inner.Kind == "Area" && inner.AreaId == outer.Id && inner.X == 40 && inner.Height == 110 && inner.Collapsed);
        Require(At(sheet, 36).AreaId == null && At(sheet, 450).AreaId == null);
        Require(At(sheet, 150).AreaId == outer.Id && At(sheet, 335).AreaId == outer.Id);
        Require(At(sheet, 220).AreaId == inner.Id && At(sheet, 260).AreaId == inner.Id);
        Require(At(sheet, 220).Text == "Inner note" && At(sheet, 335).Text == "Outer note");

        var layout = new AreaLayout(sheet);
        Require(layout.IsVisible(outer) && layout.IsVisible(inner) && layout.IsVisible(At(sheet, 335)));
        Require(!layout.IsVisible(At(sheet, 220)) && !layout.IsVisible(At(sheet, 260)));
        var values = Calculation.Run(sheet);
        Require(values.Count == 3 && values[At(sheet, 260).Id].Display == "12" && values[At(sheet, 450).Id].Display == "13");
        var changed = sheet.Replace(At(sheet, 150) with { Formula = FormulaParser.Parse("span := 5") });
        Require(Calculation.Run(changed)[At(sheet, 450).Id].Display == "21");
    }

    public static void LegacyArea()
    {
        var root = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Fixtures", "areas.sm")).Root!;
        XNamespace ns = root.Name.Namespace;
        var source = root.Element(ns + "regions")!.Elements(ns + "region").Single(e => e.Element(ns + "area") != null);
        var previous = new Region { Kind = "Unsupported", X = 24, Y = 100, Text = "Unsupported SMath region: area.",
            ImportedXml = source.ToString(SaveOptions.DisableFormatting) };
        var outside = new Region { Y = 450, Formula = FormulaParser.Parse("load + 1") };
        var legacy = Sheet.Blank() with { SchemaVersion = 1, Regions = [previous, outside] };
        var restored = Reopen(legacy);
        Require(restored.SchemaVersion == 2 && restored.DocumentId == legacy.DocumentId);
        Require(At(restored, 100).Kind == "Area" && At(restored, 100).Id == previous.Id);
        Require(At(restored, 200).AreaId == previous.Id && At(restored, 220).AreaId == At(restored, 200).Id);
        Require(restored.Regions.Count(r => r.Kind == "Area") == 2 && Calculation.Run(restored)[outside.Id].Display == "13");
        var again = Reopen(restored);
        Require(again.Regions.Length == restored.Regions.Length && At(again, 220).Id == At(restored, 220).Id);
    }

    public static void EditAreas()
    {
        var sheet = Example();
        var outer = At(sheet, 100);
        var inner = At(sheet, 200);
        var after = At(sheet, 450);
        var group = AreaEditing.Group(sheet, 135, 180, outer.Id, out var header);
        var definition = group.Regions.Single(r => r.Id == At(sheet, 150).Id);
        Require(definition.AreaId == header.Id && header.AreaId == outer.Id && definition.Y > header.Y);
        Require(Calculation.Run(group)[after.Id].Display == "13");
        var ungrouped = AreaEditing.Remove(group, [header.Id]);
        Require(ungrouped.Regions.Single(r => r.Id == definition.Id).AreaId == outer.Id);
        Require(Calculation.Run(Reopen(ungrouped))[after.Id].Display == "13");

        var added = new Region { Kind = "Note", Text = "New note" };
        var appended = AreaEditing.Append(sheet, inner.Id, added);
        var owner = appended.Regions.Single(r => r.Id == inner.Id);
        var note = appended.Regions.Single(r => r.Id == added.Id);
        Require(!owner.Collapsed && note.AreaId == inner.Id && note.Y < owner.Y + owner.Height);
        Require(appended.Regions.Single(r => r.Id == after.Id).Y > after.Y && Calculation.Run(appended)[after.Id].Display == "13");
        Require(!new AreaLayout(appended.Replace(owner with { Collapsed = true })).IsVisible(note));

        var copied = AreaEditing.Copy(sheet, inner);
        Require(copied.Length == 3 && copied[0].AreaId == null);
        var pasted = AreaEditing.Paste(sheet, copied, 80, 510, out var duplicate);
        Require(duplicate.AreaId == null && duplicate.Collapsed && duplicate.Id != inner.Id);
        var pastedChildren = pasted.Regions.Where(r => r.AreaId == duplicate.Id).ToArray();
        Require(pastedChildren.Length == 2 && pastedChildren.All(r => !sheet.Regions.Any(old => old.Id == r.Id)));
        var moved = AreaEditing.Move(pasted, [duplicate.Id], 12, 40);
        foreach (var previous in pastedChildren.Prepend(duplicate))
        {
            var next = moved.Regions.Single(r => r.Id == previous.Id);
            Require(next.X == previous.X + 12 && next.Y == previous.Y + 40 && next.AreaId == previous.AreaId);
        }
        var opened = Reopen(moved);
        Require(Calculation.Run(opened)[after.Id].Display == "13");
        Throws<InvalidDataException>(() => SheetFile.Validate(sheet.Replace(inner with { AreaId = Guid.NewGuid() })));
        Throws<InvalidDataException>(() => SheetFile.Validate(sheet.Replace(outer with { AreaId = inner.Id })));
    }

    public static void LayoutAndPersistence()
    {
        var imported = Example();
        var expanded = Toggle(imported, 200, false);
        var all = new AreaLayout(expanded);
        foreach (var r in expanded.Regions)
            Require(all.IsVisible(r) && all.DisplayY(r.Y) == r.Y && all.LogicalY(r.Y) == r.Y);

        var innerOnly = new AreaLayout(imported);
        Require(innerOnly.DisplayY(150) == 150 && innerOnly.DisplayY(200) == 200);
        double afterInner = innerOnly.DisplayY(335);
        Require(afterInner == 243 && innerOnly.DisplayY(450) == afterInner + 115);
        Require(innerOnly.LogicalY(afterInner) == 335 && innerOnly.LogicalY(innerOnly.DisplayY(450)) == 450);

        var collapsed = Toggle(imported, 100, true);
        var copy = Reopen(collapsed);
        Require(copy.DocumentId == imported.DocumentId);
        foreach (var r in imported.Regions)
        {
            var stored = At(copy, r.Y);
            Require(stored.Id == r.Id && stored.X == r.X && stored.Height == r.Height && stored.AreaId == r.AreaId);
            Require(stored.Collapsed == At(collapsed, r.Y).Collapsed);
        }
        var nested = new AreaLayout(copy);
        var outerOnly = new AreaLayout(Toggle(copy, 200, false));
        Require(nested.IsVisible(At(copy, 100)) && !nested.IsVisible(At(copy, 200)) && !nested.IsVisible(At(copy, 335)));
        double afterOuter = nested.DisplayY(450);
        Require(afterOuter == 168 && afterOuter < innerOnly.DisplayY(450) && nested.LogicalY(afterOuter) == 450);
        Require(afterOuter == outerOnly.DisplayY(450));
        Require(nested.IsVisible(At(copy, 450)) && Calculation.Run(copy)[At(copy, 450).Id].Display == "13");

        var reopened = Reopen(Toggle(copy, 100, false));
        var restored = new AreaLayout(reopened);
        Require(restored.IsVisible(At(reopened, 200)) && !restored.IsVisible(At(reopened, 220)));
        Require(restored.DisplayY(450) == innerOnly.DisplayY(450));

        var sibling = new Region { Kind = "Area", X = 24, Y = 500, Height = 60, Collapsed = true };
        var afterSibling = new Region { Kind = "Note", X = 40, Y = 600, Text = "After both groups" };
        var siblings = copy with { Regions = [.. copy.Regions, sibling, afterSibling] };
        var separate = new AreaLayout(siblings);
        Require(separate.IsVisible(sibling) && separate.IsVisible(afterSibling));
        Require(separate.DisplayY(500) == 218 && separate.DisplayY(600) == 276);
        Require(separate.LogicalY(276.5) == 600.5);
    }
}
