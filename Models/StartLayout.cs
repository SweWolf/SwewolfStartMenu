using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SwewolfStartMenu.Models;

/// <summary>A group of tiles with a title.</summary>
public class TileGroup : INotifyPropertyChanged
{
    private string _title = "";

    public string Title
    {
        get => _title;
        set { _title = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title))); }
    }

    public ObservableCollection<Tile> Tiles { get; set; } = new();

    /// <summary>For a group made from somewhere else (a browser's bookmarks): nothing in it can be changed.</summary>
    [JsonIgnore]
    public bool IsReadOnly { get; init; }

    private int _columns;

    /// <summary>
    /// Width of the group in small cells. It grows when a tile is placed near its right edge and
    /// never shrinks by itself, so dropping a tile never moves the rest of the board.
    /// 0 means not set yet (older files): it is filled in when the layout loads.
    /// </summary>
    public int Columns
    {
        get => _columns;
        set { _columns = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Columns))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// A whole menu: groups of tiles. One layout is one JSON file, so the user can keep several
/// and switch between them.
/// </summary>
public class StartLayout
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public string Name { get; set; } = "Default";

    public ObservableCollection<TileGroup> Groups { get; set; } = new();

    /// <summary>The file this layout was loaded from or saved to.</summary>
    [JsonIgnore]
    public string FilePath { get; set; } = "";

    /// <summary>A view of something the app doesn't own (a browser's bookmarks): it can't be changed and is never saved.</summary>
    [JsonIgnore]
    public bool IsReadOnly { get; init; }

    public static StartLayout Load(string path)
    {
        using var stream = File.OpenRead(path);
        var layout = JsonSerializer.Deserialize<StartLayout>(stream, JsonOptions)
                     ?? throw new InvalidDataException("The file is empty.");
        layout.FilePath = path;
        if (string.IsNullOrWhiteSpace(layout.Name))
            layout.Name = System.IO.Path.GetFileNameWithoutExtension(path);
        return layout;
    }

    public void Save() => SaveAs(FilePath);

    public void SaveAs(string path)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        // Write to a temp file first, so a crash never leaves a half-written layout.
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, JsonOptions));
        File.Move(temp, path, overwrite: true);
        FilePath = path;
    }
}
