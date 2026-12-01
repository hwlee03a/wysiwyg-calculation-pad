using System.Diagnostics;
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

internal sealed partial class WpfEditorChecks
{
    private static IEnumerable<T> AdvancedVisuals<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) yield return match;
            foreach (var value in AdvancedVisuals<T>(child)) yield return value;
        }
    }

    private void AdvancedDialog(string menu, string command, string submit, Action<Window> change)
    {
        Exception? failure = null;
        bool opened = false;
        window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            var dialog = window.OwnedWindows.OfType<Window>().SingleOrDefault(w => w.IsVisible);
            if (dialog == null) return;
            opened = true;
            try
            {
                dialog.UpdateLayout();
                change(dialog);
                AdvancedVisuals<Button>(dialog).Single(b => Equals(b.Content, submit))
                    .RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                if (dialog.IsVisible) throw new InvalidOperationException("Expected the dialog to accept its fields.");
            }
            catch (Exception e)
            {
                failure = e;
                if (dialog.IsVisible) dialog.DialogResult = false;
            }
        }));
        Click(menu, command);
        if (failure != null) throw new InvalidOperationException(command, failure);
        Require(opened, command + " did not open.");
    }

    private void CheckFractionalUnitPowers()
    {
        void Calculate(string source)
        {
            var editor = Add();
            editor.Text = source;
            Press(editor, Key.Enter);
        }

        void ExpectResult(string expected)
        {
            var timer = Stopwatch.StartNew();
            while (true)
            {
                Pump();
                if (AdvancedVisuals<TextBlock>(Paper).Any(label => label.Text == expected)) return;
                Require(timer.Elapsed.TotalSeconds < 20, $"Expected '{expected}' on the worksheet.");
                Thread.Sleep(10);
            }
        }

        Calculate("(4 m²)**(3/2)");
        ExpectResult("8 m³");
        Calculate("(4 m)**(3/2)");
        ExpectResult("8 m^(3/2)");
        AdvancedDialog("_Math", "Result unit…", "Apply",
            dialog => AdvancedVisuals<TextBox>(dialog).Single().Text = "cm^(3/2)");
        ExpectResult("8000 cm^(3/2)");

        Calculate("dn := 1 m");
        Calculate("ell := 1 m");
        const string kernel = "1/(u**2+v**2+ell**2)**(3/2)";
        Calculate($"dn/(4*π)*quad(quad({kernel},v,0 m,1 m),u,0 m,1 m)");
        ExpectResult("≈ 0.0416667");
    }

    internal static void RunAdvanced()
    {
        string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wmws");
        try
        {
            SheetFile.Save(Sheet.Blank(), file);
            var target = new MainWindow();
            target.Show();
            target.Activate();
            target.OpenPath(file);
            var check = new WpfEditorChecks(target);
            check.Add();
            check.Click("_Insert", "Integral");
            var integral = AdvancedVisuals<TextBlock>(check.Paper).Single(t => t.Text == "∫");
            Require(integral.IsVisible, "The integral must render on the paper.");
            var slots = AdvancedVisuals<Border>(check.Paper).Select(b => b.Tag).OfType<int[]>()
                .Where(p => p.Length == 1).Select(p => p[0]).ToHashSet();
            Require(slots.SetEquals(new[] { 0, 1, 2, 3 }), "Missing integral body, variable or limit slots.");
            // Select the whole integral and complete it through the method dialog.
            check.Click("_Edit", "Select parent");
            check.AdvancedDialog("_Insert", "Integral settings…", "Insert expression", dialog =>
            {
                void Fill(string name, string value) => AdvancedVisuals<TextBox>(dialog)
                    .Single(b => AutomationProperties.GetName(b) == name).Text = value;
                Fill("Integrand", "u");
                Fill("Variable", "u");
                Fill("Lower limit", "0");
                Fill("Upper limit", "2");
            });

            check.Add();
            check.AdvancedDialog("_Insert", "Equation solver…", "Insert expression", dialog =>
            {
                var method = AdvancedVisuals<ComboBox>(dialog).Single();
                method.SelectedItem = method.Items.OfType<AdvancedToolsForm.Method>().Single(m => m.Call == "bracket");
                dialog.UpdateLayout();
                foreach (var field in new[] { ("Residual or equation", "x-3"), ("Lower bound", "1"), ("Upper bound", "5") })
                    AdvancedVisuals<TextBox>(dialog).Single(b => AutomationProperties.GetName(b) == field.Item1).Text = field.Item2;
            });
            check.AdvancedDialog("_Math", "Result presentation…", "Apply", dialog =>
            {
                AdvancedVisuals<ComboBox>(dialog).Single().SelectedItem = "Fixed";
                AdvancedVisuals<TextBox>(dialog).Single().Text = "3";
                AdvancedVisuals<CheckBox>(dialog).Single().IsChecked = true;
            });
            foreach (var (integrand, upper) in new[]
            {
                ("1/sqrt(1+x**2)", ""), ("1/(x**2-1)", "0.5"), ("x**3*ln(1+x)", "1")
            })
            {
                check.Add();
                check.AdvancedDialog("_Insert", "Integral settings…", "Insert expression", dialog =>
                {
                    var method = AdvancedVisuals<ComboBox>(dialog).Single();
                    string call = upper.Length == 0 ? "primitive" : "exactint";
                    method.SelectedItem = method.Items.OfType<AdvancedToolsForm.Method>().Single(m => m.Call == call);
                    dialog.UpdateLayout();
                    void Fill(string name, string value) => AdvancedVisuals<TextBox>(dialog)
                        .Single(b => AutomationProperties.GetName(b) == name).Text = value;
                    Fill("Integrand", integrand);
                    if (upper.Length > 0)
                    {
                        Fill("Lower limit", "0");
                        Fill("Upper limit", upper);
                    }
                });
            }
            var timer = Stopwatch.StartNew();
            while (true)
            {
                check.Pump();
                var labels = AdvancedVisuals<TextBlock>(check.Paper).Select(t => t.Text.Trim()).ToHashSet();
                if (labels.Contains("+ C") && labels.Contains("≈ -0.549306") && labels.Contains("≈ 0.145833")) break;
                Require(timer.Elapsed.TotalSeconds < 20,
                    "Expected an indefinite primitive (+ C) and analytic results -0.549306 and 0.145833 on paper.");
                Thread.Sleep(10);
            }
            check.Click("_File", "Save");
            var sheet = SheetFile.Read(file);
            var rows = sheet.Ordered().ToArray();
            Require(rows.Select(r => r.Formula.Text).SequenceEqual(new[] { "integral", "bracket", "primitive", "exactint", "exactint" }),
                "Advanced menu output did not persist.");
            Require(Calculation.Run(sheet)[rows[0].Id].Display == "2", "The integrated expression must evaluate to 2.");
            Require(rows[1].ResultFormat == "Fixed" && rows[1].Digits == 3 && rows[1].ShowSubstitution,
                "Result presentation settings did not persist.");
            check.CheckFractionalUnitPowers();
            check.Click("_File", "Save");
            target.Close();
            Console.WriteLine("PASS  Advanced WPF workbench, integral slots, bracket controls and result presentation");
        }
        finally { File.Delete(file); }
    }
}
