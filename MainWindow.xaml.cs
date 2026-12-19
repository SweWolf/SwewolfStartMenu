using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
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

    private readonly List<AppEntry> _apps;
    private readonly ICollectionView _appsView;
    private StartLayout _layout = new();

    // Drag and drop of tiles
    private Tile? _pressedTile;
    private Point _pressPoint;
    private bool _dragged;

    public MainWindow()
    {
        InitializeComponent();

        // Always full screen: the whole primary screen, over the taskbar.
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;

        _apps = StartMenuScanner.Scan();
        AppsList.ItemsSource = _apps;
        _appsView = CollectionViewSource.GetDefaultView(_apps);
        _appsView.Filter = o => MatchesSearch((AppEntry)o);

        var layout = LayoutStore.LoadInitial(_apps, out string? problem);
        ShowLayout(layout);
        if (problem != null) ShowMessage(problem, MessageBoxImage.Warning);

        Loaded += (_, _) => Activate();
    }

    // ---------- Layout ----------

    private void ShowLayout(StartLayout layout)
    {
        _layout = layout;
        GroupsList.ItemsSource = layout.Groups;
        LayoutNameText.Text = layout.Name;
        AppPaths.SaveLayoutPath(layout.FilePath);
    }

    private void SaveLayout()
    {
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
        menu.IsOpen = true;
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
        if (menu.Items.Count > 0) menu.Items.Add(new Separator());

        AddItem(menu, "New group", (_, _) => AddGroup());
        menu.Items.Add(new Separator());
        AddItem(menu, "New layout...", (_, _) => NewLayout());
        AddItem(menu, "Save layout as...", (_, _) => SaveLayoutAs());
        AddItem(menu, "Open layout file...", (_, _) => OpenLayoutDialog());
        AddItem(menu, "Open layouts folder", (_, _) => OpenLayoutsFolder());

        return menu;
    }

    /// <summary>Right-click on the empty background: group and layout commands.</summary>
    private void Background_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var menu = BuildLayoutMenu();
        menu.Items.Add(new Separator());
        AddItem(menu, "Close", (_, _) => Close());
        ShowMenu((FrameworkElement)sender, menu, e);
    }

    /// <summary>
    /// Opens a context menu at the mouse. A menu that is only assigned to ContextMenu inside the
    /// ContextMenuOpening event is not shown by WPF, so it is opened here directly.
    /// </summary>
    private static void ShowMenu(FrameworkElement target, ContextMenu menu, ContextMenuEventArgs e)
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
        _layout.Groups.Add(new TileGroup { Title = $"Group {_layout.Groups.Count + 1}" });
        SaveLayout();
    }

    // ---------- Starting programs ----------

    private static bool IsStoreApp(string path) => path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase);

    private void Launch(string path, bool asAdmin = false)
    {
        try
        {
            var info = new ProcessStartInfo(path) { UseShellExecute = true };
            if (asAdmin) info.Verb = "runas";
            Process.Start(info);
            Close();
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

    /// <summary>Shows the program's file in Windows Explorer. For a shortcut, that is the file it points to.</summary>
    private void OpenFileLocation(string path)
    {
        string target = path;
        if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            string? resolved = ShortcutTarget(path);
            if (!string.IsNullOrEmpty(resolved) && (File.Exists(resolved) || Directory.Exists(resolved))) target = resolved;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{target}\"") { UseShellExecute = true });
            Close();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            ShowMessage($"The folder could not be opened:\n{ex.Message}", MessageBoxImage.Warning);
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
    private void AddProgramItems(ContextMenu menu, string path)
    {
        AddItem(menu, "Open", (_, _) => Launch(path));
        if (IsStoreApp(path)) return; // Store apps have neither an administrator mode nor a file location
        AddItem(menu, "Run as administrator", (_, _) => Launch(path, asAdmin: true));
        AddItem(menu, "Open file location", (_, _) => OpenFileLocation(path));
    }

    private void ShowMessage(string text, MessageBoxImage icon) =>
        MessageBox.Show(this, text, AppPaths.AppName, MessageBoxButton.OK, icon);

    // ---------- Tiles: click, drag and drop, menu ----------

    private static Tile? TileOf(object sender) => (sender as FrameworkElement)?.DataContext as Tile;

    private void Tile_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _pressedTile = TileOf(sender);
        _pressPoint = e.GetPosition(null);
        _dragged = false;
    }

    private void Tile_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressedTile == null || _dragged) return;

        var pos = e.GetPosition(null);
        if (Math.Abs(pos.X - _pressPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - _pressPoint.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        _dragged = true;
        var tile = _pressedTile;
        DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(typeof(Tile), tile), DragDropEffects.Move);
        _pressedTile = null;
    }

    private void Tile_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var tile = TileOf(sender);
        bool click = tile != null && tile == _pressedTile && !_dragged;
        _pressedTile = null;
        if (click) Launch(tile!.Path);
    }

    private void Drag_Over(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(typeof(Tile)) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void Tile_Drop(object sender, DragEventArgs e)
    {
        var target = TileOf(sender);
        if (target != null && e.Data.GetData(typeof(Tile)) is Tile dragged && dragged != target)
            MoveTile(dragged, FindGroup(target), target);
        e.Handled = true;
    }

    private void Group_Drop(object sender, DragEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is TileGroup group && e.Data.GetData(typeof(Tile)) is Tile dragged)
            MoveTile(dragged, group, null);
        e.Handled = true;
    }

    private TileGroup? FindGroup(Tile tile) => _layout.Groups.FirstOrDefault(g => g.Tiles.Contains(tile));

    /// <summary>Moves a tile into a group, before <paramref name="before"/>, or last when that is null.</summary>
    private void MoveTile(Tile tile, TileGroup? toGroup, Tile? before)
    {
        if (toGroup == null) return;
        FindGroup(tile)?.Tiles.Remove(tile);
        int index = before == null ? toGroup.Tiles.Count : toGroup.Tiles.IndexOf(before);
        toGroup.Tiles.Insert(Math.Max(0, index), tile);
        SaveLayout();
    }

    private void Tile_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not FrameworkElement element || TileOf(sender) is not Tile tile) return;

        var menu = new ContextMenu();

        AddProgramItems(menu, tile.Path);
        menu.Items.Add(new Separator());
        AddItem(menu, "Rename...", (_, _) =>
        {
            var prompt = new PromptWindow("Rename tile", "Name of the tile:", tile.Name) { Owner = this };
            if (prompt.ShowDialog() != true) return;
            tile.Name = prompt.Value;
            SaveLayout();
        });

        var size = new MenuItem { Header = "Size" };
        foreach (TileSize s in Enum.GetValues<TileSize>())
        {
            var item = new MenuItem { Header = s.ToString(), IsCheckable = true, IsChecked = tile.Size == s };
            var chosen = s;
            item.Click += (_, _) => { tile.Size = chosen; SaveLayout(); };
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

        menu.Items.Add(new Separator());
        AddItem(menu, "Unpin from Start", (_, _) =>
        {
            FindGroup(tile)?.Tiles.Remove(tile);
            SaveLayout();
        });

        ShowMenu(element, menu, e);
    }

    private static void AddItem(ContextMenu menu, string header, RoutedEventHandler click)
    {
        var item = new MenuItem { Header = header };
        item.Click += click;
        menu.Items.Add(item);
    }

    // ---------- Groups ----------

    private void GroupTitle_LostFocus(object sender, RoutedEventArgs e) =>
        Dispatcher.BeginInvoke(SaveLayout, DispatcherPriority.Background);

    private void GroupTitle_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not FrameworkElement element || element.DataContext is not TileGroup group) return;

        var menu = new ContextMenu();
        AddItem(menu, "Rename group", (_, _) =>
        {
            var box = (TextBox)element;
            box.Focus();
            box.SelectAll();
        });
        AddItem(menu, "New group", (_, _) => AddGroup());
        menu.Items.Add(new Separator());
        AddItem(menu, "Delete group", (_, _) =>
        {
            if (group.Tiles.Count > 0 && MessageBox.Show(this,
                    $"Delete the group \"{group.Title}\" and its {group.Tiles.Count} tiles?",
                    AppPaths.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            _layout.Groups.Remove(group);
            SaveLayout();
        });
        ShowMenu(element, menu, e);
    }

    // ---------- All apps and search ----------

    private bool MatchesSearch(AppEntry app)
    {
        string text = SearchBox.Text.Trim();
        return text.Length == 0 || app.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase);
    }

    private void UpdateAllAppsVisibility()
    {
        bool show = AllAppsButton.IsChecked == true || SearchBox.Text.Length > 0;
        AllAppsPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        // Hide the tiles behind the list, or they show through it.
        TilesScroll.Visibility = show ? Visibility.Hidden : Visibility.Visible;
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
        AddProgramItems(menu, app.Path);
        menu.Items.Add(new Separator());

        var pinned = _layout.Groups.SelectMany(g => g.Tiles).FirstOrDefault(
            t => string.Equals(t.Path, app.Path, StringComparison.OrdinalIgnoreCase));
        if (pinned == null)
        {
            AddItem(menu, "Pin to Start", (_, _) =>
            {
                if (_layout.Groups.Count == 0) _layout.Groups.Add(new TileGroup { Title = "Group 1" });
                _layout.Groups[0].Tiles.Add(new Tile { Name = app.Name, Path = app.Path, Size = TileSize.Medium });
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

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (SearchBox.Text.Length > 0) SearchBox.Clear();
            else if (AllAppsButton.IsChecked == true) { AllAppsButton.IsChecked = false; UpdateAllAppsVisibility(); }
            else Close();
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
