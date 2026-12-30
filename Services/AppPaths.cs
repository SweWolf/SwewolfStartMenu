using System.IO;
using System.Text.Json;

namespace SwewolfStartMenu.Services;

/// <summary>Where the app keeps its files, and its small settings file.</summary>
public static class AppPaths
{
    public const string AppName = "SweWolf Start Menu";

    /// <summary>%AppData%\SweWolfSoftware\SwewolfStartMenu: the user would miss these files, so Roaming.</summary>
    public static string DataFolder { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SweWolfSoftware", "SwewolfStartMenu");

    public static string LayoutsFolder { get; } = System.IO.Path.Combine(DataFolder, "Layouts");

    /// <summary>%LocalAppData%\SweWolfSoftware\SwewolfStartMenu: things the app can make again by itself (caches).</summary>
    public static string CacheFolder { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SweWolfSoftware", "SwewolfStartMenu");

    public static string IconCacheFolder { get; } = System.IO.Path.Combine(CacheFolder, "IconCache");

    /// <summary>Copies of the icons chosen for folders.</summary>
    public static string FolderIconsFolder { get; } = System.IO.Path.Combine(DataFolder, "FolderIcons");

    /// <summary>The shortcuts of the tiles the user added.</summary>
    public static string ShortcutsFolder { get; } = System.IO.Path.Combine(DataFolder, "Shortcuts");

    /// <summary>Copies of the Windows shortcuts that tiles point to, in case they are removed.</summary>
    public static string ShortcutBackupsFolder { get; } = System.IO.Path.Combine(DataFolder, "ShortcutBackups");

    private static string SettingsFile => System.IO.Path.Combine(DataFolder, "settings.json");

    public const int DefaultBackgroundOpacity = 90;

    /// <summary>The narrowest the menu can be set to, in percent of the screen.</summary>
    public const int MinMenuWidth = 50;

    private class SettingsData
    {
        public string? LayoutPath { get; set; }
        public bool ShowTileComment { get; set; } = true;
        public bool MinimizeOnLaunch { get; set; }
        public bool ShowTaskbar { get; set; }
        public bool HideTopBar { get; set; }
        public int BackgroundOpacity { get; set; } = DefaultBackgroundOpacity;

        public int MenuWidth { get; set; } = 100;

        public bool CheckForUpdatesOnStartup { get; set; } = true;

        /// <summary>The arguments typed last for a program, by its path.</summary>
        public Dictionary<string, string> Arguments { get; set; } = new();
    }

    private static SettingsData ReadSettings()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                var data = JsonSerializer.Deserialize<SettingsData>(
                    File.ReadAllText(SettingsFile),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (data != null) return data;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // An unreadable settings file means default settings.
        }
        return new SettingsData();
    }

    private static void WriteSettings(SettingsData data)
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(
                data,
                new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not being able to remember a setting is not worth a message.
        }
    }

    public static string? LoadLayoutPath() => ReadSettings().LayoutPath;

    public static void SaveLayoutPath(string path)
    {
        var data = ReadSettings();
        data.LayoutPath = path;
        WriteSettings(data);
    }

    /// <summary>What was typed last in "Run with arguments" for this program.</summary>
    public static string LoadArguments(string program) =>
        ReadSettings().Arguments.GetValueOrDefault(program.ToLowerInvariant(), "");

    public static void SaveArguments(string program, string arguments)
    {
        var data = ReadSettings();
        if (arguments.Length == 0) data.Arguments.Remove(program.ToLowerInvariant());
        else data.Arguments[program.ToLowerInvariant()] = arguments;
        WriteSettings(data);
    }

    /// <summary>Settings > when a program is started, minimize the start menu to the taskbar instead of closing it. Off by default.</summary>
    public static bool MinimizeOnLaunch
    {
        get => ReadSettings().MinimizeOnLaunch;
        set
        {
            var data = ReadSettings();
            data.MinimizeOnLaunch = value;
            WriteSettings(data);
        }
    }

    /// <summary>Settings > leave the Windows taskbar visible below (or beside) the menu. Off by default.</summary>
    public static bool ShowTaskbar
    {
        get => ReadSettings().ShowTaskbar;
        set
        {
            var data = ReadSettings();
            data.ShowTaskbar = value;
            WriteSettings(data);
        }
    }

    /// <summary>Settings > show the search box and the buttons only while the mouse is over them. Off by default.</summary>
    public static bool HideTopBar
    {
        get => ReadSettings().HideTopBar;
        set
        {
            var data = ReadSettings();
            data.HideTopBar = value;
            WriteSettings(data);
        }
    }

    /// <summary>Settings > how much the background hides what is behind the menu, 0 to 100 percent.</summary>
    public static int BackgroundOpacity
    {
        get => Math.Clamp(ReadSettings().BackgroundOpacity, 0, 100);
        set
        {
            var data = ReadSettings();
            data.BackgroundOpacity = Math.Clamp(value, 0, 100);
            WriteSettings(data);
        }
    }

    /// <summary>Settings > how wide the menu is, in percent of the screen. It stays at the left edge.</summary>
    public static int MenuWidth
    {
        get => Math.Clamp(ReadSettings().MenuWidth, MinMenuWidth, 100);
        set
        {
            var data = ReadSettings();
            data.MenuWidth = Math.Clamp(value, MinMenuWidth, 100);
            WriteSettings(data);
        }
    }

    /// <summary>Settings > ask GitHub at startup whether a newer version has been released. On by default.</summary>
    public static bool CheckForUpdatesOnStartup
    {
        get => ReadSettings().CheckForUpdatesOnStartup;
        set
        {
            var data = ReadSettings();
            data.CheckForUpdatesOnStartup = value;
            WriteSettings(data);
        }
    }

    /// <summary>Settings > show the shortcut's comment under the name in a tile's tooltip. On by default.</summary>
    public static bool ShowTileComment
    {
        get => ReadSettings().ShowTileComment;
        set
        {
            var data = ReadSettings();
            data.ShowTileComment = value;
            WriteSettings(data);
        }
    }
}
