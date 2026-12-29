using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using SwewolfStartMenu.Models;

namespace SwewolfStartMenu.Services;

/// <summary>
/// The main pages of Windows' Settings as a layout, one group for each category in its left menu. Windows has no list of the pages
/// that can be read, so the list is kept here, with the addresses Microsoft documents for them. The layout made here is never saved.
/// </summary>
public static class WindowsSettings
{
    /// <summary>The stand-in for a layout's file path.</summary>
    public const string LayoutPath = "windowssettings:";

    public const string Name = "Windows Settings";

    /// <summary>Hardware a page needs. Without it the page is left out.</summary>
    private enum Needs { Nothing, WiFi, Touchpad, Pen }

    private record Page(string Name, string Address, int Glyph, Needs Needs = Needs.Nothing);

    private static readonly (string Title, Page[] Pages)[] Categories =
    {
        ("System", new Page[]
        {
            new("Display", "display", 0xE7F4),
            new("Sound", "sound", 0xE767),
            new("Notifications", "notifications", 0xEA8F),
            new("Focus", "quiethours", 0xE708),
            new("Power & battery", "powersleep", 0xE7E8),
            new("Storage", "storagesense", 0xEDA2),
            new("Nearby sharing", "crossdevice", 0xE72D),
            new("Multitasking", "multitasking", 0xE7C4),
            new("Activation", "activation", 0xE8D7),
            new("Troubleshoot", "troubleshoot", 0xE90F),
            new("Recovery", "recovery", 0xE81C),
            new("Projecting to this PC", "project", 0xEBC6),
            new("Remote Desktop", "remotedesktop", 0xE8AF),
            new("Clipboard", "clipboard", 0xE77F),
            new("About", "about", 0xE946)
        }),
        ("Bluetooth & devices", new Page[]
        {
            new("Bluetooth", "bluetooth", 0xE702),
            new("Devices", "connecteddevices", 0xE772),
            new("Printers & scanners", "printers", 0xE749),
            new("Mobile devices", "mobile-devices", 0xE8EA),
            new("Cameras", "camera", 0xE722),
            new("Mouse", "mousetouchpad", 0xE962),
            new("Touchpad", "devices-touchpad", 0xEFA5, Needs.Touchpad),
            new("Pen & Windows Ink", "pen", 0xEDC6, Needs.Pen),
            new("AutoPlay", "autoplay", 0xE768),
            new("USB", "usb", 0xE88E)
        }),
        ("Network & internet", new Page[]
        {
            new("Network status", "network-status", 0xE774),
            new("Wi-Fi", "network-wifi", 0xE701, Needs.WiFi),
            new("Ethernet", "network-ethernet", 0xE839),
            new("VPN", "network-vpn", 0xE705),
            new("Mobile hotspot", "network-mobilehotspot", 0xE704),
            new("Airplane mode", "network-airplanemode", 0xE709),
            new("Proxy", "network-proxy", 0xE968),
            new("Dial-up", "network-dialup", 0xE717),
            new("Advanced settings", "network-advancedsettings", 0xE713)
        }),
        ("Personalization", new Page[]
        {
            new("Background", "personalization-background", 0xE8B9),
            new("Colors", "colors", 0xE790),
            new("Themes", "themes", 0xE771),
            new("Lock screen", "lockscreen", 0xE72E),
            new("Start", "personalization-start", 0xE71D),
            new("Taskbar", "taskbar", 0xE90E),
            new("Fonts", "fonts", 0xE8D2),
            new("Dynamic Lighting", "personalization-lighting", 0xE706),
            new("Device usage", "deviceusage", 0xE7F8)
        }),
        ("Apps", new Page[]
        {
            new("Installed apps", "appsfeatures", 0xE71D),
            new("Default apps", "defaultapps", 0xE7AC),
            new("Optional features", "optionalfeatures", 0xE710),
            new("Startup apps", "startupapps", 0xE7B5),
            new("Apps for websites", "appsforwebsites", 0xE71B),
            new("Video playback", "videoplayback", 0xE714)
        }),
        ("Accounts", new Page[]
        {
            new("Your info", "yourinfo", 0xE77B),
            new("Sign-in options", "signinoptions", 0xE928),
            new("Email & accounts", "emailandaccounts", 0xE715),
            new("Family", "family-group", 0xE716),
            new("Windows backup", "backup", 0xE895),
            new("Other users", "otherusers", 0xE8FA),
            new("Access work or school", "workplace", 0xE821)
        }),
        ("Time & language", new Page[]
        {
            new("Date & time", "dateandtime", 0xE917),
            new("Language & region", "regionlanguage", 0xE774),
            new("Typing", "typing", 0xE765),
            new("Speech", "speech", 0xE720)
        }),
        ("Gaming", new Page[]
        {
            new("Game Bar", "gaming-gamebar", 0xE7FC),
            new("Captures", "gaming-gamedvr", 0xE7C8),
            new("Game Mode", "gaming-gamemode", 0xEC4A)
        }),
        ("Accessibility", new Page[]
        {
            new("Text size", "easeofaccess-display", 0xE8E9),
            new("Visual effects", "easeofaccess-visualeffects", 0xE790),
            new("Mouse pointer", "easeofaccess-mousepointer", 0xE7C9),
            new("Text cursor", "easeofaccess-cursor", 0xE8AC),
            new("Magnifier", "easeofaccess-magnifier", 0xE71E),
            new("Color filters", "easeofaccess-colorfilter", 0xE71C),
            new("Contrast themes", "easeofaccess-highcontrast", 0xE793),
            new("Narrator", "easeofaccess-narrator", 0xE8C3),
            new("Audio", "easeofaccess-audio", 0xE8D6),
            new("Captions", "easeofaccess-closedcaptioning", 0xE7F0),
            new("Speech", "easeofaccess-speechrecognition", 0xE720),
            new("Keyboard", "easeofaccess-keyboard", 0xE765),
            new("Mouse", "easeofaccess-mouse", 0xE962),
            new("Eye control", "easeofaccess-eyecontrol", 0xE7B3)
        }),
        ("Privacy & security", new Page[]
        {
            new("Windows Security", "windowsdefender", 0xEA18),
            new("Find my device", "findmydevice", 0xE81D),
            new("Device encryption", "deviceencryption", 0xE72E),
            new("For developers", "developers", 0xEC7A),
            new("General", "privacy", 0xE713),
            new("Diagnostics", "privacy-feedback", 0xE9D9),
            new("Activity history", "privacy-activityhistory", 0xE81C),
            new("Search permissions", "search-permissions", 0xE721),
            new("Location", "privacy-location", 0xE81D),
            new("Camera", "privacy-webcam", 0xE722),
            new("Microphone", "privacy-microphone", 0xE720)
        }),
        ("Windows Update", new Page[]
        {
            new("Windows Update", "windowsupdate", 0xE895),
            new("Update history", "windowsupdate-history", 0xE81C),
            new("Advanced options", "windowsupdate-options", 0xE713),
            new("Insider Program", "windowsinsider", 0xED15)
        })
    };

