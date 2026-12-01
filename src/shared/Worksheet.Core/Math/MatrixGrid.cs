using System.Globalization;
using System.Text;

namespace Worksheet.Core;

public static class MatrixGrid
{
    public const int PreviewRows = 12, PreviewColumns = 8;
    public static Expr Body(Expr formula) => formula.Op == ":=" ? formula.B : formula;
    public static Expr Replace(Expr formula, Expr matrix) => formula.Op == ":=" ? Expr.Bin(":=", formula.A, matrix) : matrix;

    public static bool Shape(Expr matrix, out int rows, out int columns)
    {
        rows = columns = 0;
        if (matrix.Op != "call") return false;
        if (matrix.Text == "vec" && matrix.Args.Length is > 0 and <= MatrixMath.MaxCells)
        { rows = matrix.Args.Length; columns = 1; return true; }
        return matrix.Text == "matrix" && matrix.Args.Length >= 3 &&
            int.TryParse(matrix.A.Text, NumberStyles.None, CultureInfo.InvariantCulture, out rows) &&
            int.TryParse(matrix.B.Text, NumberStyles.None, CultureInfo.InvariantCulture, out columns) &&
            rows > 0 && columns > 0 && matrix.Args.Length - 2 == (long)rows * columns && matrix.Args.Length - 2 <= MatrixMath.MaxCells;
    }
    public static int CellOffset(Expr matrix) => matrix.Text == "vec" ? 0 : 2;
    public static Expr Cell(Expr matrix, int row, int column)
    {
        if (!Shape(matrix, out int rows, out int columns) || row < 0 || column < 0 || row >= rows || column >= columns)
            throw new MathError("Cell is outside the matrix.");
        return matrix.Args[CellOffset(matrix) + row * columns + column];
    }
    public static Expr Create(int rows, int columns, Func<int,int,Expr>? cell = null)
    {
        MatrixMath.CheckSize(rows, columns);
        var args = new Expr[2 + rows * columns];
        args[0] = Expr.Num(rows.ToString(CultureInfo.InvariantCulture));
        args[1] = Expr.Num(columns.ToString(CultureInfo.InvariantCulture));
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                args[2 + r * columns + c] = cell?.Invoke(r,c) ?? Expr.Num("0");
        return new("call", "matrix", args);
    }
    public static Expr Resize(Expr matrix, int rows, int columns)
    {
        if (!Shape(matrix, out int oldRows, out int oldCols)) throw new MathError("Select a matrix to resize.");
        return Create(rows, columns, (r,c) => r < oldRows && c < oldCols ? Cell(matrix,r,c) : Expr.Num("0"));
    }
    public static Expr WithCellDrafts(Expr matrix, IReadOnlyList<string> sources)
    {
        if (!Shape(matrix, out int rows, out int columns) || sources.Count != rows * columns)
            throw new MathError("The matrix changed while editing. Select the cell again.");
        int offset = CellOffset(matrix);
        Expr[]? changed = null;
        for (int i = 0; i < sources.Count; i++)
        {
            if (matrix.Args[offset+i].Source() == sources[i]) continue;
            changed ??= (Expr[])matrix.Args.Clone();
            try { changed[offset+i] = ParseCell(sources[i]); }
            catch (MathError ex) { throw new MathError($"Row {i / columns + 1}, column {i % columns + 1}: {ex.Message}"); }
        }
        return changed == null ? matrix : matrix with { Args = changed };
    }

    private static Expr ParseCell(string text) => string.IsNullOrWhiteSpace(text) ? Expr.Num("0") : FormulaParser.ParseInteractive(text);

    public static Expr Edit(Expr matrix, int row, int column, string source)
    {
        Cell(matrix,row,column);
        Shape(matrix, out _, out int columns);
        var args = (Expr[])matrix.Args.Clone();
        args[CellOffset(matrix) + row * columns + column] = ParseCell(source);
        return matrix with { Args = args };
    }

