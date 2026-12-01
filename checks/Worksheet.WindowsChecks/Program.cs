using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Xps.Packaging;
using Worksheet.Core;
using Worksheet.Wpf;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var app = new Application();
        // Construct the real window, load its resources and use the normal command handlers.
        Application.ResourceAssembly ??= typeof(App).Assembly;
        var window = new MainWindow();
        window.Show();
        window.UpdateLayout();
        var toolbar = (WrapPanel)window.FindName("Tools");
        var math = toolbar.Children.OfType<Button>().Single(b => Equals(b.Content, "Math"));
        window.OpenPath(Path.Combine(AppContext.BaseDirectory, "Examples", "Pressure.sm"));
        var paper = (Canvas)window.FindName("Paper");
        void WaitFor(Func<bool> predicate)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (!predicate())
            {
                if (timer.Elapsed.TotalSeconds > 15) throw new Exception("Timed out waiting for worksheet input or evaluation.");
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); Thread.Sleep(10);
            }
        }
        void KeyEvent(UIElement target, Key key, RoutedEvent evt)
        {
            target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), Environment.TickCount, key) { RoutedEvent = evt });
        }
        bool HasText(string value) => Children<TextBlock>(paper).Any(t => t.Text == value);
        WaitFor(() => HasText("1 MPa"));
        var number = Children<TextBlock>(paper).Single(t => t.Text == "20");
        ((Border)number.Parent).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        KeyEvent(window, Key.F2, Keyboard.PreviewKeyDownEvent);
        var denominator = paper.Children.OfType<TextBox>().Single();
        denominator.Text = "40";
        WaitFor(() => HasText("0.5 MPa"));
        KeyEvent(denominator, Key.Enter, Keyboard.KeyDownEvent);
        var editMenu = ((Menu)window.FindName("Menus")).Items.OfType<MenuItem>().Single(m => Equals(m.Header, "_Edit"));
        editMenu.Items.OfType<MenuItem>().Single(m => Equals(m.Header, "Undo")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        WaitFor(() => HasText("1 MPa"));
        Console.WriteLine("PASS  Imported worksheet, inline operand edit, live result and undo");
        math.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var box = paper.Children.OfType<TextBox>().Single();
        box.Text = "m"; box.CaretIndex = 1;
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        KeyEvent(box, Key.Down, Keyboard.PreviewKeyDownEvent);
        KeyEvent(box, Key.Tab, Keyboard.PreviewKeyDownEvent);
        if (box.Text != "@mm") throw new Exception("Unit completion did not insert millimeters: " + box.Text);
        box.Text = "m"; box.CaretIndex = 1;
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        KeyEvent(box, Key.Escape, Keyboard.PreviewKeyDownEvent);
        if (box.Text != "$m") throw new Exception("Escape did not preserve the variable.");
        Console.WriteLine("PASS  Unit completion with Down/Tab and variable with Escape");
        box.Text = "1 year + 1 month";
        box.CaretIndex = box.Text.Length;
        WaitFor(() => HasText("34 186 698 s"));
        KeyEvent(box, Key.Tab, Keyboard.PreviewKeyDownEvent);
        if (box.Text != "1 year + 1 @mo") throw new Exception("Month completion did not insert the unit: " + box.Text);
        Console.WriteLine("PASS  Year and month entry, conversion to seconds and month completion");
        box.Text = "1 MPa";
        var note = toolbar.Children.OfType<Button>().Single(b => Equals(b.Content, "Note"));
        note.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var memo = paper.Children.OfType<TextBox>().Single();
        memo.Text = "한글 메모";
        math.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (!Children<TextBlock>(paper).Any(t => t.Text=="1 000 000 Pa"))
        {
            if (timer.Elapsed.TotalSeconds > 15) throw new Exception("Timed out waiting for the edited worksheet to recalculate.");
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Thread.Sleep(10);
        }
        if (!Children<TextBlock>(paper).Any(t => t.Text == "한글 메모")) throw new Exception("Missing Unicode note.");
        Console.WriteLine("PASS  WPF app commands, calculation and Unicode note editing");
        var sheet = Sheet.Blank() with
        {
            Regions = [
            new(){X=10,Y=10,Formula=FormulaParser.Parse("p:=1 @MPa")},
            new(){X=10,Y=100,Formula=FormulaParser.Parse("{p//(1+2)}"),Unit="kN"},
            new(){Kind="Note",X=12,Y=160,Text="검산 · Pressure"},
            new(){Kind="Surface",X=10,Y=240,Formula=FormulaParser.Parse("sin(x)*cos(y)"),Camera=new(25,44,3.1)},
            new(){X=10,Y=1150,Formula=FormulaParser.Parse("log(8,2)")}]
        };
        var values = Calculation.Run(sheet);
        if (values.Values.Any(a => a.Failed)) throw new Exception("Invalid print fixture.");
        var doc = SheetPrint.Pages(sheet, values, 794, 1123);
        if (doc.Pages.Count != 2) throw new Exception("Expected two print pages.");
        var output = args.Length > 0 ? args[0] : "worksheet.xps";
        using (var xps = new XpsDocument(output, FileAccess.Write))
            XpsDocument.CreateXpsDocumentWriter(xps).Write(doc.DocumentPaginator);
        using (var xps = new XpsDocument(output, FileAccess.Read))
        {
            var paginator = xps.GetFixedDocumentSequence().DocumentPaginator;
            paginator.ComputePageCount();
            if (paginator.PageCount != 2) throw new Exception("XPS did not preserve both pages.");
        }
        Console.WriteLine("PASS  Two-page WPF print document with a rotated surface");
        WpfRenderChecks.Run();
        WpfEditorChecks.Run();
        WpfMatrixChecks.Run();
        WpfEditorChecks.RunAdvanced();
        WpfEditorChecks.RunExamples();
        if (args.Length > 1)
        {
            PdfSpool.Print(output, args[1]);
            Console.WriteLine("PASS  Microsoft Print to PDF");
        }
        // Shutdown without the user's unsaved-changes dialog in the interactive window.
        Environment.Exit(0);
    }
    private static IEnumerable<T> Children<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T t) yield return t;
            foreach (var nested in Children<T>(child)) yield return nested;
        }
    }
}
