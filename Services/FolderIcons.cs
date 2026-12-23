using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SwewolfStartMenu.Services;

/// <summary>
/// The icons the user has chosen for folders. A chosen picture or icon is copied (as a PNG) into the app's own
/// data folder, so it stays when the original is moved or deleted. A layout only holds the file's name.
/// </summary>
public static class FolderIcons
{
    private const int MaxSize = 256;

    public const string DialogFilter =
        "Pictures, icons and programs|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.ico;*.exe;*.lnk|All files (*.*)|*.*";

    /// <summary>Copies the picture, or the icon of the program, and returns the new file's name.</summary>
    /// <exception cref="InvalidDataException">No picture could be read from the file.</exception>
    public static string Save(string source)
    {
        string extension = Path.GetExtension(source).ToLowerInvariant();
        var picture = extension is ".exe" or ".lnk" or ".dll"
            ? ShellIcons.Get(source, MaxSize) as BitmapSource
            : Read(source) ?? ShellIcons.Get(source, MaxSize) as BitmapSource;
        if (picture == null) throw new InvalidDataException("No picture could be read from the file.");

        double scale = (double)MaxSize / Math.Max(picture.PixelWidth, picture.PixelHeight);
        if (scale < 1) picture = new TransformedBitmap(picture, new ScaleTransform(scale, scale));

        using var png = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        encoder.Save(png);
        byte[] bytes = png.ToArray();

        // Named by content: choosing the same picture again does not make another copy.
        string name = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(bytes)) + ".png";
        Directory.CreateDirectory(AppPaths.FolderIconsFolder);
        File.WriteAllBytes(Path.Combine(AppPaths.FolderIconsFolder, name), bytes);
        return name;
    }

    /// <summary>A saved icon, or null when its file is gone or broken (the folder then looks as without one).</summary>
    public static ImageSource? Load(string name) => Read(Path.Combine(AppPaths.FolderIconsFolder, name));

    /// <summary>Reads a picture by its content, not its extension. For an .ico file the largest picture in it.</summary>
    private static BitmapSource? Read(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder is IconBitmapDecoder
                ? decoder.Frames.OrderByDescending(f => f.PixelWidth).ThenByDescending(f => f.Format.BitsPerPixel).First()
                : decoder.Frames[0];
            frame.Freeze();
            return frame;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                                       or ArgumentException or System.Runtime.InteropServices.COMException or InvalidOperationException
                                       or FileFormatException)
        {
            return null;
        }
    }
}
