using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Worksheet.Core;

namespace Worksheet.Wpf;

public partial class MainWindow : Window
{
    private Sheet sheet = Sheet.Blank();
    private Sheet saved;
    private string? exampleName;
    private AreaLayout layout = new(Sheet.Blank());
    private readonly List<Border> areaEnds = [];
    private string? file;
    private readonly Stack<Sheet> undo = new(), redo = new();
    private Dictionary<Guid, Answer> answers = [];
    private CancellationTokenSource? calculation;
    private Guid? selected;
    private int[] path = [];
    private Point insert = new(30, 30);
    private TextBox? editor;
    private Func<bool>? finishEdit;
    private bool closing;
    private DispatcherTimer? previewTimer;
    private bool previewed;
    private Region? previewRegion;
    private bool? activeScript;
    private readonly Dictionary<Guid, Border> cards = [];
    private Region? Current => sheet.Regions.FirstOrDefault(r => r.Id == selected);
    public MainWindow()
    {
        InitializeComponent();
        saved = sheet;
        MenuItem Menu(string title)
        {
            var m = new MenuItem { Header = title, Foreground = Brushes.White }; Menus.Items.Add(m); return m;
        }
        void Item(MenuItem parent, string title, Action action, string shortcut = "")
        {
            var item = new MenuItem { Header = title, InputGestureText = shortcut, Foreground = Brushes.Black };
            item.Click += (_, _) => Safe(action); parent.Items.Add(item);
        }
        var files = Menu("_File");
        Item(files, "New", New, "Ctrl+N"); Item(files, "Open…", Open, "Ctrl+O"); Item(files, "Save", () => Save(false), "Ctrl+S");
        Item(files, "Save As…", () => Save(true)); Item(files, "Page Setup…", PageSetup); Item(files, "Print Preview", () => Print(true)); Item(files, "Print / PDF…", () => Print(false), "Ctrl+P");
        var edit = Menu("_Edit"); Item(edit, "Undo", () => History(false), "Ctrl+Z"); Item(edit, "Redo", () => History(true), "Ctrl+Y");
        Item(edit, "Copy", Copy, "Ctrl+C"); Item(edit, "Paste", Paste, "Ctrl+V"); Item(edit, "Delete", Delete, "Delete");
        Item(edit, "Edit selection", () => Edit(), "F2"); Item(edit, "Select parent", () => Navigate(Key.Left), "Left");
        var ins = Menu("_Insert"); Item(ins, "Math", () => Add("Math")); Item(ins, "Note", () => Add("Note")); Item(ins, "3D Surface", () => Add("Surface"));
        Item(ins, "Data plot", () => Add("DataPlot"));
        Item(ins, "Matrix", InsertMatrix);
        Item(ins, "Area…", GroupArea);
        MenuItem Submenu(MenuItem parent, string label)
        {
            var child = new MenuItem { Header = label, Foreground = Brushes.Black };
            parent.Items.Add(child); return child;
        }
        Item(ins, "Integral", InsertIntegral);
        foreach (var tool in AdvancedToolsForm.Tools)
            Item(ins, tool.Label == "Integral" ? "Integral settings…" : tool.Label + "…", () => AdvancedTool(tool));
        Item(ins, "Power", () => InsertStructure("^"), "^ → Space");
        Item(ins, "Subscript (variable name)", () => InsertStructure("sub"), "_ → Space");
        Item(ins, "Superscript and subscript (variable name)", () => InsertStructure("scripts"), "^ → _ → Space");
        var greek = Submenu(ins, "Greek letters");
        foreach (var symbol in ExpressionEdit.GreekLetters)
            Item(greek, symbol.ToString(), () => InsertStructure(symbol.ToString()));
        var brackets = Submenu(ins, "Brackets");
        Item(brackets, "Parentheses", () => InsertStructure("round"), "( )");
        Item(brackets, "Square brackets", () => InsertStructure("square"), "[ ]");
        Item(brackets, "Braces", () => InsertStructure("brace"), "{ }");
        var fractions = Submenu(ins, "Fraction");
        Item(fractions, "Inline", () => InsertStructure("/"), "a/b · /");
        Item(fractions, "Skewed", () => InsertStructure("skew"), "ᵃ⁄ᵦ · ///");
        Item(fractions, "Stacked", () => InsertStructure("frac"), "a over b · //");
        var math = Menu("_Math");
        Item(math, "Stacked fraction", () => InsertStructure("frac")); Item(math, "Inline division", () => InsertStructure("/"));
        Item(math, "Group selection", () => InsertTemplate("group"));
        Item(math, "Exponent", () => InsertStructure("^")); Item(math, "Square root", () => InsertTemplate("sqrt"));
        Item(math, "Logarithm with base", () => InsertTemplate("log")); Item(math, "Parentheses", () => InsertStructure("round")); Item(math, "Braces", () => InsertStructure("brace"));
        Item(math, "Result presentation…", ResultPresentation);
        Item(math, "Result unit…", ResultUnit);
        foreach (var mode in new[] { "Numeric", "Simplify", "Expand", "Factor", "Differentiate" })
            Item(math, mode, () => SetMode(mode));
        var examples = Menu("E_xamples");
        foreach (var example in WorksheetExamples.All)
            Item(examples, example.Title, () =>
            {
                if (MayLeave()) LoadSheet(WorksheetExamples.Open(example), null, exampleName: Path.ChangeExtension(example.FileName, ".wmws"));
            });
        var help = Menu("_Help");
        Item(help, "Worksheet controls", () => MessageBox.Show(this,
            "Click the paper to write a formula. Enter applies an edit. Use := to define a variable or a function.\n\n" +
            "Choose a declared variable, unit or constant with ↑/↓ and Tab or Enter. Esc keeps a variable. Use $m for a variable and @m for a unit in linear input.\n\n" +
            "Click a formula part to select it. Double-click or press F2 to edit. Insert offers powers, name scripts, brackets and three fraction styles. Type ^ then Space for a power, or ^ between integers for XOR.\n\n" +
            "Click a name script to edit it. Use ↑/↓ between its upper and lower slots and → at the end to continue on the baseline. Outside an editor, Left selects the parent, Right its first child and Up/Down a sibling.\n\n" +
            "Drag a region by its left handle. For a surface, drag to rotate, Shift-drag to pan and scroll to zoom. Double-click the plot to fit.\n\n" +
            "File → Print / PDF uses the selected Windows printer. Choose Microsoft Print to PDF to save a PDF.", "Worksheet controls"));
        void Tool(string title, Action action)
        {
            var b = new Button { Content = title, Margin = new Thickness(2), Padding = new Thickness(10, 4, 10, 4), Focusable = false };
            b.Click += (_, _) => Safe(action); Tools.Children.Add(b);
        }
        Tool("Math", () => Add("Math")); Tool("Note", () => Add("Note")); Tool("3D Surface", () => Add("Surface")); Tool("Data plot", () => Add("DataPlot"));
        Tool("Area", GroupArea);
        Tool("Fraction", () => InsertStructure("frac")); Tool("Result unit", ResultUnit);
        Tool("Properties", Properties); Tool("Print / PDF", () => Print(false));
        AddLayoutTools();
        Tool("Return to default layout", ResetViewLayout);
        var paperMenu = new ContextMenu();
        foreach (var kind in new[] { "Math", "Note", "Surface", "DataPlot" })
        {
            var item = new MenuItem { Header = kind == "DataPlot" ? "Insert data plot" : kind == "Surface" ? "Insert 3D surface" : "Insert " + kind.ToLowerInvariant() };
            item.Click += (_, _) => Safe(() => Add(kind)); paperMenu.Items.Add(item);
        }
        Paper.ContextMenu = paperMenu;
        Paper.PreviewMouseRightButtonDown += (_, e) => { if (e.OriginalSource == Paper) { var pt = e.GetPosition(Paper); insert = new(pt.X, layout.LogicalY(pt.Y)); selected = null; } };
        Paper.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource != Paper) return;
            var pt = e.GetPosition(Paper);
            if (!Finish()) return;
            insert = new(pt.X, layout.LogicalY(pt.Y)); selected = null; path = []; Add("Math");
        };
        PreviewKeyDown += Keys;
        Closing += (_, e) => { if (!closing && !MayLeave()) { e.Cancel = true; return; } closing = true; calculation?.Cancel(); };
        Render();
    }
    private void Safe(Action action)
    {
        try { action(); } catch (Exception e) { MessageBox.Show(this, e.Message, "Calculation Pad", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private bool Finish() => finishEdit?.Invoke() ?? true;
    private void EndEditor()
    {
        previewTimer?.Stop(); previewTimer = null;
        if (editor != null) Paper.Children.Remove(editor);
        editor = null; finishEdit = null; previewRegion = null; activeScript = null;
    }
    private string? DocumentName => Path.GetFileName(file) ?? exampleName;
    private void TitleBar() => Title = $"{DocumentName ?? "Untitled"}{(sheet == saved ? "" : " *")} — Calculation Pad";
    private void Change(Sheet next, bool recalc = true, bool redraw = true)
    {
        if (ReferenceEquals(sheet, next)) return;
        undo.Push(sheet); redo.Clear(); sheet = next;
        if (recalc) Recalculate();
        if (redraw) Render(); else TitleBar();
    }
    private async void Recalculate(Sheet? draft = null)
    {
        calculation?.Cancel();
        var cts = new CancellationTokenSource(); calculation = cts;
        var snapshot = draft ?? sheet; answers = []; Status.Text = "Calculating…";
        try
        {
            var result = await Task.Run(() => Calculation.Run(snapshot, cts.Token), cts.Token);
            if (calculation != cts || closing) return;
            answers = result;
            // A display-unit edit may have been made while the graph sampler was running.
            foreach (var row in snapshot.Regions)
            {
                var live = draft == null && snapshot != sheet ? sheet.Regions.FirstOrDefault(r => r.Id == row.Id) : null;
                if (live != null && (live.Unit != row.Unit || live.ImportDisplay != row.ImportDisplay) && answers.TryGetValue(row.Id, out var a) && a.Value is { } q)
                    answers[row.Id] = Calculation.Display(q, live);
            }
            int errors = result.Values.Count(a => a.Failed);
            Status.Text = errors == 0 ? "Ready" : $"{errors} region(s) need attention.";
            Render();
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (calculation == cts) Status.Text = e.Message; }
        finally { if (calculation == cts) calculation = null; cts.Dispose(); }
    }
    private void Render()
    {
        // Keep a live text box and its IME composition in the visual tree.
        foreach (var card in cards.Values) Paper.Children.Remove(card);
        cards.Clear();
        foreach (var line in areaEnds) Paper.Children.Remove(line);
        areaEnds.Clear();
        layout = new AreaLayout(sheet);
        double width = 900, height = 1150;
        foreach (var r in sheet.Regions.Where(layout.IsVisible))
        {
            double top = layout.DisplayY(r.Y);
            if (r.Kind == "Area" && !r.Collapsed)
            {
                var line = new Border { Width = Math.Max(40, sheet.Page.Width - r.X - 12), Height = 1,
                    Background = Brushes.DarkSeaGreen, IsHitTestVisible = false };
                Canvas.SetLeft(line, r.X); Canvas.SetTop(line, layout.DisplayY(r.Y + r.Height));
                Panel.SetZIndex(line, -1); Paper.Children.Add(line); areaEnds.Add(line);
                height = Math.Max(height, Canvas.GetTop(line) + 32);
            }
            var card = Card(previewRegion?.Id == r.Id ? previewRegion : r);
            Panel.SetZIndex(card, r.Id == selected ? 1 : 0);
            Canvas.SetLeft(card, r.X); Canvas.SetTop(card, top);
            cards.Add(r.Id, card); Paper.Children.Add(card);
            card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (r.Kind == "Math" && editor != null && selected == r.Id)
                Canvas.SetTop(editor, top + card.DesiredSize.Height + 2);
            width = Math.Max(width, r.X + card.DesiredSize.Width + 80); height = Math.Max(height, top + card.DesiredSize.Height + 180);
        }
        Paper.Width = width; Paper.Height = height; RefreshMatrixPanel(); TitleBar();
    }
    private Border Card(Region r)
    {
        var active = r.Id == selected;
        var border = new Border { BorderThickness = new Thickness(1), BorderBrush = active ? Brushes.SteelBlue : Brushes.Transparent, Background = Brushes.Transparent };
        var panel = new DockPanel(); border.Child = panel;
        var handle = new Thumb { Width = 8, Cursor = Cursors.SizeAll, Opacity = active ? .8 : .18, ToolTip = "Drag region" };
        DockPanel.SetDock(handle, Dock.Left); panel.Children.Add(handle);
        double x = 0, y = 0;
        handle.DragStarted += (_, _) => { if (editor != null) { handle.CancelDrag(); return; } selected = r.Id; path = []; x = r.X; y = layout.DisplayY(r.Y); };
        handle.DragDelta += (_, e) => { x = Math.Max(0, x + e.HorizontalChange); y = Math.Max(0, y + e.VerticalChange); Canvas.SetLeft(border, x); Canvas.SetTop(border, y); };
        handle.DragCompleted += (_, e) =>
        {
            if (e.Canceled) return;
            if (!Finish()) return;
            var actual = Current;
            if (actual != null && (actual.X != x || layout.DisplayY(actual.Y) != y))
                Change(AreaEditing.Move(sheet, [actual.Id], Math.Round(x / 4) * 4 - actual.X, layout.LogicalY(Math.Round(y / 4) * 4) - actual.Y));
            else Render();
        };
        void Pick(int[] at, bool edit)
        {
            if (!Finish()) return;
            selected = r.Id; path = at; Paper.Focus();
            if (edit) Edit(); else Render();
        }
        void Camera(CameraState state)
        {
            var actual = sheet.Regions.FirstOrDefault(region => region.Id == r.Id);
            if (actual != null && actual.Camera != state) Change(sheet.Replace(actual with { Camera = state }), false, false);
        }
        void PickScript(int[] at, bool upper)
        {
            if (!Finish()) return;
            selected = r.Id; path = at; Edit(scriptSlot: upper);
        }
        var content = RegionContent.Build(r, answers.GetValueOrDefault(r.Id), Pick, active ? path : null, Camera,
            () => { if (Finish()) { selected = r.Id; path = []; ResultUnit(); } }, sheet: sheet, pickScript: PickScript, toggleArea: () => ToggleArea(r));
        panel.Children.Add(content);
        border.MouseLeftButtonDown += (_, e) => { Pick([], e.ClickCount >= 2); e.Handled = true; };
        border.PreviewMouseRightButtonDown += (_, _) => { if (Finish()) { selected = r.Id; path = []; } };
        var context = new ContextMenu();
        foreach (var (title, action) in new (string, Action)[] { ("Edit", () => Edit()), ("Properties", Properties), ("Copy region", Copy), ("Delete region", Delete) })
        {
            var item = new MenuItem { Header = title }; item.Click += (_, _) => Safe(action); context.Items.Add(item);
        }
        border.ContextMenu = context;
        return border;
    }
    private void ToggleArea(Region area)
    {
        if (!Finish()) return;
        selected = area.Id; path = [];
        Change(sheet.Replace(area with { Collapsed = !area.Collapsed }), false);
    }

    private void GroupArea()
    {
        if (!Finish()) return;
        var current = Current;
        double start = current?.Y ?? insert.Y;
        double end = start + (current == null ? 96 : Math.Max(32, current.Height));
        var fields = Fields("Group worksheet rows", [("Start Y", start.ToString()), ("End Y", end.ToString())]);
        if (fields == null) return;
        if (!double.TryParse(fields[0], out start) || !double.TryParse(fields[1], out end))
            throw new InvalidDataException("Enter numeric row positions.");
        Guid? parent = current != null && current.Y == start ? current.AreaId : layout.ContainingArea(start);
        var next = AreaEditing.Group(sheet, start, end, parent, out var area);
        selected = area.Id; path = []; insert = new(24, area.Y + AreaLayout.HeaderHeight + 4);
        Change(next);
    }

    private void Add(string kind)
    {
        if (!Finish()) return;
        var at = insert;
        var region = new Region
        {
            X = Math.Max(0, at.X),
            Y = Math.Max(0, at.Y),
            Kind = kind, AreaId = layout.ContainingArea(at.Y),
            Formula = kind == "Surface" ? FormulaParser.Parse("sin(x)*cos(y)") : new("hole", "?")
        };
        var owner = Current?.Kind == "Area" ? Current.Id : Current?.AreaId;
        var next = owner is { } id ? AreaEditing.Append(sheet, id, region) : sheet with { Regions = [.. sheet.Regions, region] };
        var placed = next.Regions[^1];
        selected = placed.Id; path = []; insert = new(placed.X, placed.Y + (kind is "Surface" or "DataPlot" ? 275 : 52));
        Change(next);
        if (kind == "Surface") Properties(); else if (kind != "DataPlot") Edit();
    }
    private void Navigate(Key key)
    {
        if (Current is not { Kind: "Math" } r) return;
        if ((key == Key.Left || key == Key.Right && ExpressionEdit.At(r.Formula, path).Args.Length==0) && path.Length > 0) path = path[..^1];
        else if (key == Key.Right && ExpressionEdit.At(r.Formula, path).Args.Length > 0) path = [.. path, 0];
        else if (path.Length > 0 && key is Key.Down or Key.Up)
        {
            int last = path[^1]; path = path[..^1];
            path = [.. path, Math.Clamp(last + (key == Key.Up ? -1 : 1), 0, ExpressionEdit.At(r.Formula, path).Args.Length - 1)];
        }
        Render();
    }
    private void Edit(string? seed = null, bool? scriptSlot = null, bool atEnd = false)
    {
        if (!Finish() || Current is not { } r) return;
        if (r.Kind == "Area") { ToggleArea(r); return; }
        if (r.Kind is "Surface" or "DataPlot") { Properties(); return; }
        if (r.Kind is not ("Math" or "Note")) return;
        bool note = r.Kind == "Note";
        var node = note ? null : ExpressionEdit.At(r.Formula, path);
        ScriptedName? scripted = null;
        if (scriptSlot.HasValue && (node == null || !ScriptedName.TryParse(node.Text, out scripted))) return;
        activeScript = scriptSlot;
        var source = seed ?? (scripted != null ? (scriptSlot == true ? scripted.Upper ?? "" : scripted.Lower) :
            note ? r.Text : node!.Op == "hole" ? "" : node.Source());
        TextBox box = note ? new TextBox { Text = source, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinWidth = 200, FontSize = 16 } :
            scripted != null ? new TextBox { Text = source, MinWidth = 70, FontSize = 17, Padding = new Thickness(3) } :
            new EntryBox(source, variables: prefix => ExpressionEdit.VisibleVariables(sheet, r, prefix));
        if (!note && path.Length == 0 && r.Formula.Op == "hole")
            DataObject.AddPastingHandler(box, (_,e) =>
            {
                if (box.Text.Length > 0 || e.DataObject.GetData(DataFormats.UnicodeText) is not string text || !MatrixGrid.IsRange(text)) return;
                e.CancelCommand();
                Safe(() =>
                {
                    var matrix = MatrixGrid.ReadTable(text,decimalComma:decimalComma.IsChecked == true);
                    EndEditor(); Change(sheet.Replace(r with { Formula=matrix }));
                });
            });
        editor = box; box.MaxWidth = 720; Panel.SetZIndex(box, 10);
        Point location = new(r.X + 9, layout.DisplayY(r.Y));
        if (!note && cards.TryGetValue(r.Id, out var card))
        {
            location.Y += card.DesiredSize.Height + 2;
            if (path.Length != 0 && FindNode(card, path) is { } element)
                location.X = element.TranslatePoint(new Point(), Paper).X;
        }
        Canvas.SetLeft(box, location.X); Canvas.SetTop(box, location.Y); Paper.Children.Add(box);
        box.Focus(); if (seed == null && !atEnd) box.SelectAll(); else box.CaretIndex = box.Text.Length;
        previewed = false;
        Expr Parsed()
        {
            if (scripted != null)
            {
                var changed = scriptSlot == true ? scripted with { Upper = box.Text } : scripted with { Lower = box.Text };
                if (!ScriptedName.TryParse(changed.Key, out var check) || check != changed)
                    throw new MathError("Use letters, digits or underscores in a name script.");
                return node! with { Text = changed.Key };
            }
            return string.IsNullOrWhiteSpace(box.Text) ? new Expr("hole", "?") :
                ExpressionEdit.Bind(sheet, r, path, FormulaParser.ParseInteractive(box.Text));
        }
        if (!note)
        {
            previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            previewTimer.Tick += (_, _) =>
            {
                previewTimer?.Stop();
                Expr value;
                try { value = Parsed(); }
                catch (MathError)
                {
                    // Invalidate dependent answers while the user is between tokens.
                    value = new("hole", "?");
                    if (path.Length == 0 && r.Formula.Op == ":=") value = Expr.Bin(":=", r.Formula.A, value);
                }
                previewRegion = r with { Formula = ExpressionEdit.Replace(r.Formula, path, value) };
                previewed = true; Recalculate(sheet.Replace(previewRegion)); Render();
            };
            box.TextChanged += (_, _) => { previewTimer?.Stop(); previewTimer?.Start(); };
        }
        finishEdit = () =>
        {
            try
            {
                Region next;
                if (note) next = r with { Text = box.Text };
                else
                {
                    var parsed = Parsed();
                    next = r with { Formula = ExpressionEdit.Replace(r.Formula, path, parsed) };
                }
                EndEditor();
                if (source != box.Text || seed != null) Change(sheet.Replace(next), !note);
                else { if (previewed) Recalculate(); Render(); }
                Paper.Focus(); return true;
            }
            catch (MathError ex) { Status.Text = ex.Message; box.Focus(); return false; }
        };
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && (!note || Keyboard.Modifiers.HasFlag(ModifierKeys.Control))) { Finish(); e.Handled = true; }
            if (e.Key == Key.Escape) { EndEditor(); if (previewed) Recalculate(); Render(); Paper.Focus(); e.Handled = true; }
        };
        if (!note) box.PreviewKeyDown += (_, e) =>
        {
            if (e.Handled || Keyboard.Modifiers != ModifierKeys.None) return;
            if (scripted == null && e.Key == Key.Space && box.SelectionLength == 0)
            {
                int end = box.CaretIndex;
                string before = box.Text[..end];
                var (length, command) = before.EndsWith("^_", StringComparison.Ordinal) ? (2, "scripts") :
                    before.EndsWith('^') ? (1, "^") : before.EndsWith('_') ? (1, "sub") : (0, "");
                if (length != 0)
                {
                    e.Handled = true;
                    InsertStructure(command, box.Text.Remove(end - length, length), end - length, 0);
                }
            }
            else if (e.Key == Key.Right && box.SelectionLength == 0 && box.CaretIndex == box.Text.Length &&
                (scripted != null || path.Length > 0))
            {
                e.Handled = true;
                if (!Finish()) return;
                if (scripted == null) path = path[..^1];
                Edit(atEnd: true);
            }
            else if (scripted?.Upper != null && (scriptSlot == true && e.Key == Key.Down || scriptSlot == false && e.Key == Key.Up))
            {
                e.Handled = true;
                if (Finish()) Edit(scriptSlot: !scriptSlot);
            }
        };
        Status.Text = note ? "Ctrl+Enter to apply note" : "Enter to apply expression";
    }
    private static FrameworkElement? FindNode(DependencyObject parent, int[] key)
    {
        if (parent is FrameworkElement { Tag: int[] address } el && address.SequenceEqual(key)) return el;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            if (FindNode(VisualTreeHelper.GetChild(parent, i), key) is { } child) return child;
        return null;
    }
    private void InsertStructure(string command, string? input = null, int start = 0, int length = 0)
    {
        if (Current == null) Add("Math");
        if (activeScript.HasValue && !Finish()) return;
        if (Current is not { Kind: "Math" } r) return;
        if (input == null)
        {
            if (editor is { } box) { input = box.Text; start = box.SelectionStart; length = box.SelectionLength; }
            else { input = ExpressionEdit.At(r.Formula, path).Source(); length = input.Length; }
        }
        try
        {
            var result = ExpressionEdit.Insert(input, start, length, command);
            var expression = ExpressionEdit.Bind(sheet, r, path, FormulaParser.ParseInteractive(result.Source));
            string marker = "EditorSlot" + Guid.NewGuid().ToString("N");
            var probe = FormulaParser.ParseInteractive(result.Source.Remove(result.Start, result.Length).Insert(result.Start, marker));
            var slot = FindSlot(probe, marker, path);
            var updated = r with { Formula = ExpressionEdit.Replace(r.Formula, path, expression) };
            EndEditor();
            path = slot.Path;
            Change(sheet.Replace(updated));
            Edit(scriptSlot: slot.Script);
        }
        catch (MathError ex) { Status.Text = ex.Message; editor?.Focus(); }
    }
    private static (int[] Path, bool? Script) FindSlot(Expr node, string marker, int[] root)
    {
        (int[] Path, bool? Script)? Visit(Expr n, int[] at)
        {
            if (n.Text == marker) return (at, null);
            if (ScriptedName.TryParse(n.Text, out var name))
            {
                if (name.Upper == marker) return (at, true);
                if (name.Lower == marker) return (at, false);
            }
            for (int i = 0; i < n.Args.Length; i++)
                if (Visit(n.Args[i], [.. at, i]) is { } found) return found;
            return null;
        }
        return Visit(node, root) ?? (root, null);
    }
    private static bool ContainsGroup(Expr n) => n.Op is "round" or "brace" or "square" || n.Args.Any(ContainsGroup);
    private void InsertTemplate(string kind)
    {
        if (!Finish() || Current is not { Kind: "Math" } r) return;
        var old = ExpressionEdit.At(r.Formula, path); var hole = new Expr("hole", "?");
        Expr next = kind switch
        {
            "frac" or "/" when old.Op is "frac" or "/" => old with { Op = kind },
            "round" or "brace" => old.Op is "round" or "brace" ? old with { Op = kind } : new(kind, "", old),
            "group" => new(ContainsGroup(old) ? "brace" : "round","",old),
            "sqrt" => new("call", "sqrt", old),
            "log" => new("call", "log", old, hole),
            _ => Expr.Bin(kind, old, hole)
        };
        bool sameMath = (old.Op is "/" or "frac" && next.Op is "/" or "frac") ||
            (old.Op is "round" or "brace" && next.Op is "round" or "brace");
        var changed = ExpressionEdit.Replace(r.Formula, path, next);
        if (next.Args.LastOrDefault()?.Op == "hole") path = [.. path, next.Args.Length - 1];
        Change(sheet.Replace(r with { Formula = changed }), !sameMath); Paper.Focus();
    }
    private void ResultUnit()
    {
        if (!Finish() || Current is not {} r) return;
        if(r.Kind=="Surface")
        {
            var s=r.Surface;
            var units=Fields("Axis display units",[("X unit",s.XDisplay),("Y unit",s.YDisplay),("Z unit",s.ZDisplay)],true);
            if(units==null)return;
            UnitDisplay.AxisValue(0,s.XUnit,units[0]);
            UnitDisplay.AxisValue(0,s.YUnit,units[1]);
            UnitDisplay.AxisValue(0,s.ZUnit,units[2]);
            Change(sheet.Replace(r with{Surface=s with{XDisplay=units[0],YDisplay=units[1],ZDisplay=units[2]}}),false);
            return;
        }
        if(r.Kind!="Math")return;
        var fields = Fields("Result unit", [("Unit", r.Unit)], true);
        if (fields != null)
        {
            var updated = r.WithUnit(fields[0]);
            if (r == updated) return;
            if (!updated.ShowSubstitution && MatrixGrid.Body(updated.Formula) is not { Op: "call", Text: "exactint" } && answers.GetValueOrDefault(r.Id)?.Value is { } q)
            {
                answers[r.Id] = Calculation.Display(q, updated);
                Change(sheet.Replace(updated), false);
            }
            else Change(sheet.Replace(updated));
        }
    }
    private void SetMode(string mode)
    {
        if (!Finish() || Current is not { Kind: "Math" } r) return;
        var variable = r.Variable;
        if (mode == "Differentiate")
        {
            var fields = Fields("Differentiate", [("With respect to", variable)]);
            if (fields == null) return; variable = fields[0];
        }
        Change(sheet.Replace(r with { Mode = mode, Variable = variable }));
    }
    private void Properties()
    {
        if (!Finish() || Current is not { } r) return;
        if (r.Kind == "Area")
        {
            var title = Fields("Area properties", [("Area title", r.Text)]);
            if (title != null) Change(sheet.Replace(r with { Text = title[0] }), false);
            return;
        }
        if (r.Kind == "Math") { ResultUnit(); return; }
        if (r.Kind == "Note") { Edit(); return; }
        if (r.Kind == "DataPlot")
        {
            var dialog = new DataPlotDialog(this, r.Plot);
            if (dialog.ShowDialog() == true && dialog.Result != null) Change(sheet.Replace(r with { Plot = dialog.Result }));
            return;
        }
        if (r.Kind != "Surface") return;
        var s = r.Surface;
        var values = Fields("Surface properties", [("Expression in x and y",r.Formula.Source()),("X minimum",s.XMin),("X maximum",s.XMax),
            ("X unit",s.XUnit),("Y minimum",s.YMin),("Y maximum",s.YMax),("Y unit",s.YUnit),("Z unit",s.ZUnit),("Samples per axis",s.Samples.ToString())]);
        if (values == null) return;
        if (!int.TryParse(values[8], out var count) || count is < 2 or > 256) throw new MathError("Choose 2 to 256 samples per axis.");
        var settings = new SurfaceSettings(values[1], values[2], values[4], values[5], values[3], values[6], values[7], count);
        Change(sheet.Replace(r with { Formula = FormulaParser.ParseInteractive(values[0]), Surface = settings }));
    }
    private string[]? Fields(string title, (string Label, string Value)[] values, bool units = false)
    {
        var window = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.Height,
            Width = 390,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false
        };
        var panel = new StackPanel { Margin = new Thickness(14) }; var boxes = new List<TextBox>();
        foreach (var field in values)
        {
            panel.Children.Add(new TextBlock { Text = field.Label, Margin = new Thickness(0, 5, 0, 2) });
            TextBox box = units ? new EntryBox(field.Value, true) : new TextBox { Text = field.Value };
            boxes.Add(box); panel.Children.Add(box);
        }
        var buttons = MathView.Row();
        foreach (var name in new[] { "Apply", "Cancel" })
        {
            var button = new Button { Content = name, IsDefault = name == "Apply", IsCancel = name == "Cancel", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(3) };
            button.Click += (_, _) => window.DialogResult = name == "Apply"; buttons.Children.Add(button);
        }
        panel.Children.Add(buttons); window.Content = panel; window.Loaded += (_, _) => { boxes[0].Focus(); boxes[0].SelectAll(); };
        return window.ShowDialog() == true ? boxes.Select(b => b.Text.Trim()).ToArray() : null;
    }
    private bool MayLeave()
    {
        if (!Finish()) return false;
        if (sheet == saved) return true;
        var choice = MessageBox.Show(this, "Save changes to this worksheet?", "Calculation Pad", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return choice == MessageBoxResult.No || (choice == MessageBoxResult.Yes && Save(false));
    }
    private void LoadSheet(Sheet next, string? filename, bool imported = false, string? exampleName = null)
    {
        this.exampleName = exampleName;
        EndEditor(); sheet = next; saved = imported ? Sheet.Blank() : next; file = filename; undo.Clear(); redo.Clear();
        selected = null; path = []; insert = new(30, Math.Min(3000, next.Regions.Select(r => r.Y + Math.Max(48, r.Height)).DefaultIfEmpty(30).Max()));
        Scroll.ScrollToHome(); Recalculate(); Render();
    }
    private void New() { if (MayLeave()) LoadSheet(Sheet.Blank(), null); }
    private void Open()
    {
        if (!Finish()) return;
        var dialog = new OpenFileDialog { Filter = "Worksheets (*.wmws;*.sm;*.smz)|*.wmws;*.sm;*.smz|Calculation Pad (*.wmws)|*.wmws|SMath worksheets (*.sm;*.smz)|*.sm;*.smz" };
        if (dialog.ShowDialog(this) != true) return;
        OpenPath(dialog.FileName);
    }
    internal void OpenPath(string filename)
    {
        var next = SheetFile.Read(filename);
        if (!MayLeave()) return;
        bool imported = !Path.GetExtension(filename).Equals(".wmws", StringComparison.OrdinalIgnoreCase);
        LoadSheet(next, imported ? null : filename, imported);
    }
    private bool Save(bool choose)
    {
        if (!Finish()) return false;
        var dest = file;
        if (choose || dest == null)
        {
            var dialog = new SaveFileDialog { Filter = "Calculation Pad worksheet (*.wmws)|*.wmws", DefaultExt = ".wmws", AddExtension = true, FileName = DocumentName ?? "Worksheet" };
            if (dialog.ShowDialog(this) != true) return false; dest = dialog.FileName;
        }
        try { SheetFile.Save(sheet, dest); file = dest; saved = sheet; TitleBar(); return true; }
        catch (Exception e) { MessageBox.Show(this, e.Message, "Unable to save"); return false; }
    }
    private void History(bool forward)
    {
        EndEditor();
        var from = forward ? redo : undo; var to = forward ? undo : redo;
        if (!from.TryPop(out var next)) return;
        to.Push(sheet); sheet = next; path = [];
        if (Current is not { } region || !new AreaLayout(sheet).IsVisible(region)) selected = null;
        Recalculate(); Render(); Paper.Focus();
    }
    private void Delete()
    {
        if (!Finish() || Current is not { } r) return;
        if (r.Kind == "Math" && path.Length > 0) Change(sheet.Replace(r with { Formula = ExpressionEdit.Replace(r.Formula, path, new("hole", "?")) }));
        else { selected = null; path = []; insert = new(r.X, r.Y); Change(AreaEditing.Remove(sheet, [r.Id])); }
    }
    private const string ClipboardType = "CalculationPad.Region.1";
    private const string AreaClipboardType = "CalculationPad.Regions.2";
    private void Copy()
    {
        if (!Finish() || Current is not { } r) return;
        if (r.Kind == "Math" && path.Length > 0) { Clipboard.SetText(ExpressionEdit.At(r.Formula, path).Source()); return; }
        var data = new DataObject();
        var fragment = AreaEditing.Copy(sheet, r);
        if (r.Kind == "Area") data.SetData(AreaClipboardType, JsonSerializer.Serialize(fragment));
        else data.SetData(ClipboardType, JsonSerializer.Serialize(fragment[0]));
        data.SetText(r.Kind == "Math" ? r.Formula.Source() : r.Text); Clipboard.SetDataObject(data, true);
    }
    private void Paste()
    {
        if (!Finish()) return;
        Region r;
        if (Clipboard.GetData(AreaClipboardType) is string areaJson)
        {
            var group = JsonSerializer.Deserialize<Region[]>(areaJson);
            if (group == null || group.Length == 0) throw new InvalidDataException("Invalid clipboard area.");
            SheetFile.Validate(sheet with { SchemaVersion = 2, Regions = group });
            var updated = AreaEditing.Paste(sheet, group, insert.X, insert.Y, out var area);
            selected = area.Id; path = []; insert = new(area.X, area.Y + area.Height + 16); Change(updated); return;
        }
        if (Clipboard.GetData(ClipboardType) is string json)
            r = JsonSerializer.Deserialize<Region>(json) ?? throw new InvalidDataException("Invalid clipboard region.");
        else if (Clipboard.ContainsText())
        {
            string text = Clipboard.GetText();
            if (Current is { Kind: "Math" } target && path.Length > 0)
            {
                var value = ExpressionEdit.Bind(sheet, target, path, FormulaParser.ParseInteractive(text));
                var formula = ExpressionEdit.Replace(target.Formula, path, value);
                Change(sheet.Replace(target with { Formula = formula }));
                return;
            }
            if (MatrixGrid.IsRange(text)) r = new() { Formula = MatrixGrid.ReadTable(text,decimalComma:decimalComma.IsChecked == true) };
            else
            {
                try { r = new() { Formula = FormulaParser.ParseInteractive(text) }; } catch (MathError) { r = new() { Kind = "Note", Text = text }; }
            }
        }
        else return;
        r = r with { Id = Guid.NewGuid(), X = insert.X, Y = insert.Y, AreaId = layout.ContainingArea(insert.Y) };
        var next = sheet with { Regions = [.. sheet.Regions, r] }; SheetFile.Validate(next);
        insert = new(insert.X, insert.Y + 50); selected = r.Id; path = []; Change(next);
    }
    private void PageSetup()
    {
        if (!Finish()) return;
        var p = sheet.Page;
        var values = Fields("Page Setup", [("Paper width (mm)", p.WidthMm.ToString()), ("Paper height (mm)", p.HeightMm.ToString()), ("Margin (mm)", p.MarginMm.ToString())]);
        if (values == null) return;
        if (!double.TryParse(values[0], out var width) || !double.TryParse(values[1], out var height) || !double.TryParse(values[2], out var margin))
            throw new MathError("Enter dimensions in millimeters.");
        var settings = new PageSettings(width, height, margin);
        settings.Validate();
        Change(sheet with { Page = settings }, false);
    }
    private void Print(bool preview)
    {
        if (!Finish()) return;
        var dialog = new PrintDialog();
        if (!preview)
        {
            if (dialog.PrintTicket is { } ticket) ticket.PageMediaSize = new System.Printing.PageMediaSize(sheet.Page.Width, sheet.Page.Height);
            if (dialog.ShowDialog() != true) return;
        }
        var snapshot = sheet; var values = Calculation.Run(snapshot);
        double w = preview ? snapshot.Page.Width : dialog.PrintableAreaWidth, h = preview ? snapshot.Page.Height : dialog.PrintableAreaHeight;
        var document = SheetPrint.Pages(snapshot, values, w, h);
        if (preview)
        {
            var window = new Window { Owner = this, Title = "Print Preview", Width = 850, Height = 700, Content = new DocumentViewer { Document = document } };
            window.ShowDialog();
        }
        else dialog.PrintDocument(document.DocumentPaginator, "Calculation Pad worksheet");
    }
    private void Keys(object sender, KeyEventArgs e)
    {
        if (MatrixDock.IsKeyboardFocusWithin || layoutZoom.IsKeyboardFocusWithin || SidebarDivider.IsKeyboardFocusWithin) return;
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            Action? action = e.Key switch
            {
                Key.N => New,
                Key.O => Open,
                Key.S => () => Save(false),
                Key.P => () => Print(false),
                _ when editor != null => null,
                Key.Z => () => History(false),
                Key.Y => () => History(true),
                Key.C => Copy,
                Key.V => Paste,
                _ => null
            };
            if (action != null) { e.Handled = true; Safe(action); }
            return;
        }
        if (editor != null || Keyboard.Modifiers != ModifierKeys.None || Current == null) return;
        switch (e.Key)
        {
            case Key.F2: case Key.Enter: Safe(() => Edit()); break;
            case Key.Delete: Safe(Delete); break;
            case Key.Up: case Key.Down: case Key.Left: case Key.Right: Navigate(e.Key); break;
            default: return;
        }
        e.Handled = true;
    }
    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        base.OnTextInput(e);
        if (e.Handled || MatrixDock.IsKeyboardFocusWithin || layoutZoom.IsKeyboardFocusWithin || editor != null || Current?.Kind != "Math" || string.IsNullOrWhiteSpace(e.Text)) return;
        if(e.Text is "^" or "_" && ExpressionEdit.At(Current.Formula, path).Op != "hole")
        {
            Edit(ExpressionEdit.At(Current.Formula, path).Source() + e.Text);
        }
        else if(e.Text is "+" or "-" or "*" or "/" && ExpressionEdit.At(Current.Formula, path).Op!="hole")
        {
            InsertTemplate(e.Text);
            if(ExpressionEdit.At(Current.Formula, path).Op=="hole")Edit();
        }
        else Edit(e.Text);
        e.Handled = true;
    }
}
