using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.CSharp.RuntimeBinder;
using SwewolfStartMenu.Models;

namespace SwewolfStartMenu.Services;

/// <summary>
/// The items of the Windows Control Panel as a layout, one group for each category of its category view. The list and the names
/// are read from Windows each time, so they are what this computer has, in its language. The layout made here is never saved.
/// </summary>
public static class ControlPanel
{
    /// <summary>The stand-in for a layout's file path.</summary>
    public const string LayoutPath = "controlpanel:";

    public const string Name = "Control Panel";

    private const string AllItems = "shell:::{21EC2020-3AEA-1069-A2DD-08002B30309D}";
    private const string CategoryView = "shell:::{26EE0668-A00A-44D7-9371-BEB064C98683}";

    private const int HardwareAndSound = 2;
    private const int SystemAndSecurity = 5;

    /// <summary>
    /// Items that Windows gives no category (its category view only reaches them through links under other items), by the id at
    /// the end of their address, with the category they are shown in here.
    /// </summary>
    private static readonly (string Id, int Category)[] Uncategorized =
    {
        ("{6C8EEC18-8D75-41B2-A177-8831D59D2D50}", HardwareAndSound),  // Mouse
        ("{725BE8F7-668E-4C7B-8F90-46BDB0936430}", HardwareAndSound),  // Keyboard
        ("{74246BFC-4C96-11D0-ABEF-0020AF6B0B7A}", HardwareAndSound),  // Device Manager
        ("{40419485-C444-4567-851A-2DD7BFA1684D}", HardwareAndSound),  // Phone and Modem
        ("{B2C761C6-29BC-4F19-9251-E6195265BAF1}", HardwareAndSound),  // Color Management
        ("{87D66A43-7B11-4A28-9811-C86EE395ACF7}", SystemAndSecurity), // Indexing Options
        ("{9FE63AFD-59CF-4419-9775-ABCC3849F861}", SystemAndSecurity), // Recovery
        ("{C58C4893-3BE0-4B45-ABB5-A63E4B8C8651}", SystemAndSecurity)  // Troubleshooting
    };

    /// <summary>Reads the Control Panel into a new layout, laid out for a screen with this many rows of cells.</summary>
    /// <exception cref="InvalidDataException">Windows did not give the list.</exception>
    public static StartLayout Load(int cellRows)
    {
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;

            // The categories, named and ordered as in the category view. Their addresses end in the category's number.
            var categories = new List<(int Number, string Title)>();
            foreach (dynamic item in shell.NameSpace(CategoryView).Items())
            {
                string path = item.Path;
                // 0 is "All Control Panel Items".
                if (int.TryParse(path[(path.LastIndexOf('\\') + 1)..], out int number) && number > 0)
                    categories.Add((number, (string)item.Name));
            }

            var tiles = new List<(int Category, Tile Tile)>();
            foreach (dynamic item in shell.NameSpace(AllItems).Items())
            {
                string name = item.Name;
                string path = item.Path;
                if (string.IsNullOrWhiteSpace(name) || !path.StartsWith("::", StringComparison.Ordinal)) continue;

                // An item in several categories is shown once, in the first.
                object? value = item.ExtendedProperty("System.ControlPanel.Category");
                if (value is Array several) value = several.Length > 0 ? several.GetValue(0) : null;
                int category = value == null ? 0 : Convert.ToInt32(value);
                if (category == 0)
                    category = Uncategorized.FirstOrDefault(u => path.EndsWith(u.Id, StringComparison.OrdinalIgnoreCase)).Category;

                // Fonts has no address that can be used for its icon, so it is the Fonts folder by its own name.
                string address = path.EndsWith(@"\Fonts", StringComparison.OrdinalIgnoreCase) ? "shell:Fonts" : "shell:" + path;
                tiles.Add((category, new Tile { Name = name, Path = address }));
            }
            if (tiles.Count == 0) throw new InvalidDataException("Windows returned no items.");

            var groups = new ObservableCollection<TileGroup>();
            foreach (var (number, title) in categories)
                AddGroup(groups, title, tiles.Where(t => t.Category == number).Select(t => t.Tile), cellRows);
            AddGroup(groups, "Other", tiles.Where(t => categories.All(c => c.Number != t.Category)).Select(t => t.Tile), cellRows);

            return new StartLayout { Name = Name, FilePath = LayoutPath, IsReadOnly = true, Groups = groups };
        }
        catch (Exception ex) when (ex is COMException or RuntimeBinderException or InvalidCastException or ArgumentException
                                       or FormatException or OverflowException)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    /// <summary>
    /// Medium tiles in alphabetical order (or as they come, with <paramref name="keepOrder"/>), four across (more when
    /// they would not fit on the screen).
    /// </summary>
    internal static void AddGroup(ObservableCollection<TileGroup> groups, string title, IEnumerable<Tile> items, int cellRows,
        bool keepOrder = false)
    {
        var tiles = (keepOrder ? items : items.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)).ToList();
        if (tiles.Count == 0) return;

        int rows = Math.Max(cellRows / 2, 1);
        int across = Math.Clamp((tiles.Count + rows - 1) / rows, 4, TileGrid.MaxColumns / 2);

        var group = new TileGroup { Title = title, Columns = across * 2, IsReadOnly = true };
        for (int i = 0; i < tiles.Count; i++)
        {
            (tiles[i].Col, tiles[i].Row) = (i % across * 2, i / across * 2);
            group.Tiles.Add(tiles[i]);
        }
        groups.Add(group);
    }
}
