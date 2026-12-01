using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Worksheet.Core;

namespace Worksheet.Wpf;

public partial class MainWindow
{
    private void InsertIntegral()
    {
        if (!Finish()) return;
        if (Current?.Kind != "Math") Add("Math");
        if (!Finish() || Current is not { Kind: "Math" } r) return;
        var integrand = ExpressionEdit.At(r.Formula, path);
        var next = ExpressionEdit.Replace(r.Formula, path, AdvancedToolsForm.IntegralTemplate(integrand));
        path = [.. path, integrand.Op == "hole" ? 0 : 1];
        Change(sheet.Replace(r with { Formula = next }));
        Paper.Focus();
    }

    private void AdvancedTool(AdvancedToolsForm.Tool tool)
    {
        if (!Finish()) return;
        var current = Current is { Kind: "Math" } math ? math : null;
        var target = current == null ? Array.Empty<int>() : AdvancedToolsForm.FindTarget(current.Formula, path, tool);
        var selectedNode = current == null ? new Expr("hole", "?") : ExpressionEdit.At(current.Formula, target);
        var dialog = new AdvancedToolsWindow(this, new AdvancedToolsForm(tool, selectedNode));
        if (dialog.ShowDialog() != true || dialog.Value is not {} value) return;
        if (current == null) Add("Math");
        if (!Finish() || Current is not { Kind: "Math" } r) return;
        var bound = ExpressionEdit.Bind(sheet, r, target, value);
        path = target;
        Change(sheet.Replace(r with { Formula = ExpressionEdit.Replace(r.Formula, target, bound) }));
        Paper.Focus();
    }

    private void ResultPresentation()
    {
        if (!Finish() || Current is not { Kind: "Math" } region) return;
        var window = AdvancedToolsWindow.Dialog(this, "Result presentation");
        var panel = new StackPanel { Margin = new Thickness(16) };
        var modes = new ComboBox { ItemsSource = new[] { "General", "Fixed", "Scientific", "Engineering" }, SelectedItem = region.ResultFormat };
        AdvancedToolsWindow.Label(panel, "Result format", modes);
        var digits = new TextBox { Text = region.Digits.ToString() };
        AdvancedToolsWindow.Label(panel, "Digits", digits);
        var substitutions = new CheckBox { Content = "Show substitution", IsChecked = region.ShowSubstitution, Margin = new Thickness(0, 8, 0, 4) };
        panel.Children.Add(substitutions);
        var error = new TextBlock();
        panel.Children.Add(error);
        int count = region.Digits;
        AdvancedToolsWindow.Buttons(window, panel, "Apply", () =>
        {
            if (!int.TryParse(digits.Text, out count) || count is < 0 or > 15)
            { error.Text = "Enter a digit count from 0 to 15."; return; }
            window.DialogResult = true;
        });
        window.Content = panel;
        if (window.ShowDialog() == true)
            Change(sheet.Replace(region with { ResultFormat = (string)modes.SelectedItem, Digits = count, ShowSubstitution = substitutions.IsChecked == true }));
    }
}

internal sealed class AdvancedToolsWindow : Window
{
    internal Expr? Value { get; private set; }
    private readonly AdvancedToolsForm form;
    private readonly StackPanel fields = new();
    private readonly TextBlock message = new() { TextWrapping = TextWrapping.Wrap };
    internal AdvancedToolsWindow(Window owner, AdvancedToolsForm form)
    {
        this.form = form;
        Owner = owner;
        Title = form.Operation.Label;
        Width = 430;
        MaxHeight = 690;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(16) };
        if (form.Operation.Methods.Length > 1)
        {
            var methods = new ComboBox { ItemsSource = form.Operation.Methods, DisplayMemberPath = "Label", SelectedItem = form.Selected };
            Label(panel, "Method", methods);
            methods.SelectionChanged += (_, _) => { form.SetMethod((AdvancedToolsForm.Method)methods.SelectedItem); RenderFields(); };
        }
        panel.Children.Add(fields);
        panel.Children.Add(message);
        Buttons(this, panel, "Insert expression", () =>
        {
            try { Value = form.Build(); DialogResult = true; }
            catch (MathError e) { message.Text = e.Message; }
        });
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        RenderFields();
    }

    internal static Window Dialog(Window owner, string title) => new()
    {
        Owner = owner, Title = title, Width = 380, SizeToContent = SizeToContent.Height,
        WindowStartupLocation = WindowStartupLocation.CenterOwner
    };
    internal static void Label(Panel panel, string label, UIElement input)
    {
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 6, 0, 2) });
        AutomationProperties.SetName(input, label);
        panel.Children.Add(input);
    }
    internal static void Buttons(Window window, Panel panel, string submit, Action apply)
    {
        var row = MathView.Row();
        var ok = new Button { Content = submit, IsDefault = true, Margin = new Thickness(0, 8, 6, 0), Padding = new Thickness(8, 3, 8, 3) };
        ok.Click += (_, _) => apply();
        row.Children.Add(ok);
        row.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(0, 8, 0, 0), Padding = ok.Padding });
        panel.Children.Add(row);
    }
    private void RenderFields()
    {
        fields.Children.Clear();
        void Input(string label, string current, Action<string> set)
        {
            var box = new TextBox { Text = current };
            box.TextChanged += (_, _) => set(box.Text);
            Label(fields, label, box);
        }
        if (form.Selected.Call == "piecewise")
        {
            Input("Function definition (optional)", form.FunctionDefinition, v => form.FunctionDefinition = v);
            for (int i = 0; i < form.Branches.Count; i++)
            {
                var branch = form.Branches[i];
                Input($"Condition {i + 1}", branch.Condition, v => branch.Condition = v);
                Input($"Value {i + 1}", branch.Value, v => branch.Value = v);
                var remove = new Button { Content = $"Remove case {i + 1}", IsEnabled = form.Branches.Count > 1, HorizontalAlignment = HorizontalAlignment.Left };
                remove.Click += (_, _) => { form.Branches.Remove(branch); RenderFields(); };
                fields.Children.Add(remove);
            }
            var add = new Button { Content = "Add case", HorizontalAlignment = HorizontalAlignment.Left };
            add.Click += (_, _) => { form.Branches.Add(new("?", "?")); RenderFields(); };
            fields.Children.Add(add);
        }
        foreach (var field in form.Selected.Fields)
            Input(field.Label, form.Values[field.Label], v => form.Values[field.Label] = v);
        if (form.Selected.Fields.Any(f => f.Vector))
            fields.Children.Add(new TextBlock { Text = "Separate entries in each list with commas." });
    }
}
