using System.Windows;
namespace Worksheet.Wpf;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow();
        window.Show();
        if (e.Args.Length == 1)
        {
            try { window.OpenPath(e.Args[0]); }
            catch (Exception error) { MessageBox.Show(window, error.Message, "Unable to open worksheet"); }
        }
    }
}
