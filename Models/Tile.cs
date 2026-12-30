using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json.Serialization;
using System.Windows.Media;
using SwewolfStartMenu.Services;

namespace SwewolfStartMenu.Models;

public enum TileSize
{
    Small,   // 1 x 1
    Medium,  // 2 x 2
    Wide,    // 4 x 2
    Large    // 4 x 4
}

/// <summary>One tile in a layout. This class is saved to the layout's JSON file.</summary>
public class Tile : INotifyPropertyChanged
{
    private string _name = "";
    private TileSize _size = TileSize.Medium;
    private string? _color;

    public string Name
    {
        get => _name;
        set { _name = value; Raise(nameof(Name)); Raise(nameof(ToolTipText)); }
    }

    /// <summary>The shortcut (.lnk), program, folder or shell:AppsFolder path to start.</summary>
    public string Path { get; set; } = "";

    /// <summary>What is really started and shown: <see cref="Path"/>, or the kept copy of a shortcut that is gone.</summary>
    [JsonIgnore]
    public string EffectivePath => ShortcutBackups.Resolve(Path);

    /// <summary>Not a tile to click but a title placed on the grid, above the tiles it names.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsHeading { get; init; }

    /// <summary>How many small cells wide a title is.</summary>
    public const int HeadingColumns = 4;

    /// <summary>For a bookmark tile: the web address. Such tiles are never saved in a layout file.</summary>
    [JsonIgnore]
    public string? Url { get; init; }

    /// <summary>What a made tile's tooltip says under the name (a SweWolf app's description).</summary>
    [JsonIgnore]
    public string? Info { get; init; }

    /// <summary>For a SweWolf app that is not on this computer: where it is downloaded. The tile has no Path then.</summary>
    [JsonIgnore]
    public string? DownloadPage { get; init; }

    /// <summary>A picture that is not loaded from a file (a bookmark's).</summary>
    [JsonIgnore]
    public ImageSource? FixedIcon { get; init; }

    /// <summary>The largest the icon is drawn. Small pictures (sites' icons) are not stretched to the usual size.</summary>
    [JsonIgnore]
    public double IconSize
    {
        get => _siteIconSize ?? _iconSize;
        init => _iconSize = value;
    }

    private readonly double _iconSize = 64;
    private double? _siteIconSize;

    /// <summary>For a folder tile: the groups on its screen. Null for an ordinary tile (which has a Path instead).</summary>
    public ObservableCollection<TileGroup>? Folder { get; set; }

    [JsonIgnore]
    public bool IsFolder => Folder != null;

    private string? _iconFile;
    private ImageSource? _ownIcon;

    /// <summary>A folder's chosen icon (a file name in the FolderIcons folder). Null: show the icons of its tiles.</summary>
    public string? IconFile
    {
        get => _iconFile;
        set
        {
            _iconFile = value;
            _ownIcon = string.IsNullOrEmpty(value) ? null : FolderIcons.Load(value);
            Raise(nameof(Icon));
            RefreshPreview();
        }
    }

    /// <summary>The first tiles of a folder, whose icons are shown small on the folder's tile.</summary>
    [JsonIgnore]
    public IEnumerable<Tile> PreviewTiles =>
        _ownIcon == null && Folder != null ? Folder.SelectMany(g => g.Tiles).Where(t => !t.IsFolder && !t.IsHeading).Take(4) : Enumerable.Empty<Tile>();

    [JsonIgnore]
    public bool IsEmptyFolder => IsFolder && _ownIcon == null && !PreviewTiles.Any();

    /// <summary>Call after the tiles in a folder changed.</summary>
    public void RefreshPreview()
    {
        Raise(nameof(PreviewTiles));
        Raise(nameof(IsEmptyFolder));
    }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TileSize Size
    {
        get => _size;
        set
        {
            _size = value;
            Raise(nameof(Size));
            Raise(nameof(ColSpan));
            Raise(nameof(RowSpan));
        }
    }

    /// <summary>Tile color as #RRGGBB or #AARRGGBB. Empty means the default color.</summary>
    public string? Color
    {
        get => _color;
        set { _color = value; Raise(nameof(Color)); Raise(nameof(Brush)); }
    }

    private int _col = -1;
    private int _row = -1;

