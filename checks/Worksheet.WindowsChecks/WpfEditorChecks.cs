using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Worksheet.Core;
using Worksheet.Core.Units;
using Worksheet.Wpf;

internal sealed partial class WpfEditorChecks(MainWindow window)
{
    private Canvas Paper => (Canvas)window.FindName("Paper");
    private TextBox Editor => Paper.Children.OfType<TextBox>().Single();

    private void Pump() => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private void Type(UIElement target, string text)
    {
        target.Focus();
        foreach (char c in text)
            TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, target, c.ToString()));
        Pump();
    }

    private void Press(UIElement target, Key key)
    {
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), Environment.TickCount, key)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(args);
        if (!args.Handled)
        {
            args.RoutedEvent = Keyboard.KeyDownEvent;
            target.RaiseEvent(args);
        }
        Pump();
    }

    private MenuItem Menu(params string[] path)
    {
        ItemsControl container = (Menu)window.FindName("Menus");
        foreach (string title in path)
            container = container.Items.OfType<MenuItem>().Single(m => Equals(m.Header, title));
        return (MenuItem)container;
    }

    private void Click(params string[] path)
    {
        Menu(path).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Pump();
    }

    private TextBox Add()
    {
        var toolbar = (WrapPanel)window.FindName("Tools");
        toolbar.Children.OfType<Button>().Single(b => Equals(b.Content, "Math")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Pump();
        return Editor;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    internal static void Run()
    {
        var fixture = Sheet.Blank() with { Regions = [
            new() { Y = 10, Formula = FormulaParser.ParseInteractive("load_{in}:=3 m") },
            new() { Y = 60, Formula = FormulaParser.ParseInteractive("load_{out}:=4 m") },
            new() { Y = 110, Kind = "Note", Text = "검산" },
            new() { Y = 160, Formula = FormulaParser.ParseInteractive("[{(6///3)}]") }
        ] };
        string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wmws");
        try
        {
            // The web host uses this stream entry point for downloaded .wmws files.
            using (var output = File.Create(file)) SheetFile.Write(fixture, output);
            var window = new MainWindow();
            window.Show();
            window.Activate();
            var test = new WpfEditorChecks(window);
            window.OpenPath(file);
            test.Pump();
            test.Exercise(file, fixture);
            window.Close();
        }
        finally { File.Delete(file); }
    }

    private void Exercise(string file, Sheet fixture)
    {
        var power = Add();
        Type(power, "e^");
        Press(power, Key.Space);
        Type(Editor, "2");
        Press(Editor, Key.Enter);

        var bits = Add();
        Type(bits, "5");
        Press(bits, Key.Enter);
        Type(Paper, "^");
        Type(Editor, "3");
        Press(Editor, Key.Enter);

        var name = Add();
        Type(name, "mass");
        Click("_Insert", "Subscript (variable name)");
        Type(Editor, "dry");
        Press(Editor, Key.Right);
        Type(Editor, ":=7");
        Press(Editor, Key.Enter);

        var both = Add();
        Type(both, "T");
        Click("_Insert", "Superscript and subscript (variable name)");
        Press(Editor, Key.Down);
        Press(Editor, Key.Up);
        Press(Editor, Key.Right);
        Type(Editor, ":=9");
        Press(Editor, Key.Enter);

        var variable = Add();
        Type(variable, "lo");
        Press(variable, Key.Down);
        Press(variable, Key.Up);
        Press(variable, Key.Tab);
        Require(variable.Text == "$load_{in}", "Declared variable completion failed: " + variable.Text);
        Click("_Insert", "Power");
        Type(Editor, "3");
        Press(Editor, Key.Enter);

        foreach (string style in new[] { "Stacked", "Skewed", "Inline" })
        {
            var division = Add();
            Type(division, "(2+4)//(1+2)");
            division.SelectAll();
            Click("_Insert", "Fraction", style);
            Press(Editor, Key.Enter);
        }
        foreach (string shape in new[] { "Parentheses", "Square brackets", "Braces" })
        {
            var group = Add();
            Type(group, "2+4");
            group.SelectAll();
            Click("_Insert", "Brackets", shape);
            Press(Editor, Key.Enter);
        }
        Click("_File", "Save");

        using var input = File.OpenRead(file);
        var saved = SheetFile.Read(input, ".wmws");
        Require(saved.DocumentId == fixture.DocumentId &&
            saved.Regions.Take(4).Select(r => r.Id).SequenceEqual(fixture.Regions.Select(r => r.Id)) &&
            saved.Regions[2].Text == "검산" && saved.Regions[3].Formula.Source() == fixture.Regions[3].Formula.Source(),
            "Saving in the Windows editor changed the imported worksheet.");
        var rows = saved.Regions.Skip(4).ToArray();
        Require(rows.Length == 11, "Missing inserted regions.");
        var values = Calculation.Run(saved);
        Require(rows[0].Formula.Op == "^" && Math.Abs((values[rows[0].Id].Value?.Value ?? double.NaN) - Math.Exp(2)) < 1e-12, "Keyboard power did not yield e².");
        Require(rows[1].Formula.Op == "xor" && values[rows[1].Id].Display == "6", "Baseline caret did not yield integer XOR.");
        Require(rows[2].Formula.A.Text == "mass_{dry}" && rows[3].Formula.A.Text == "T^{}_{}", "Script names lost their slot identity.");
        Require(rows[4].Formula.A.Text == "load_{in}" && values[rows[4].Id].Value is { Value: 27 } volume && volume.Dim == Dimension.LengthBase.Pow(3), "Declared variable power lost its value.");
        Require(rows.Skip(5).Select(r => r.Formula.Op).SequenceEqual(["frac", "skew", "/", "round", "square", "brace"]),
            "Insert did not preserve the requested fraction or bracket shape.");
        Require(rows.Skip(5).Take(3).All(r => values[r.Id].Display == "2") &&
            rows.Skip(8).All(r => values[r.Id].Display == "6"), "Changing a display style altered the operands.");

        foreach (var header in new[] { "Power", "Subscript (variable name)", "Superscript and subscript (variable name)" })
            Require(!string.IsNullOrWhiteSpace(Menu("_Insert", header).InputGestureText), $"Missing key hint for {header}.");
        Console.WriteLine("PASS  WPF routed text and keyboard power/XOR, named scripts, variable completion, menus and stream-file round trip");
    }
}
