using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using SwewolfStartMenu.Models;

namespace SwewolfStartMenu.Services;

/// <summary>
/// The bookmarks of a Chromium browser (Google Chrome, Brave, Microsoft Edge) as a layout: its folders first, then its bookmarks,
/// in the browser's order. The bookmark files are only ever read; the layout made here is never saved.
/// </summary>
public static class BrowserBookmarks
{
    /// <summary>A supported browser. Key starts the stand-in for a layout's file path: "chrome:Default".</summary>
    private sealed record Browser(string Key, string Name, string UserData, string Exe)
    {
        /// <summary>What the browser itself calls them: Edge says favorites.</summary>
        public string Items { get; init; } = "Bookmarks";
    }

    private static readonly Browser[] Browsers =
    {
        new("chrome", "Chrome", Local("Google", "Chrome", "User Data"), "chrome.exe"),
        new("brave", "Brave", Local("BraveSoftware", "Brave-Browser", "User Data"), "brave.exe"),
        new("edge", "Edge", Local("Microsoft", "Edge", "User Data"), "msedge.exe") { Items = "Favorites" }
    };

    private static string Local(params string[] parts) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Path.Combine(parts));

    /// <summary>The browser and the profile folder that a path such as "brave:Profile 1" stands for, or null.</summary>
    private static (Browser Browser, string Profile)? Parse(string layoutPath)
    {
        int colon = layoutPath.IndexOf(':');
        var browser = colon < 0 ? null : Browsers.FirstOrDefault(b => b.Key == layoutPath[..colon]);
        return browser == null ? null : (browser, layoutPath[(colon + 1)..]);
    }

    /// <summary>The profiles of installed browsers that have at least one bookmark, with the name to show in the Layout menu.</summary>
    public static List<(string Path, string Name)> Profiles() => Browsers.SelectMany(Profiles).ToList();

    private static List<(string Path, string Name)> Profiles(Browser browser)
    {
        var found = new List<(string Dir, string Name)>();
        if (FindExe(browser.Exe) == null) return new(); // uninstalled browsers can leave their files behind

        try
        {
            using var state = ReadJson(Path.Combine(browser.UserData, "Local State"));
            foreach (var profile in state.RootElement.GetProperty("profile").GetProperty("info_cache").EnumerateObject())
            {
                if (HasBookmarks(browser, profile.Name))
                    found.Add((profile.Name, profile.Value.TryGetProperty("name", out var n) ? n.GetString() ?? profile.Name : profile.Name));
            }
        }
        catch (Exception ex) when (IsReadError(ex))
        {
            // The browser is not installed, or a file can't be read: there is nothing to offer.
        }

        string title = $"{browser.Name} {browser.Items.ToLowerInvariant()}";
        return found
            .Select(p => (browser.Key + ":" + p.Dir, found.Count == 1 ? title : $"{title} ({p.Name})"))
            .ToList();
    }

    private static bool HasBookmarks(Browser browser, string profile)
    {
        try
        {
            using var file = ReadJson(Path.Combine(browser.UserData, profile, "Bookmarks"));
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
        var (browser, profile) = Parse(layoutPath) ?? throw new InvalidDataException("Unknown browser.");
        try
        {
            using var file = ReadJson(Path.Combine(browser.UserData, profile, "Bookmarks"));
            var roots = file.RootElement.GetProperty("roots");

            // The top screen holds the browser's collections as folders, the bookmarks bar first.
            var folders = new List<Tile>();
            using var icons = new BrowserFavicons(Path.Combine(browser.UserData, profile));
            foreach (var (key, name) in new[]
                     {
                         ("bookmark_bar", $"{browser.Items} bar"),
                         ("other", $"Other {browser.Items.ToLowerInvariant()}"),
                         ("synced", $"Mobile {browser.Items.ToLowerInvariant()}")
                     })
            {
                if (roots.TryGetProperty(key, out var root) && root.TryGetProperty("children", out var c) && c.GetArrayLength() > 0)
                    folders.Add(Folder(name, root, cellRows, icons, browser.Items));
            }

            return new StartLayout
            {
                Name = Profiles().FirstOrDefault(p => p.Path == layoutPath).Name ?? $"{browser.Name} {browser.Items.ToLowerInvariant()}",
                FilePath = layoutPath,
                IsReadOnly = true,
                Groups = Arrange(folders, new List<Tile>(), cellRows, browser.Items)
            };
        }
        catch (Exception ex) when (IsReadError(ex))
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    private static bool IsReadError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException;

    // Opened so that the browser can go on writing (or replacing) the file meanwhile.
    private static JsonDocument ReadJson(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 256 });
    }

    private static void Read(JsonElement folder, List<Tile> folders, List<Tile> bookmarks, int cellRows, BrowserFavicons icons, string title)
    {
        if (!folder.TryGetProperty("children", out var children)) return;
        foreach (var child in children.EnumerateArray())
        {
            string name = child.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            if (child.TryGetProperty("type", out var type) && type.GetString() == "folder")
            {
                folders.Add(Folder(name, child, cellRows, icons, title));
                continue;
            }

            string url = child.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
            if (!CanOpen(url)) continue; // a "javascript:" bookmarklet only works inside a page
            if (name.Length == 0) name = Site(url);
            // The site's own icon when the browser has one. They are small, so they are shown near their real size.
            var tile = icons.Find(url) is var (image, width)
                ? new Tile { Name = name, Url = url, FixedIcon = image, IconSize = width >= 32 ? 32 : 24 }
                : new Tile { Name = name, Url = url, FixedIcon = LetterIcon(url, name), IconSize = 40 };
            bookmarks.Add(tile);
        }
    }

    private static Tile Folder(string name, JsonElement element, int cellRows, BrowserFavicons icons, string title)
    {
        var folders = new List<Tile>();
        var bookmarks = new List<Tile>();
        Read(element, folders, bookmarks, cellRows, icons, title);
        return new Tile { Name = name, Folder = Arrange(folders, bookmarks, cellRows, title) };
    }

    // ---------- Placing the tiles ----------

    private static ObservableCollection<TileGroup> Arrange(List<Tile> folders, List<Tile> bookmarks, int cellRows, string title)
    {
        var groups = new ObservableCollection<TileGroup>();
        AddGroups(groups, "Folders", folders, cellRows);
        AddGroups(groups, title, bookmarks, cellRows);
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

    /// <summary>Opens the address in the browser and profile the bookmark came from.</summary>
    public static void Open(string url, string layoutPath)
    {
        if (!CanOpen(url) || Parse(layoutPath) is not var (browser, profile)) return;
        string? exe = FindExe(browser.Exe);
        if (exe != null)
        {
            var info = new ProcessStartInfo(exe) { UseShellExecute = false };
            info.ArgumentList.Add("--profile-directory=" + profile);
            info.ArgumentList.Add(url);
            Process.Start(info);
        }
        else if (url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); // the default browser
        }
    }

    private static string? FindExe(string exe)
    {
        string key = @"Software\Microsoft\Windows\CurrentVersion\App Paths\" + exe;
        foreach (var hive in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
        {
            using var k = hive.OpenSubKey(key);
            if (k?.GetValue(null) is string path && File.Exists(path)) return path;
        }
        return null;
    }

    // ---------- The pictures ----------
    // For a site the browser has no icon for: the first letter of the site's name, in a color that goes with the site.

    private static string Site(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Host.Length == 0) return url;
        return uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
    }

    private static readonly string[] Colors =
        { "#FFD13438", "#FFCA5010", "#FF986F0B", "#FF107C10", "#FF038387", "#FF005A9E", "#FF744DA9", "#FFC239B3", "#FF4C5560" };

    private static readonly Dictionary<(char, int), ImageSource> Letters = new();

    internal static ImageSource LetterIcon(string url, string name)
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
