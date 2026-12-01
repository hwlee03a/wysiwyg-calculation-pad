using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using Worksheet.Core;

namespace Worksheet.Wpf;

internal static class MathView
{
    internal static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(15, 81, 155));
    internal static TextBlock Label(string text, double size = 19, bool unit = false) => new()
    {
        Text = text,
        FontSize = size,
        FontFamily = new FontFamily("Cambria Math, Segoe UI"),
        VerticalAlignment = VerticalAlignment.Center,
        FontWeight = unit ? FontWeights.Bold : FontWeights.Normal,
        Foreground = unit ? Blue : Brushes.Black,
        TextWrapping = TextWrapping.NoWrap
    };
    internal static StackPanel Row(params UIElement[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var c in children) panel.Children.Add(c);
        return panel;
    }
    private static TextBlock SolverLabel(string text, bool heading = false) => new()
    {
        Text = text, FontFamily = new FontFamily("Segoe UI"), FontSize = heading ? 12 : 13,
        FontWeight = heading ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = new SolidColorBrush(Color.FromRgb(67, 90, 81)), VerticalAlignment = VerticalAlignment.Center
    };

    internal static Grid SolverLine(FrameworkElement formula, FrameworkElement? solution)
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        for (int i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        grid.ColumnDefinitions[0].MinWidth = 192;
        void Place(FrameworkElement element, int row, int column)
        {
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            element.VerticalAlignment = VerticalAlignment.Top;
            grid.Children.Add(element);
        }
        var inputLabel = SolverLabel("Solve equation", heading: true);
        inputLabel.Margin = new Thickness(0, 0, 0, 3);
        Place(inputLabel, 0, 0);
        Place(formula, 1, 0);
        if (solution != null)
        {
            Place(SolverLabel("Solution", heading: true), 0, 2);
            var arrow = Label("→", 24);
            arrow.Margin = new Thickness(16, 0, 16, 0);
            Place(arrow, 1, 1);
            Place(solution, 1, 2);
        }
        return grid;
    }

    private static FrameworkElement Fence(string open, FrameworkElement body, string close, double size)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        Grid.SetColumn(body, 1); grid.Children.Add(body);
        FrameworkElement Side(string text)
        {
            var box = new Viewbox { Stretch = Stretch.Fill, Width = size * .38 };
            box.Child = Label(text, size);
            return box;
        }
        var a = Side(open); var b = Side(close);
        Grid.SetColumn(b, 2); grid.Children.Add(a); grid.Children.Add(b);
        return grid;
    }
    internal static FrameworkElement Name(string key, double size = 19, bool declared = true, Action<bool>? pickScript = null)
    {
        TextBlock Segment(string text, double fontSize)
        {
            var label = Label(text, fontSize);
            if (declared)
            {
                label.Foreground = Brushes.SaddleBrown;
                label.FontStyle = FontStyles.Italic;
            }
            return label;
        }

        if (!ScriptedName.TryParse(key, out var name)) return Segment(key, size);
        var scripts = new Grid();
        double small = Math.Max(10, size * .65);
        scripts.RowDefinitions.Add(new() { Height = GridLength.Auto, MinHeight = small });
        scripts.RowDefinitions.Add(new() { Height = GridLength.Auto });
        void Slot(string text, bool upper)
        {
            var slot = new Border
            {
                Child = Segment(text, small),
                MinWidth = small * .55,
                MinHeight = small,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.LightGray,
                BorderThickness = text.Length == 0 && pickScript != null ? new Thickness(0, 0, 0, 1) : new Thickness(0)
            };
            AutomationProperties.SetName(slot, upper ? "Upper name script" : "Lower name script");
            if (pickScript != null) slot.MouseLeftButtonDown += (_, e) => { e.Handled = true; pickScript(upper); };
            Grid.SetRow(slot, upper ? 0 : 1);
            scripts.Children.Add(slot);
        }
        if (name.Upper != null) Slot(name.Upper, true);
        Slot(name.Lower, false);
        var row = Row(Segment(name.Base, size), scripts);
        if (name.Tail.Length != 0) row.Children.Add(Segment(name.Tail, size));
        return row;
    }

    private static FrameworkElement Stacked(FrameworkElement numerator, FrameworkElement denominator)
    {
        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        for (int i = 0; i < 3; i++) grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        foreach (var part in new[] { numerator, denominator })
        {
            part.Margin = new Thickness(2, 0, 2, 0);
            part.HorizontalAlignment = HorizontalAlignment.Center;
            grid.Children.Add(part);
        }
        var bar = new Border { Height = 1, Background = Brushes.Black, Margin = new Thickness(0, 1, 0, 1) };
        AutomationProperties.SetName(bar, "Fraction bar");
        Grid.SetRow(bar, 1);
        Grid.SetRow(denominator, 2);
        grid.Children.Add(bar);
        return grid;
    }

    internal static FrameworkElement Render(Expr root, Action<int[], bool>? pick = null, int[]? selection = null,
        IReadOnlySet<string>? declarations = null, Action<int[], bool>? pickScript = null, SolverNotation? solver = null)
    {
        FrameworkElement Draw(Expr n, int[] path, double size, int parent = 0, string holeText = "□")
        {
            int rank = n.Op switch
            {
                ":=" or "and" => 0, "<" or "<=" or ">" or ">=" or "==" or "!=" => 1, "xor" => 2, "+" or "-" => 3, "*" or "/" or "skew" => 4,
                "neg" => 5, "number" when n.Text.StartsWith('-') => 5, "^" => 6, _ => 9
            };
            FrameworkElement Part(int i, double? smaller = null, int precedence = 0, string placeholder = "□") => Draw(n.Args[i], [.. path, i], smaller ?? size, precedence, placeholder);
            FrameworkElement result;
            switch (n.Op)
            {
                case "unit":
                    var u = Catalog.Lookup(n.Text);
                    result = Label(u?.Symbol ?? n.Text, size, true); result.ToolTip = u?.ToString(); break;
                case "number": result = Label(n.Text, size); break;
                case "name": case "variable":
                    bool declared = declarations?.Contains(n.Text) == true || (root.Op == ":=" && path is [0]);
                    if (!declared && n.Op == "name" && Catalog.Lookup(n.Text) is { } builtin)
                    {
                        result = Label(builtin.Symbol, size, true);
                        result.ToolTip = builtin.ToString();
                    }
                    else result = Name(n.Text, size, declared, pickScript == null ? null : upper => pickScript(path, upper));
                    break;
                case "hole": result = Label(holeText, size); break;
                case "round":
                case "brace":
                case "square":
                    var (opening, closing) = n.Op switch { "round" => ("(", ")"), "square" => ("[", "]"), _ => ("{", "}") };
                    result = Fence(opening, Part(0), closing, size); break;
                case "neg": result = Row(Label("−", size), Part(0, precedence: 5)); break;
                case "frac":
                    result = Stacked(Part(0), Part(1)); break;
                case "skew":
                    var numerator = Part(0, precedence: 5);
                    var denominator = Part(1, precedence: 5);
                    numerator.Margin = new Thickness(0, 0, 0, size * .45);
                    denominator.Margin = new Thickness(0, size * .45, 0, 0);
                    result = Row(numerator, Label("⁄", size * 1.2), denominator); break;
                case "^":
                    var power = Part(1, Math.Max(11, size * .73));
                    power.VerticalAlignment = VerticalAlignment.Top;
                    var basis = Part(0, precedence: 7); basis.Margin = new Thickness(0, size * .4, 0, 0);
                    result = Row(basis, power); break;
                case "call" when solver != null && path.Length == 0:
                    var equation = Row(Part(0));
                    if (solver.ShowEqualsZero) equation.Children.Add(Label(" = 0", size));
                    var settings = Row(SolverLabel("for "), Part(1, 15));
                    var method = new Border
                    {
                        Child = SolverLabel(solver.Method), BorderBrush = Brushes.DarkGray,
                        BorderThickness = new Thickness(1, 0, 0, 0), Padding = new Thickness(10, 0, 0, 0),
                        Margin = new Thickness(10, 0, 0, 0)
                    };
                    settings.Children.Add(method);
                    if (n.Args.Length >= 3)
                    {
                        var qualifier = SolverLabel(n.Args.Length == 3 ? "start " : "in [");
                        qualifier.Margin = new Thickness(10, 0, 0, 0);
                        settings.Children.Add(qualifier);
                        settings.Children.Add(Part(2, 15));
                        if (n.Args.Length == 4)
                        {
                            settings.Children.Add(Label(", ", 15));
                            settings.Children.Add(Part(3, 15));
                            settings.Children.Add(Label("]", 15));
                        }
                    }
                    settings.Margin = new Thickness(0, 4, 0, 0);
                    result = new StackPanel { Children = { equation, settings } };
                    break;
                case "call" when (n.Text is "integral" or "quad" or "exactint") && n.Args.Length == 4 || n.Text == "primitive" && n.Args.Length == 2:
                    var bounds = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    if (n.Args.Length == 4) bounds.Children.Add(Part(3, size * .68));
                    bounds.Children.Add(Label("∫", size * 1.55));
                    if (n.Args.Length == 4) bounds.Children.Add(Part(2, size * .68));
                    result = Row(bounds, Part(0), Label(" d(", size), Part(1, placeholder: "?"), Label(")", size)); break;
                case "call" when n.Text == "piecewise" && n.Args.Length >= 3 && n.Args.Length % 2 == 1:
                    var cases = new StackPanel();
                    for (int i = 0; i < n.Args.Length - 1; i += 2)
                        cases.Children.Add(Row(Part(i + 1), Label("   if ", size), Part(i)));
                    cases.Children.Add(Row(Part(n.Args.Length - 1), Label("   otherwise", size)));
                    var brace = new Viewbox { Stretch = Stretch.Fill, Width = size * .6, Child = Label("{", size) };
                    result = Row(brace, cases); break;
                case "call" when MatrixGrid.Shape(n, out int matrixRows, out int matrixColumns):
                    var matrixGrid = new Grid();
                    int shownRows = Math.Min(matrixRows, MatrixGrid.PreviewRows), shownCols = Math.Min(matrixColumns, MatrixGrid.PreviewColumns);
                    for (int c = 0; c < shownCols; c++) matrixGrid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
                    for (int r = 0; r < shownRows; r++)
                    {
                        matrixGrid.RowDefinitions.Add(new() { Height = GridLength.Auto });
                        for (int c = 0; c < shownCols; c++)
                        {
                            var cell = Part(MatrixGrid.CellOffset(n) + r * matrixColumns + c);
                            cell.HorizontalAlignment = HorizontalAlignment.Center;
                            var frame = new Border { Child = cell, BorderBrush = Brushes.LightSlateGray,
                                BorderThickness = new Thickness(.4), Padding = new Thickness(4,1,4,1) };
                            Grid.SetRow(frame,r); Grid.SetColumn(frame,c); matrixGrid.Children.Add(frame);
                        }
                    }
                    if (matrixRows != shownRows || matrixColumns != shownCols)
                    {
                        matrixGrid.RowDefinitions.Add(new() { Height = GridLength.Auto });
                        var caption = Label($"… {matrixRows} × {matrixColumns}", size * .72);
                        caption.HorizontalAlignment = HorizontalAlignment.Center;
                        Grid.SetRow(caption,shownRows); Grid.SetColumnSpan(caption,shownCols); matrixGrid.Children.Add(caption);
                    }
                    result = Fence("[", matrixGrid, "]", size); break;
                case "call" when n.Text == "sqrt" && n.Args.Length == 1:
                    result = Row(Label("√", size * 1.25), new Border { Child = Part(0), BorderBrush = Brushes.Black, BorderThickness = new Thickness(0, 1, 0, 0) }); break;
                case "call":
                    var args = Row();
                    int count = n.Text == "log" && n.Args.Length == 2 ? 1 : n.Args.Length;
                    for (int i = 0; i < count; i++) { if (i > 0) args.Children.Add(Label(", ", size)); args.Children.Add(Part(i)); }
                    var fun = Row(Label(n.Text, size));
                    if (count < n.Args.Length) { var sub = Part(1, Math.Max(11, size * .72)); sub.Margin = new Thickness(0, size * .55, 0, 0); fun.Children.Add(sub); }
                    fun.Children.Add(Fence("(", args, ")", size)); result = fun; break;
                default:
                    var symbol = n.Op switch { "*" => "·", "-" => "−", ":=" => "≔", "xor" => "^", "<=" => "≤", ">=" => "≥", "!=" => "≠", "and" => "∧", "==" => "=", _ => n.Op };
                    result = Row(Part(0, precedence: rank), Label(" " + symbol + " ", size), Part(1, precedence: rank + 1)); break;
            }
            if (rank < parent) result = Fence("(", result, ")", size);
            var border = new Border
            {
                Tag = path,
                Child = result,
                Background = pick != null && selection != null && path.SequenceEqual(selection)
                ? new SolidColorBrush(Color.FromRgb(217, 236, 248)) : Brushes.Transparent,
                Padding = new Thickness(.5),
                VerticalAlignment = VerticalAlignment.Center
            };
            if (pick != null) border.MouseLeftButtonDown += (_, e) => { e.Handled = true; pick(path, e.ClickCount >= 2); };
            return border;
        }
        return Draw(root, [], 20);
    }
}
