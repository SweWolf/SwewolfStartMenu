using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using SwewolfStartMenu.Models;

namespace SwewolfStartMenu.Services;

/// <summary>
/// Google Chrome's bookmarks as a layout: its folders first, then its bookmarks, in Chrome's order.
/// The bookmark files are only ever read; the layout made here is never saved.
/// </summary>
public static class ChromeBookmarks
{
    /// <summary>Stands in for a layout's file path: "chrome:" and the profile's folder name.</summary>
    public const string PathPrefix = "chrome:";

    private static string UserData { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "User Data");

    /// <summary>The Chrome profiles that have bookmarks, with the name to show in the Layout menu.</summary>
    public static List<(string Path, string Name)> Profiles()
    {
        var found = new List<(string Dir, string Name)>();
        try
        {
            using var state = ReadJson(Path.Combine(UserData, "Local State"));
            foreach (var profile in state.RootElement.GetProperty("profile").GetProperty("info_cache").EnumerateObject())
            {
                if (HasBookmarks(profile.Name))
                    found.Add((profile.Name, profile.Value.TryGetProperty("name", out var n) ? n.GetString() ?? profile.Name : profile.Name));
            }
        }
        catch (Exception ex) when (IsReadError(ex))
        {
            // No Chrome, or a file that can't be read: there is nothing to offer.
        }

        return found
            .Select(p => (PathPrefix + p.Dir, found.Count == 1 ? "Chrome bookmarks" : $"Chrome bookmarks ({p.Name})"))
            .ToList();
    }

    private static bool HasBookmarks(string profile)
    {
        try
        {
            using var file = ReadJson(Path.Combine(UserData, profile, "Bookmarks"));
            return file.RootElement.GetProperty("roots").EnumerateObject().Any(r =>
                r.Value.ValueKind == JsonValueKind.Object && r.Value.TryGetProperty("children", out var c) && c.GetArrayLength() > 0);
        }
        catch (Exception ex) when (IsReadError(ex))
        {
            return false;
        }
    }

