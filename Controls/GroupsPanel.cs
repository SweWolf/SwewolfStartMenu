using System.Windows;
using System.Windows.Controls;

namespace SwewolfStartMenu.Controls;

/// <summary>
/// Lays the tile groups out in columns, top to bottom, starting a new column when the next group does not fit
/// (like a vertical WrapPanel). Every group ends in some empty space (the spare row where a tile can be dropped,
/// and the gap to the next group). That space is not counted when deciding whether a group fits, so a group
/// whose tiles fit stays under the one above it.
/// </summary>
public class GroupsPanel : Panel
{
    /// <summary>
    /// Empty space at the bottom of every group: TilePanel's spare rows plus the group's bottom margin in the XAML (24).
    /// </summary>
    public double TrailingSpace { get; set; } = TilePanel.SpareRows * 74 + 24;

    private readonly List<Point> _positions = new();

    protected override Size MeasureOverride(Size availableSize)
    {
        _positions.Clear();
        double limit = availableSize.Height;
        double x = 0, y = 0, columnWidth = 0, tallest = 0;

        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = child.DesiredSize;

            // Does it fit below the groups already in this column? (The first group of a column always stays.)
            if (y > 0 && y + size.Height - TrailingSpace > limit)
            {
                x += columnWidth;
                y = 0;
                columnWidth = 0;
            }

            _positions.Add(new Point(x, y));
            y += size.Height;
            columnWidth = Math.Max(columnWidth, size.Width);
            tallest = Math.Max(tallest, y);
        }

        double height = double.IsInfinity(limit) ? tallest : Math.Min(tallest, limit);
        return new Size(x + columnWidth, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (int i = 0; i < InternalChildren.Count && i < _positions.Count; i++)
        {
            var child = InternalChildren[i];
            child.Arrange(new Rect(_positions[i], child.DesiredSize));
        }
        return finalSize;
    }
}
