using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media;
using SwewolfStartMenu.Models;

namespace SwewolfStartMenu.Services;

/// <summary>
/// The SweWolf Software applications as a layout. The list is swewolf-apps.json in this app's GitHub repository: a copy is
/// built into the EXE, and a newer one is downloaded to the Local cache. Only apps with a public repository belong in it.
/// The apps' icons are built in too (Assets\Apps), so an app that is not on this computer has its picture; for one that
/// was added to the list later, the icon is downloaded from that app's own repository. The layout is never saved.
/// </summary>
public static class SwewolfApps
{
    /// <summary>The stand-in for a layout's file path.</summary>
    public const string LayoutPath = "swewolfsoftware:";

    public const string Name = "SweWolf Software applications";

    private const string ListUrl = "https://raw.githubusercontent.com/SweWolf/SwewolfStartMenu/main/swewolf-apps.json";
    private const string FileName = "swewolf-apps.json";
    private const int MaxBytes = 100 * 1024;

    private sealed class Catalog
    {
        /// <summary>yyyy-MM-dd: of the built-in and the downloaded list, the later one counts.</summary>
        public string Updated { get; set; } = "";
        public List<App> Apps { get; set; } = new();
    }

    private sealed class App
    {
        public string Group { get; set; } = "";
        public string Name { get; set; } = "";

        /// <summary>The name of the EXE, of its folder and of its GitHub repository.</summary>
        [System.Text.Json.Serialization.JsonPropertyName("app")]
        public string Id { get; set; } = "";

        /// <summary>Where the icon file is in the app's repository.</summary>
        public string Icon { get; set; } = "";
        public string Description { get; set; } = "";
    }

    private static string CacheFile => Path.Combine(AppPaths.CacheFolder, FileName);

    private static bool _downloaded;

    /// <summary>
    /// Downloads the list and any icons it needs, once per run. True when that brought something new. Without a
    /// connection nothing happens.
    /// </summary>
    public static async Task<bool> Update()
    {
        if (_downloaded) return false;
        _downloaded = true;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = MaxBytes };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SwewolfStartMenu");
        bool news = false;
        try
        {
            string text = await http.GetStringAsync(ListUrl);
            if (Parse(text) is Catalog found && string.CompareOrdinal(found.Updated, Current().Updated) > 0)
            {
                Directory.CreateDirectory(AppPaths.CacheFolder);
                File.WriteAllText(CacheFile, text);
                news = true;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException) { }

        foreach (var app in Current().Apps.Where(a => a.Icon.Length > 0 && Icon(a.Id) == null))
        {
            try
            {
                byte[] bytes = await http.GetByteArrayAsync($"https://raw.githubusercontent.com/SweWolf/{app.Id}/HEAD/{app.Icon}");
                if (SiteIcons.Decode(bytes) == null) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(IconCacheFile(app.Id))!);
                File.WriteAllBytes(IconCacheFile(app.Id), bytes);
                news = true;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException) { }
        }
        return news;
    }

    private static string IconCacheFile(string app) => Path.Combine(AppPaths.CacheFolder, "AppIcons", app + ".icon");

    /// <summary>The built-in icon of an app, or the downloaded one. Null when there is neither.</summary>
    private static ImageSource? Icon(string app)
    {
        try
        {
            using var builtIn = typeof(SwewolfApps).Assembly.GetManifestResourceStream($"apps/{app}.ico");
            if (builtIn != null)
            {
                var bytes = new MemoryStream();
                builtIn.CopyTo(bytes);
                return SiteIcons.Decode(bytes.ToArray());
            }
            return File.Exists(IconCacheFile(app)) ? SiteIcons.Decode(File.ReadAllBytes(IconCacheFile(app))) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static StartLayout Load(int cellRows)
    {
        var tiles = new List<(string Group, Tile Tile)>();
        foreach (var app in Current().Apps)
        {
            string? exe = Find(app.Id);
            if (exe != null)
                tiles.Add((app.Group, new Tile { Name = app.Name, Path = exe, Info = app.Description }));
            else
            {
                string page = $"https://github.com/SweWolf/{app.Id}/releases";
                tiles.Add((app.Group, new Tile
                {
                    Name = app.Name,
                    DownloadPage = page,
                    Info = app.Description + "\n\nNot found on this computer. Click to go to its download page.",
                    FixedIcon = Icon(app.Id) ?? BrowserBookmarks.LetterIcon(page, app.Name)
                }));
            }
        }

        var groups = new ObservableCollection<TileGroup>();
        foreach (var group in tiles.GroupBy(t => t.Group)) // in the order of the list
            ControlPanel.AddGroup(groups, group.Key, group.Select(t => t.Tile), cellRows, keepOrder: true);
        return new StartLayout { Name = Name, FilePath = LayoutPath, IsReadOnly = true, Groups = groups };
    }

    /// <summary>Next to the start menu's own EXE, else in a sibling folder with the app's name. Null when in neither.</summary>
    private static string? Find(string app)
    {
        string here = AppContext.BaseDirectory;
        return new[] { Path.Combine(here, app + ".exe"), Path.GetFullPath(Path.Combine(here, "..", app, app + ".exe")) }
            .FirstOrDefault(File.Exists);
    }

    private static Catalog Current()
    {
        var builtIn = BuiltIn();
        try
        {
            if (File.Exists(CacheFile) && Parse(File.ReadAllText(CacheFile)) is Catalog kept &&
                string.CompareOrdinal(kept.Updated, builtIn.Updated) > 0)
                return kept;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return builtIn;
    }

    private static Catalog BuiltIn()
    {
        using var stream = typeof(SwewolfApps).Assembly.GetManifestResourceStream(FileName)!;
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd())!;
    }

    /// <summary>Null when the text is not a list of apps.</summary>
    private static Catalog? Parse(string text)
    {
        try
        {
            var catalog = JsonSerializer.Deserialize<Catalog>(text, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (catalog?.Apps == null || catalog.Updated == null) return null;
            // The app's name becomes part of a path that is started and of an address: nothing but a plain name.
            catalog.Apps.RemoveAll(a => a == null || string.IsNullOrWhiteSpace(a.Name) || a.Group == null || a.Description == null ||
                                        a.Id == null || !Regex.IsMatch(a.Id, @"\A[A-Za-z0-9][A-Za-z0-9_-]*\z"));
            foreach (var a in catalog.Apps)
            {
                // Part of an address: a plain path to a picture within the repository, else no download.
                if (a.Icon == null || a.Icon.Contains("..") || !Regex.IsMatch(a.Icon, @"\A[A-Za-z0-9_][A-Za-z0-9_./-]*\.(ico|png)\z"))
                    a.Icon = "";
            }
            return catalog.Apps.Count > 0 ? catalog : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