    /// <summary>Makes the layout, laid out for a screen with this many rows of cells.</summary>
    public static StartLayout Load(int cellRows)
    {
        // Windows 11 has the first font; Windows 10 has the second, with the same symbols at the same places.
        var font = new Typeface(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var missing = MissingHardware();

        var groups = new ObservableCollection<TileGroup>();
        foreach (var (title, pages) in Categories)
        {
            var tiles = pages.Where(p => !missing.Contains(p.Needs))
                .Select(p => new Tile { Name = p.Name, Path = "ms-settings:" + p.Address, FixedIcon = Symbol(p.Glyph, font), IconSize = 48 });
            ControlPanel.AddGroup(groups, title, tiles, cellRows);
        }

        return new StartLayout { Name = Name, FilePath = LayoutPath, IsReadOnly = true, Groups = groups };
    }

    /// <summary>A white picture of one symbol of the font. All have the same frame, so they keep their sizes to each other.</summary>
    private static ImageSource Symbol(int glyph, Typeface font)
    {
        const double size = 64;
        var text = new FormattedText(char.ConvertFromUtf32(glyph), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            font, size, Brushes.White, 1.0);

        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, size, size))));
        drawing.Children.Add(new GeometryDrawing(Brushes.White, null, text.BuildGeometry(new Point())));
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }

    // ---------- Hardware ----------

    private static HashSet<Needs> MissingHardware()
    {
        var missing = new HashSet<Needs>();
        if (!HasWiFi()) missing.Add(Needs.WiFi);
        if (!HasTouchpad()) missing.Add(Needs.Touchpad);
        // SM_DIGITIZER: 0x04 is a built-in pen, 0x08 an external one.
        if ((GetSystemMetrics(94) & 0x0C) == 0) missing.Add(Needs.Pen);
        return missing;
    }

    private static bool HasWiFi()
    {
        try { return NetworkInterface.GetAllNetworkInterfaces().Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211); }
        catch (NetworkInformationException) { return true; } // not known: show the page
    }

    private static bool HasTouchpad()
    {
        const int Touchpad = 4; // POINTER_DEVICE_TYPE_TOUCH_PAD
        uint count = 0;
        if (!GetPointerDevices(ref count, null) || count == 0) return false;
        var devices = new PointerDevice[count];
        return GetPointerDevices(ref count, devices) && devices.Any(d => d.Type == Touchpad);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PointerDevice
    {
        public uint DisplayOrientation;
        public IntPtr Device;
        public int Type;
        public IntPtr Monitor;
        public uint StartingCursorId;
        public ushort MaxActiveContacts;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 520)]
        public string Product;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetPointerDevices(ref uint deviceCount, [In, Out] PointerDevice[]? devices);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
