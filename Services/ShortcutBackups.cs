using System.IO;

namespace SwewolfStartMenu.Services;

/// <summary>
/// A tile pinned from All apps points to Windows' own shortcut. A copy of it is kept here and used only when the
/// original is gone, so the tile still follows changes to the original but survives its removal.
/// </summary>
public static class ShortcutBackups
{
    /// <summary>Copies the shortcut, or copies it again when it has changed. Other paths are left alone.</summary>
    public static void Keep(string path)
    {
        if (!IsForeignShortcut(path)) return;
        try
        {
            if (!File.Exists(path)) return;
            string copy = CopyOf(path);
            if (File.Exists(copy) && File.GetLastWriteTimeUtc(copy) == File.GetLastWriteTimeUtc(path)) return;
            Directory.CreateDirectory(AppPaths.ShortcutBackupsFolder);
            File.Copy(path, copy, overwrite: true);
            File.SetAttributes(copy, FileAttributes.Normal); // a read-only original must not stop the next copy
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // No copy then: the tile works as long as the original does.
        }
    }

    /// <summary>
    /// What to use for this path: itself, or the copy when the original shortcut is gone and the copy still leads
    /// somewhere. An uninstalled program's copy is of no use.
    /// </summary>
    public static string Resolve(string path)
    {
        if (!IsForeignShortcut(path) || File.Exists(path)) return path;
        string copy = CopyOf(path);
        return File.Exists(copy) && TargetExists(copy) ? copy : path;
    }

    private static bool IsForeignShortcut(string path) =>
        (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || OwnShortcuts.IsWebLink(path)) &&
        !string.Equals(Path.GetDirectoryName(path), AppPaths.ShortcutsFolder, StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(Path.GetDirectoryName(path), AppPaths.ShortcutBackupsFolder, StringComparison.OrdinalIgnoreCase);

    /// <summary>Named after the original, with a mark from its full path: two programs can have the same shortcut name.</summary>
    private static string CopyOf(string path)
    {
        byte[] hash = System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(path.ToLowerInvariant()));
        return Path.Combine(AppPaths.ShortcutBackupsFolder,
            $"{Path.GetFileNameWithoutExtension(path)} [{Convert.ToHexString(hash, 0, 4)}]{Path.GetExtension(path)}");
    }

    private static bool TargetExists(string link)
    {
        if (OwnShortcuts.IsWebLink(link)) return true; // an address, nothing to look for on disk
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic shortcut = shell.CreateShortcut(link);
            string target = Environment.ExpandEnvironmentVariables((string)shortcut.TargetPath);
            // Some shortcuts (from installers, or to system pages) name no file: try them.
            return target.Length == 0 || File.Exists(target) || Directory.Exists(target);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException
                                       or ArgumentNullException)
        {
            return false;
        }
    }
}
