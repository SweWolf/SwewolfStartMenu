using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using SwewolfStartMenu.Controls;
using SwewolfStartMenu.Models;
using SwewolfStartMenu.Services;

namespace SwewolfStartMenu;

/// <summary>Adding the user's own tiles: from the "Add tile" menu, pasted, or dragged in from another program.</summary>
public partial class MainWindow
{
    /// <summary>Where a new tile goes. Without a group: the first one on the screen that is shown.</summary>
    private readonly record struct Spot(TileGroup? Group = null, int Col = -1, int Row = -1);

    /// <summary>No particular place: the first free one. (Not <c>default</c>, which is the top left corner.)</summary>
    private static readonly Spot Anywhere = new(null, -1, -1);

    private MenuItem AddTileMenu(Spot? at = null)
    {
        var spot = at ?? Anywhere;
        var menu = new MenuItem { Header = "Add tile" };
        menu.Items.Add(NewItem("Program or file...", (_, _) => AddFileTile(spot)));
        menu.Items.Add(NewItem("Folder...", (_, _) => AddFolderTile(spot)));
        menu.Items.Add(NewItem("Website...", (_, _) => AddWebsiteTile(spot)));
        menu.Items.Add(new Separator());
        var paste = NewItem("Paste from clipboard", (_, _) => PasteTiles(spot));
        paste.InputGestureText = "Ctrl+V";
        paste.IsEnabled = Pasteable().Count > 0;
        menu.Items.Add(paste);
        return menu;
    }

    private void AddFileTile(Spot spot)
    {
        var dlg = new OpenFileDialog { Title = "Add tile", Filter = "All files (*.*)|*.*", DereferenceLinks = false, Multiselect = true };
        if (dlg.ShowDialog(this) != true) return;
        foreach (string file in dlg.FileNames)
        {
            AddPathTile(file, spot);
            spot = spot with { Col = -1, Row = -1 }; // only the first one goes where the click was
        }
    }

    private void AddFolderTile(Spot spot)
    {
        var dlg = new OpenFolderDialog { Title = "Add tile" };
        if (dlg.ShowDialog(this) == true) AddPathTile(dlg.FolderName, spot);
    }

    private void AddWebsiteTile(Spot spot)
    {
        var address = new PromptWindow("Add website", "Web address:", "https://") { Owner = this };
        if (address.ShowDialog() != true) return;
        if (WebAddress(address.Value) is not Uri uri)
        {
            ShowMessage($"\"{address.Value}\" is not a web address.", MessageBoxImage.Warning);
            return;
        }
        var name = new PromptWindow("Add website", "Name of the tile:", SiteName(uri)) { Owner = this };
        if (name.ShowDialog() == true) AddWebTile(uri, name.Value, spot);
    }

    /// <summary>The address with https:// added when it has no scheme. Null when it is not a web address.</summary>
    private static Uri? WebAddress(string text)
    {
        text = text.Trim();
        if (!text.Contains("://")) text = "https://" + text;
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && uri.Host.Length > 0
            ? uri : null;
    }

    private static string SiteName(Uri uri) => uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;

    private void AddPathTile(string source, Spot spot) =>
        AddOwnTile(source, () => (OwnShortcuts.ForFile(source), OwnShortcuts.NameFor(source)), spot);

    private void AddWebTile(Uri address, string name, Spot spot) =>
        AddOwnTile(address.AbsoluteUri, () => (OwnShortcuts.ForWebsite(address, name), name), spot);

