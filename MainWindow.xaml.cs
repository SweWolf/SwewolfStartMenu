using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using SwewolfStartMenu.Controls;
using SwewolfStartMenu.Models;
using SwewolfStartMenu.Services;

namespace SwewolfStartMenu;

public partial class MainWindow : Window
{
    private static readonly (string Name, string? Hex)[] TileColors =
    {
        ("Default blue", null),
        ("Green", "#CC107C10"),
        ("Red", "#CCC50F1F"),
        ("Purple", "#CC744DA9"),
        ("Orange", "#CCCA5010"),
        ("Teal", "#CC038387"),
        ("Gray", "#CC4C5560")
    };

    private readonly ObservableCollection<AppEntry> _apps;
    private readonly ICollectionView _appsView;
    private StartLayout _layout = new();
    private Tile? _folder; // the folder whose screen is shown; null on the main screen
    private readonly Stack<Tile> _parents = new(); // the folders around it (only browser bookmarks have folders in folders)

    // Drag and drop of tiles
    private Tile? _pressedTile;
    private Point _pressPoint;
    private bool _dragged;
    private bool _closing;
    private bool _hideTopBar = AppPaths.HideTopBar;
    private ContextMenu? _layoutButtonMenu; // open below the Layout button
    private bool _propertiesOpen; // the shortcut Properties window may belong to another program
    private Point _grabOffset;

    public MainWindow()
    {
        InitializeComponent();
        Activated += (_, _) =>
        {
            Topmost = true; // after the shortcut Properties window has been closed
            _propertiesOpen = false;
        };
        Deactivated += Window_Deactivated;
        Closing += (_, _) => _closing = true;
        StateChanged += Window_StateChanged;
        ShowInTaskbar = AppPaths.MinimizeOnLaunch; // a button in the taskbar is needed to open it again after minimizing

        FillScreen();
        ApplyOpacity(AppPaths.BackgroundOpacity);
        UpdateTopBar();

        // The list of programs: the one from last time at once, and a fresh scan in the background (it takes a
        // second or more, mostly the Store apps). The tiles do not need the list.
        _apps = new ObservableCollection<AppEntry>(AppListCache.Load());
        AppsList.ItemsSource = _apps;
        _appsView = CollectionViewSource.GetDefaultView(_apps);
        _appsView.Filter = o => MatchesSearch((AppEntry)o);
        if (_appsView is ListCollectionView appsView) appsView.CustomSort = new SearchRankComparer(() => SearchBox.Text.Trim());
        StartBackgroundScan();

        var layout = LayoutStore.LoadInitial(
            () => _apps.Count > 0 ? _apps.ToList() : StartMenuScanner.Scan(), out string? problem);
        ShowLayout(layout);
        if (problem != null) ShowMessage(problem, MessageBoxImage.Warning);

        Loaded += (_, _) =>
        {
            Activate();
            // The tiles have a place on the screen now, so the number of visible rows can be worked out.
            Dispatcher.BeginInvoke(UpdateMaxRows, DispatcherPriority.Loaded);
            if (AppPaths.CheckForUpdatesOnStartup) _ = CheckForUpdateAsync();
        };
    }

    private string? _updateReleasePageUrl;

    /// <summary>
    /// Asks GitHub Releases once, in the background (fails silently when offline); a newer version shows a link at the
    /// top right. Nothing is downloaded or installed. The version is read like the About window does.
    /// </summary>
    private async Task CheckForUpdateAsync()
    {
        var current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
        var result = await GitHubUpdateChecker.CheckAsync("SweWolf", "SwewolfStartMenu", current);
        if (result is not { IsUpdateAvailable: true } || _closing) return;
        _updateReleasePageUrl = result.ReleasePageUrl;
        NewVersionButton.Content = $"Version {result.LatestVersion} available";
        NewVersionButton.Visibility = Visibility.Visible;
    }

