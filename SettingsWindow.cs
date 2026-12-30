using System.Windows;
using System.Windows.Controls;
using SwewolfStartMenu.Services;

namespace SwewolfStartMenu;

/// <summary>The Settings window. Changes are saved when OK is clicked.</summary>
public class SettingsWindow : Window
{
    private readonly CheckBox _showComment = new()
    {
        Content = "Show the comment in a tile's tooltip",
        IsChecked = AppPaths.ShowTileComment,
        ToolTip = "A tile's tooltip shows its name. With this on, the shortcut's comment follows after a blank line."
    };

    private readonly CheckBox _minimize = new()
    {
        Content = new TextBlock
        {
            Text = "Minimize the start menu instead of closing it when a program is started",
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 340
        },
        IsChecked = AppPaths.MinimizeOnLaunch,
        Margin = new Thickness(0, 10, 0, 0),
        ToolTip = "The start menu stays in the taskbar, so it can be opened again from there. Esc minimizes it too. The close button (X) and Alt+F4 still close it. When this is off, it closes and has to be started again."
    };

    private readonly CheckBox _showTaskbar = new()
    {
        Content = "Show the taskbar",
        IsChecked = AppPaths.ShowTaskbar,
        ToolTip = "The start menu leaves the Windows taskbar visible and usable. When you switch to another program, the menu closes, or minimizes if that setting is on."
    };

    private readonly CheckBox _hideTopBar = new()
    {
        Content = "Hide the top bar until the mouse is over it",
        IsChecked = AppPaths.HideTopBar,
        Margin = new Thickness(0, 10, 0, 0),
        ToolTip = "The search box and the buttons above the tiles are invisible until you point at them. They also show while you search or All apps is open. Not recommended for touch screens."
    };

    private readonly CheckBox _checkUpdates = new()
    {
        Content = "Check for a new version at startup",
        IsChecked = AppPaths.CheckForUpdatesOnStartup,
        ToolTip = "On: when the start menu starts it asks GitHub whether a newer version has been released. If there is one, a link appears at the top right. Nothing is downloaded or installed, and nothing is sent except the request itself."
    };

    private readonly Slider _width = PercentSlider(AppPaths.MinMenuWidth, AppPaths.MenuWidth);

    private readonly Slider _opacity = PercentSlider(0, AppPaths.BackgroundOpacity);

    private static Slider PercentSlider(int minimum, int value) => new()
    {
        Minimum = minimum,
        Maximum = 100,
        Value = value,
        IsSnapToTickEnabled = true,
        TickFrequency = 1,
        LargeChange = 10,
        Width = 200,
        VerticalAlignment = VerticalAlignment.Center
    };

    /// <summary>A label, a slider and the number in percent. A change is shown on the menu at once.</summary>
    private static StackPanel PercentRow(string label, Slider slider, Action<int> preview, string toolTip)
    {
        var number = new TextBox { Width = 36, MaxLength = 3, TextAlignment = TextAlignment.Right, Margin = new Thickness(8, 0, 4, 0) };
        number.Text = ((int)slider.Value).ToString();
        slider.ValueChanged += (_, _) =>
        {
            int value = (int)Math.Round(slider.Value);
            if (!number.IsKeyboardFocused) number.Text = value.ToString();
            preview(value);
        };
        number.TextChanged += (_, _) =>
        {
            if (number.IsKeyboardFocused && int.TryParse(number.Text, out int value) && value >= slider.Minimum && value <= slider.Maximum)
                slider.Value = value;
        };
        number.LostKeyboardFocus += (_, _) => number.Text = ((int)Math.Round(slider.Value)).ToString();

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0), ToolTip = toolTip };
        // A fixed width, so the sliders line up.
        row.Children.Add(new Label { Content = label, Target = number, Width = 130, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(slider);
        row.Children.Add(number);
        row.Children.Add(new TextBlock { Text = "%", VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    public SettingsWindow(Action<int> previewOpacity, Action<int> previewWidth)
    {
        Title = "Settings";
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;

        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 75, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 75 };
        ok.Click += (_, _) =>
        {
            AppPaths.ShowTileComment = _showComment.IsChecked == true;
            AppPaths.MinimizeOnLaunch = _minimize.IsChecked == true;
            AppPaths.ShowTaskbar = _showTaskbar.IsChecked == true;
            AppPaths.HideTopBar = _hideTopBar.IsChecked == true;
            AppPaths.CheckForUpdatesOnStartup = _checkUpdates.IsChecked == true;
            AppPaths.MenuWidth = (int)Math.Round(_width.Value);
            AppPaths.BackgroundOpacity = (int)Math.Round(_opacity.Value);
            DialogResult = true;
        };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 20, 0, 0)
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var panel = new StackPanel { Margin = new Thickness(16), MinWidth = 320 };
        panel.Children.Add(new TextBlock { Text = "Tiles", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(_showComment);
        panel.Children.Add(new TextBlock { Text = "Starting programs", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 18, 0, 0) });
        panel.Children.Add(_minimize);
        panel.Children.Add(new TextBlock { Text = "Screen", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 18, 0, 8) });
        panel.Children.Add(_showTaskbar);
        panel.Children.Add(_hideTopBar);
        panel.Children.Add(PercentRow("Menu _width:", _width, previewWidth,
            "How much of the screen's width the menu covers, from the left edge. Below 100%, the menu closes when you click beside it, or minimizes if that setting is on. The default is 100%."));
        panel.Children.Add(PercentRow("Background _opacity:", _opacity, previewOpacity,
            $"How much the background hides what is behind the menu. 100% hides it completely. The default is {AppPaths.DefaultBackgroundOpacity}%."));
        panel.Children.Add(new TextBlock { Text = "Updates", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 18, 0, 8) });
        panel.Children.Add(_checkUpdates);
        panel.Children.Add(buttons);
        Content = panel;
    }
}
