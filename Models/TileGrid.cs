namespace SwewolfStartMenu.Models;

/// <summary>
/// The grid rules for the tiles of one group: a fixed number of columns and any number of rows.
/// Every tile has its own Col and Row, so there can be gaps. Col = -1 means "no place yet".
/// </summary>
public static class TileGrid
{
    /// <summary>Small cells across a group when it holds nothing further out (6 = three medium tiles). Keep in sync with TilePanel.Columns in the XAML.</summary>
    public const int DefaultColumns = 6;

    /// <summary>Width of a new group.</summary>
    public const int NewGroupColumns = 8;

    /// <summary>Empty columns kept to the right of the furthest tile, so there is always room to drop one further out.</summary>
    public const int SpareColumns = 4;

    /// <summary>The furthest right a tile can go. A group grows to the right as tiles are placed further out.</summary>
    public const int MaxColumns = 40;

    /// <summary>
    /// How many rows are visible on the screen, so a tile can't be put where it can't be seen. The window sets it
    /// once it knows its size. 0 means no limit (until then).
    /// </summary>
    public static int MaxRows { get; set; }

    /// <summary>True when a tile of this size fits at this place without touching another tile.</summary>
    public static bool Fits(IEnumerable<Tile> tiles, int col, int row, int colSpan, int rowSpan, Tile? ignore)
    {
        if (col < 0 || row < 0 || col + colSpan > MaxColumns) return false;
        if (MaxRows > 0 && row + rowSpan > MaxRows) return false;
        foreach (var t in tiles)
        {
            if (t == ignore || t.Col < 0 || t.Row < 0) continue;
            bool overlap = col < t.Col + t.ColSpan && t.Col < col + colSpan &&
                           row < t.Row + t.RowSpan && t.Row < row + rowSpan;
            if (overlap) return false;
        }
        return true;
    }

    /// <summary>The first free place, scanning row by row from the top left, within the default width.</summary>
    public static (int Col, int Row) FirstFree(IEnumerable<Tile> tiles, Tile tile)
    {
        var list = tiles.ToList();
        if (MaxRows <= 0)
        {
            int width = Math.Max(DefaultColumns, tile.ColSpan);
            for (int row = 0; ; row++)
                for (int col = 0; col + tile.ColSpan <= width; col++)
                    if (Fits(list, col, row, tile.ColSpan, tile.RowSpan, tile))
                        return (col, row);
        }

        // Only the visible rows can be used, so a full group grows to the right instead of downwards.
        for (int width = Math.Max(DefaultColumns, tile.ColSpan); width <= MaxColumns; width++)
            for (int row = 0; row + tile.RowSpan <= MaxRows; row++)
                for (int col = 0; col + tile.ColSpan <= width; col++)
                    if (Fits(list, col, row, tile.ColSpan, tile.RowSpan, tile))
                        return (col, row);

        // Not even room for that: put it below the others rather than lose it.
        int lastRow = list.Where(t => t != tile && t.Row >= 0).Select(t => t.Row + t.RowSpan).DefaultIfEmpty(0).Max();
        return (0, lastRow);
    }

    /// <summary>The free place closest to where the user wants the tile.</summary>
    public static (int Col, int Row) NearestFree(IEnumerable<Tile> tiles, Tile tile, int wantCol, int wantRow)
    {
        var list = tiles.ToList();
        int lastRow = list.Where(t => t != tile && t.Row >= 0).Select(t => t.Row + t.RowSpan).DefaultIfEmpty(0).Max() + 1;

        (int Col, int Row) best = (0, lastRow);
        long bestDistance = long.MaxValue;
        for (int row = 0; row <= lastRow; row++)
        {
            for (int col = 0; col + tile.ColSpan <= MaxColumns; col++)
            {
                if (!Fits(list, col, row, tile.ColSpan, tile.RowSpan, tile)) continue;
                long dc = col - wantCol, dr = row - wantRow;
                long distance = dc * dc + dr * dr;
                if (distance < bestDistance) { bestDistance = distance; best = (col, row); }
            }
        }
        return best;
    }

