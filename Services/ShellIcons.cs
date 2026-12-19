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

    private static ImageSource? Load(string path, int size)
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
        catch (Exception ex) when (ex is COMException or ArgumentException or InvalidCastException)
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
