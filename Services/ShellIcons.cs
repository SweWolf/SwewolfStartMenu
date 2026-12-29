using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SwewolfStartMenu.Services;

/// <summary>
/// Gets the large icon of a file, shortcut or shell:AppsFolder item from the Windows shell
/// (IShellItemImageFactory), as a WPF picture. Icons are cached.
/// </summary>
public static class ShellIcons
{
    private static readonly ConcurrentDictionary<(string, int), ImageSource?> Cache = new();

    public static ImageSource? Get(string path, int size)
    {
        if (string.IsNullOrEmpty(path)) return null;
        return Cache.GetOrAdd((path, size), key => Load(key.Item1, key.Item2));
    }

    /// <summary>The icon if it has been loaded already. True also for "this item has no icon" (icon is then null).</summary>
    public static bool TryGetLoaded(string path, int size, out ImageSource? icon)
    {
        icon = null;
        return !string.IsNullOrEmpty(path) && Cache.TryGetValue((path, size), out icon);
    }

    /// <summary>Drops the icons kept for a file that has been written again.</summary>
    public static void Forget(string path)
    {
        foreach (var key in Cache.Keys.Where(k => string.Equals(k.Item1, path, StringComparison.OrdinalIgnoreCase)).ToList())
        {
            Cache.TryRemove(key, out _);
            try { System.IO.File.Delete(CacheFile(key.Item1, key.Item2)); }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { }
        }
    }

    // ---------- Loading in the background ----------
    // The shell wants its icons from a thread with the STA apartment model, so the workers are our own threads.

    private static readonly System.Collections.Concurrent.BlockingCollection<Action> Queue = new();
    private static int _workersStarted;

    /// <summary>Loads the icon on a background thread and then calls <paramref name="done"/> (on that thread).</summary>
    public static void LoadInBackground(string path, int size, Action done)
    {
        EnsureWorkers();
        Queue.Add(() =>
        {
            try { Get(path, size); }
            finally { done(); }
        });
    }

    private static void EnsureWorkers()
    {
        if (Interlocked.Exchange(ref _workersStarted, 1) == 1) return;
        for (int i = 0; i < 3; i++)
        {
            var thread = new Thread(() =>
            {
                foreach (var work in Queue.GetConsumingEnumerable()) work();
            }) { IsBackground = true, Name = "Icon loader " + i };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }
    }

    // ---------- Disk cache ----------
    // Finished (trimmed) icons are kept as PNG files, so the next start does not have to ask the shell again.
    // They are thrown away after a week, or when the file they belong to is newer than the cached picture.

    private const int CacheVersion = 1;
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromDays(7);

    private static string CacheFile(string path, int size)
    {
        byte[] hash = System.Security.Cryptography.SHA1.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{CacheVersion}|{size}|{path.ToLowerInvariant()}"));
        return System.IO.Path.Combine(AppPaths.IconCacheFolder, Convert.ToHexString(hash) + ".png");
    }

    private static ImageSource? ReadFromDiskCache(string path, int size)
    {
        try
        {
            string file = CacheFile(path, size);
            if (!System.IO.File.Exists(file)) return null;
            var written = System.IO.File.GetLastWriteTimeUtc(file);
            if (DateTime.UtcNow - written > CacheLifetime) return null;
            if (System.IO.File.Exists(path) && System.IO.File.GetLastWriteTimeUtc(path) > written) return null;

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad; // read it now, so the file is not kept open
            image.UriSource = new Uri(file);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or NotSupportedException
                                       or ArgumentException or InvalidOperationException)
        {
            return null; // a broken cache file: ask the shell instead
        }
    }

    private static void WriteToDiskCache(string path, int size, ImageSource icon)
    {
        try
        {
            if (icon is not BitmapSource bitmap) return;
            System.IO.Directory.CreateDirectory(AppPaths.IconCacheFolder);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            string file = CacheFile(path, size);
            string temp = file + "." + Environment.CurrentManagedThreadId + ".tmp";
            using (var stream = System.IO.File.Create(temp)) encoder.Save(stream);
            System.IO.File.Move(temp, file, overwrite: true);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // No cache then: only the next start is slower.
        }
    }

    private static ImageSource? Load(string path, int size)
    {
        var cached = ReadFromDiskCache(path, size);
        if (cached != null) return cached;

        var icon = LoadFromShell(path, size);
        if (icon != null) WriteToDiskCache(path, size, icon);
        return icon;
    }

    private static ImageSource? LoadFromShell(string path, int size)
    {
        IntPtr hbitmap = IntPtr.Zero;
        try
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var factory);
            int hr = factory.GetImage(new SIZE { cx = size, cy = size }, SIIGBF.BiggerSizeOk | SIIGBF.IconOnly, out hbitmap);
            if (hr != 0 || hbitmap == IntPtr.Zero) return null;

            var source = Imaging.CreateBitmapSourceFromHBitmap(
                hbitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return TrimTransparentBorder(source);
        }
        // An item that is gone comes as FileNotFoundException, not as a COMException. Uncaught, it would end the program.
        catch (Exception ex) when (ex is COMException or ArgumentException or InvalidCastException
                                       or System.IO.IOException or UnauthorizedAccessException)
        {
            return null; // the tile then simply has no icon
        }
        finally
        {
            if (hbitmap != IntPtr.Zero) DeleteObject(hbitmap);
        }
    }

    /// <summary>
    /// Some icons (7-Zip, for one) only come in a small size, so the shell centers them in a big
    /// transparent picture and they look tiny on a tile. Cut away the empty border when it is large.
    /// </summary>
    private static BitmapSource TrimTransparentBorder(BitmapSource source)
    {
        var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int w = bgra.PixelWidth, h = bgra.PixelHeight;
        var pixels = new byte[w * h * 4];
        bgra.CopyPixels(pixels, w * 4, 0);

        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // Skip transparent and faint pixels (shadows, glows, 7-Zip's pale frame)
                if (pixels[(y * w + x) * 4 + 3] <= 100) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (maxX < 0) return source; // nothing visible

        int bw = maxX - minX + 1, bh = maxY - minY + 1;
        if (bw >= w * 0.8 && bh >= h * 0.8) return source; // a normal icon

        // Keep it square and centered on what is visible, so the shape is not stretched.
        int side = Math.Max(bw, bh);
        side = Math.Min((int)(side * 1.15), Math.Min(w, h)); // a little air around it
        int x0 = Math.Clamp(minX + bw / 2 - side / 2, 0, w - side);
        int y0 = Math.Clamp(minY + bh / 2 - side / 2, 0, h - side);
        var cropped = new CroppedBitmap(source, new Int32Rect(x0, y0, side, side));
        cropped.Freeze();
        return cropped;
    }

    [Flags]
    private enum SIIGBF
    {
        BiggerSizeOk = 0x1,
        IconOnly = 0x4
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int cx;
        public int cy;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(SIZE size, SIIGBF flags, out IntPtr phbm);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        string path, IntPtr pbc, ref Guid riid, out IShellItemImageFactory ppv);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);
}
