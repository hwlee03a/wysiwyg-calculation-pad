using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Worksheet.Core;

namespace Worksheet.Wpf;

public partial class MainWindow
{
    private Guid? matrixOwner;
    private Expr? shownMatrix;
    private TextBox[,] matrixCells = new TextBox[0,0];
    private TextBox matrixRows = new(), matrixColumns = new();
    private readonly CheckBox decimalComma = new() { Content = "Decimal comma (1,5)", Margin = new(4) };

    private void InsertMatrix()
    {
        if (!Finish()) return;
        var body = MatrixGrid.Create(2,2);
        if (Current is { Kind: "Math" } current && current.Formula.Op is "hole" or ":=")
        {
            Change(sheet.Replace(current with { Formula = MatrixGrid.Replace(current.Formula,body) }));
            return;
        }
        var row = new Region { X = insert.X, Y = insert.Y, AreaId = layout.ContainingArea(insert.Y), Formula = body };
        selected = row.Id; path = [];
        Change(sheet with { Regions = [.. sheet.Regions, row] });
    }

    private void UpdateMatrix(Func<Expr,Expr> edit)
    {
        if (Current is not { } target || target.Id != matrixOwner) return;
        var next = edit(MatrixGrid.Body(target.Formula));
        var formula = ExpressionEdit.Bind(sheet, target, [], MatrixGrid.Replace(target.Formula,next));
        path = [];
        Change(sheet.Replace(target with { Formula = formula }));
    }
    private Button ExportValuesButton()
    {
        var export = new Button { Content="Export values (SI CSV)", Margin=new(4), Padding=new(4) };
        export.Click += (_,_) => Safe(() =>
        {
            if (Current is not { } r || answers.GetValueOrDefault(r.Id)?.Matrix is not { } value)
                throw new MathError("Calculate a matrix result before exporting its values.");
            var save = new SaveFileDialog { Filter="CSV (*.csv)|*.csv", FileName="Values.csv" };
            if (save.ShowDialog(this) == true) File.WriteAllText(save.FileName,MatrixGrid.CsvValues(value));
        });
        return export;
    }