    /// <summary>Column of the tile's top left cell in its group. -1 means no place yet (it gets one when the layout loads).</summary>
    public int Col
    {
        get => _col;
        set { _col = value; Raise(nameof(Col)); }
    }

    /// <summary>Row of the tile's top left cell in its group. -1 means no place yet.</summary>
    public int Row
    {
        get => _row;
        set { _row = value; Raise(nameof(Row)); }
    }

    [JsonIgnore]
    public int ColSpan => IsHeading ? HeadingColumns : Size switch { TileSize.Small => 1, TileSize.Medium => 2, _ => 4 };

    [JsonIgnore]
    public int RowSpan => IsHeading ? 1 : Size switch { TileSize.Small => 1, TileSize.Medium => 2, TileSize.Wide => 2, _ => 4 };

    [JsonIgnore]
    public bool ShowName => Size != TileSize.Small && !IsHeading;

    [JsonIgnore]
    public Brush Brush
    {
        get
        {
            if (IsHeading) return Brushes.Transparent; // still catches the mouse
            if (!string.IsNullOrWhiteSpace(Color))
            {
                try { return (Brush)new BrushConverter().ConvertFromString(Color)!; }
                catch (FormatException) { /* fall through to the default color */ }
            }
            return DefaultBrush;
        }
    }

    private string? _comment;

    /// <summary>The name, and the shortcut's comment after a blank line when Settings asks for it and there is one that differs from the name.</summary>
    [JsonIgnore]
    public string ToolTipText
    {
        get
        {
            if (IsFolder || !AppPaths.ShowTileComment) return Name;
            if (Info != null) return Name + "\n\n" + Info;
            if (Url != null) return Name + "\n\n" + (Url.Length > 120 ? Url[..120] + "..." : Url);
            _comment ??= ShortcutInfo.Comment(EffectivePath);
            // No comment, or one that only repeats the name: show just the name. Otherwise a blank line between.
            bool same = string.Equals(_comment, Name.Trim(), StringComparison.OrdinalIgnoreCase);
            return _comment.Length == 0 || same ? Name : Name + "\n\n" + _comment;
        }
    }

    /// <summary>Call after the Settings window changed what the tooltip shows.</summary>
    public void RefreshToolTip() => Raise(nameof(ToolTipText));

    [JsonIgnore]
    public ImageSource? Icon
    {
        get
        {
            if (IsHeading) return null;
            if (FixedIcon != null) return FixedIcon;
            if (IsFolder) return _ownIcon; // without one, a folder shows the icons of its tiles instead

            string path = EffectivePath;
            // A website: the site's own icon once it is there, until then what Windows shows for such a shortcut.
            if (OwnShortcuts.IsWebLink(path) && SiteIcon(path) is ImageSource siteIcon) return siteIcon;
            if (ShellIcons.TryGetLoaded(path, 128, out var icon)) return icon;

            // Not loaded yet: the tile is shown without its picture now, and the picture follows from a background thread.
            if (!_iconRequested)
            {
                _iconRequested = true;
                var dispatcher = System.Windows.Application.Current.Dispatcher;
                ShellIcons.LoadInBackground(path, 128, () => dispatcher.BeginInvoke(() => Raise(nameof(Icon))));
            }
            return null;
        }
    }

    private bool _iconRequested;
    private bool _siteIconAwaited;

    private ImageSource? SiteIcon(string path)
    {
        var dispatcher = System.Windows.Application.Current.Dispatcher;
        bool wait = !_siteIconAwaited;
        _siteIconAwaited = true;
        var image = SiteIcons.Get(path, () =>
        {
            if (wait) dispatcher.BeginInvoke(() => Raise(nameof(Icon)));
        });
        if (image == null) return null;

        // A small icon stretched to the usual size would be a blur.
        double size = image.PixelWidth >= 64 ? 64 : image.PixelWidth >= 32 ? 48 : 32;
        if (_siteIconSize != size)
        {
            _siteIconSize = size;
            dispatcher.BeginInvoke(() => Raise(nameof(IconSize)));
        }
        return image;
    }

    private static readonly Brush DefaultBrush = MakeDefaultBrush();

    private static Brush MakeDefaultBrush()
    {
        var b = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xCC, 0x00, 0x78, 0xD7));
        b.Freeze();
        return b;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
