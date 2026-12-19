using System.Windows;
using System.Windows.Controls;

namespace SwewolfStartMenu;

/// <summary>A small "type a text" dialog (WPF has none built in).</summary>
public class PromptWindow : Window
{
    private readonly TextBox _box = new() { Margin = new Thickness(0, 8, 0, 12), MinWidth = 280 };

    public string Value => _box.Text.Trim();

    public PromptWindow(string title, string label, string initial = "")
    {
        Title = title;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;

        _box.Text = initial;

        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 75, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 75 };
        ok.Click += (_, _) => { if (Value.Length > 0) DialogResult = true; };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = label });
        panel.Children.Add(_box);
        panel.Children.Add(buttons);
        Content = panel;

        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }
}
