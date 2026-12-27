using System.IO;
using Microsoft.VisualBasic.FileIO;
using SwewolfStartMenu.Models;

namespace SwewolfStartMenu.Services;

/// <summary>
/// The shortcuts of the tiles the user added: ordinary .lnk and .url files in the app's Shortcuts folder.
/// The originals are never moved or changed.
/// </summary>
public static class OwnShortcuts
{
    public static bool IsWebLink(string path) => path.EndsWith(".url", StringComparison.OrdinalIgnoreCase);

    private static bool IsOwn(string path) =>
        string.Equals(Path.GetDirectoryName(path), AppPaths.ShortcutsFolder, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The shortcut for a file or folder: a copy when it already is a shortcut, otherwise a new .lnk pointing to it.
    /// Returns the shortcut's path.
    /// </summary>
    public static string ForFile(string source)
    {
        source = Path.GetFullPath(source);
        if (!File.Exists(source) && !Directory.Exists(source)) throw new FileNotFoundException("The file or folder does not exist.", source);
        if (IsOwn(source)) return source;
        Directory.CreateDirectory(AppPaths.ShortcutsFolder);

        string extension = Path.GetExtension(source).ToLowerInvariant();
        if (File.Exists(source) && extension is ".lnk" or ".url")
        {
            byte[] bytes = File.ReadAllBytes(source);
            string copy = FreePath(Path.GetFileNameWithoutExtension(source), extension, p => File.ReadAllBytes(p).AsSpan().SequenceEqual(bytes));
            if (!File.Exists(copy)) Write(copy, bytes);
            return copy;
        }

        string link = FreePath(NameFor(source), ".lnk", p => string.Equals(TargetOf(p), source, StringComparison.OrdinalIgnoreCase));
        if (File.Exists(link)) return link;

        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic shortcut = shell.CreateShortcut(link);
        shortcut.TargetPath = source;
        if (File.Exists(source)) shortcut.WorkingDirectory = Path.GetDirectoryName(source)!;
        shortcut.Save();
        ShellIcons.Forget(link);
        return link;
    }

    /// <summary>The shortcut for a web address (a .url file). Returns its path.</summary>
    public static string ForWebsite(Uri address, string name)
    {
        Directory.CreateDirectory(AppPaths.ShortcutsFolder);
        byte[] bytes = System.Text.Encoding.ASCII.GetBytes($"[InternetShortcut]\r\nURL={address.AbsoluteUri}\r\n");
        string path = FreePath(name, ".url", p => File.ReadAllBytes(p).AsSpan().SequenceEqual(bytes));
        if (!File.Exists(path)) Write(path, bytes);
        return path;
    }

    /// <summary>The name a tile gets for a file or folder: a program's own name for itself, otherwise the file's.</summary>
    public static string NameFor(string source)
    {
        if (source.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(source) &&
            ProgramNames.For(source) is string program)
            return program;
        string trimmed = Path.TrimEndingDirectorySeparator(source);
        string name = Directory.Exists(source) ? Path.GetFileName(trimmed) : Path.GetFileNameWithoutExtension(trimmed);
        if (name.Length > 0) return name;
        return source.Length > 1 && source[1] == ':' ? $"Drive {char.ToUpperInvariant(source[0])}" : source;
    }

    /// <summary>
    /// Sends the app's own shortcuts of removed tiles to the Recycle Bin, unless a tile somewhere still uses them:
    /// in the layout that is open or in any layout in the Layouts folder.
    /// </summary>
    public static void RemoveUnused(IEnumerable<Tile> removed, StartLayout open)
    {
        var candidates = PathsOf(removed).Where(IsOwn).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (candidates.Count == 0) return;

        candidates.ExceptWith(PathsOf(open.Groups.SelectMany(g => g.Tiles)));
        foreach (string file in LayoutStore.ListLayoutFiles())
        {
            // The open layout counts as it is now, not as it was last saved.
            if (string.Equals(file, open.FilePath, StringComparison.OrdinalIgnoreCase)) continue;
            try { candidates.ExceptWith(PathsOf(StartLayout.Load(file).Groups.SelectMany(g => g.Tiles))); }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidDataException or UnauthorizedAccessException)
            {
                return; // it may use any of them: keep them all
            }
        }

        foreach (string path in candidates.Where(File.Exists))
        {
            try { FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                // A shortcut left behind does no harm.
            }
        }
    }

    /// <summary>What the tiles start, the ones in folders too.</summary>
    private static IEnumerable<string> PathsOf(IEnumerable<Tile> tiles) =>
        tiles.SelectMany(t => t.Folder != null ? PathsOf(t.Folder.SelectMany(g => g.Tiles)) : new[] { t.Path }).ToList();

    /// <summary>"name.ext" in the Shortcuts folder, or "name (2).ext" and so on. An existing file that is the same is used again.</summary>
    private static string FreePath(string name, string extension, Func<string, bool> same)
    {
        string safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim().TrimEnd('.');
        if (safe.Length == 0) safe = "Shortcut";
        if (safe.Length > 80) safe = safe[..80].TrimEnd();

        string path = Path.Combine(AppPaths.ShortcutsFolder, safe + extension);
        for (int i = 2; File.Exists(path) && !same(path); i++)
            path = Path.Combine(AppPaths.ShortcutsFolder, $"{safe} ({i}){extension}");
        return path;
    }

    private static void Write(string path, byte[] bytes)
    {
        File.WriteAllBytes(path, bytes);
        ShellIcons.Forget(path); // an earlier shortcut may have had the same name
    }

    private static string? TargetOf(string link)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic shortcut = shell.CreateShortcut(link);
        // With arguments it starts something else than the bare file.
        return ((string)shortcut.Arguments).Length == 0 ? (string)shortcut.TargetPath : null;
    }
}
