namespace SwewolfStartMenu.Services;

/// <summary>Reads a shortcut (.lnk) file.</summary>
public static class ShortcutInfo
{
    /// <summary>
    /// What a shortcut leads to: the file or folder of a .lnk with its arguments, or the address of a .url.
    /// Empty when it names none or can't be read.
    /// </summary>
    public static (string Target, string Arguments) Destination(string path)
    {
        try
        {
            if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
            {
                string? line = System.IO.File.ReadLines(path).FirstOrDefault(l => l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase));
                return (line?[4..].Trim() ?? "", "");
            }
            _shell ??= Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic link = ((dynamic)_shell).CreateShortcut(path);
            return (Environment.ExpandEnvironmentVariables(((string?)link.TargetPath) ?? ""), ((string?)link.Arguments ?? "").Trim());
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException
                                       or System.IO.IOException or UnauthorizedAccessException or ArgumentException)
        {
            return ("", "");
        }
    }

    [ThreadStatic] private static object? _shell; // one per thread: a scan reads hundreds of shortcuts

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
