using System.Windows;
using System.Windows.Controls;
using Worksheet.Core;

namespace Worksheet.Wpf;

internal sealed class DataPlotDialog : Window
{
    public DataPlotSettings? Result { get; private set; }

    public DataPlotDialog(Window owner, DataPlotSettings p)
    {
        Owner = owner; Title = "Data plot settings"; Width = 420; Height = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var fields = new StackPanel { Margin = new Thickness(14) };
        Content = new ScrollViewer { Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        TextBox Field(string label, string value)
        {
            fields.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 5, 0, 2) });
            var box = new TextBox { Text = value }; fields.Children.Add(box); return box;
        }
        ComboBox Choice(string label, string[] choices, string value)
        {
            fields.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 5, 0, 2) });
            var box = new ComboBox { ItemsSource = choices, SelectedItem = value }; fields.Children.Add(box); return box;
        }
        var source = Choice("Plot source", DataPlots.Sources, p.Source);
        var hint = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) };
        fields.Children.Add(hint);
        var table = Field("Data matrix", p.Table);
        var x = Field("X", p.X); var y = Field("Y", p.Y);
        var z = Field("Z (optional)", p.Z); var color = Field("Color (optional)", p.Color);
        var minimum = Field("t minimum", p.Minimum); var maximum = Field("t maximum", p.Maximum);
        var samples = Field("Plot samples", p.Samples.ToString());
        var style = Choice("Plot style", DataPlots.Styles, p.Style);
        var palette = Choice("Color scale", DataPlots.Palettes, p.Palette);
        void SourceChanged(bool reset)
        {
            var mode = (string)source.SelectedItem;
            hint.Text = mode switch
            {
                "Columns" => "Enter the matrix expression and 1-based column numbers.",
                "Vectors" => "Enter a row or column vector expression for each coordinate.",
                _ => "Enter scalar expressions using the sample variable t."
            };
            table.IsEnabled = mode == "Columns";
            minimum.IsEnabled = maximum.IsEnabled = samples.IsEnabled = mode == "Sample";
            if (!reset) return;
            x.Text = mode switch { "Columns" => "1", "Vectors" => "x", _ => "t" };
            y.Text = mode switch { "Columns" => "2", "Vectors" => "y", _ => "sin(t)" };
            z.Clear(); color.Clear();
        }
        SourceChanged(false);
        source.SelectionChanged += (_, _) => SourceChanged(true);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        var apply = new Button { Content = "Apply", IsDefault = true, Padding = new Thickness(10, 4, 10, 4) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Padding = new Thickness(10, 4, 10, 4) };
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
        apply.Click += (_, _) =>
        {
            if (!int.TryParse(samples.Text, out var n) || n is < 2 or > 4096) { error.Text = "Choose 2 to 4096 samples."; return; }
            Result = new()
            {
                Source = (string)source.SelectedItem,
                Table = table.Text.Trim(),
                X = x.Text.Trim(),
                Y = y.Text.Trim(),
                Z = z.Text.Trim(),
                Color = color.Text.Trim(),
                Minimum = minimum.Text.Trim(),
                Maximum = maximum.Text.Trim(),
                Samples = n,
                Style = (string)style.SelectedItem,
                Palette = (string)palette.SelectedItem
            };
            DialogResult = true;
        };
        actions.Children.Add(apply); actions.Children.Add(cancel); fields.Children.Add(actions); fields.Children.Add(error);
    }
}
