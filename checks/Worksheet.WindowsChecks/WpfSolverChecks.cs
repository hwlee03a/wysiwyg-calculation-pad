using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

internal sealed partial class WpfEditorChecks
{
    private void CheckSolverExample()
    {
        window.UpdateLayout();
        var cards = Paper.Children.OfType<Border>()
            .Select(card => AdvancedVisuals<TextBlock>(card).ToArray())
            .Where(labels => labels.Any(t => t.Text.Trim() == "Solve equation")).ToArray();
        Require(cards.Length == 3, "Expected the three solver cards on paper.");
        foreach (string method in new[] { "Automatic", "Newton", "Bracketed" })
        {
            var labels = cards.Single(parts => parts.Any(t => t.Text.Contains(method, StringComparison.Ordinal)));
            var input = labels.Single(t => t.Text.Trim() == "Solve equation");
            var arrow = labels.Single(t => t.Text.Trim() == "→");
            var output = labels.Single(t => t.Text.Trim() == "Solution");
            string text = string.Join(" ", labels.Select(t => t.Text));
            Require(Regex.IsMatch(text, @"for\s+side", RegexOptions.IgnoreCase), "Expected a named solver variable.");
            if (method == "Automatic")
                Require(Regex.IsMatch(text, @"\{\s*[−-]3\s*,\s*3\s*\}"), "Expected the formatted set of solutions.");
            if (method == "Newton") Require(text.Contains("start", StringComparison.OrdinalIgnoreCase), "Missing initial guess.");
            if (method == "Bracketed") Require(Regex.IsMatch(text, @"\[\s*0\s*,\s*6\s*\]"), "Missing interval bounds.");

            double Left(TextBlock label) => label.TranslatePoint(new Point(0, 0), Paper).X;
            double Right(TextBlock label) => Left(label) + label.ActualWidth;
            Require(Right(input) + 2 <= Left(arrow) && Right(arrow) + 2 <= Left(output),
                $"{method} requires a visible gap on either side of the solution arrow.");
        }
    }
}
