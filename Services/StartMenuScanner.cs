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

    /// <summary>Set only when several programs have this name: what tells this one apart, shown under the name.</summary>
    public string? Detail { get; set; }

    /// <summary>Set with <see cref="Detail"/>: the whole target with its arguments.</summary>
    public string? Tip { get; set; }

    // Loaded when the list shows the row (the list is virtualized), so only visible icons are fetched.
    public ImageSource? Icon => ShellIcons.Get(Path, 48);
}

/// <summary>Finds the programs in the all-users and the current user's Start Menu folders and on the desktops.</summary>
public static class StartMenuScanner
{
    /// <summary>One shortcut file and where it leads.</summary>
    private sealed record Found(AppEntry App, string Target, string Arguments);

    public static List<AppEntry> Scan()
    {
        // Shortcuts that start by themselves with Windows are not for starting by hand.
        var startup = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)
        }.Where(f => f.Length > 0).Select(f => f + System.IO.Path.DirectorySeparatorChar).ToList();

        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs)
        };
        // On the desktop (yours and the one all users share) not those in folders there.
        var desktops = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
        };

        var files = roots.Where(r => !string.IsNullOrEmpty(r) && Directory.Exists(r))
            .SelectMany(r => EnumerateShortcuts(r)
                .Where(f => !startup.Any(s => f.StartsWith(s, StringComparison.OrdinalIgnoreCase)))
                .Select(f => (File: f, IsTopLevel: string.Equals(System.IO.Path.GetDirectoryName(f), r, StringComparison.OrdinalIgnoreCase))))
            .Concat(desktops.Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d))
                .SelectMany(DesktopShortcuts)
                .Select(f => (File: f, IsTopLevel: false)));

        // Two shortcuts are the same program when they have the same name and lead to the same place with the same
        // arguments. The first is kept, so the Start Menu's before the desktop's.
        var found = new List<Found>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (file, top) in files)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(file);
            if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)) continue;

            var (target, arguments) = ShortcutInfo.Destination(file);
            if (IsBroken(target)) continue;
            // A shortcut that names no target (to a system page, or from some installers) can't be compared: by name then.
            if (seen.Add($"{name}|{target}|{(target.Length == 0 ? "" : arguments)}"))
                found.Add(new Found(new AppEntry { Name = name, Path = file, IsTopLevel = top }, target, arguments));
        }

        var apps = new List<AppEntry>();
        foreach (var sameName in found.GroupBy(f => f.App.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (sameName.Count() > 1) Describe(sameName.ToList());
            apps.AddRange(sameName.Select(f => f.App));
        }

        // Store apps (Notepad, Calculator, Settings...) have no shortcut files
        var names = new HashSet<string>(apps.Select(a => a.Name), StringComparer.OrdinalIgnoreCase);
        apps.AddRange(StoreApps.Enumerate().Where(store => names.Add(store.Name)));

        return apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(a => a.Detail, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// True when the file or folder the shortcut leads to is gone. Not when that can't be known: a drive that is not
    /// connected, a network path, or a name the shell could not read (it puts ? for some characters).
    /// </summary>
    private static bool IsBroken(string target)
    {
        if (target.Length < 3 || target[1] != ':' || target.Contains('?')) return false;
        return Directory.Exists(target[..3]) && !File.Exists(target) && !Directory.Exists(target);
    }

    /// <summary>
    /// Tells programs with the same name apart: by the folder each is in, or, when two are in the same folder (two
    /// shortcuts to cmd.exe, say), by the folder each shortcut is in.
    /// </summary>
    private static void Describe(List<Found> sameName)
    {
        var folders = sameName.Select(f => System.IO.Path.GetDirectoryName(f.Target) ?? f.Target).ToList();
        bool enough = folders.All(f => f.Length > 0) &&
            folders.Distinct(StringComparer.OrdinalIgnoreCase).Count() == folders.Count;

        for (int i = 0; i < sameName.Count; i++)
        {
            var (app, target, arguments) = sameName[i];
            app.Detail = enough ? folders[i] : "Shortcut in " + System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(app.Path));
            app.Tip = target.Length == 0 ? app.Path : $"{target} {arguments}".TrimEnd();
        }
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
