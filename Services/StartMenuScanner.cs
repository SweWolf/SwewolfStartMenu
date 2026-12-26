using System.IO;
using System.Windows.Media;

namespace SwewolfStartMenu.Services;

/// <summary>One program found in the Windows Start Menu folders.</summary>
public class AppEntry
{
    public string Name { get; init; } = "";
    public string Path { get; init; } = "";

    /// <summary>True when the shortcut sits directly in the Programs folder, not in a subfolder.</summary>
    public bool IsTopLevel { get; init; }

    // Loaded when the list shows the row (the list is virtualized), so only visible icons are fetched.
    public ImageSource? Icon => ShellIcons.Get(Path, 48);
}

/// <summary>Finds the programs in the all-users and the current user's Start Menu folders.</summary>
public static class StartMenuScanner
{
    public static List<AppEntry> Scan()
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs)
        };

        var byName = new Dictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (string root in roots.Where(r => !string.IsNullOrEmpty(r) && Directory.Exists(r)))
        {
            foreach (string file in EnumerateShortcuts(root))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(file);
                if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)) continue;
                if (byName.ContainsKey(name)) continue; // same program in both folders: keep the first

                bool top = string.Equals(System.IO.Path.GetDirectoryName(file), root, StringComparison.OrdinalIgnoreCase);
                byName[name] = new AppEntry { Name = name, Path = file, IsTopLevel = top };
            }
        }

        // Shortcuts on the desktop (yours and the one all users share), not in folders there. After the Start Menu:
        // a program that is in both is listed once, with the Start Menu's shortcut.
        var desktops = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
        };
        foreach (string file in desktops.Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d)).SelectMany(DesktopShortcuts))
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(file);
            if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)) continue;
            byName.TryAdd(name, new AppEntry { Name = name, Path = file });
        }

        // Store apps (Notepad, Calculator, Settings...) have no shortcut files
        foreach (var store in StoreApps.Enumerate())
            byName.TryAdd(store.Name, store);

        return byName.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Shortcuts to programs and files (.lnk), and to web addresses and Steam games (.url).</summary>
    private static IEnumerable<string> DesktopShortcuts(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder)
                .Where(f => f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    private static IEnumerable<string> EnumerateShortcuts(string root)
    {
        try
        {
            return Directory.EnumerateFiles(root, "*.lnk", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true
            }).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }
}
