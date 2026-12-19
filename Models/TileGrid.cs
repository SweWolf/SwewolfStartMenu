namespace SwewolfStartMenu.Models;

/// <summary>
/// The grid rules for the tiles of one group: a fixed number of columns and any number of rows.
/// Every tile has its own Col and Row, so there can be gaps. Col = -1 means "no place yet".
/// </summary>
public static class TileGrid
{
    /// <summary>Small cells across a group (6 = three medium tiles). Keep in sync with TilePanel.Columns in the XAML.</summary>
    public const int Columns = 6;

    /// <summary>True when a tile of this size fits at this place without touching another tile.</summary>
    public static bool Fits(IEnumerable<Tile> tiles, int col, int row, int colSpan, int rowSpan, Tile? ignore)
    {
        if (col < 0 || row < 0 || col + colSpan > Columns) return false;
        foreach (var t in tiles)
        {
            if (t == ignore || t.Col < 0 || t.Row < 0) continue;
            bool overlap = col < t.Col + t.ColSpan && t.Col < col + colSpan &&
                           row < t.Row + t.RowSpan && t.Row < row + rowSpan;
            if (overlap) return false;
        }
        return true;
    }

    /// <summary>The first free place, scanning row by row from the top left.</summary>
    public static (int Col, int Row) FirstFree(IEnumerable<Tile> tiles, Tile tile)
    {
        var list = tiles.ToList();
        for (int row = 0; ; row++)
            for (int col = 0; col + tile.ColSpan <= Columns; col++)
                if (Fits(list, col, row, tile.ColSpan, tile.RowSpan, tile))
                    return (col, row);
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
            for (int col = 0; col + tile.ColSpan <= Columns; col++)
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
    /// Makes sure every tile has a valid place: tiles with a good place keep it, tiles with none
    /// (new, pinned, resized into a neighbor) go to the first free place. <paramref name="keepFirst"/>
    /// is the tile that must keep its place if it collides with another one.
    /// Returns true when any tile moved.
    /// </summary>
    public static bool Normalize(TileGroup group, Tile? keepFirst = null)
    {
        var before = group.Tiles.Select(t => (t.Col, t.Row)).ToList();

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

        var after = group.Tiles.Select(t => (t.Col, t.Row)).ToList();
        return !before.SequenceEqual(after);
    }

    /// <summary>Forgets all places and packs the tiles again, in their list order.</summary>
    public static void Repack(TileGroup group)
    {
        foreach (var t in group.Tiles) { t.Col = -1; t.Row = -1; }
        Normalize(group);
    }
}
