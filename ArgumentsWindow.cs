using System.Windows;
using System.Windows.Controls;

namespace SwewolfStartMenu;

/// <summary>Asks for the arguments to start a program with.</summary>
public class ArgumentsWindow : Window
{
    private readonly TextBox _box = new() { Margin = new Thickness(0, 4, 0, 10), Width = 420 };
    private readonly CheckBox _admin = new() { Content = "Run as administrator", Margin = new Thickness(0, 0, 0, 12) };

    public string Arguments => _box.Text.Trim();
    public bool AsAdministrator => _admin.IsChecked == true;

    public ArgumentsWindow(string program, string initial)
    {
        Title = "Run with arguments";
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;

        _box.Text = initial;

        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 75, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 75 };
        ok.Click += (_, _) => DialogResult = true;

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = program, FontWeight = FontWeights.SemiBold, MaxWidth = 420, TextTrimming = TextTrimming.CharacterEllipsis });
        panel.Children.Add(new Label { Content = "_Arguments:", Target = _box, Padding = new Thickness(0), Margin = new Thickness(0, 10, 0, 0) });
        panel.Children.Add(_box);
        panel.Children.Add(_admin);
        panel.Children.Add(buttons);
        Content = panel;

        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }
}
