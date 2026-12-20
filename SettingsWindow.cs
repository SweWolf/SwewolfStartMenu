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

    public SettingsWindow()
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
        panel.Children.Add(buttons);
        Content = panel;
    }
}