    private void RefreshMatrixPanel()
    {
        var row = Current;
        var body = row?.Kind == "Math" ? MatrixGrid.Body(row.Formula) : null;
        if (body == null || !MatrixGrid.Shape(body,out int rows,out int cols))
        {
            matrixOwner = null;
            if (row != null && answers.GetValueOrDefault(row.Id)?.Matrix is { } result)
            {
                MatrixDock.Visibility = Visibility.Visible;
                MatrixTools.Children.Clear();
                MatrixTools.Children.Add(new TextBlock { Text=$"Matrix result · {result.Rows} × {result.Columns}", Margin=new(4) });
                MatrixTools.Children.Add(ExportValuesButton());
            }
            else MatrixDock.Visibility = Visibility.Collapsed;
            return;
        }
        MatrixDock.Visibility = Visibility.Visible;
        if (matrixOwner == row!.Id && matrixCells.GetLength(0) == rows && matrixCells.GetLength(1) == cols)
        {
            if (ReferenceEquals(shownMatrix,body)) return;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    if (!matrixCells[r,c].IsKeyboardFocused) matrixCells[r,c].Text = MatrixGrid.Cell(body,r,c).Source();
            shownMatrix = body;
            return;
        }
        matrixOwner = row.Id; shownMatrix = body;
        MatrixTools.Children.Clear();
        MatrixTools.Children.Add(new TextBlock { Text="Matrix", FontSize=18, FontWeight=FontWeights.SemiBold, Margin=new(4,6,4,8) });
        var sizes = new WrapPanel();
        TextBox SizeField(string label, int number)
        {
            sizes.Children.Add(new TextBlock { Text=label, Margin=new(4), VerticalAlignment=VerticalAlignment.Center });
            var field = new TextBox { Text = number.ToString(CultureInfo.InvariantCulture), MinWidth=38, Margin=new(2) };
            sizes.Children.Add(field); return field;
        }
        matrixRows = SizeField("Rows",rows);
        matrixColumns = SizeField("Columns",cols);
        MatrixTools.Children.Add(sizes);
        void Button(string label, Action action)
        {
            var button = new Button { Content=label, Margin=new(4), Padding=new(4) };
            button.Click += (_,_) => Safe(action);
            MatrixTools.Children.Add(button);
        }
        Button("Resize matrix", () =>
        {
            if (!int.TryParse(matrixRows.Text,out int height) || !int.TryParse(matrixColumns.Text,out int width))
                throw new MathError("Rows and columns must be positive integers.");
            var drafts = matrixCells.Cast<TextBox>().Select(cell => cell.Text).ToArray();
            UpdateMatrix(m => MatrixGrid.Resize(MatrixGrid.WithCellDrafts(m,drafts),height,width));
        });
        var grid = new Grid();
        matrixCells = new TextBox[rows,cols];
        for (int c=0; c<cols; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        for (int r=0; r<rows; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
            for (int c=0; c<cols; c++)
            {
                int rr=r, cc=c;
                var box = new TextBox { Width=72, Text=MatrixGrid.Cell(body,r,c).Source(), Margin=new(1), ToolTip=$"Cell {r+1}, {c+1}" };
                matrixCells[r,c]=box;
                void Commit()
                {
                    if (Current?.Id != row.Id) return;
                    var current = MatrixGrid.Body(Current.Formula);
                    if (!MatrixGrid.Shape(current,out int currentRows,out int currentCols) || rr >= currentRows || cc >= currentCols ||
                        MatrixGrid.Cell(current,rr,cc).Source() == box.Text) return;
                    UpdateMatrix(m => MatrixGrid.Edit(m,rr,cc,box.Text));
                }
                box.LostKeyboardFocus += (_,_) => Safe(Commit);
                box.PreviewKeyDown += (_,e) =>
                {
                    if (e.Key == Key.Enter) { e.Handled=true; Safe(Commit); }
                };
                DataObject.AddPastingHandler(box, (_,e) =>
                {
                    if (e.DataObject.GetData(DataFormats.UnicodeText) is not string text || !MatrixGrid.IsRange(text)) return;
                    e.CancelCommand();
                    Safe(() =>
                    {
                        var block = MatrixGrid.ReadTable(text,decimalComma:decimalComma.IsChecked == true);
                        UpdateMatrix(m => MatrixGrid.Paste(m,rr,cc,block));
                        if (matrixOwner == row.Id) matrixCells[rr,cc].Text = MatrixGrid.Cell(MatrixGrid.Body(Current!.Formula),rr,cc).Source();
                    });
                });
                Grid.SetRow(box,r); Grid.SetColumn(box,c); grid.Children.Add(box);
            }
        }
        MatrixTools.Children.Add(new ScrollViewer { Content=grid, HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto, MaxHeight=380 });
        MatrixTools.Children.Add(decimalComma);
        MatrixTools.Children.Add(ExportValuesButton());
        Button("Import CSV…", () =>
        {
            var open = new OpenFileDialog { Filter="CSV (*.csv)|*.csv" };
            if (open.ShowDialog(this) != true) return;
            if (new FileInfo(open.FileName).Length > 2_000_000) throw new MathError("CSV exceeds the 2 MB import limit.");
            UpdateMatrix(_ => MatrixGrid.ReadTable(File.ReadAllText(open.FileName),csv:true));
        });
        Button("Export CSV…", () =>
        {
            var save = new SaveFileDialog { Filter="CSV (*.csv)|*.csv", FileName="Matrix.csv" };
            if (save.ShowDialog(this) == true) File.WriteAllText(save.FileName,MatrixGrid.Csv(MatrixGrid.Body(Current!.Formula)));
        });
    }
}
