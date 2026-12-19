using System.Runtime.InteropServices;

namespace SwewolfStartMenu.Services;

/// <summary>
/// Lists the packaged (Store) apps, such as Notepad and Calculator on Windows 11. They have no
/// shortcut file: Windows lists them in the virtual "shell:AppsFolder", and they are started
/// with "shell:AppsFolder\&lt;app id&gt;".
/// </summary>
public static class StoreApps
{
    public static List<AppEntry> Enumerate()
    {
        var result = new List<AppEntry>();
        try
        {
            var folderId = FolderIdAppsFolder;
            var iidItem = typeof(IShellItem).GUID;
            SHGetKnownFolderItem(ref folderId, 0, IntPtr.Zero, ref iidItem, out IShellItem folder);

            var bhid = BhidEnumItems;
            var iidEnum = typeof(IEnumShellItems).GUID;
            folder.BindToHandler(IntPtr.Zero, ref bhid, ref iidEnum, out IntPtr enumPtr);
            var items = (IEnumShellItems)Marshal.GetObjectForIUnknown(enumPtr);
            Marshal.Release(enumPtr);

            while (items.Next(1, out IShellItem item, out uint fetched) == 0 && fetched == 1)
            {
                string? name = GetName(item, Sigdn.NormalDisplay);
                string? parsing = GetName(item, Sigdn.DesktopAbsoluteParsing);
                Marshal.ReleaseComObject(item);

                // Packaged apps have an id of the form "PackageFamilyName!AppId".
                // Classic programs also appear here, but the Start Menu shortcuts cover those.
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrEmpty(parsing) || !parsing.Contains('!')) continue;

                string path = parsing.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                    ? parsing
                    : @"shell:AppsFolder\" + parsing;
                result.Add(new AppEntry { Name = name, Path = path });
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or EntryPointNotFoundException)
        {
            // Without Store apps the list still works with the shortcuts alone.
        }
        return result;
    }

    private static string? GetName(IShellItem item, Sigdn kind)
    {
        if (item.GetDisplayName(kind, out IntPtr ptr) != 0 || ptr == IntPtr.Zero) return null;
        try { return Marshal.PtrToStringUni(ptr); }
        finally { Marshal.FreeCoTaskMem(ptr); }
    }

    private enum Sigdn : uint
    {
        NormalDisplay = 0,
        DesktopAbsoluteParsing = 0x80028000
    }

    private static Guid FolderIdAppsFolder = new("1e87508d-89c2-42f0-8a7e-645a0f50ca58");
    private static readonly Guid BhidEnumItems = new("94f60519-2850-4924-aa5a-d15e84868039");

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem ppsi);
        [PreserveSig] int GetDisplayName(Sigdn sigdnName, out IntPtr ppszName);
        void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        void Compare(IShellItem psi, uint hint, out int piOrder);
    }

    [ComImport, Guid("70629033-e363-4a28-a567-0db78006e6d7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumShellItems
    {
        [PreserveSig] int Next(uint celt, out IShellItem rgelt, out uint pceltFetched);
        void Skip(uint celt);
        void Reset();
        void Clone(out IEnumShellItems ppenum);
    }

    [DllImport("shell32.dll", PreserveSig = false)]
    private static extern void SHGetKnownFolderItem(
        ref Guid rfid, uint flags, IntPtr hToken, ref Guid riid, out IShellItem ppv);
}