    public static bool IsRange(string text)
    {
        var trimmed = text.TrimEnd('\r','\n');
        return trimmed.Contains('\t') || trimmed.Contains('\n') || trimmed.Contains('\r');
    }
    public static Expr Paste(Expr matrix, int row, int column, Expr block)
    {
        if (!Shape(matrix, out int rows, out int columns) || !Shape(block, out int height, out int width) ||
            row < 0 || column < 0 || row >= rows || column >= columns) throw new MathError("Select a matrix cell to paste.");
        return Create(Math.Max(rows, row+height), Math.Max(columns, column+width), (r,c) =>
            r >= row && r < row + height && c >= column && c < column + width ? Cell(block,r-row,c-column) :
            r < rows && c < columns ? Cell(matrix,r,c) : Expr.Num("0"));
    }
    public static Expr ReadTable(string source, bool csv = false, bool decimalComma = false)
    {
        if (source.Length > 2_000_000) throw new MathError("The table exceeds the 2 MB import limit.");
        var fields = new List<Expr>();
        int rows = 0, columns = 0, currentColumn = 0;
        var value = new StringBuilder();
        bool quoted = false, closed = false, pending = false;
        char delimiter = csv ? ',' : '\t';
        void Field()
        {
            if (fields.Count >= MatrixMath.MaxCells) throw new MathError($"A matrix supports at most {MatrixMath.MaxCells} cells.");
            currentColumn++;
            string text = value.ToString().Trim();
            try
            {
                if (text.Length == 0) fields.Add(Expr.Num("0"));
                else if (csv) fields.Add(FormulaParser.ParseInteractive(text));
                else
                {
                    var culture = decimalComma ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.InvariantCulture;
                    if (!double.TryParse(text, NumberStyles.Float, culture, out double number) || !double.IsFinite(number))
                        throw new MathError("Expected a finite number in the selected decimal format.");
                    fields.Add(Expr.Num(number.ToString("R", CultureInfo.InvariantCulture)));
                }
            }
            catch (MathError ex) { throw new MathError($"Row {rows+1}, column {currentColumn}: {ex.Message}"); }
            value.Clear(); closed = false;
        }
        void Row()
        {
            Field();
            if (rows == 0) columns = currentColumn;
            if (columns != currentColumn) throw new MathError($"Row {rows+1} has {currentColumn} columns; expected {columns}.");
            rows++; currentColumn = 0; pending = false;
        }
        source = source.TrimStart('\uFEFF');
        for (int i = 0; i < source.Length; i++)
        {
            char ch = source[i];
            if (quoted)
            {
                if (ch != '"') value.Append(ch);
                else if (i+1 < source.Length && source[i+1] == '"') { value.Append('"'); i++; }
                else { quoted = false; closed = true; }
                continue;
            }
            if (ch == delimiter) { Field(); pending = true; continue; }
            if (ch is '\r' or '\n')
            {
                if (ch == '\r' && i+1 < source.Length && source[i+1] == '\n') i++;
                Row(); continue;
            }
            if (closed || ch == '"' && value.Length != 0) throw new MathError($"Invalid quote at row {rows+1}, column {currentColumn+1}.");
            pending = true;
            if (ch == '"') quoted = true; else value.Append(ch);
        }
        if (quoted) throw new MathError($"Unclosed quote at row {rows+1}, column {currentColumn+1}.");
        if (pending) Row();
        return Create(rows, columns, (r,c) => fields[r * columns + c]);
    }
    public static string CsvValues(MatrixValue matrix)
    {
        MatrixMath.CheckSize(matrix.Rows, matrix.Columns);
        return string.Join("\r\n", Enumerable.Range(0, matrix.Rows).Select(r =>
            string.Join(",", Enumerable.Range(0, matrix.Columns).Select(c =>
                matrix[r,c].Value.ToString("R", CultureInfo.InvariantCulture)))));
    }

    public static string Csv(Expr matrix)
    {
        if (!Shape(matrix, out int rows, out int columns)) throw new MathError("Select a matrix to export.");
        string Escape(string text) => text.IndexOfAny([',','"','\r','\n']) < 0 ? text : "\"" + text.Replace("\"", "\"\"") + "\"";
        return string.Join("\r\n", Enumerable.Range(0,rows).Select(r =>
            string.Join(",", Enumerable.Range(0,columns).Select(c => Escape(Cell(matrix,r,c).Source())))));
    }
}
