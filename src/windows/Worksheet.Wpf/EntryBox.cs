using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Worksheet.Core;

namespace Worksheet.Wpf;

internal sealed class EntryBox : TextBox
{
    private readonly ListBox list = new() { MaxHeight = 220, MinWidth = 230 };
    private readonly Popup popup = new() { AllowsTransparency = true, StaysOpen = true };
    private readonly bool unitsOnly;
    private readonly Func<string, IEnumerable<string>>? variables;
    private bool replacing;
    private (int Start, int Length, string Prefix) token;

    public EntryBox(string source, bool unitsOnly = false, Func<string, IEnumerable<string>>? variables = null)
    {
        this.unitsOnly = unitsOnly; this.variables = variables;
        Text = source; MinWidth = 80; FontSize = 17; Padding = new Thickness(3);
        popup.PlacementTarget = this; popup.Placement = PlacementMode.Bottom; popup.Child = list;
        list.Focusable = false;
        list.PreviewMouseLeftButtonUp += (_, e) => { if (list.SelectedItem != null) { Complete(false); e.Handled = true; } };
        TextChanged += (_, _) => { if (!replacing) Dispatcher.BeginInvoke(Suggest, System.Windows.Threading.DispatcherPriority.Input); };
        LostKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(() => { if (!IsKeyboardFocusWithin && !list.IsMouseOver) popup.IsOpen = false; });
        Unloaded += (_, _) => popup.IsOpen = false;
    }

    private void Suggest()
    {
        if (replacing || !IsKeyboardFocused) return;
        token = ExpressionEdit.CompletionToken(Text, CaretIndex);
        list.Items.Clear();
        if (token.Prefix.Length > 0)
        {
            foreach (var name in variables?.Invoke(token.Prefix) ?? [])
            {
                var row = MathView.Row();
                row.Children.Add(MathView.Name(name, 16, true));
                row.Children.Add(new TextBlock { Text = "   Variable", VerticalAlignment = VerticalAlignment.Center });
                list.Items.Add(new ListBoxItem { Content = row, Tag = "$" + name });
            }
            foreach (var u in Catalog.Find(token.Prefix).Where(u => !unitsOnly || !u.Constant))
            {
                var row = MathView.Row();
                row.Children.Add(new TextBlock { Text = u.Symbol, FontWeight = FontWeights.Bold, Foreground = Brushes.SteelBlue });
                row.Children.Add(new TextBlock { Text = $"   {u.Name} · {(u.Constant ? "Constant" : "Unit")}", ToolTip = u.ToString() });
                list.Items.Add(new ListBoxItem { Content = row, Tag = unitsOnly ? u.Symbol : "@" + u.Id });
            }
        }
        list.SelectedIndex = list.Items.Count > 0 ? 0 : -1;
        popup.IsOpen = list.Items.Count > 0;
    }

    private void Complete(bool forceVariable)
    {
        if (list.SelectedItem is not ListBoxItem { Tag: string chosen }) return;
        var current = ExpressionEdit.CompletionToken(Text, CaretIndex);
        if (current != token) { popup.IsOpen = false; return; }
        if (forceVariable) chosen = "$" + Text.Substring(token.Start, token.Length).TrimStart('$', '@');
        replacing = true;
        Select(token.Start, token.Length); SelectedText = chosen; Select(token.Start + chosen.Length, 0);
        popup.IsOpen = false; replacing = false;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (popup.IsOpen)
        {
            if (e.Key is Key.Up or Key.Down)
            {
                list.SelectedIndex = Math.Clamp(list.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, list.Items.Count - 1);
                list.ScrollIntoView(list.SelectedItem); e.Handled = true; return;
            }
            if (e.Key is Key.Enter or Key.Tab || (e.Key == Key.Escape && !unitsOnly))
            { Complete(e.Key == Key.Escape); e.Handled = true; return; }
            if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; return; }
        }
        base.OnPreviewKeyDown(e);
    }
}
