using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
