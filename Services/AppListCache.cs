using System.IO;
using System.Text.Json;

namespace SwewolfStartMenu.Services;

/// <summary>
/// Remembers the list of programs from the last scan, so the All apps list and the search work
/// the moment the menu opens. A new scan then runs in the background and replaces it.
/// </summary>
public static class AppListCache
{
    private class Item
    {
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public bool IsTopLevel { get; set; }
        public string? Detail { get; set; }
        public string? Tip { get; set; }
    }

    private static string CacheFile => System.IO.Path.Combine(AppPaths.CacheFolder, "apps.json");

    public static List<AppEntry> Load()
    {
        try
        {
            if (!File.Exists(CacheFile)) return new List<AppEntry>();
            var items = JsonSerializer.Deserialize<List<Item>>(File.ReadAllText(CacheFile));
            return items?
                .Where(i => i.Name.Length > 0 && i.Path.Length > 0)
                .Select(i => new AppEntry { Name = i.Name, Path = i.Path, IsTopLevel = i.IsTopLevel, Detail = i.Detail, Tip = i.Tip })
                .ToList() ?? new List<AppEntry>();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new List<AppEntry>();
        }
    }

    public static void Save(List<AppEntry> apps)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.CacheFolder);
            var items = apps.Select(a => new Item { Name = a.Name, Path = a.Path, IsTopLevel = a.IsTopLevel, Detail = a.Detail, Tip = a.Tip });
            string temp = CacheFile + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(items));
            File.Move(temp, CacheFile, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // No cache then: only the next start is slower.
        }
    }
}
