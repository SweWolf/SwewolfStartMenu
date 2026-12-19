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

    private static string SettingsFile => System.IO.Path.Combine(DataFolder, "settings.json");

    private class SettingsData
    {
        public string? LayoutPath { get; set; }
    }

    public static string? LoadLayoutPath()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return null;
            var data = JsonSerializer.Deserialize<SettingsData>(
                File.ReadAllText(SettingsFile),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return data?.LayoutPath;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void SaveLayoutPath(string path)
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(
                new SettingsData { LayoutPath = path },
                new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not being able to remember the last layout is not worth a message.
        }
    }
}
