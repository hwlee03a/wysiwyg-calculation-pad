using System.Diagnostics;
using System.Windows.Controls;
using Worksheet.Core;
using Worksheet.Wpf;

internal sealed partial class WpfEditorChecks
{
    internal static void RunExamples()
    {
        var window = new MainWindow();
        window.Show();
        var ui = new WpfEditorChecks(window);
        var entries = WorksheetExamples.All;
        var menu = ui.Menu("E_xamples");
        Require(menu.Items.OfType<MenuItem>().Select(i => i.Header.ToString())
            .SequenceEqual(entries.Select(e => e.Title)), "The Examples menu does not match the catalog.");
        foreach (var entry in entries)
        {
            ui.Click("E_xamples", entry.Title);
            // A distinctive note identifies the open document. A calculated value or plot
            // verifies that opening scheduled the ordinary WPF rendering and calculation path.
            var source = WorksheetExamples.Open(entry);
            var heading = source.Ordered().First(r => r.Kind == "Note" && r.Text.Length > 0).Text;
            var calculated = Calculation.Run(source);
            var expected = source.Ordered().Last(r => r.Kind == "Math" &&
                calculated.TryGetValue(r.Id, out var result) && !result.Failed && result.Primitive == null && r.ShouldShowResult(result));
            string answer = calculated[expected.Id].Display;
            var watch = Stopwatch.StartNew();
            while (true)
            {
                ui.Pump();
                var labels = AdvancedVisuals<TextBlock>(ui.Paper).Select(t => t.Text).ToHashSet();
                if (labels.Contains(heading) && labels.Contains(answer) &&
                    AdvancedVisuals<Image>(ui.Paper).Count(i => i.Source != null) >= source.Regions.Count(r => r.Kind == "DataPlot")) break;
                if (watch.Elapsed.TotalSeconds > 20)
                    throw new InvalidOperationException($"Opening {entry.Title} did not display its note, result or plots.");
                Thread.Sleep(10);
            }
            if (entry.FileName == "EquationSolving.wmws") ui.CheckSolverExample();
        }
        window.Close();
        Console.WriteLine("PASS  WPF Examples menu, rendered results and plots");
    }
}
