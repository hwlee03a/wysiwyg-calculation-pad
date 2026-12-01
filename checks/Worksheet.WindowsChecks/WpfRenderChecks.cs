using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Worksheet.Core;
using Worksheet.Wpf;

internal static class WpfRenderChecks
{
    private static IEnumerable<T> Visuals<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T node) yield return node;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Visuals<T>(VisualTreeHelper.GetChild(root, i))) yield return child;
    }

    private static FrameworkElement Layout(FrameworkElement element)
    {
        element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        element.Arrange(new Rect(new Point(), element.DesiredSize));
        element.UpdateLayout();
        return element;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        CheckNames();
        CheckFractionsAndFences();
        CheckBitRegion();
        CheckImportedDisplay();
        CheckWarningLayout();
        CheckSolverFailureAndNestedCall();
        CheckAreaControls();
        CheckDataPlot();
        Console.WriteLine("PASS  WPF bound names and script hit targets, fraction and fence metrics, persistent bit-operation chrome");
    }

    private static void CheckNames()
    {
        var key = "load^{ref}_{in}tail";
        var definition = new Region { Y = 10, Formula = Expr.Bin(":=", Expr.Name(key), Expr.Num("4")) };
        var before = new Region { Y = 5, Formula = Expr.Name(key) };
        var after = new Region { Y = 20, Formula = Expr.Bin("^", Expr.Name(key), Expr.Num("2")) };
        var sheet = Sheet.Blank() with { Regions = [after, before, definition] };
        foreach (var region in sheet.Regions)
        {
            var visual = Layout(RegionContent.Build(region, null, sheet: sheet));
            foreach (string segment in new[] { "load", "ref", "in", "tail" })
            {
                var text = Visuals<TextBlock>(visual).Single(t => t.Text == segment);
                bool highlighted = text.Foreground == Brushes.SaddleBrown && text.FontStyle == FontStyles.Italic;
                Require(highlighted == (region != before), "Incorrect binding style for " + segment);
            }
        }
        var empty = new Region { Formula = Expr.Bin(":=", Expr.Name("T^{}_{}"), Expr.Num("4")) };
        var clicks = new List<bool>();
        var editor = Layout(RegionContent.Build(empty, null, pickScript: (path, upper) =>
        {
            Require(path.SequenceEqual(new[] { 0 }), "Script click selected the wrong expression.");
            clicks.Add(upper);
        }));
        foreach (string slot in new[] { "Upper name script", "Lower name script" })
        {
            var border = Visuals<Border>(editor).Single(b => AutomationProperties.GetName(b) == slot);
            Require(border.ActualWidth > 0 && border.ActualHeight > 0, "Empty name slot lost its hit area.");
            border.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        }
        Require(clicks.SequenceEqual(new[] { true, false }), "Empty upper/lower name slots did not select independently.");
        var builtin = Layout(MathView.Render(new Expr("unit", "m")));
        var symbol = Visuals<TextBlock>(builtin).Single();
        Require(symbol.Foreground == MathView.Blue && symbol.FontWeight == FontWeights.Bold, "Built-in unit lost its styling.");
    }

    private static void CheckFractionsAndFences()
    {
        double Bar(string a, string b)
        {
            var visual = Layout(MathView.Render(Expr.Bin("frac", Expr.Num(a), Expr.Num(b))));
            var bar = Visuals<Border>(visual).Single(node => AutomationProperties.GetName(node) == "Fraction bar");
            var parts = Visuals<Border>(visual).Where(node => node.Tag is int[] { Length: 1 }).ToArray();
            Require(parts.Length == 2 && Math.Abs(bar.ActualWidth - parts.Max(p => p.ActualWidth) - 4) < .1,
                "The fraction bar must span the widest operand plus padding.");
            return bar.ActualWidth;
        }
        double shortBar = Bar("1", "2");
        Require(Bar("1234567890", "2") > shortBar && Bar("1", "2345678901") > shortBar, "Fraction bar did not grow for either operand.");

        foreach (var (op, open, close) in new[] { ("round", "(", ")"), ("square", "[", "]"), ("brace", "{", "}") })
        {
            var fraction = Expr.Bin("frac", Expr.Num("1"), Expr.Bin("frac", Expr.Num("2"), Expr.Num("3")));
            var visual = Layout(MathView.Render(new Expr(op, "", fraction)));
            var body = Visuals<Border>(visual).Single(b => b.Tag is int[] p && p.SequenceEqual(new[] { 0 }));
            var sides = Visuals<Viewbox>(visual).ToArray();
            Require(sides.Length == 2 && sides.All(v => v.ActualHeight >= body.ActualHeight - .1)
                && sides.Select(v => ((TextBlock)v.Child).Text).SequenceEqual(new[] { open, close }),
                "Fence did not follow nested fraction height for " + op);
        }

        foreach (string op in new[] { "/", "skew", "^" })
        {
            var visual = Layout(MathView.Render(Expr.Bin(op, Expr.Num("5"), Expr.Num("3"))));
            var left = Visuals<TextBlock>(visual).Single(t => t.Text == "5");
            var right = Visuals<TextBlock>(visual).Single(t => t.Text == "3");
            double top(FrameworkElement el) => el.TranslatePoint(new Point(), visual).Y;
            double delta = top(right) - top(left);
            Require(op switch { "/" => Math.Abs(delta) < .1, "skew" => delta > 2, _ => delta < -2 },
                "Operand placement did not match " + op);
        }
    }

    private static void CheckImportedDisplay()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "Fixtures", "grouped-units.sm");
        var imported = SheetFile.Read(source);
        var distance = imported.Regions.Single(r => r.Kind == "Math" && r.Formula.Op == ":=" && r.Formula.A.Text == "distance");
        var fallback = imported.Regions.Single(r => r.ImportDisplay?.UnitWarning != null);
        var firstAnswers = Calculation.Run(imported);
        Require(!Visuals<TextBlock>(Layout(RegionContent.Build(distance, firstAnswers[distance.Id], sheet: imported)))
            .Any(t => t.Text.Trim() == "="), "A definition acquired an unrequested result.");
        var automatic = distance.WithUnit("");
        Require(Visuals<TextBlock>(Layout(RegionContent.Build(automatic, firstAnswers[distance.Id]))).Any(t => t.Text == "24 m"),
            "Explicitly selecting automatic units did not expose the value.");
        var corrected = fallback.WithUnit("km/h");
        var correctedAnswer = Calculation.Display(firstAnswers[fallback.Id].Value!.Value, corrected);
        var correctedText = Visuals<TextBlock>(Layout(RegionContent.Build(corrected, correctedAnswer))).Select(t => t.Text).ToArray();
        Require(correctedText.Any(t => t.StartsWith("21.6 ", StringComparison.Ordinal)) &&
            correctedText.All(t => !t.Contains("unlistedUnit")), "Changing the unit did not replace the import warning.");

        var incompatible = distance with
        {
            Unit = "°C",
            ImportDisplay = distance.ImportDisplay! with { RequestedUnit = "°C", UnitExpression = new Expr("unit", "°C") }
        };
        var fallbackAnswer = Calculation.Display(firstAnswers[distance.Id].Value!.Value, incompatible);
        var runtimeText = Visuals<TextBlock>(Layout(RegionContent.Build(incompatible, fallbackAnswer))).Select(t => t.Text).ToArray();
        Require(runtimeText.Contains("24 m") && runtimeText.Any(t => t.StartsWith("Requested unit “°C”")),
            "An incompatible imported display unit hid the fallback value or diagnostic.");

        // Start with a native copy so File > Save uses a known local path.
        string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wmws");
        try
        {
            SheetFile.Save(imported, file);
            var window = new MainWindow();
            window.Show();
            window.OpenPath(file);
            var paper = (Canvas)window.FindName("Paper");
            void WaitForText(string prefix)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (!Visuals<TextBlock>(paper).Any(t => t.Text.StartsWith(prefix, StringComparison.Ordinal)))
                {
                    if (watch.Elapsed.TotalSeconds > 15) throw new InvalidOperationException("Missing WPF result: " + prefix);
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    Thread.Sleep(10);
                }
            }
            WaitForText("21.6 ");
            WaitForText("6 m/s");
            WaitForText("Requested unit “unlistedUnit”");
            var number = Visuals<TextBlock>(paper).Single(t => t.Text == "24");
            ((Border)number.Parent).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
            window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), Environment.TickCount, Key.F2)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            var box = paper.Children.OfType<TextBox>().Single();
            box.Text = "48";
            box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), Environment.TickCount, Key.Enter)
                { RoutedEvent = Keyboard.KeyDownEvent });
            WaitForText("43.2 ");
            WaitForText("12 m/s");

            var menu = ((Menu)window.FindName("Menus")).Items.OfType<MenuItem>().Single(m => Equals(m.Header, "_File"));
            menu.Items.OfType<MenuItem>().Single(m => Equals(m.Header, "Save")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            window.OpenPath(file);
            WaitForText("43.2 ");
            window.Close();

            var reopened = SheetFile.Read(file);
            var doc = SheetPrint.Pages(reopened, Calculation.Run(reopened), 794, 1123);
            Require(doc.Pages.Count == 1, "Imported worksheet unexpectedly split across pages.");
            var printed = Visuals<TextBlock>(Layout(doc.Pages[0].Child)).Select(t => t.Text).ToArray();
            var displayed = printed.Single(t => t.StartsWith("43.2 ", StringComparison.Ordinal));
            Require(displayed.Contains("km") && displayed.Contains("rad") && displayed.Contains("h") && !displayed.Contains("//")
                && printed.Contains("12 m/s") && printed.Any(t => t.StartsWith("Requested unit “unlistedUnit”"))
                && printed.All(t => t != "99999" && t != "43210") && !printed.Contains("48 m"),
                "Printed imported result, warning, or result visibility differs from the worksheet.");
        }
        finally { File.Delete(file); }
        Console.WriteLine("PASS  WPF grouped SMath units, hidden definition, warning, live edit, native round trip and print");
    }

    private static void CheckDataPlot()
    {
        var region = new Region { Kind = "DataPlot", Plot = new() { Source = "Columns", Table = "matrix(3,4,1,4,2,9,2,0,3,1,3,2,1,5)",
            X = "1", Y = "2", Z = "3", Color = "4", Style = "Both", Palette = "CoolWarm" }, Camera = new CameraState(Yaw: 20) };
        var sheet = Sheet.Blank() with { Regions = [region] };
        var results = Calculation.Run(sheet);
        var visual = Layout(RegionContent.Build(region, results[region.Id], sheet: sheet));
        static IEnumerable<GeometryDrawing> Geometry(Drawing drawing) => drawing switch
        {
            GeometryDrawing geometry => [geometry],
            DrawingGroup group => group.Children.SelectMany(Geometry),
            _ => []
        };
        Require(visual is DataPlotView { Source: DrawingImage { Drawing: DrawingGroup screen } } && Geometry(screen).Count() > 30,
            "The WPF plot is missing its vector drawing or color legend.");
        var doc = SheetPrint.Pages(sheet, results, 794, 1123);
        var printed = Visuals<DataPlotView>(Layout(doc.Pages[0].Child)).Single();
        Require(printed.Source is DrawingImage { Drawing: DrawingGroup drawing } && Geometry(drawing).Count() > 30 &&
            Geometry(drawing).Count(g => g.Geometry is EllipseGeometry) == 3,
            "The printed XYZ plot lost ordered markers or the color scale.");

        string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wmws");
        try
        {
            SheetFile.Save(sheet, file);
            var window = new MainWindow();
            window.Show();
            window.OpenPath(file);
            var paper = (Canvas)window.FindName("Paper");
            var toolbar = (WrapPanel)window.FindName("Tools");
            toolbar.Children.OfType<Button>().Single(b => Equals(b.Content, "Data plot")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var timeout = System.Diagnostics.Stopwatch.StartNew();
            while (Visuals<DataPlotView>(paper).Count() != 2)
            {
                if (timeout.Elapsed.TotalSeconds > 15) throw new Exception("Adding a WPF data plot did not render the second plot.");
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Thread.Sleep(10);
            }
            var menu = ((Menu)window.FindName("Menus")).Items.OfType<MenuItem>().Single(m => Equals(m.Header, "_File"));
            menu.Items.OfType<MenuItem>().Single(m => Equals(m.Header, "Save")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            var saved = SheetFile.Read(file);
            Require(saved.Regions.Count(r => r.Kind == "DataPlot") == 2 && saved.Regions[0].Plot == region.Plot &&
                saved.Regions[0].Camera == region.Camera, "Saving through WPF changed plot inputs or camera.");
            window.Close();
        }
        finally { File.Delete(file); }
    }

    private static void CheckAreaControls()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "Fixtures", "areas.sm");
        var imported = SheetFile.Read(source);
        var outer = imported.Regions.Single(r => r.Kind == "Area" && r.AreaId is null);
        var inner = imported.Regions.Single(r => r.Kind == "Area" && r.AreaId == outer.Id);
        string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wmws");
        try
        {
            SheetFile.Save(imported, file);
            var window = new MainWindow();
            window.Show();
            var paper = (Canvas)window.FindName("Paper");
            bool VisibleText(string text) => Visuals<TextBlock>(paper).Any(t => t.IsVisible && t.Text == text);
            void WaitFor(Func<bool> condition, string message)
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (!condition())
                {
                    if (timer.Elapsed.TotalSeconds > 15) throw new InvalidOperationException(message);
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    Thread.Sleep(10);
                }
            }
            void Toggle(string name, bool last = false)
            {
                window.UpdateLayout();
                var buttons = Visuals<ButtonBase>(paper)
                    .Where(b => b.IsVisible && AutomationProperties.GetName(b) == name)
                    .OrderBy(b => b.TranslatePoint(new Point(), paper).Y).ToArray();
                Require(buttons.Length > 0, "Missing WPF " + name + " button.");
                (last ? buttons.Last() : buttons.First()).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                window.UpdateLayout();
            }
            void Save()
            {
                var menu = ((Menu)window.FindName("Menus")).Items.OfType<MenuItem>().Single(m => Equals(m.Header, "_File"));
                menu.Items.OfType<MenuItem>().Single(m => Equals(m.Header, "Save")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            }
            double CheckPrint(Sheet sheet, bool innerNote, bool outerNote)
            {
                var pages = SheetPrint.Pages(sheet, Calculation.Run(sheet), 794, 1123);
                Require(pages.Pages.Count == 1, "Unexpected page break in Area fixture.");
                var page = Layout(pages.Pages[0].Child);
                var contents = Visuals<TextBlock>(page).ToArray();
                var labels = contents.Select(t => t.Text).ToArray();
                Require(labels.Any(t => t.Contains("Area", StringComparison.Ordinal)) && labels.Contains("Before area") && labels.Contains("21") &&
                    labels.Contains("Inner note") == innerNote && labels.Contains("Outer note") == outerNote,
                    "WPF printed hidden Area contents or omitted a visible note or dependent result.");
                return contents.Single(t => t.Text == "21").TranslatePoint(new Point(), page).Y;
            }

            window.OpenPath(file);
            WaitFor(() => VisibleText("13"), "The collapsed child definition did not produce the outside value 13.");
            Require(VisibleText("Outer note") && !VisibleText("Inner note"), "Incorrect imported Area visibility.");
            var operand = Visuals<TextBlock>(paper).Single(t => t.Text == "3" && t.IsVisible);
            ((Border)operand.Parent).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
            window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), Environment.TickCount, Key.F2)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            var box = paper.Children.OfType<TextBox>().Single();
            box.Text = "5";
            box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), Environment.TickCount, Key.Enter)
                { RoutedEvent = Keyboard.KeyDownEvent });
            WaitFor(() => VisibleText("21"), "Editing span while the inner Area was closed did not recalculate load + 1.");

            double ResultY() => Visuals<TextBlock>(paper).Single(t => t.IsVisible && t.Text == "21").TranslatePoint(new Point(), paper).Y;
            double initialY = ResultY();
            Toggle("Expand area");
            Require(ResultY() > initialY, "Expanding the nested Area left the outside cell at its collapsed position.");
            Require(VisibleText("Inner note"), "Expanding the nested Area did not show its note.");
            Save();
            var expandedPrintY = CheckPrint(SheetFile.Read(file), innerNote: true, outerNote: true);
            Toggle("Collapse area", last: true);
            Require(!VisibleText("Inner note") && VisibleText("Outer note"), "Closing the inner Area hid the outer note.");
            Toggle("Collapse area");
            Require(!VisibleText("Outer note") && VisibleText("21"), "Closing the outer Area changed the outside result.");
            Save();

            var collapsed = SheetFile.Read(file);
            Require(collapsed.Regions.Single(r => r.Id == outer.Id).Collapsed && collapsed.Regions.Single(r => r.Id == inner.Id).Collapsed,
                "Saving the collapsed groups lost an Area state.");
            var foldedPrintY = CheckPrint(collapsed, innerNote: false, outerNote: false);
            window.OpenPath(file);
            WaitFor(() => VisibleText("21"), "Reopening the collapsed Areas lost the recalculated result.");
            Require(!VisibleText("Outer note") && !VisibleText("Inner note"), "Reopening discarded the collapsed state.");
            Toggle("Expand area");
            Require(VisibleText("Outer note") && !VisibleText("Inner note"), "Expanding a parent changed the saved child state.");
            Save();
            var innerFoldedPrintY = CheckPrint(SheetFile.Read(file), innerNote: false, outerNote: true);
            Require(foldedPrintY < innerFoldedPrintY && innerFoldedPrintY < expandedPrintY,
                "Print did not compact the rows below collapsed Areas.");
            window.Close();
        }
        finally { File.Delete(file); }
        Console.WriteLine("PASS  WPF nested Area controls, live hidden definitions, native persistence and print visibility");
    }

    private static void CheckSolverFailureAndNestedCall()
    {
        var failed = new Region { Formula = FormulaParser.ParseInteractive("newton(x*x+1,x,0)") };
        var nested = new Region { Y = 100, Formula = FormulaParser.ParseInteractive("1+newton(x-3,x,2)") };
        var sheet = Sheet.Blank() with { Regions = [failed, nested] };
        var answers = Calculation.Run(sheet);
        string[] Labels(Region row) => Visuals<TextBlock>(Layout(RegionContent.Build(row, answers[row.Id], sheet: sheet)))
            .Select(t => t.Text.Trim()).ToArray();
        var failure = Labels(failed);
        Require(answers[failed.Id].Failed && failure.Contains(answers[failed.Id].Display) &&
            failure.Contains("Solve equation") && !failure.Contains("→") && !failure.Contains("Solution"),
            "A failed solver must show its diagnosis without a solution arrow or caption.");
        var value = Labels(nested);
        Require(value.Contains("newton") && value.Contains("=") && value.Contains("4") && !value.Contains("Solve equation"),
            "Nested solver calls should use ordinary mathematical notation and a numeric equals sign.");
    }

    private static void CheckWarningLayout()
    {
        var region = new Region { X = 32, Y = 60, Text = "Sensor reading", Formula = new("variable", "pending") };
        var note = new Region { Kind = "Note", X = 172, Y = 60, Text = "Check inlet" };
        var sheet = Sheet.Blank() with { Regions = [region, note] };
        var answer = Calculation.Run(sheet)[region.Id];
        var visual = Layout(RegionContent.Build(region, answer, sheet: sheet));
        var tint = Color.FromRgb(248, 242, 236);
        Require(visual is Border { Background: SolidColorBrush brush } && brush.Color == tint, "Missing warning background.");
        var labels = Visuals<TextBlock>(visual).ToArray();
        var annotation = labels.Single(t => t.Text == region.Text);
        var warning = labels.Single(t => t.Text == answer.Display);
        Require(warning.TextWrapping == TextWrapping.NoWrap && warning.TextTrimming != TextTrimming.None &&
            Equals(warning.ToolTip, answer.Display), "Warning must occupy one line with its full text in the tooltip.");
        var bottom = annotation.TranslatePoint(new Point(0, annotation.ActualHeight), visual);
        var top = warning.TranslatePoint(new Point(), visual);
        Require(!labels.Any(t => t.Text.Trim() == "=") && top.Y >= bottom.Y && Math.Abs(top.X - bottom.X) < 1,
            "The warning must be below the annotation and align with its left edge.");
        Require(region.X + 10 + visual.DesiredSize.Width <= note.X, "The warning card covers the adjacent note.");

        var corrected = region with { Formula = Expr.Num("12") };
        var healthy = Layout(RegionContent.Build(corrected, Calculation.Run(sheet.Replace(corrected))[region.Id]));
        Require(!Visuals<Border>(healthy).Any(b => b.Background is SolidColorBrush bg && bg.Color == tint)
            && Visuals<TextBlock>(healthy).Any(t => t.Text == "Sensor reading"), "The corrected cell lost its annotation or retained warning styling.");
    }

    private static void CheckBitRegion()
    {
        var region = new Region { Formula = FormulaParser.ParseInteractive("1 + (5^3)"), Text = "annotated" };
        foreach (bool selected in new[] { false, true })
        {
            var element = RegionContent.Build(region, new Answer("7"), select: selected ? (_, _) => { } : null, path: []);
            var frame = element as Border;
            Require(frame != null && frame.Background == Brushes.LightYellow && frame.BorderThickness.Left > 0, "Missing outer bit frame.");
            var labels = Visuals<TextBlock>(Layout(element)).Select(t => t.Text).ToArray();
            Require(labels.Count(s => s == "BIT_OPERATION") == 1 && labels.First() == "BIT_OPERATION" &&
                labels.Contains(" ^ ") && labels.Contains("7") && labels.Contains("annotated"), "Incomplete nested bit region.");
        }
        var power = RegionContent.Build(region with { Formula = FormulaParser.Parse("5^3") }, new Answer("125"));
        Require(!Visuals<TextBlock>(power).Any(t => t.Text == "BIT_OPERATION"), "Legacy power gained bit chrome.");
    }
}