    private void AddOwnTile(string source, Func<(string Path, string Name)> make, Spot spot)
    {
        if (_layout.IsReadOnly) return;
        try
        {
            var (path, name) = make();
            var tile = new Tile { Name = name, Path = path, Size = TileSize.Medium };
            var group = spot.Group ?? FirstGroup(CurrentGroups);
            group.Tiles.Add(tile);
            if (spot.Col >= 0)
            {
                (tile.Col, tile.Row) = (spot.Col, spot.Row);
                TileGrid.PushAside(group, tile);
                TileGrid.EnsureWidth(group, withSpare: true);
            }
            else TileGrid.Normalize(group);
            foreach (var folder in Folders()) folder.RefreshPreview();
            SaveLayout();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                       or System.Runtime.InteropServices.COMException)
        {
            ShowMessage($"A tile could not be made for \"{source}\":\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    // ---------- Pasted ----------

    /// <summary>One thing to make a tile of: a file or folder, or a web address.</summary>
    private readonly record struct Pasted(string? File, Uri? Address);

    /// <summary>
    /// What on the clipboard can become tiles: copied files and folders, or text that is nothing but full paths that
    /// exist or web addresses, one per line. Empty for anything else.
    /// </summary>
    private static List<Pasted> Pasteable()
    {
        try
        {
            return Pasteable(Clipboard.GetDataObject());
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            return new List<Pasted>(); // another program is holding the clipboard
        }
    }

    private static List<Pasted> Pasteable(IDataObject? data)
    {
        var result = new List<Pasted>();
        if (data?.GetData(DataFormats.FileDrop) is string[] files)
        {
            result.AddRange(files.Select(f => new Pasted(f, null)));
            return result;
        }
        if (data?.GetData(DataFormats.UnicodeText) is not string text || text.Length > 20_000) return result;

        foreach (string line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string item = line.Trim('"').Trim(); // Explorer's "Copy as path" puts quotes around it
            bool web = !item.Any(char.IsWhiteSpace) &&
                       (item.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                        item.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                        item.StartsWith("www.", StringComparison.OrdinalIgnoreCase));
            if (web && WebAddress(item) is Uri address)
            {
                result.Add(new Pasted(null, address));
                continue;
            }
            if (item.StartsWith("file:///", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(item, UriKind.Absolute, out var local))
                item = local.LocalPath;
            item = Environment.ExpandEnvironmentVariables(item);
            if (Path.IsPathFullyQualified(item) && (File.Exists(item) || Directory.Exists(item)))
                result.Add(new Pasted(item, null));
            else
                return new List<Pasted>(); // some other text: leave it all alone
        }
        return result;
    }

    /// <summary>Makes tiles of what is on the clipboard. False when there is nothing to make one of.</summary>
    private bool PasteTiles(Spot spot)
    {
        var items = Pasteable();
        foreach (var item in items)
        {
            if (item.Address != null) AddWebTile(item.Address, SiteName(item.Address), spot);
            else AddPathTile(item.File!, spot);
            spot = spot with { Col = -1, Row = -1 };
        }
        return items.Count > 0;
    }

    /// <summary>
    /// Ctrl+V adds tiles only where it can't mean pasting text: not in a group title, and in the search box only
    /// while that is empty.
    /// </summary>
    private bool CanPasteTiles() =>
        !_layout.IsReadOnly && TilesScroll.IsVisible && AllAppsButton.IsChecked != true &&
        (Keyboard.FocusedElement is not TextBox box || (box == SearchBox && SearchBox.Text.Length == 0));

    /// <summary>The place in a group that the mouse points at, else the default place.</summary>
    private static Spot SpotUnderMouse()
    {
        var element = Mouse.DirectlyOver as DependencyObject;
        while (element is Visual && element is not TilePanel) element = VisualTreeHelper.GetParent(element);
        return element is TilePanel { DataContext: TileGroup group } panel ? SpotAt(group, panel, Mouse.GetPosition(panel)) : Anywhere;
    }

    /// <summary>Where a tile of the usual size goes when put at this point of a group.</summary>
    private static Spot SpotAt(TileGroup group, TilePanel panel, Point pos)
    {
        int col = Math.Clamp((int)Math.Round(pos.X / panel.CellSize) - 1, 0, TileGrid.MaxColumns - 2);
        int row = Math.Max((int)Math.Round(pos.Y / panel.CellSize) - 1, 0);
        if (TileGrid.MaxRows > 0) row = Math.Min(row, Math.Max(TileGrid.MaxRows - 2, 0));
        return new Spot(group, col, row);
    }

    // ---------- Dragged in from another program ----------

    /// <summary>Files from Windows Explorer or the desktop, or a web address from a browser.</summary>
    private static bool IsFromOutside(IDataObject data) =>
        data.GetDataPresent(DataFormats.FileDrop) || DraggedAddress(data) != null;

    /// <summary>Never Move: the program the drag comes from could then delete the original.</summary>
    private static DragDropEffects OutsideEffect(DragEventArgs e) =>
        (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : e.AllowedEffects & DragDropEffects.Copy;

    private static Uri? DraggedAddress(IDataObject data)
    {
        string? text = data.GetData(DataFormats.UnicodeText) as string;
        text = text?.Trim();
        return text != null && !text.Any(char.IsWhiteSpace) &&
               (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            ? WebAddress(text) : null;
    }

    /// <summary>A dragged link's title: browsers offer it as the name of a .url file.</summary>
    private static string? DraggedTitle(IDataObject data)
    {
        const int nameOffset = 76, nameBytes = 520; // FILEGROUPDESCRIPTORW: the first file's name
        if (data.GetData("FileGroupDescriptorW") is not MemoryStream stream) return null;
        byte[] bytes = stream.ToArray();
        if (bytes.Length < nameOffset + nameBytes) return null;
        string name = System.Text.Encoding.Unicode.GetString(bytes, nameOffset, nameBytes).Split('\0')[0];
        if (name.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        return name.Trim().Length > 0 ? name.Trim() : null;
    }

    private void DropFromOutside(IDataObject data, Spot spot, Tile? into)
    {
        // Onto a folder tile: the new tiles go into the folder.
        if (into != null) spot = new Spot(FirstGroup(into.Folder!));

        if (data.GetData(DataFormats.FileDrop) is string[] files)
        {
            foreach (string file in files)
            {
                AddPathTile(file, spot);
                spot = spot with { Col = -1, Row = -1 };
            }
        }
        else if (DraggedAddress(data) is Uri address)
        {
            AddWebTile(address, DraggedTitle(data) ?? SiteName(address), spot);
        }
    }

    /// <summary>Where something from outside would land in a group, and the folder under the mouse if there is one.</summary>
    private (Spot Spot, TilePanel Panel, Tile? Into)? OutsideTarget(object sender, DragEventArgs e)
    {
        if (_layout.IsReadOnly || (sender as FrameworkElement)?.DataContext is not TileGroup group ||
            FindDescendant<TilePanel>((DependencyObject)sender) is not TilePanel panel || !IsFromOutside(e.Data))
            return null;

        var pos = e.GetPosition(panel);
        var into = group.Tiles.FirstOrDefault(t => t.IsFolder && t.Col >= 0 &&
            pos.X / panel.CellSize >= t.Col && pos.X / panel.CellSize < t.Col + t.ColSpan &&
            pos.Y / panel.CellSize >= t.Row && pos.Y / panel.CellSize < t.Row + t.RowSpan);
        return (SpotAt(group, panel, pos), panel, into);
    }

    // Outside the groups: the tile goes to the first free place of the first group.
    private void Board_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = !_layout.IsReadOnly && IsFromOutside(e.Data) ? OutsideEffect(e) : DragDropEffects.None;
        e.Handled = true;
    }

    private void Board_Drop(object sender, DragEventArgs e)
    {
        if (!_layout.IsReadOnly && IsFromOutside(e.Data))
        {
            var data = e.Data;
            Dispatcher.BeginInvoke(() => DropFromOutside(data, Anywhere, null));
        }
        e.Handled = true;
    }
}
