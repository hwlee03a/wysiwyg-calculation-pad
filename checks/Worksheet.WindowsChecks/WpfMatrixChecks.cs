using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Worksheet.Wpf;

internal static class WpfMatrixChecks
{
    internal static void Run()
    {
        var window = new MainWindow();
        window.Show();
        var menu = (Menu)window.FindName("Menus");
        void Command(string group,string name) =>
            menu.Items.OfType<MenuItem>().Single(m => Equals(m.Header,group)).Items.OfType<MenuItem>()
                .Single(m => Equals(m.Header,name)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Command("_Insert","Matrix");
        window.UpdateLayout();
        var panel = (StackPanel)window.FindName("MatrixTools");
        var size = panel.Children.OfType<WrapPanel>().Single().Children.OfType<TextBox>().ToArray();
        TextBox[] Cells() => Descendants(panel).OfType<TextBox>().Where(x => x.ToolTip is string s && s.StartsWith("Cell ")).ToArray();
        var transfer = new DataObject(DataFormats.UnicodeText,"1\t2\t3\r\n4\t5\t6\r\n");
        Cells()[0].RaiseEvent(new DataObjectPastingEventArgs(transfer,false,DataFormats.UnicodeText));
        window.UpdateLayout();
        if (!Cells().Select(c => c.Text).SequenceEqual(["1","2","3","4","5","6"])) throw new Exception("Excel range did not form a 2 × 3 matrix.");
        size = panel.Children.OfType<WrapPanel>().Single().Children.OfType<TextBox>().ToArray();
        size[0].Text="3"; size[1].Text="2";
        panel.Children.OfType<Button>().Single(b => Equals(b.Content,"Resize matrix")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.UpdateLayout();
        if (!Cells().Select(c => c.Text).SequenceEqual(["1","2","4","5","0","0"])) throw new Exception("Matrix resize lost coordinates.");
        Command("_Edit","Undo");
        window.UpdateLayout();
        if (!Cells().Select(c => c.Text).SequenceEqual(["1","2","3","4","5","6"])) throw new Exception("Matrix undo did not restore the range.");
        window.Hide();
        Console.WriteLine("PASS  WPF matrix insert, Excel range, grid resize and undo");
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        for (int i=0; i<VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child=VisualTreeHelper.GetChild(node,i); yield return child;
            foreach (var part in Descendants(child)) yield return part;
        }
    }
}
