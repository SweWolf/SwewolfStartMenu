using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SwewolfStartMenu.Services;

namespace SwewolfStartMenu;

/// <summary>The About window, laid out like the other SweWolf apps' About windows.</summary>
public class AboutWindow : Window
{
    private const string GitHubUrl = "https://github.com/SweWolf/SwewolfStartMenu";

    // The header is a fixed banner in the colors of the sibling apps' About windows.
    private static readonly Brush BannerBrush = new SolidColorBrush(Color.FromRgb(15, 52, 96));
    private static readonly Brush BannerSubTextBrush = new SolidColorBrush(Color.FromRgb(160, 195, 225));

    private readonly Version _currentVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
    private readonly TextBlock _updateStatus = new() { FontSize = 11.5, Foreground = BannerSubTextBrush, Margin = new Thickness(0, 2, 0, 0) };

    /// <summary>True when the window was closed because the web page was opened.</summary>
    public bool LinkOpened { get; private set; }

    /// <summary>True when the window was closed with the Help button.</summary>
    public bool HelpWanted { get; private set; }

    public AboutWindow()
    {
        Title = $"About {AppPaths.AppName}";
        Width = 500;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        UseLayoutRounding = true;

        // An .ico holds several sizes and WPF shows the first (16 px) by default: take the biggest one.
        var decoder = new IconBitmapDecoder(new Uri("pack://application:,,,/Assets/Windows10StartScreen.ico"),
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var icon = new Image
        {
            Source = decoder.Frames.OrderByDescending(f => f.PixelWidth).First(),
            Width = 52,
            Height = 52,
            Margin = new Thickness(0, 0, 14, 0),
            VerticalAlignment = VerticalAlignment.Top
        };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);

        var heading = new StackPanel();
        heading.Children.Add(new TextBlock { Text = AppPaths.AppName, FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        heading.Children.Add(new TextBlock
        {
            Text = $"Version {_currentVersion.Major}.{_currentVersion.Minor}.{_currentVersion.Build}",
            Foreground = BannerSubTextBrush,
            Margin = new Thickness(0, 4, 0, 0)
        });
        heading.Children.Add(_updateStatus);

        var header = new DockPanel();
        header.Children.Add(icon);
        header.Children.Add(heading);

        var link = new Hyperlink(new Run(GitHubUrl));
        link.Click += Link_Click;

        var close = new Button
        {
            Content = "Close",
            Width = 80,
            IsDefault = true,
            IsCancel = true
        };
        var help = new Button { Content = "Help", Width = 80, Margin = new Thickness(0, 0, 8, 0), ToolTip = "Open the help file (F1)" };
        help.Click += (_, _) =>
        {
            HelpWanted = true;
            Close();
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0)
        };
        buttons.Children.Add(help);
        buttons.Children.Add(close);

        var body = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };
        body.Children.Add(new TextBlock
        {
            Text = "A full-screen tile start menu for Windows, with folders and your browser bookmarks.",
            TextWrapping = TextWrapping.Wrap
        });
        body.Children.Add(new TextBlock { Text = "SweWolf Software", Opacity = 0.65, Margin = new Thickness(0, 12, 0, 0) });
        body.Children.Add(new TextBlock(link) { Margin = new Thickness(0, 4, 0, 0) });
        body.Children.Add(new TextBlock { Text = "Built with:", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 16, 0, 4) });
        body.Children.Add(new TextBlock { Text = "\u2022 .NET 10 / WPF", Opacity = 0.85 });
        body.Children.Add(new TextBlock { Text = "\u2022 SQLite, the copy in Windows (the site icons of bookmarks)", Opacity = 0.85 });
        body.Children.Add(buttons);

        var panel = new StackPanel();
        panel.Children.Add(new Border { Background = BannerBrush, Padding = new Thickness(20, 16, 20, 16), Child = header });
        panel.Children.Add(body);
        Content = panel;

        Loaded += AboutWindow_Loaded;
    }

    private async void AboutWindow_Loaded(object sender, RoutedEventArgs e)
    {
        var result = await GitHubUpdateChecker.CheckAsync("SweWolf", "SwewolfStartMenu", _currentVersion);
        if (result == null || !IsLoaded) return; // network error or window already closed

        if (result.IsUpdateAvailable)
        {
            _updateStatus.Text = $"\u2191 Version {result.LatestVersion} available";
            _updateStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 210, 80));
        }
        else
        {
            _updateStatus.Text = "\u2713 This is the latest version";
            _updateStatus.Foreground = new SolidColorBrush(Color.FromRgb(120, 210, 120));
        }
    }

    private void Link_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(GitHubUrl) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, $"The web page could not be opened:\n{ex.Message}", AppPaths.AppName,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        LinkOpened = true;
        Close();
    }
}