    /// <summary>
    /// Call after <paramref name="placed"/> got its place: every other tile it overlaps is pushed forward, each to
    /// the next free place after its old one (left to right, then the next row). Tiles that don't overlap stay put.
    /// </summary>
    public static void PushAside(TileGroup group, Tile placed)
    {
        var displaced = group.Tiles
            .Where(t => t != placed && t.Col >= 0 && t.Row >= 0 &&
                        placed.Col < t.Col + t.ColSpan && t.Col < placed.Col + placed.ColSpan &&
                        placed.Row < t.Row + t.RowSpan && t.Row < placed.Row + placed.RowSpan)
            .OrderBy(t => t.Row).ThenBy(t => t.Col)
            .Select(t => (Tile: t, t.Col, t.Row))
            .ToList();
        foreach (var d in displaced) d.Tile.Col = -1; // out of the way while they are placed again

        int width = Math.Max(group.Columns, DefaultColumns);
        foreach (var (tile, oldCol, oldRow) in displaced)
        {
            int lastRow = MaxRows > 0 ? MaxRows : oldRow + 200;
            bool found = false;
            for (int row = oldRow; !found && row + tile.RowSpan <= lastRow; row++)
                for (int col = row == oldRow ? oldCol + 1 : 0; !found && col + tile.ColSpan <= width; col++)
                    if (Fits(group.Tiles, col, row, tile.ColSpan, tile.RowSpan, tile))
                    {
                        tile.Col = col; tile.Row = row; found = true;
                    }
            if (!found) (tile.Col, tile.Row) = FirstFree(group.Tiles, tile);
        }
    }

    /// <summary>
    /// Makes sure every tile has a valid place: tiles with a good place keep it, tiles with none
    /// (new, pinned, resized into a neighbor) go to the first free place. <paramref name="keepFirst"/>
    /// is the tile that must keep its place if it collides with another one.
    /// Returns true when any tile moved.
    /// </summary>
    public static bool Normalize(TileGroup group, Tile? keepFirst = null)
    {
        var before = group.Tiles.Select(t => (t.Col, t.Row)).ToList();
        int columnsBefore = group.Columns;

        var order = group.Tiles.ToList();
        if (keepFirst != null && order.Remove(keepFirst)) order.Insert(0, keepFirst);

        var placed = new List<Tile>();
        var unplaced = new List<Tile>();
        foreach (var t in order)
        {
            if (Fits(placed, t.Col, t.Row, t.ColSpan, t.RowSpan, null)) placed.Add(t);
            else unplaced.Add(t);
        }
        foreach (var t in unplaced)
        {
            (t.Col, t.Row) = FirstFree(placed, t);
            placed.Add(t);
        }

        EnsureWidth(group);

        var after = group.Tiles.Select(t => (t.Col, t.Row)).ToList();
        return !before.SequenceEqual(after) || group.Columns != columnsBefore;
    }

    /// <summary>The column just right of the furthest tile.</summary>
    public static int Extent(TileGroup group) =>
        group.Tiles.Where(t => t.Col >= 0).Select(t => t.Col + t.ColSpan).DefaultIfEmpty(0).Max();

    /// <summary>
    /// Makes the group wide enough for its tiles, and gives a group without a width its first one.
    /// With <paramref name="withSpare"/> (after a drop) it also keeps spare columns to the right of the
    /// furthest tile. Only ever grows the group, so the groups beside it stay where they are.
    /// </summary>
    public static void EnsureWidth(TileGroup group, bool withSpare = false)
    {
        int extent = Extent(group);
        int wanted = group.Columns <= 0 ? Math.Max(NewGroupColumns, extent + SpareColumns)
                   : withSpare ? extent + SpareColumns
                   : extent;
        wanted = Math.Min(wanted, MaxColumns);
        if (group.Columns < wanted) group.Columns = wanted;
    }

    /// <summary>Forgets all places and packs the tiles again, in their list order.</summary>
    public static void Repack(TileGroup group)
    {
        foreach (var t in group.Tiles) { t.Col = -1; t.Row = -1; }
        Normalize(group);
    }
}
