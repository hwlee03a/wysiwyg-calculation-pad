using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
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
        var app=new App();
        // Construct the real window, load its resources and use the normal command handlers.
        app.InitializeComponent();
        var window=new MainWindow();
        window.Show();
        window.UpdateLayout();
        var toolbar=(WrapPanel)window.FindName("Tools");
        var math=toolbar.Children.OfType<Button>().Single(b=>Equals(b.Content,"Math"));
        math.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var paper=(Canvas)window.FindName("Paper");
        var box=paper.Children.OfType<TextBox>().Single();
        box.Text="1 MPa";
        var note=toolbar.Children.OfType<Button>().Single(b=>Equals(b.Content,"Note"));
        note.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var memo=paper.Children.OfType<TextBox>().Single();
        memo.Text="한글 메모";
        math.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var timer=System.Diagnostics.Stopwatch.StartNew();
        while(!Children<TextBlock>(paper).Any(t=>t.Text.Contains("1E+06 Pa") || t.Text.Contains("1000000 Pa")))
        {
            if(timer.Elapsed.TotalSeconds>15)throw new Exception("Timed out waiting for the edited worksheet to recalculate.");
            window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
            Thread.Sleep(10);
        }
        if(!Children<TextBlock>(paper).Any(t=>t.Text=="한글 메모"))throw new Exception("Missing Unicode note.");
        Console.WriteLine("PASS  WPF app commands, calculation and Unicode note editing");
        var sheet=Sheet.Blank() with {Regions=[
            new(){X=10,Y=10,Formula=FormulaParser.Parse("p:=1 @MPa")},
            new(){X=10,Y=100,Formula=FormulaParser.Parse("{p//(1+2)}"),Unit="kN"},
            new(){Kind="Note",X=12,Y=160,Text="검산 · Pressure"},
            new(){Kind="Surface",X=10,Y=240,Formula=FormulaParser.Parse("sin(x)*cos(y)"),Camera=new(25,44,3.1)},
            new(){X=10,Y=1150,Formula=FormulaParser.Parse("log(8,2)")}]};
        var values=Calculation.Run(sheet);
        if(values.Values.Any(a=>a.Failed))throw new Exception("Invalid print fixture.");
        var doc=SheetPrint.Pages(sheet,values,794,1123);
        if(doc.Pages.Count!=2)throw new Exception("Expected two print pages.");
        var output=args.Length>0?args[0]:"worksheet.xps";
        using(var xps=new XpsDocument(output,FileAccess.Write))
            XpsDocument.CreateXpsDocumentWriter(xps).Write(doc.DocumentPaginator);
        using(var xps=new XpsDocument(output,FileAccess.Read))
        {
            var paginator=xps.GetFixedDocumentSequence().DocumentPaginator;
            paginator.ComputePageCount();
            if(paginator.PageCount!=2)throw new Exception("XPS did not preserve both pages.");
        }
        Console.WriteLine("PASS  Two-page WPF print document with a rotated surface");
        if(args.Length>1)
        {
            PdfSpool.Print(output,args[1]);
            Console.WriteLine("PASS  Microsoft Print to PDF");
        }
        // Shutdown without the user's unsaved-changes dialog in the interactive window.
        Environment.Exit(0);
    }
    private static IEnumerable<T> Children<T>(DependencyObject parent) where T:DependencyObject
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
        {
            var child=VisualTreeHelper.GetChild(parent,i);
            if(child is T t)yield return t;
            foreach(var nested in Children<T>(child))yield return nested;
        }
    }
}
