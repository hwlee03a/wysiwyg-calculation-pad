using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Worksheet.Wpf;

internal static class WpfMatrixChecks
{
    internal static void Run()
    {
        var window = new MainWindow();
        window.Show();
        window.Activate();
        var menu = (Menu)window.FindName("Menus");
        void Command(string group,string name) =>
            menu.Items.OfType<MenuItem>().Single(m => Equals(m.Header,group)).Items.OfType<MenuItem>()
                .Single(m => Equals(m.Header,name)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Command("_Insert","Matrix");
        window.UpdateLayout();
        var sidebar = (ScrollViewer)window.FindName("MatrixDock");
        var divider = (Thumb)window.FindName("SidebarDivider");
        var paper = (Canvas)window.FindName("Paper");
        var tools = (WrapPanel)window.FindName("Tools");
        var zoom = tools.Children.OfType<ComboBox>().Single();
        double defaultWidth = sidebar.ActualWidth;
        if (!divider.IsVisible) throw new Exception("Matrix sidebar divider is hidden.");
        divider.RaiseEvent(new DragDeltaEventArgs(-80, 0) { RoutedEvent = Thumb.DragDeltaEvent });
        var zoomEntry = (TextBox)zoom.Template.FindName("PART_EditableTextBox", zoom);
        Keyboard.Focus(zoomEntry);
        zoomEntry.Text = 137.5.ToString(System.Globalization.CultureInfo.CurrentCulture) + "%";
        zoomEntry.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Enter)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        window.UpdateLayout();
        if (Math.Abs(sidebar.ActualWidth - defaultWidth - 80) > 1)
            throw new Exception($"Dragging the dock divider gave {sidebar.ActualWidth} instead of {defaultWidth + 80}.");
        if (Math.Abs(paper.LayoutTransform.Value.M11 - 1.375) > .0001)
            throw new Exception($"Entering 137.5% gave scale {paper.LayoutTransform.Value.M11}; Zoom contains {zoom.Text}.");
        tools.Children.OfType<Button>().Single(b => Equals(b.Content, "Return to default layout"))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.UpdateLayout();
        if (Math.Abs(sidebar.ActualWidth - defaultWidth) > 1 || paper.LayoutTransform.Value.M11 != 1)
            throw new Exception("Reset did not restore the default worksheet layout.");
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
