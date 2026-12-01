using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Text.RegularExpressions;
using Worksheet.Core;

namespace Worksheet.Wpf;

internal sealed class EntryBox : TextBox
{
    private readonly ListBox list = new() { MaxHeight = 220, MinWidth = 230 };
    private readonly Popup popup = new() { AllowsTransparency = true, StaysOpen = true };
    private readonly bool unitsOnly;
    private bool replacing;
    private int start;
    public EntryBox(string source, bool unitsOnly = false)
    {
        this.unitsOnly = unitsOnly;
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
        var before = Text[..Math.Clamp(CaretIndex, 0, Text.Length)];
        var match = Regex.Match(before, @"(?<![\w@$])[@$]?(?<word>[\p{L}_°%][\p{L}\d₀-₉_°]*)$");
        if (!match.Success) { popup.IsOpen = false; return; }
        start = match.Index;
        var items = Catalog.Find(match.Groups["word"].Value).Where(u => !unitsOnly || !u.Constant).Take(24).ToArray();
        list.ItemsSource = items; list.SelectedIndex = items.Length > 0 ? 0 : -1;
        popup.IsOpen = items.Length > 0;
    }
    private void Complete(bool variable)
    {
        if (list.SelectedItem is not Unit u) return;
        int end = Math.Clamp(CaretIndex, start, Text.Length);
        var chosen = variable ? "$" + Text[start..end].TrimStart('$', '@') : unitsOnly ? u.Symbol : "@" + u.Id;
        replacing = true;
        Select(start, end - start); SelectedText = chosen; Select(start + chosen.Length, 0);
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
