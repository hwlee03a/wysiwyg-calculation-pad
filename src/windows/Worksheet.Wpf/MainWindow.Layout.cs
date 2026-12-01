using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Worksheet.Core;

namespace Worksheet.Wpf;

public partial class MainWindow
{
    private const int DefaultSidebarWidth = 275;
    private readonly ComboBox layoutZoom = new()
    {
        IsEditable = true, IsTextSearchEnabled = false, Width = 80, Margin = new Thickness(3),
        VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Choose a zoom or enter 25–400%."
    };
    private double zoomPercent = WorksheetZoom.Default;

    private void AddLayoutTools()
    {
        Tools.Children.Add(new TextBlock { Text = "Zoom", Margin = new Thickness(8, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center });
        AutomationProperties.SetName(layoutZoom, "Worksheet zoom");
        foreach (int preset in WorksheetZoom.Presets) layoutZoom.Items.Add(preset + "%");
        layoutZoom.Text = "100%";
        layoutZoom.SelectionChanged += (_, _) =>
        {
            if (layoutZoom.SelectedItem is string preset) ApplyZoom(preset);
        };
        layoutZoom.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            if (e.Key == Key.Enter) ApplyZoom(layoutZoom.Text);
            else ApplyZoom("");
            layoutZoom.IsDropDownOpen = false;
            e.Handled = true;
        };
        layoutZoom.LostKeyboardFocus += (_, _) =>
        {
            if (!layoutZoom.IsKeyboardFocusWithin) ApplyZoom(layoutZoom.Text);
        };
        Tools.Children.Add(layoutZoom);

        SizeChanged += (_, _) => MatrixDock.MaxWidth = Math.Max(200, ActualWidth - 300);
        SidebarDivider.DragDelta += (_, e) => ResizeSidebar(MatrixDock.ActualWidth - e.HorizontalChange);
        SidebarDivider.KeyDown += (_, e) =>
        {
            double width = e.Key switch
            {
                Key.Left => MatrixDock.ActualWidth + 16, Key.Right => MatrixDock.ActualWidth - 16,
                Key.Home => 200, Key.End => MatrixDock.MaxWidth, _ => double.NaN
            };
            if (double.IsNaN(width)) return;
            ResizeSidebar(width);
            e.Handled = true;
        };
    }

    private void ApplyZoom(string text)
    {
        if (double.TryParse(text.Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
            && WorksheetZoom.IsValid(value))
        {
            zoomPercent = Math.Round(value, 2);
            Paper.LayoutTransform = new ScaleTransform(zoomPercent / 100, zoomPercent / 100);
        }
        layoutZoom.Text = zoomPercent.ToString("0.##", CultureInfo.CurrentCulture) + "%";
    }

    private void ResizeSidebar(double width) => MatrixDock.Width = Math.Clamp(width, 200, MatrixDock.MaxWidth);

    private void ResetViewLayout()
    {
        ApplyZoom("100");
        ResizeSidebar(DefaultSidebarWidth);
    }
}
