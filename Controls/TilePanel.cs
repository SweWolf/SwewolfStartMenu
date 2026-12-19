using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SwewolfStartMenu.Controls;

/// <summary>
/// A grid of small square cells with a fixed number of columns. Every tile says where it sits
/// (Col, Row) and how big it is (ColSpan, RowSpan), so tiles can be put anywhere and gaps stay.
/// The panel is always a little taller than its tiles, so there is room to drop a tile below them.
/// </summary>
public class TilePanel : Panel
{
    private const int SpareRows = 2;
    private const int MaxColumns = 40; // keep equal to TileGrid.MaxColumns
    private const int MinRows = 2;

    private static FrameworkPropertyMetadata LayoutProperty(int defaultValue) =>
        new(defaultValue, FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange);

    public static readonly DependencyProperty ColProperty =
        DependencyProperty.RegisterAttached("Col", typeof(int), typeof(TilePanel), LayoutProperty(-1));
    public static readonly DependencyProperty RowProperty =
        DependencyProperty.RegisterAttached("Row", typeof(int), typeof(TilePanel), LayoutProperty(-1));
    public static readonly DependencyProperty ColSpanProperty =
        DependencyProperty.RegisterAttached("ColSpan", typeof(int), typeof(TilePanel), LayoutProperty(2));
    public static readonly DependencyProperty RowSpanProperty =
        DependencyProperty.RegisterAttached("RowSpan", typeof(int), typeof(TilePanel), LayoutProperty(2));

    public static int GetCol(DependencyObject o) => (int)o.GetValue(ColProperty);
    public static void SetCol(DependencyObject o, int v) => o.SetValue(ColProperty, v);
    public static int GetRow(DependencyObject o) => (int)o.GetValue(RowProperty);
    public static void SetRow(DependencyObject o, int v) => o.SetValue(RowProperty, v);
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

    /// <summary>Number of small cells across. The panel is wider if a tile sits further out.</summary>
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

    private Rect? _ghost;

    /// <summary>
    /// An outline drawn at a cell area (col, row, colSpan, rowSpan) while a tile is dragged over the
    /// panel, showing where it would land. Null removes it.
    /// </summary>
    public void SetGhost((int Col, int Row, int ColSpan, int RowSpan)? cells)
    {
        _ghost = cells is { } c
            ? new Rect(c.Col * CellSize + 2, c.Row * CellSize + 2, c.ColSpan * CellSize - 4, c.RowSpan * CellSize - 4)
            : null;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        // Painting the whole area (nearly transparent) also makes empty cells receive mouse and drop events.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (_ghost is { } g)
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)),
                new Pen(new SolidColorBrush(Color.FromArgb(0xAA, 0xFF, 0xFF, 0xFF)), 2), g);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        int rows = 0, cols = Columns;
        foreach (UIElement child in InternalChildren)
        {
            int cs = Math.Clamp(GetColSpan(child), 1, MaxColumns);
            int rs = Math.Max(1, GetRowSpan(child));
            child.Measure(new Size(cs * CellSize, rs * CellSize));
            rows = Math.Max(rows, Math.Max(GetRow(child), 0) + rs);
            cols = Math.Max(cols, Math.Max(GetCol(child), 0) + cs);
        }
        cols = Math.Min(cols, MaxColumns);
        return new Size(cols * CellSize, (Math.Max(rows, MinRows) + SpareRows) * CellSize);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            int cs = Math.Clamp(GetColSpan(child), 1, MaxColumns);
            int rs = Math.Max(1, GetRowSpan(child));
            int col = Math.Clamp(GetCol(child), 0, MaxColumns - cs);
            int row = Math.Max(GetRow(child), 0);
            child.Arrange(new Rect(col * CellSize, row * CellSize, cs * CellSize, rs * CellSize));
        }
        return finalSize;
    }
}