    private void NewVersion_Click(object sender, RoutedEventArgs e)
    {
        if (Uri.TryCreate(_updateReleasePageUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            OpenWebPage(uri.AbsoluteUri);
    }

    private void FillScreen() => FillScreen(AppPaths.MenuWidth);

    /// <summary>
    /// The whole primary screen, or (Settings) all of it but the taskbar, or only the left part of it: so many percent
    /// of the width, but never too narrow for the search box and the buttons.
    /// </summary>
    private void FillScreen(int widthPercent)
    {
        const double topBarNeeds = 840;
        var area = Taskbar.MenuArea(AppPaths.ShowTaskbar);
        Left = area.Left;
        Top = area.Top;
        Width = Math.Max(Math.Round(area.Width * widthPercent / 100), Math.Min(area.Width, topBarNeeds));
        Height = area.Height;
    }

    /// <summary>
    /// How much the background hides what is behind the menu, in percent. When that is little, the texts and buttons
    /// get a plate of the same color, so that together they stay readable on anything.
    /// </summary>
    private void ApplyOpacity(int percent)
    {
        const double readable = 0.85;
        double opacity = Math.Clamp(percent, 0, 100) / 100.0;
        // Never quite 0: Windows lets clicks through fully transparent pixels, to whatever is behind.
        byte background = (byte)Math.Max(1, Math.Round(opacity * 255));
        byte plate = opacity >= readable ? (byte)0 : (byte)Math.Round((readable - opacity) / (1 - opacity) * 255);

        Board.Background = new SolidColorBrush(Color.FromArgb(background, 0x10, 0x18, 0x22));
        Resources["PlateBrush"] = new SolidColorBrush(Color.FromArgb(plate, 0x10, 0x18, 0x22));
    }

    /// <summary>
    /// With the taskbar showing, or the menu narrower than the screen, the user can go to another program. The menu
    /// is topmost and would hide it, so it gets out of the way, like after starting a program. Its own dialogs don't
    /// count.
    /// </summary>
    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (!AppPaths.ShowTaskbar && AppPaths.MenuWidth >= 100) return;
        LeaveWhenAnotherProgramIsUsed();
    }

    private void LeaveWhenAnotherProgramIsUsed()
    {
        // Looked at a moment later, when Windows has decided which window comes to the front.
        Dispatcher.BeginInvoke(() =>
        {
            if (_closing || _propertiesOpen || IsActive || WindowState == WindowState.Minimized ||
                !Taskbar.AnotherProgramIsInFront())
                return;

            // A held button can be the start of dragging something from that program onto the menu: wait for the release.
            if (Taskbar.MouseButtonIsDown()) AfterMouseRelease();
            else LeaveMenu();
        }, DispatcherPriority.Background);
    }

    private void AfterMouseRelease()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) =>
        {
            if (Taskbar.MouseButtonIsDown()) return;
            timer.Stop();
            // Released over the menu: something was dropped on it (or nearly), so it stays.
            if (!Taskbar.MouseIsOver(this)) LeaveWhenAnotherProgramIsUsed();
        };
        timer.Start();
    }

    /// <summary>
    /// Works out how many rows of tiles are visible and keeps tiles inside them, so none can be put (or left)
    /// below the bottom of the screen where it could not be seen. Tiles that are too low move to a free place.
    /// </summary>
    private void UpdateMaxRows()
    {
        var panel = FindDescendant<TilePanel>(GroupsList);
        double top = panel != null ? panel.TranslatePoint(new Point(0, 0), TilesScroll).Y : 36;
        double cell = panel?.CellSize ?? 74;
        // The scroll viewer's bottom padding (small, or a row that fits would be lost), and its horizontal scroll bar.
        double usable = TilesScroll.ActualHeight - top - TilesScroll.Padding.Bottom - SystemParameters.HorizontalScrollBarHeight;
        int rows = Math.Max((int)Math.Floor(usable / cell), 4);
        if (rows == TileGrid.MaxRows) return;

        TileGrid.MaxRows = rows;
        if (_layout.IsReadOnly)
        {
            ReopenReadOnly(); // made to fit the screen, so made again
            return;
        }
        bool moved = false;
        foreach (var group in AllGroups()) moved |= TileGrid.Normalize(group);
        if (moved) SaveLayout();
    }

    // ---------- The list of programs ----------

    private void StartBackgroundScan()
    {
        // The shell wants an STA thread. The result is saved for the next start, and shown if it differs.
        var thread = new Thread(() =>
        {
            var found = StartMenuScanner.Scan();
            AppListCache.Save(found);
            Dispatcher.BeginInvoke(() => ApplyScan(found));
        }) { IsBackground = true, Name = "App scan" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private void ApplyScan(List<AppEntry> found)
    {
        bool same = found.Count == _apps.Count
            && found.Zip(_apps).All(p => p.First.Name == p.Second.Name && p.First.Path == p.Second.Path && p.First.Detail == p.Second.Detail);
        if (same) return;

        _apps.Clear();
        foreach (var app in found) _apps.Add(app);
    }

    // ---------- Layout ----------

    private void ShowLayout(StartLayout layout)
    {
        _layout = layout;

        // Give every tile a place on the grid (older files and new layouts have none yet).
        bool moved = false;
        foreach (var group in AllGroups()) moved |= TileGrid.Normalize(group);

        ShowScreen(null);
        KeepShortcutCopies();
        AppPaths.SaveLayoutPath(layout.FilePath);
        if (moved && !string.IsNullOrEmpty(layout.FilePath)) SaveLayout();
    }

    private void KeepShortcutCopies()
    {
        if (_layout.IsReadOnly) return;
        foreach (var tile in AllGroups().SelectMany(g => g.Tiles)) ShortcutBackups.Keep(tile.Path);
    }

    // ---------- Screens: the main one, and one for each folder ----------

    /// <summary>The groups on the screen that is shown.</summary>
    private ObservableCollection<TileGroup> CurrentGroups => _folder?.Folder ?? _layout.Groups;

    /// <summary>The groups of the whole layout, the ones in folders too.</summary>
    private IEnumerable<TileGroup> AllGroups() =>
        _layout.Groups.Concat(_layout.Groups.SelectMany(g => g.Tiles).Where(t => t.Folder != null).SelectMany(t => t.Folder!)).ToList();

    /// <summary>The folder tiles (they are only on the main screen: there are no folders in folders).</summary>
    private IEnumerable<Tile> Folders() => _layout.Groups.SelectMany(g => g.Tiles).Where(t => t.IsFolder);

    /// <summary>Shows a folder's screen, or the main screen (null).</summary>
    private void ShowScreen(Tile? folder)
    {
        if (folder == null) _parents.Clear();
        _folder = folder;
        GroupsList.ItemsSource = CurrentGroups;
        LayoutNameText.Text = folder?.Name ?? _layout.Name;
        // A folder's name is the title of its screen; the layout's name is only a note beside the search box.
        LayoutNameText.FontSize = folder != null ? 22 : 14;
        LayoutNameText.Foreground = (System.Windows.Media.Brush)FindResource(folder != null ? "TextBrush" : "DimBrush");
        BackButton.Visibility = folder != null ? Visibility.Visible : Visibility.Collapsed;
        TilesScroll.ScrollToHorizontalOffset(0);
        UpdateTopBar();
    }

    private void OpenFolder(Tile folder)
    {
        SearchBox.Clear();
        AllAppsButton.IsChecked = false;
        UpdateAllAppsVisibility();
        if (_folder != null) _parents.Push(_folder);
        ShowScreen(folder);
    }

    private void GoBack() => ShowScreen(_parents.Count > 0 ? _parents.Pop() : null);

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        GoBack();
        SearchBox.Focus();
    }

    /// <summary>A new folder, at the clicked cell of a group when there is room, otherwise in the first free place.</summary>
    private void NewFolder(TileGroup? group, int col, int row)
    {
        var prompt = new PromptWindow("New folder", "Name of the folder:", "New folder") { Owner = this };
        if (prompt.ShowDialog() != true) return;

        var folder = new Tile
        {
            Name = prompt.Value,
            Size = TileSize.Medium,
            Folder = new ObservableCollection<TileGroup> { new() { Columns = TileGrid.NewGroupColumns } }
        };
        group ??= FirstGroup(_layout.Groups);
        if (col >= 0 && TileGrid.Fits(group.Tiles, col, row, folder.ColSpan, folder.RowSpan, null))
            (folder.Col, folder.Row) = (col, row);
        group.Tiles.Add(folder);
        TileGrid.Normalize(group);
        SaveLayout();
    }

    /// <summary>A title on the grid, in the clicked row. It names the tiles below it without moving them.</summary>
    private void AddHeading(TileGroup group, int col, int row)
    {
        // Tiles usually start at an even column, so the title does too; further left when there is no room to the right.
        col -= col % 2;
        int free = new[] { col, col - 2 }.Where(c => TileGrid.Fits(group.Tiles, c, row, Tile.HeadingColumns, 1, null))
                                         .DefaultIfEmpty(-1).First();
        if (free < 0)
        {
            ShowMessage($"There is no room for a title here. It needs {Tile.HeadingColumns} empty small cells in a row.", MessageBoxImage.Information);
            return;
        }
        var prompt = new PromptWindow("Add title", "Title:") { Owner = this };
        if (prompt.ShowDialog() != true) return;

        group.Tiles.Add(new Tile { Name = prompt.Value, IsHeading = true, Col = free, Row = row });
        TileGrid.EnsureWidth(group);
        SaveLayout();
    }

    private static TileGroup FirstGroup(ObservableCollection<TileGroup> groups)
    {
        if (groups.Count == 0) groups.Add(new TileGroup { Title = "Group 1", Columns = TileGrid.NewGroupColumns });
        return groups[0];
    }

    /// <summary>Takes a tile from where it is and puts it in the first free place of the first group there.</summary>
    private void MoveTile(Tile tile, ObservableCollection<TileGroup> to)
    {
        FindGroup(tile)?.Tiles.Remove(tile);
        var group = FirstGroup(to);
        (tile.Col, tile.Row) = (-1, -1);
        group.Tiles.Add(tile);
        TileGrid.Normalize(group);
        foreach (var folder in Folders()) folder.RefreshPreview();
        SaveLayout();
    }

    private void SelectFolderIcon(Tile folder)
    {
        var dlg = new OpenFileDialog { Title = "Select icon", Filter = FolderIcons.DialogFilter, DereferenceLinks = false };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            folder.IconFile = FolderIcons.Save(dlg.FileName);
            SaveLayout();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ShowMessage($"\"{dlg.FileName}\" could not be used as an icon:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    private void DeleteFolder(Tile folder)
    {
        int count = folder.Folder!.Sum(g => g.Tiles.Count(t => !t.IsHeading));
        if (count > 0 && MessageBox.Show(this,
                $"Delete the folder \"{folder.Name}\" and the {count} tiles in it?",
                AppPaths.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        FindGroup(folder)?.Tiles.Remove(folder);
        SaveLayout();
        OwnShortcuts.RemoveUnused(new[] { folder }, _layout);
    }

    /// <summary>How many rows of cells a layout made from something else is laid out for.</summary>
    private static int CellRows => TileGrid.MaxRows > 0 ? TileGrid.MaxRows : 12;

    private void OpenBookmarks(string path)
    {
        try { ShowLayout(BrowserBookmarks.Load(path, CellRows)); }
        catch (InvalidDataException ex)
        {
            ShowMessage($"The bookmarks could not be read:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    private void OpenControlPanel()
    {
        try { ShowLayout(ControlPanel.Load(CellRows)); }
        catch (InvalidDataException ex)
        {
            ShowMessage($"The Control Panel could not be read:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    private void OpenWindowsSettings() => ShowLayout(WindowsSettings.Load(CellRows));

    private void OpenSwewolfApps()
    {
        ShowLayout(SwewolfApps.Load(CellRows));
        _ = UpdateSwewolfApps();
    }

    /// <summary>The newer list is shown at once, unless the user has gone on to something else meanwhile.</summary>
    private async Task UpdateSwewolfApps()
    {
        if (await SwewolfApps.Update() && !_closing && _layout.FilePath == SwewolfApps.LayoutPath)
            ShowLayout(SwewolfApps.Load(CellRows));
    }

    private void ShowDownloadPage(Tile tile)
    {
        var answer = MessageBox.Show(this,
            $"{tile.Name} was not found on this computer. It belongs in a folder next to the start menu's own folder.\n\n" +
            $"It can be downloaded from {tile.DownloadPage}\n\nDo you want to open that page?",
            "SweWolf Start Menu", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes) OpenWebPage(tile.DownloadPage!);
    }

    private void OpenWebPage(string address)
    {
        try
        {
            Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
            LeaveMenu();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            ShowMessage($"The page could not be opened:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    /// <summary>Makes a layout that is not from a file again.</summary>
    private void ReopenReadOnly()
    {
        if (_layout.FilePath == ControlPanel.LayoutPath) OpenControlPanel();
        else if (_layout.FilePath == WindowsSettings.LayoutPath) OpenWindowsSettings();
        else if (_layout.FilePath == SwewolfApps.LayoutPath) OpenSwewolfApps();
        else OpenBookmarks(_layout.FilePath);
    }

    private void SaveLayout()
    {
        if (_layout.IsReadOnly) return;
        KeepShortcutCopies();
        try { _layout.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowMessage($"The layout could not be saved:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    private void LayoutButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = BuildLayoutMenu();
        menu.PlacementTarget = LayoutButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.Closed += (_, _) =>
        {
            _layoutButtonMenu = null;
            UpdateTopBar();
        };
        _layoutButtonMenu = menu;
        menu.IsOpen = true;
        UpdateTopBar();
    }

    /// <summary>The menu of the Layout button. Also used by the right-click menu on the empty background.</summary>
    private ContextMenu BuildLayoutMenu()
    {
        var menu = new ContextMenu();

        foreach (string file in LayoutStore.ListLayoutFiles())
        {
            string path = file;
            string name = LayoutNameOf(path);
            var item = new MenuItem
            {
                Header = name.Replace("_", "__"),
                IsCheckable = true,
                IsChecked = string.Equals(path, _layout.FilePath, StringComparison.OrdinalIgnoreCase)
            };
            item.Click += (_, _) => OpenLayoutFile(path);
            menu.Items.Add(item);
        }
        foreach (var (path, name) in BrowserBookmarks.Profiles())
        {
            var item = new MenuItem
            {
                Header = name.Replace("_", "__"),
                IsCheckable = true,
                IsChecked = string.Equals(path, _layout.FilePath, StringComparison.OrdinalIgnoreCase)
            };
            item.Click += (_, _) => OpenBookmarks(path);
            menu.Items.Add(item);
        }
        var controlPanel = new MenuItem
        {
            Header = ControlPanel.Name,
            IsCheckable = true,
            IsChecked = _layout.FilePath == ControlPanel.LayoutPath
        };
        controlPanel.Click += (_, _) => OpenControlPanel();
        menu.Items.Add(controlPanel);
        var windowsSettings = new MenuItem
        {
            Header = WindowsSettings.Name,
            IsCheckable = true,
            IsChecked = _layout.FilePath == WindowsSettings.LayoutPath
        };
        windowsSettings.Click += (_, _) => OpenWindowsSettings();
        menu.Items.Add(windowsSettings);
        var swewolfApps = new MenuItem
        {
            Header = SwewolfApps.Name,
            IsCheckable = true,
            IsChecked = _layout.FilePath == SwewolfApps.LayoutPath
        };
        swewolfApps.Click += (_, _) => OpenSwewolfApps();
        menu.Items.Add(swewolfApps);
        menu.Items.Add(new Separator());

        if (!_layout.IsReadOnly) menu.Items.Add(AddTileMenu());
        if (!_layout.IsReadOnly) AddItem(menu, "New group", (_, _) => AddGroup());
        if (!_layout.IsReadOnly) menu.Items.Add(new Separator());
        AddItem(menu, "New layout...", (_, _) => NewLayout());
        if (!_layout.IsReadOnly) AddItem(menu, "Save layout as...", (_, _) => SaveLayoutAs());
        AddItem(menu, "Open layout file...", (_, _) => OpenLayoutDialog());
        AddItem(menu, "Open layouts folder", (_, _) => OpenLayoutsFolder());

        return menu;
    }

    /// <summary>Right-click on the empty background: group and layout commands.</summary>
    private void Background_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var menu = BuildLayoutMenu();
        if (_folder == null && !_layout.IsReadOnly && TilesScroll.IsVisible)
        {
            // Where the click was, if it was in a group: the new folder goes there.
            TileGroup? group = null;
            int col = -1, row = -1;
            if (e.OriginalSource is TilePanel panel && panel.DataContext is TileGroup clicked)
            {
                var pos = Mouse.GetPosition(panel);
                (group, col, row) = (clicked, (int)(pos.X / panel.CellSize), (int)(pos.Y / panel.CellSize));
            }
            // "Add tile" here puts the tile where the click was.
            int add = menu.Items.IndexOf(menu.Items.OfType<MenuItem>().First(i => Equals(i.Header, "Add tile")));
            menu.Items[add] = AddTileMenu(new Spot(group, col, row));
            menu.Items.Insert(menu.Items.IndexOf(menu.Items.OfType<MenuItem>().First(i => Equals(i.Header, "New group"))) + 1,
                NewItem("New folder...", (_, _) => NewFolder(group, col, row)));
            if (group != null)
            {
                menu.Items.Insert(add, NewItem("Add title here...", (_, _) => AddHeading(group, col, row)));
            }
        }
        menu.Items.Add(new Separator());
        if (_folder != null) AddItem(menu, "Back", BackButton_Click);
        var help = NewItem($"{AppPaths.AppName} Help", (_, _) => ShowHelp());
        help.InputGestureText = "F1";
        menu.Items.Add(help);
        AddItem(menu, "Close", (_, _) => Close());
        ShowMenu((FrameworkElement)sender, menu, e);
    }

    /// <summary>
    /// Opens a context menu at the mouse. A menu that is only assigned to ContextMenu inside the
    /// ContextMenuOpening event is not shown by WPF, so it is opened here directly.
    /// </summary>
    private static void ShowMenu(FrameworkElement target, ContextMenu menu, RoutedEventArgs e)
    {
        menu.PlacementTarget = target;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private static string LayoutNameOf(string path)
    {
        try { return StartLayout.Load(path).Name; }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            return Path.GetFileNameWithoutExtension(path);
        }
    }

    private void OpenLayoutFile(string path)
    {
        try { ShowLayout(StartLayout.Load(path)); }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            ShowMessage($"The layout file \"{path}\" could not be read:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    private void OpenLayoutDialog()
    {
        Directory.CreateDirectory(AppPaths.LayoutsFolder);
        var dlg = new OpenFileDialog
        {
            Title = "Open layout file",
            Filter = "Layout files (*.json)|*.json|All files (*.*)|*.*",
            InitialDirectory = AppPaths.LayoutsFolder
        };
        if (dlg.ShowDialog(this) == true) OpenLayoutFile(dlg.FileName);
    }

    private void SaveLayoutAs()
    {
        Directory.CreateDirectory(AppPaths.LayoutsFolder);
        var dlg = new SaveFileDialog
        {
            Title = "Save layout as",
            Filter = "Layout files (*.json)|*.json",
            InitialDirectory = AppPaths.LayoutsFolder,
            FileName = Path.GetFileName(_layout.FilePath)
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _layout.Name = Path.GetFileNameWithoutExtension(dlg.FileName);
            _layout.SaveAs(dlg.FileName);
            ShowLayout(_layout);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowMessage($"The layout could not be saved:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    private void NewLayout()
    {
        var prompt = new PromptWindow("New layout", "Name of the new layout:", "My layout") { Owner = this };
        if (prompt.ShowDialog() != true) return;

        var layout = LayoutStore.CreateEmpty(prompt.Value);
        try
        {
            layout.SaveAs(LayoutStore.UniquePath(prompt.Value));
            ShowLayout(layout);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowMessage($"The layout could not be created:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    private void OpenLayoutsFolder()
    {
        Directory.CreateDirectory(AppPaths.LayoutsFolder);
        Process.Start(new ProcessStartInfo(AppPaths.LayoutsFolder) { UseShellExecute = true });
    }

    private void AddGroup()
    {
        CurrentGroups.Add(new TileGroup { Title = $"Group {CurrentGroups.Count + 1}", Columns = TileGrid.NewGroupColumns });
        SaveLayout();
    }

    // ---------- Starting programs ----------

    private static bool IsStoreApp(string path) => path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase);

    /// <summary>After something was started: closes the menu, or (Settings) minimizes it to the taskbar to be opened again from there.</summary>
    private void LeaveMenu()
    {
        if (AppPaths.MinimizeOnLaunch) WindowState = WindowState.Minimized;
        else Close();
    }

    /// <summary>Opened again from the taskbar: start fresh, as if the menu had just been started.</summary>
    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized) return;

        FillScreen(); // the taskbar may have been moved meanwhile
        Dispatcher.BeginInvoke(UpdateMaxRows, DispatcherPriority.Loaded);
        ShowScreen(null);
        SearchBox.Clear();
        AllAppsButton.IsChecked = false;
        UpdateAllAppsVisibility();
        Activate();
        SearchBox.Focus();
        if (_layout.IsReadOnly) ReopenReadOnly(); // bookmarks may have been added meanwhile
        StartBackgroundScan(); // programs may have been installed meanwhile; the list updates only if something changed
    }

    private void Launch(string path, bool asAdmin = false, string arguments = "")
    {
        try
        {
            // For a shortcut, Windows adds these after the shortcut's own arguments.
            var info = new ProcessStartInfo(path) { UseShellExecute = true, Arguments = arguments };
            if (asAdmin) info.Verb = "runas";
            Process.Start(info);
            LeaveMenu();
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // The user canceled the administrator prompt: stay in the menu.
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            ShowMessage($"\"{path}\" could not be started:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    /// <summary>A program, or a shortcut to one. Documents and folders take no arguments.</summary>
    private static bool TakesArguments(string path)
    {
        string? program = path;
        if (IsShortcut(path))
        {
            program = ShortcutTarget(path);
            if (string.IsNullOrEmpty(program)) return true; // some installers' shortcuts do not tell their target
        }
        return Path.GetExtension(program).ToLowerInvariant() is ".exe" or ".com" or ".bat" or ".cmd";
    }

    private void RunWithArguments(string name, string path)
    {
        var window = new ArgumentsWindow(name, AppPaths.LoadArguments(path)) { Owner = this };
        if (window.ShowDialog() != true) return;
        AppPaths.SaveArguments(path, window.Arguments);
        Launch(path, window.AsAdministrator, window.Arguments);
    }

    private void OpenBookmark(string url)
    {
        try
        {
            BrowserBookmarks.Open(url, _layout.FilePath);
            LeaveMenu();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            ShowMessage($"The bookmark could not be opened:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    private static bool IsShortcut(string path) => path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);

    /// <summary>Shows a file or folder in Windows Explorer, selected.</summary>
    private void ShowInExplorer(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            LeaveMenu();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            ShowMessage($"The folder could not be opened:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    /// <summary>Shows the file the shortcut points to. Tells the user if the target is gone.</summary>
    private void OpenTargetLocation(string shortcutPath)
    {
        string? target = ShortcutTarget(shortcutPath);
        if (string.IsNullOrEmpty(target) || !(File.Exists(target) || Directory.Exists(target)))
        {
            ShowMessage("The file this shortcut points to could not be found.", MessageBoxImage.Information);
            return;
        }
        ShowInExplorer(target);
    }

    /// <summary>Opens the shortcut's Properties window (the Shortcut tab: target, arguments, start in, icon...).</summary>
    private void EditShortcut(string shortcutPath)
    {
        try
        {
            // The menu is topmost and would cover the dialog; it becomes topmost again when it is activated.
            Topmost = false;
            _propertiesOpen = true;
            Process.Start(new ProcessStartInfo(shortcutPath) { UseShellExecute = true, Verb = "properties" });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Topmost = true;
            _propertiesOpen = false;
            ShowMessage($"The shortcut could not be opened for editing:\n{ex.Message}", MessageBoxImage.Warning);
        }
    }

    private static string? ShortcutTarget(string lnkPath)
    {
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic link = shell.CreateShortcut(lnkPath);
            return (string)link.TargetPath;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException
                                       or ArgumentNullException)
        {
            return null;
        }
    }

    /// <summary>The commands every program has in a right-click menu: Open, Run as administrator, Open file location.</summary>
    private void AddProgramItems(ContextMenu menu, string name, string path)
    {
        AddItem(menu, "Open", (_, _) => Launch(path));
        if (IsStoreApp(path)) return; // Store apps have neither an administrator mode nor a file location
        if (OwnShortcuts.IsWebLink(path)) // a web address has no administrator mode either
        {
            AddItem(menu, "Open shortcut location", (_, _) => ShowInExplorer(path));
            AddItem(menu, "Edit shortcut", (_, _) => EditShortcut(path));
            return;
        }
        AddItem(menu, "Run as administrator", (_, _) => Launch(path, asAdmin: true));
        if (TakesArguments(path)) AddItem(menu, "Run with arguments...", (_, _) => RunWithArguments(name, path));
        if (IsShortcut(path))
        {
            AddItem(menu, "Open shortcut location", (_, _) => ShowInExplorer(path));
            AddItem(menu, "Open target file location", (_, _) => OpenTargetLocation(path));
            AddItem(menu, "Edit shortcut", (_, _) => EditShortcut(path));
        }
        else
        {
            AddItem(menu, "Open file location", (_, _) => ShowInExplorer(path));
        }
    }

    private void ShowMessage(string text, MessageBoxImage icon) =>
        MessageBox.Show(this, text, AppPaths.AppName, MessageBoxButton.OK, icon);

    // ---------- Tiles: click, drag and drop, menu ----------

    private static Tile? TileOf(object sender) => (sender as FrameworkElement)?.DataContext as Tile;

    private void Tile_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _pressedTile = TileOf(sender);
        _pressPoint = e.GetPosition(null);
        _grabOffset = e.GetPosition((IInputElement)sender); // where on the tile it was picked up
        _dragged = false;
    }

    private void Tile_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressedTile == null || _dragged || _layout.IsReadOnly) return;

        var pos = e.GetPosition(null);
        if (Math.Abs(pos.X - _pressPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - _pressPoint.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        _dragged = true;
        var tile = _pressedTile;

        try
        {
            DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(typeof(Tile), tile), DragDropEffects.Move);
        }
        finally
        {
            foreach (var panel in FindAll<TilePanel>(GroupsList)) panel.SetGhost(null);
            _pressedTile = null;
        }
    }

    private void Tile_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var tile = TileOf(sender);
        bool click = tile != null && tile == _pressedTile && !_dragged;
        _pressedTile = null;
        if (!click || tile!.IsHeading) return;
        if (tile!.IsFolder) OpenFolder(tile);
        else if (tile.Url != null) OpenBookmark(tile.Url);
        else if (tile.DownloadPage != null) ShowDownloadPage(tile);
        else Launch(tile.EffectivePath);
    }

    /// <summary>
    /// Where a tile dragged over a group would land: the cell under the tile's top left corner, or
    /// the nearest free place if that spot is taken. Null when this is not a tile drag.
    /// </summary>
    private (TileGroup Group, TilePanel Panel, Tile Tile, int Col, int Row)? DropTarget(object sender, DragEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not TileGroup group ||
            e.Data.GetData(typeof(Tile)) is not Tile tile ||
            FindDescendant<TilePanel>((DependencyObject)sender) is not TilePanel panel)
            return null;

        var pos = e.GetPosition(panel);
        int col = (int)Math.Round((pos.X - _grabOffset.X) / panel.CellSize);
        int row = (int)Math.Round((pos.Y - _grabOffset.Y) / panel.CellSize);
        col = Math.Clamp(col, 0, TileGrid.MaxColumns - tile.ColSpan);
        row = Math.Max(row, 0);
        if (TileGrid.MaxRows > 0) row = Math.Min(row, Math.Max(TileGrid.MaxRows - tile.RowSpan, 0)); // not below the visible rows

        // A tile already there is not a problem: it gets pushed forward when the dropped tile lands (Group_Drop).
        return (group, panel, tile, col, row);
    }

    /// <summary>The folder tile under the mouse, when a tile is dragged there to be put into it.</summary>
    private static Tile? FolderUnder(DragEventArgs e, TileGroup group, TilePanel panel, Tile dragged)
    {
        if (dragged.IsFolder || dragged.IsHeading) return null; // no folders in folders: it just pushes the other one aside
        var pos = e.GetPosition(panel);
        double col = pos.X / panel.CellSize, row = pos.Y / panel.CellSize;
        return group.Tiles.FirstOrDefault(t => t.IsFolder && t != dragged && t.Col >= 0 &&
                                               col >= t.Col && col < t.Col + t.ColSpan &&
                                               row >= t.Row && row < t.Row + t.RowSpan);
    }

    private void Group_DragOver(object sender, DragEventArgs e)
    {
        if (OutsideTarget(sender, e) is { } o)
        {
            e.Effects = OutsideEffect(e);
            o.Panel.SetGhost(o.Into != null
                ? (o.Into.Col, o.Into.Row, o.Into.ColSpan, o.Into.RowSpan)
                : (o.Spot.Col, o.Spot.Row, 2, 2));
            e.Handled = true;
            return;
        }
        var target = DropTarget(sender, e);
        e.Effects = target != null ? DragDropEffects.Move : DragDropEffects.None;
        if (target is { } t)
        {
            var into = FolderUnder(e, t.Group, t.Panel, t.Tile);
            t.Panel.SetGhost(into != null
                ? (into.Col, into.Row, into.ColSpan, into.RowSpan) // the outline on the folder: it will go in there
                : (t.Col, t.Row, t.Tile.ColSpan, t.Tile.RowSpan));
        }
        e.Handled = true;
    }

    private void Group_DragLeave(object sender, DragEventArgs e)
    {
        if (FindDescendant<TilePanel>((DependencyObject)sender) is TilePanel panel) panel.SetGhost(null);
    }

    private void Group_Drop(object sender, DragEventArgs e)
    {
        if (OutsideTarget(sender, e) is { } o)
        {
            o.Panel.SetGhost(null);
            e.Effects = OutsideEffect(e);
            DropFromOutside(e.Data, o.Spot, o.Into);
            e.Handled = true;
            return;
        }
        var target = DropTarget(sender, e);
        if (target is { } t)
        {
            t.Panel.SetGhost(null);
            if (FolderUnder(e, t.Group, t.Panel, t.Tile) is Tile into)
            {
                MoveTile(t.Tile, into.Folder!);
                e.Handled = true;
                return;
            }
            var from = FindGroup(t.Tile);
            if (from != t.Group)
            {
                from?.Tiles.Remove(t.Tile);
                t.Group.Tiles.Add(t.Tile);
            }
            t.Tile.Col = t.Col;
            t.Tile.Row = t.Row;
            TileGrid.PushAside(t.Group, t.Tile);
            TileGrid.EnsureWidth(t.Group, withSpare: true); // dropping near the right edge makes the group wider
            SaveLayout();
        }
        e.Handled = true;
    }

    private static IEnumerable<T> FindAll<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T found) yield return found;
            foreach (var deeper in FindAll<T>(child)) yield return deeper;
        }
    }

    // Dragging near the left or right edge of the screen scrolls the board sideways.
    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        double x = e.GetPosition(this).X;
        if (x > ActualWidth - 40) TilesScroll.ScrollToHorizontalOffset(TilesScroll.HorizontalOffset + 12);
        else if (x < 40) TilesScroll.ScrollToHorizontalOffset(TilesScroll.HorizontalOffset - 12);
    }

    private TileGroup? FindGroup(Tile tile) => AllGroups().FirstOrDefault(g => g.Tiles.Contains(tile));

    private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T found) return found;
            var deeper = FindDescendant<T>(child);
            if (deeper != null) return deeper;
        }
        return null;
    }

    private void Tile_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not FrameworkElement element || TileOf(sender) is not Tile tile) return;

        var menu = new ContextMenu();

        if (_layout.IsReadOnly)
        {
            if (tile.IsFolder) AddItem(menu, "Open", (_, _) => OpenFolder(tile));
            else if (tile.DownloadPage != null) AddItem(menu, "Open download page...", (_, _) => ShowDownloadPage(tile));
            else if (tile.Url == null) AddItem(menu, "Open", (_, _) => Launch(tile.Path)); // a Control Panel or Settings item
            else
            {
                AddItem(menu, "Open", (_, _) => OpenBookmark(tile.Url!));
                AddItem(menu, "Copy address", (_, _) =>
                {
                    try { Clipboard.SetText(tile.Url!); }
                    catch (System.Runtime.InteropServices.ExternalException) { } // another program holds the clipboard
                });
            }
            ShowMenu(element, menu, e);
            return;
        }

        if (tile.IsHeading)
        {
            AddItem(menu, "Rename...", (_, _) =>
            {
                var prompt = new PromptWindow("Rename title", "Title:", tile.Name) { Owner = this };
                if (prompt.ShowDialog() != true) return;
                tile.Name = prompt.Value;
                SaveLayout();
            });
            AddItem(menu, "Remove title", (_, _) =>
            {
                FindGroup(tile)?.Tiles.Remove(tile);
                SaveLayout();
            });
            ShowMenu(element, menu, e);
            return;
        }

        if (tile.IsFolder) AddItem(menu, "Open", (_, _) => OpenFolder(tile));
        else AddProgramItems(menu, tile.Name, tile.EffectivePath);
        menu.Items.Add(new Separator());
        AddItem(menu, "Rename...", (_, _) =>
        {
            var prompt = tile.IsFolder
                ? new PromptWindow("Rename folder", "Name of the folder:", tile.Name) { Owner = this }
                : new PromptWindow("Rename tile", "Name of the tile:", tile.Name) { Owner = this };
            if (prompt.ShowDialog() != true) return;
            tile.Name = prompt.Value;
            SaveLayout();
        });

        var size = new MenuItem { Header = "Size" };
        foreach (TileSize s in Enum.GetValues<TileSize>())
        {
            var item = new MenuItem { Header = s.ToString(), IsCheckable = true, IsChecked = tile.Size == s };
            var chosen = s;
            item.Click += (_, _) =>
            {
                tile.Size = chosen;
                // A bigger tile may run into its neighbors: they move away, this tile stays.
                if (FindGroup(tile) is TileGroup g) TileGrid.Normalize(g, tile);
                SaveLayout();
            };
            size.Items.Add(item);
        }
        menu.Items.Add(size);

        var color = new MenuItem { Header = "Color" };
        foreach (var (name, hex) in TileColors)
        {
            var item = new MenuItem { Header = name, IsCheckable = true, IsChecked = string.Equals(tile.Color, hex, StringComparison.OrdinalIgnoreCase) || (hex == null && string.IsNullOrEmpty(tile.Color)) };
            var chosen = hex;
            item.Click += (_, _) => { tile.Color = chosen; SaveLayout(); };
            color.Items.Add(item);
        }
        menu.Items.Add(color);

        if (tile.IsFolder)
        {
            AddItem(menu, "Select icon...", (_, _) => SelectFolderIcon(tile));
            if (tile.IconFile != null) AddItem(menu, "Remove icon", (_, _) => { tile.IconFile = null; SaveLayout(); });
        }

        menu.Items.Add(new Separator());
        if (tile.IsFolder)
        {
            AddItem(menu, "Delete folder", (_, _) => DeleteFolder(tile));
        }
        else
        {
            if (_folder != null) AddItem(menu, "Move out of folder", (_, _) => MoveTile(tile, _layout.Groups));
            else if (Folders().Any())
            {
                var move = new MenuItem { Header = "Move to folder" };
                foreach (var folder in Folders())
                {
                    var target = folder;
                    var item = new MenuItem { Header = target.Name.Replace("_", "__") };
                    item.Click += (_, _) => MoveTile(tile, target.Folder!);
                    move.Items.Add(item);
                }
                menu.Items.Add(move);
            }
            AddItem(menu, "Unpin from Start", (_, _) =>
            {
                FindGroup(tile)?.Tiles.Remove(tile);
                SaveLayout();
                OwnShortcuts.RemoveUnused(new[] { tile }, _layout);
            });
        }

        ShowMenu(element, menu, e);
    }

    private static void AddItem(ContextMenu menu, string header, RoutedEventHandler click) => menu.Items.Add(NewItem(header, click));

    private static MenuItem NewItem(string header, RoutedEventHandler click)
    {
        var item = new MenuItem { Header = header };
        item.Click += click;
        return item;
    }

    // ---------- Groups ----------

    private void GroupTitle_LostFocus(object sender, RoutedEventArgs e) =>
        Dispatcher.BeginInvoke(SaveLayout, DispatcherPriority.Background);

    // A text box has its own Cut/Copy/Paste menu, which wins over ours, so the group title menu is opened by hand.
    private void GroupTitle_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement element || element.DataContext is not TileGroup group) return;
        if (_layout.IsReadOnly) { e.Handled = true; return; }

        var menu = new ContextMenu();
        bool renaming = false;
        AddItem(menu, "Rename group", (_, _) =>
        {
            renaming = true;
            var box = (TextBox)element;
            box.Focus();
            box.SelectAll();
        });
        // The right-click put the cursor in the title box: take it out again unless the user wants to type.
        menu.Closed += (_, _) =>
        {
            if (!renaming) Dispatcher.BeginInvoke(() => SearchBox.Focus(), DispatcherPriority.ApplicationIdle);
        };
        if (!string.IsNullOrEmpty(group.Title))
        {
            AddItem(menu, "Remove title", (_, _) =>
            {
                group.Title = ""; // the tiles stay exactly where they are
                SaveLayout();
            });
        }
        var add = AddTileMenu(new Spot(group));
        menu.Items.Add(add);
        AddItem(menu, "New group", (_, _) => AddGroup());
        var width = new MenuItem { Header = "Width" };
        foreach (int columns in new[] { 6, 8, 10, 12, 16, 20, 24, 32 })
        {
            int chosen = columns;
            var item = new MenuItem { Header = $"{columns} columns", IsCheckable = true, IsChecked = group.Columns == columns };
            item.Click += (_, _) =>
            {
                group.Columns = Math.Max(chosen, TileGrid.Extent(group)); // never narrower than its tiles
                SaveLayout();
            };
            width.Items.Add(item);
        }
        var fit = new MenuItem { Header = "Fit to tiles" };
        fit.Click += (_, _) =>
        {
            group.Columns = Math.Max(TileGrid.DefaultColumns, TileGrid.Extent(group));
            SaveLayout();
        };
        width.Items.Add(new Separator());
        width.Items.Add(fit);
        menu.Items.Add(width);
        AddItem(menu, "Arrange tiles automatically", (_, _) =>
        {
            TileGrid.Repack(group);
            SaveLayout();
        });
        menu.Items.Add(new Separator());
        if (group.Tiles.Count > 0)
        {
            var keep = new MenuItem { Header = "Delete group, keep its tiles", IsEnabled = CurrentGroups.Count > 1 };
            keep.Click += (_, _) => DeleteGroupKeepTiles(group);
            menu.Items.Add(keep);
        }
        AddItem(menu, group.Tiles.Count > 0 ? "Delete group and its tiles" : "Delete group", (_, _) =>
        {
            string folders = group.Tiles.Any(t => t.IsFolder) ? " This includes folders and everything in them." : "";
            if (group.Tiles.Count > 0 && MessageBox.Show(this,
                    $"Delete the group {GroupName(group)} and its {group.Tiles.Count(t => !t.IsHeading)} tiles?{folders}",
                    AppPaths.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            CurrentGroups.Remove(group);
            SaveLayout();
            OwnShortcuts.RemoveUnused(group.Tiles, _layout);
        });
        ShowMenu(element, menu, e);
    }

    private static string GroupName(TileGroup group) =>
        string.IsNullOrWhiteSpace(group.Title) ? "(no title)" : $"\"{group.Title}\"";

    /// <summary>
    /// Removes a group but moves its tiles into the group before it (or after it, for the first group).
    /// A tile keeps its column and row when that place is free there, otherwise it takes the nearest free one.
    /// </summary>
    private void DeleteGroupKeepTiles(TileGroup group)
    {
        int index = CurrentGroups.IndexOf(group);
        var target = index > 0 ? CurrentGroups[index - 1] : CurrentGroups.ElementAtOrDefault(1);
        if (target == null) return;

        foreach (var tile in group.Tiles.ToList())
        {
            if (!TileGrid.Fits(target.Tiles, tile.Col, tile.Row, tile.ColSpan, tile.RowSpan, null))
                (tile.Col, tile.Row) = TileGrid.NearestFree(target.Tiles, tile, tile.Col, tile.Row);
            target.Tiles.Add(tile);
        }
        group.Tiles.Clear();
        TileGrid.EnsureWidth(target, withSpare: true);
        CurrentGroups.Remove(group);
        SaveLayout();
    }

    // ---------- All apps and search ----------

    private bool MatchesSearch(AppEntry app)
    {
        string text = SearchBox.Text.Trim();
        return text.Length == 0 || app.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase);
    }

    /// <summary>
    /// The order of the program list while searching: names that start with the typed text first, then names with a word that starts
    /// with it, then the rest (the text is somewhere inside a word); each group alphabetical. With no text: alphabetical.
    /// </summary>
    private sealed class SearchRankComparer : System.Collections.IComparer
    {
        private readonly Func<string> _text;
        public SearchRankComparer(Func<string> text) => _text = text;

        public int Compare(object? x, object? y)
        {
            var a = (AppEntry)x!;
            var b = (AppEntry)y!;
            string text = _text();
            int ra = Rank(a.Name, text), rb = Rank(b.Name, text);
            if (ra != rb) return ra.CompareTo(rb);
            return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
        }

        private static int Rank(string name, string text)
        {
            if (text.Length == 0) return 0;
            if (name.StartsWith(text, StringComparison.CurrentCultureIgnoreCase)) return 0;
            int i = 0;
            while ((i = name.IndexOf(text, i, StringComparison.CurrentCultureIgnoreCase)) >= 0)
            {
                if (i > 0 && !char.IsLetterOrDigit(name[i - 1])) return 1;   // a word starts here (after a space, dash, bracket ...)
                i++;
            }
            return 2;
        }
    }

    private void UpdateAllAppsVisibility()
    {
        bool show = AllAppsButton.IsChecked == true || SearchBox.Text.Length > 0;
        AllAppsPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        // Hide the tiles behind the list, or they show through it.
        TilesScroll.Visibility = show ? Visibility.Hidden : Visibility.Visible;
        UpdateTopBar();
    }

    private void TopBar_Changed(object sender, MouseEventArgs e) => UpdateTopBar();

    private void TopBar_FocusChanged(object sender, DependencyPropertyChangedEventArgs e) => UpdateTopBar();

    /// <summary>
    /// With "Hide the top bar" on, the bar is only visible while it is in use: the mouse is over it, something is
    /// being searched for, All apps or the Layout menu is open, or a button has been reached with the keyboard.
    /// In a folder its name stays visible, so it is clear where you are. Hidden parts keep their room, so nothing moves.
    /// </summary>
    private void UpdateTopBar()
    {
        bool show = !_hideTopBar || TopBarArea.IsMouseOver || SearchBox.Text.Length > 0 ||
                    AllAppsButton.IsChecked == true || _layoutButtonMenu != null ||
                    (TopBarArea.IsKeyboardFocusWithin && Keyboard.FocusedElement is System.Windows.Controls.Primitives.ButtonBase &&
                     InputManager.Current.MostRecentInputDevice is KeyboardDevice);
        SearchArea.Opacity = BackButton.Opacity = BarButtons.Opacity = show ? 1 : 0;
        LayoutNameText.Opacity = show || _folder != null ? 1 : 0;
    }

    private void AllAppsButton_Click(object sender, RoutedEventArgs e) => UpdateAllAppsVisibility();

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _appsView?.Refresh();
        UpdateAllAppsVisibility();
    }

    private void AppItem_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is AppEntry app) Launch(app.Path);
    }

    private void AppItem_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not FrameworkElement element || element.DataContext is not AppEntry app) return;

        var menu = new ContextMenu();
        AddProgramItems(menu, app.Name, app.Path);
        if (_layout.IsReadOnly) // nothing can be pinned in a layout made from something else
        {
            ShowMenu(element, menu, e);
            return;
        }
        menu.Items.Add(new Separator());

        var pinned = AllGroups().SelectMany(g => g.Tiles).FirstOrDefault(
            t => string.Equals(t.Path, app.Path, StringComparison.OrdinalIgnoreCase));
        if (pinned == null)
        {
            AddItem(menu, "Pin to Start", (_, _) =>
            {
                // On the screen that is shown: the main one, or the open folder.
                var group = FirstGroup(CurrentGroups);
                group.Tiles.Add(new Tile { Name = app.Name, Path = app.Path, Size = TileSize.Medium });
                TileGrid.Normalize(group);
                SaveLayout();
            });
        }
        else
        {
            AddItem(menu, "Unpin from Start", (_, _) =>
            {
                FindGroup(pinned)?.Tiles.Remove(pinned);
                SaveLayout();
            });
        }
        ShowMenu(element, menu, e);
    }

    // ---------- Window ----------

    /// <summary>Help (F1): opens the help file in the browser, and gets out of its way.</summary>
    private void ShowHelp()
    {
        if (HelpFiles.OpenHelp(AppPaths.AppName)) LeaveMenu();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new AboutWindow { Owner = this };
        window.ShowDialog();
        if (window.HelpWanted) ShowHelp();
        else if (window.LinkOpened) LeaveMenu(); // the menu is on top of everything and would hide the browser
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new SettingsWindow(ApplyOpacity, FillScreen) { Owner = this };
        bool ok = window.ShowDialog() == true;
        ApplyOpacity(AppPaths.BackgroundOpacity); // the saved values: the previews are undone on Cancel
        FillScreen();
        if (!ok) return;

        ShowInTaskbar = AppPaths.MinimizeOnLaunch;
        _hideTopBar = AppPaths.HideTopBar;
        UpdateTopBar();
        Dispatcher.BeginInvoke(UpdateMaxRows, DispatcherPriority.Loaded); // the number of visible rows may differ

        // The tooltips may show something different now.
        foreach (var group in AllGroups())
            foreach (var tile in group.Tiles) tile.RefreshToolTip();
    }

    // A click on the empty background ends editing a group title.
    private void Background_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox box && box != SearchBox) SearchBox.Focus();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Enter or Esc in a group title finishes the edit (the search box takes the focus back).
        if ((e.Key == Key.Enter || e.Key == Key.Escape) && Keyboard.FocusedElement is TextBox title && title != SearchBox)
        {
            SearchBox.Focus();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && CanPasteTiles() && PasteTiles(SpotUnderMouse()))
        {
            e.Handled = true;
        }
        else if (e.Key == Key.F1)
        {
            ShowHelp();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (SearchBox.Text.Length > 0) SearchBox.Clear();
            else if (AllAppsButton.IsChecked == true) { AllAppsButton.IsChecked = false; UpdateAllAppsVisibility(); }
            else if (_folder != null) GoBack();
            else LeaveMenu(); // closes, or minimizes when Settings says so (the close button and Alt+F4 always close)
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && SearchBox.IsKeyboardFocused)
        {
            if (_appsView.Cast<AppEntry>().FirstOrDefault() is AppEntry first) Launch(first.Path);
            e.Handled = true;
        }
    }

    // Typing anywhere starts a search, as in the Windows Start menu.
    private void Window_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox) return;
        SearchBox.Focus();
        SearchBox.Text += e.Text;
        SearchBox.CaretIndex = SearchBox.Text.Length;
        e.Handled = true;
    }

    // The mouse wheel scrolls the tile columns sideways.
    private void TilesScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        TilesScroll.ScrollToHorizontalOffset(TilesScroll.HorizontalOffset - e.Delta);
        e.Handled = true;
    }
}
