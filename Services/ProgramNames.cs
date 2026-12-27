using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace SwewolfStartMenu.Services;

/// <summary>The name a program calls itself, from the properties of its .exe file.</summary>
public static class ProgramNames
{
    /// <summary>Words that say nothing about which program of a product it is ("Password Safe Application").</summary>
    private static readonly string[] EmptyWords = { "application", "app", "launcher", "setup", "installer" };

    /// <summary>
    /// The product name; the file description instead when there is no product name of its own (Windows' programs all
    /// say "Windows Operating System") or when the description adds a word or two to it (LibreOffice Writer).
    /// Null when neither is of use.
    /// </summary>
    public static string? For(string exe)
    {
        string? product, description;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(exe);
            product = Clean(info.ProductName);
            description = Clean(info.FileDescription);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }

        if (product != null && product.Contains("Windows", StringComparison.OrdinalIgnoreCase) &&
            product.Contains("Operating System", StringComparison.OrdinalIgnoreCase))
            product = null;

        if (product == null) return description;
        return description != null && Narrows(description, product) ? description : product;
    }

    /// <summary>True for "product Word" and "product Word Word", but not for a version number or a slogan.</summary>
    private static bool Narrows(string description, string product)
    {
        if (!description.StartsWith(product + " ", StringComparison.OrdinalIgnoreCase)) return false;
        string[] words = description[(product.Length + 1)..].Split(' ');
        return words.Length <= 2 &&
               words.All(w => w.All(char.IsLetter) && !EmptyWords.Contains(w, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Without trademark signs and extra spaces. Null when empty, a file name or too long for a tile.</summary>
    private static string? Clean(string? text)
    {
        if (text == null) return null;
        text = Regex.Replace(text, @"[®™©]|\((R|TM|C)\)", "", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text.Length is 0 or > 60 || text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? null : text;
    }
}
