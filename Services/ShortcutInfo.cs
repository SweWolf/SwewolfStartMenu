namespace SwewolfStartMenu.Services;

/// <summary>Reads a shortcut (.lnk) file.</summary>
public static class ShortcutInfo
{
    /// <summary>The shortcut's Comment field, or an empty string when it has none or the path is not a shortcut.</summary>
    public static string Comment(string path)
    {
        if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(path)) return "";
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic link = shell.CreateShortcut(path);
            return ((string?)link.Description ?? "").Trim();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException
                                       or ArgumentNullException)
        {
            return "";
        }
    }
}
