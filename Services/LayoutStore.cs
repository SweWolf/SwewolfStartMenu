using System.IO;
using SwewolfStartMenu.Models;

namespace SwewolfStartMenu.Services;

/// <summary>Finds, creates and loads layout files.</summary>
public static class LayoutStore
{
    /// <summary>Layout files in the Layouts folder, sorted by name.</summary>
    public static List<string> ListLayoutFiles()
    {
        if (!Directory.Exists(AppPaths.LayoutsFolder)) return new List<string>();
        return Directory.EnumerateFiles(AppPaths.LayoutsFolder, "*.json")
            .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Loads the layout to start with: always "Default". If that is missing or broken, the one used last time,
    /// then the first one in the folder, and as a last resort a new default one is made from the Start Menu.
    /// </summary>
    public static StartLayout LoadInitial(Func<List<AppEntry>> getApps, out string? problem)
    {
        problem = null;
        var candidates = new List<string> { Path.Combine(AppPaths.LayoutsFolder, "Default.json") };
        string? last = AppPaths.LoadLayoutPath();
        if (!string.IsNullOrEmpty(last)) candidates.Add(last);
        candidates.AddRange(ListLayoutFiles());

        foreach (string path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(path)) continue;
            try { return StartLayout.Load(path); }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidDataException or UnauthorizedAccessException)
            {
                problem = $"The layout file \"{path}\" could not be read:\n{ex.Message}";
            }
        }

        var layout = CreateDefault(getApps()); // only now is the list of programs needed
        layout.SaveAs(UniquePath("Default")); // a broken Default.json is left as it is
        return layout;
    }

    /// <summary>A starting layout: the programs that sit at the top of the Start Menu.</summary>
    public static StartLayout CreateDefault(List<AppEntry> apps)
    {
        var group = new TileGroup { Title = "Programs" };
        foreach (var app in apps.Where(a => a.IsTopLevel).DistinctBy(a => a.Name).Take(12))
            group.Tiles.Add(new Tile { Name = app.Name, Path = app.Path, Size = TileSize.Medium });

        var layout = new StartLayout { Name = "Default" };
        layout.Groups.Add(group);
        return layout;
    }

    public static StartLayout CreateEmpty(string name)
    {
        var layout = new StartLayout { Name = name };
        layout.Groups.Add(new TileGroup { Title = "Group 1" });
        return layout;
    }

    /// <summary>A file path in the Layouts folder for this name that does not exist yet.</summary>
    public static string UniquePath(string name)
    {
        string safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        if (safe.Length == 0) safe = "Layout";
        string path = Path.Combine(AppPaths.LayoutsFolder, safe + ".json");
        for (int i = 2; File.Exists(path); i++)
            path = Path.Combine(AppPaths.LayoutsFolder, $"{safe} {i}.json");
        return path;
    }
}