    /// <summary>Reads the bookmarks into a new layout, laid out for a screen with this many rows of cells.</summary>
    /// <exception cref="InvalidDataException">The bookmark file is missing or can't be read.</exception>
    public static StartLayout Load(string layoutPath, int cellRows)
    {
        string profile = layoutPath[PathPrefix.Length..];
        try
        {
            using var file = ReadJson(Path.Combine(UserData, profile, "Bookmarks"));
            var roots = file.RootElement.GetProperty("roots");

            // The top screen holds Chrome's collections as folders, the bookmarks bar first.
            var folders = new List<Tile>();
            using var icons = new ChromeFavicons(Path.Combine(UserData, profile));
            foreach (var (key, name) in new[] { ("bookmark_bar", "Bookmarks bar"), ("other", "Other bookmarks"), ("synced", "Mobile bookmarks") })
            {
                if (roots.TryGetProperty(key, out var root) && root.TryGetProperty("children", out var c) && c.GetArrayLength() > 0)
                    folders.Add(Folder(name, root, cellRows, icons));
            }

            return new StartLayout
            {
                Name = Profiles().FirstOrDefault(p => p.Path == layoutPath).Name ?? "Chrome bookmarks",
                FilePath = layoutPath,
                IsReadOnly = true,
                Groups = Arrange(folders, new List<Tile>(), cellRows)
            };
        }
        catch (Exception ex) when (IsReadError(ex))
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    private static bool IsReadError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException;

    // Opened so that Chrome can go on writing (or replacing) the file meanwhile.
    private static JsonDocument ReadJson(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 256 });
    }

    private static void Read(JsonElement folder, List<Tile> folders, List<Tile> bookmarks, int cellRows, ChromeFavicons icons)
    {
        if (!folder.TryGetProperty("children", out var children)) return;
        foreach (var child in children.EnumerateArray())
        {
            string name = child.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            if (child.TryGetProperty("type", out var type) && type.GetString() == "folder")
            {
                folders.Add(Folder(name, child, cellRows, icons));
                continue;
            }

            string url = child.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
            if (!CanOpen(url)) continue; // a "javascript:" bookmarklet only works inside a page
            if (name.Length == 0) name = Site(url);
            // The site's own icon when Chrome has one. They are small, so they are shown near their real size.
            var tile = icons.Find(url) is var (image, width)
                ? new Tile { Name = name, Url = url, FixedIcon = image, IconSize = width >= 32 ? 32 : 24 }
                : new Tile { Name = name, Url = url, FixedIcon = LetterIcon(url, name), IconSize = 40 };
            bookmarks.Add(tile);
        }
    }

    private static Tile Folder(string name, JsonElement element, int cellRows, ChromeFavicons icons)
    {
        var folders = new List<Tile>();
        var bookmarks = new List<Tile>();
        Read(element, folders, bookmarks, cellRows, icons);
        return new Tile { Name = name, Folder = Arrange(folders, bookmarks, cellRows) };
    }

    // ---------- Placing the tiles ----------

    private static ObservableCollection<TileGroup> Arrange(List<Tile> folders, List<Tile> bookmarks, int cellRows)
    {
        var groups = new ObservableCollection<TileGroup>();
        AddGroups(groups, "Folders", folders, cellRows);
        AddGroups(groups, "Bookmarks", bookmarks, cellRows);
        return groups;
    }

    /// <summary>Medium tiles, left to right and then down. More than fit in one group continue in the next.</summary>
    private static void AddGroups(ObservableCollection<TileGroup> groups, string title, List<Tile> tiles, int cellRows)
    {
        if (tiles.Count == 0) return;
        int rows = Math.Max(cellRows / 2, 1);
        int across = Math.Clamp((tiles.Count + rows - 1) / rows, Math.Min(tiles.Count, 8), TileGrid.MaxColumns / 2);

        foreach (var chunk in tiles.Chunk(across * rows))
        {
            var group = new TileGroup { Title = title, Columns = across * 2, IsReadOnly = true };
            for (int i = 0; i < chunk.Length; i++)
            {
                (chunk[i].Col, chunk[i].Row) = (i % across * 2, i / across * 2);
                group.Tiles.Add(chunk[i]);
            }
            groups.Add(group);
        }
    }

    // ---------- Opening ----------

    private static bool CanOpen(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "file" or "chrome";

    /// <summary>Opens the address in Chrome, in the profile the bookmark came from.</summary>
    public static void Open(string url, string layoutPath)
    {
        if (!CanOpen(url)) return;
        string? chrome = FindChrome();
        if (chrome != null)
        {
            var info = new ProcessStartInfo(chrome) { UseShellExecute = false };
            info.ArgumentList.Add("--profile-directory=" + layoutPath[PathPrefix.Length..]);
            info.ArgumentList.Add(url);
            Process.Start(info);
        }
        else if (url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); // the default browser
        }
    }

    private static string? FindChrome()
    {
        const string key = @"Software\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe";
        foreach (var hive in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
        {
            using var k = hive.OpenSubKey(key);
            if (k?.GetValue(null) is string path && File.Exists(path)) return path;
        }
        return null;
    }

    // ---------- The pictures ----------
    // For a site Chrome has no icon for: the first letter of the site's name, in a color that goes with the site.

    private static string Site(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Host.Length == 0) return url;
        return uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
    }

    private static readonly string[] Colors =
        { "#FFD13438", "#FFCA5010", "#FF986F0B", "#FF107C10", "#FF038387", "#FF005A9E", "#FF744DA9", "#FFC239B3", "#FF4C5560" };

    private static readonly Dictionary<(char, int), ImageSource> Letters = new();

    private static ImageSource LetterIcon(string url, string name)
    {
        string site = Site(url);
        char letter = char.ToUpperInvariant((name + site).FirstOrDefault(char.IsLetterOrDigit, '?'));
        int color = (int)((uint)site.Aggregate(17, (hash, c) => unchecked(hash * 31 + c)) % Colors.Length);
        if (Letters.TryGetValue((letter, color), out var known)) return known;

        var text = new FormattedText(letter.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 34, Brushes.White, 1.0);
        var shape = text.BuildGeometry(new Point(0, 0));
        var bounds = shape.Bounds;
        shape.Transform = new TranslateTransform(32 - bounds.X - bounds.Width / 2, 32 - bounds.Y - bounds.Height / 2);

        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing((Brush)new BrushConverter().ConvertFromString(Colors[color])!,
            new Pen(Brushes.White, 2), new EllipseGeometry(new Point(32, 32), 31, 31)));
        drawing.Children.Add(new GeometryDrawing(Brushes.White, null, shape));
        var image = new DrawingImage(drawing);
        image.Freeze();
        Letters[(letter, color)] = image;
        return image;
    }
}
