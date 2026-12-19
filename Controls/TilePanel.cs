using System.Windows;
using System.Windows.Controls;

namespace SwewolfStartMenu.Controls;

/// <summary>
/// Lays tiles out on a grid of small squares, like the Windows 10 Start menu: a fixed number of
/// columns, each tile takes ColSpan x RowSpan cells and goes to the first free place.
/// </summary>
public class TilePanel : Panel
{
    public static readonly DependencyProperty ColSpanProperty = DependencyProperty.RegisterAttached(
        "ColSpan", typeof(int), typeof(TilePanel),
        new FrameworkPropertyMetadata(2, FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static readonly DependencyProperty RowSpanProperty = DependencyProperty.RegisterAttached(
        "RowSpan", typeof(int), typeof(TilePanel),
        new FrameworkPropertyMetadata(2, FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static int GetColSpan(DependencyObject o) => (int)o.GetValue(ColSpanProperty);
    public static void SetColSpan(DependencyObject o, int v) => o.SetValue(ColSpanProperty, v);
    public static int GetRowSpan(DependencyObject o) => (int)o.GetValue(RowSpanProperty);
    public static void SetRowSpan(DependencyObject o, int v) => o.SetValue(RowSpanProperty, v);

    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(int), typeof(TilePanel),
        new FrameworkPropertyMetadata(6, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty CellSizeProperty = DependencyProperty.Register(
        nameof(CellSize), typeof(double), typeof(TilePanel),
        new FrameworkPropertyMetadata(74.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Number of small cells across (6 = three medium tiles).</summary>
    public int Columns
    {
        get => (int)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    /// <summary>Width and height of one small cell, including the gap.</summary>
    public double CellSize
    {
        get => (double)GetValue(CellSizeProperty);
        set => SetValue(CellSizeProperty, value);
    }

    private readonly List<(int Col, int Row, int ColSpan, int RowSpan)> _places = new();

    private void Pack()
    {
        _places.Clear();
        var used = new List<bool[]>(); // one bool[Columns] per row

        bool Free(int col, int row, int cs, int rs)
        {
            for (int r = row; r < row + rs; r++)
            {
                if (r >= used.Count) continue;
                for (int c = col; c < col + cs; c++)
                    if (used[r][c]) return false;
            }
            return true;
        }

        foreach (UIElement child in InternalChildren)
        {
            int cs = Math.Clamp(GetColSpan(child), 1, Columns);
            int rs = Math.Max(1, GetRowSpan(child));
            int placedCol = 0, placedRow = 0;
            bool placed = false;
            for (int row = 0; !placed; row++)
            {
                for (int col = 0; col + cs <= Columns; col++)
                {
                    if (!Free(col, row, cs, rs)) continue;
                    placedCol = col; placedRow = row; placed = true;
                    break;
                }
            }

            while (used.Count < placedRow + rs) used.Add(new bool[Columns]);
            for (int r = placedRow; r < placedRow + rs; r++)
                for (int c = placedCol; c < placedCol + cs; c++)
                    used[r][c] = true;

            _places.Add((placedCol, placedRow, cs, rs));
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Pack();
        int rows = 0;
        for (int i = 0; i < InternalChildren.Count; i++)
        {
            var p = _places[i];
            InternalChildren[i].Measure(new Size(p.ColSpan * CellSize, p.RowSpan * CellSize));
            rows = Math.Max(rows, p.Row + p.RowSpan);
        }
        // Always at least one row high, so an empty group can still receive a drop.
        return new Size(Columns * CellSize, Math.Max(rows, 1) * CellSize);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (int i = 0; i < InternalChildren.Count && i < _places.Count; i++)
        {
            var p = _places[i];
            InternalChildren[i].Arrange(new Rect(
                p.Col * CellSize, p.Row * CellSize, p.ColSpan * CellSize, p.RowSpan * CellSize));
        }
        return finalSize;
    }
}
