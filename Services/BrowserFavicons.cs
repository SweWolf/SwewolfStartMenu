using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SwewolfStartMenu.Services;

/// <summary>
/// The site icons a Chromium browser has stored for a profile (its "Favicons" file, an SQLite database). The browser keeps that file
/// locked while it runs, so a temporary copy is read and then deleted; the original is never opened for writing.
/// Uses the SQLite that is part of Windows (winsqlite3.dll). Without icons, or if anything fails, there are just none.
/// </summary>
public sealed class BrowserFavicons : IDisposable
{
    private readonly string _copy = Path.Combine(AppPaths.CacheFolder, "Favicons.tmp");
    private IntPtr _db;

    // Page address, and "scheme://host", to the best icon there: its id and width.
    private readonly Dictionary<string, (long Id, long Width)> _pages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (long Id, long Width)> _sites = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<long, ImageSource?> _images = new();

    public BrowserFavicons(string profileFolder)
    {
        try
        {
            string source = Path.Combine(profileFolder, "Favicons");
            if (!File.Exists(source)) return;
            Directory.CreateDirectory(AppPaths.CacheFolder);
            Copy(source, _copy);
            if (File.Exists(source + "-journal")) Copy(source + "-journal", _copy + "-journal");

            const int readWrite = 2; // on the copy only: SQLite may have to finish a write the browser was in the middle of
            if (sqlite3_open_v2(Utf8(_copy), out _db, readWrite, IntPtr.Zero) != 0) return;
            ReadMappings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DllNotFoundException or EntryPointNotFoundException)
        {
            // No icons this time.
        }
    }

    /// <summary>The icon of this page, or else of another page on the same site, with its width in pixels.</summary>
    public (ImageSource Image, int Width)? Find(string url)
    {
        if (!_pages.TryGetValue(url, out var icon) && !(Site(url) is string site && _sites.TryGetValue(site, out icon)))
            return null;
        if (!_images.TryGetValue(icon.Id, out var image)) _images[icon.Id] = image = ReadImage(icon.Id);
        return image == null ? null : (image, (int)icon.Width);
    }

    public void Dispose()
    {
        if (_db != IntPtr.Zero) sqlite3_close(_db);
        _db = IntPtr.Zero;
        try
        {
            File.Delete(_copy);
            File.Delete(_copy + "-journal");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It is overwritten the next time.
        }
    }

    private static void Copy(string from, string to)
    {
        using var source = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var target = File.Create(to);
        source.CopyTo(target);
    }

    private static string? Site(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Host.Length > 0 ? uri.Scheme + "://" + uri.Host : null;

    private void ReadMappings()
    {
        var query = Prepare("SELECT m.page_url, b.icon_id, b.width FROM icon_mapping m " +
                            "JOIN favicon_bitmaps b ON b.icon_id = m.icon_id WHERE length(b.image_data) > 0");
        if (query == IntPtr.Zero) return;
        while (sqlite3_step(query) == Row)
        {
            string? page = Marshal.PtrToStringUni(sqlite3_column_text16(query, 0));
            if (page == null) continue;
            var icon = (Id: sqlite3_column_int64(query, 1), Width: sqlite3_column_int64(query, 2));
            Keep(_pages, page, icon);
            if (Site(page) is string site) Keep(_sites, site, icon);
        }
        sqlite3_finalize(query);

        static void Keep(Dictionary<string, (long Id, long Width)> map, string key, (long Id, long Width) icon)
        {
            if (!map.TryGetValue(key, out var known) || icon.Width > known.Width) map[key] = icon;
        }
    }

    private ImageSource? ReadImage(long iconId)
    {
        var query = Prepare("SELECT image_data FROM favicon_bitmaps WHERE icon_id = ?1 AND length(image_data) > 0 ORDER BY width DESC LIMIT 1");
        if (query == IntPtr.Zero) return null;
        try
        {
            sqlite3_bind_int64(query, 1, iconId);
            if (sqlite3_step(query) != Row) return null;
            IntPtr data = sqlite3_column_blob(query, 0);
            var bytes = new byte[sqlite3_column_bytes(query, 0)];
            if (data == IntPtr.Zero || bytes.Length == 0) return null;
            Marshal.Copy(data, bytes, 0, bytes.Length);

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(bytes);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is NotSupportedException or IOException or ArgumentException or COMException or FileFormatException)
        {
            return null;
        }
        finally
        {
            sqlite3_finalize(query);
        }
    }

    private IntPtr Prepare(string sql) =>
        sqlite3_prepare_v2(_db, Utf8(sql), -1, out var statement, IntPtr.Zero) == 0 ? statement : IntPtr.Zero;

    private static byte[] Utf8(string text) => System.Text.Encoding.UTF8.GetBytes(text + "\0");

    private const int Row = 100; // SQLITE_ROW
    private const string Dll = "winsqlite3.dll";

    [DllImport(Dll)] private static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(Dll)] private static extern int sqlite3_close(IntPtr db);
    [DllImport(Dll)] private static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int length, out IntPtr statement, IntPtr tail);
    [DllImport(Dll)] private static extern int sqlite3_bind_int64(IntPtr statement, int index, long value);
    [DllImport(Dll)] private static extern int sqlite3_step(IntPtr statement);
    [DllImport(Dll)] private static extern IntPtr sqlite3_column_text16(IntPtr statement, int column);
    [DllImport(Dll)] private static extern long sqlite3_column_int64(IntPtr statement, int column);
    [DllImport(Dll)] private static extern IntPtr sqlite3_column_blob(IntPtr statement, int column);
    [DllImport(Dll)] private static extern int sqlite3_column_bytes(IntPtr statement, int column);
    [DllImport(Dll)] private static extern int sqlite3_finalize(IntPtr statement);
}
