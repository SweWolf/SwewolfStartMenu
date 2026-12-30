using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace SwewolfStartMenu.Services;

/// <summary>
/// The icon of a website tile, fetched from the site itself (from no icon service, so nobody else learns which sites
/// there are) and kept in the Local cache. Fetched again after a month; the old one is used if that fails.
/// </summary>
public static class SiteIcons
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private const int MaxBytes = 2 * 1024 * 1024;

    // One per site and run, so tiles of the same site share it and a site without an icon is asked only once.
    private static readonly ConcurrentDictionary<string, Task<BitmapSource?>> Sites = new(StringComparer.OrdinalIgnoreCase);

    private static readonly HttpClient Http = CreateClient();

    private static string Folder => Path.Combine(AppPaths.CacheFolder, "SiteIcons");

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = MaxBytes };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; SwewolfStartMenu)");
        return client;
    }

    /// <summary>
    /// The icon for a .url file's address, when there is one by now. When it is still being fetched, null is returned
    /// and <paramref name="arrived"/> is called (on a background thread) if it turns out there is one.
    /// </summary>
    public static BitmapSource? Get(string linkFile, Action arrived)
    {
        var (target, _) = ShortcutInfo.Destination(linkFile);
        if (!Uri.TryCreate(target, UriKind.Absolute, out var address) ||
            (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
            return null; // steam:// and the like: the shortcut has its own icon

        var task = Sites.GetOrAdd(address.GetLeftPart(UriPartial.Authority), site => Task.Run(() => Load(site, address)));
        if (task.IsCompletedSuccessfully) return task.Result;
        task.ContinueWith(t => { if (t.IsCompletedSuccessfully && t.Result != null) arrived(); }, TaskScheduler.Default);
        return null;
    }

    private static async Task<BitmapSource?> Load(string site, Uri address)
    {
        byte[] hash = System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(site.ToLowerInvariant()));
        string file = Path.Combine(Folder, Convert.ToHexString(hash) + ".icon");

        byte[]? kept = null;
        try
        {
            if (File.Exists(file))
            {
                kept = File.ReadAllBytes(file);
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < Lifetime) return Decode(kept);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

        foreach (Uri candidate in await Candidates(address))
        {
            byte[]? bytes = await Fetch(candidate);
            if (bytes == null || Decode(bytes) is not BitmapSource image) continue;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(file, bytes);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return image;
        }
        return kept == null ? null : Decode(kept);
    }

    /// <summary>Where the icon may be, the best first: what the page names, then the usual places.</summary>
    private static async Task<List<Uri>> Candidates(Uri address)
    {
        var named = new List<(Uri Address, int Size)>();
        try
        {
            using var response = await Http.GetAsync(address);
            Uri page = response.RequestMessage?.RequestUri ?? address; // after redirects
            string html = await response.Content.ReadAsStringAsync();
            foreach (Match tag in Regex.Matches(html, @"<link\b[^>]*>", RegexOptions.IgnoreCase))
            {
                string rel = Attribute(tag.Value, "rel").ToLowerInvariant();
                string href = Attribute(tag.Value, "href");
                if (!rel.Contains("icon") || rel.Contains("mask") || href.Length == 0 || !Uri.TryCreate(page, href, out var found) ||
                    (found.Scheme != Uri.UriSchemeHttp && found.Scheme != Uri.UriSchemeHttps))
                    continue;
                // The touch icon is a large picture made for a tile like this one.
                var size = Regex.Match(Attribute(tag.Value, "sizes"), @"^\d{1,4}");
                named.Add((found, rel.Contains("apple-touch") ? 180 : size.Success ? int.Parse(size.Value) : 32));
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or ArgumentException)
        {
            // No page: the usual places are tried anyway.
        }

        var result = named.OrderByDescending(n => n.Size).Select(n => n.Address).Take(5).ToList();
        result.Add(new Uri(address, "/apple-touch-icon.png"));
        result.Add(new Uri(address, "/favicon.ico"));
        return result.Distinct().ToList();
    }

    private static string Attribute(string tag, string name)
    {
        var match = Regex.Match(tag, $@"\s{name}\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.IgnoreCase);
        return System.Net.WebUtility.HtmlDecode(match.Groups[1].Value + match.Groups[2].Value + match.Groups[3].Value).Trim();
    }

    private static async Task<byte[]?> Fetch(Uri address)
    {
        try
        {
            using var response = await Http.GetAsync(address);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync() : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>The largest picture in the data; null when it is none that Windows can read (SVG, or an error page).</summary>
    internal static BitmapSource? Decode(byte[] bytes)
    {
        try
        {
            var decoder = BitmapDecoder.Create(new MemoryStream(bytes),
                BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames.OrderByDescending(f => f.PixelWidth).ThenByDescending(f => f.Format.BitsPerPixel).First();
            frame.Freeze();
            return frame;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or IOException or ArgumentException
                                       or InvalidOperationException or OverflowException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }
}
