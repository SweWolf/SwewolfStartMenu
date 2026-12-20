using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace SwewolfStartMenu;

public partial class App : Application
{
    // One copy at a time. Starting the program again brings the running copy back instead.
    private const string MutexName = @"Local\SweWolfSoftware.SwewolfStartMenu";
    private const string ShowEventName = @"Local\SweWolfSoftware.SwewolfStartMenu.Show";

    private Mutex? _mutex; // kept alive for as long as the program runs
    private EventWaitHandle? _showEvent;

    protected override void OnStartup(StartupEventArgs e)
    {
        if (!BecomeTheOnlyInstance())
        {
            Shutdown();
            return; // no window: StartupUri is handled by base.OnStartup
        }

        base.OnStartup(e);
    }

    private bool BecomeTheOnlyInstance()
    {
        bool first;
        try
        {
            _mutex = new Mutex(true, MutexName, out first);
        }
        catch (UnauthorizedAccessException)
        {
            // The running copy belongs to a program with more rights (started as administrator): it can't be reached.
            return false;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        if (!first)
        {
            AllowSetForegroundWindow(-1); // let the running copy take the screen, since this start was the user's last action
            _showEvent.Set();
            return false;
        }

        var listener = new Thread(() =>
        {
            while (_showEvent.WaitOne())
                Dispatcher.BeginInvoke(BringBack);
        }) { IsBackground = true, Name = "Show request listener" };
        listener.Start();
        return true;
    }

    /// <summary>Another start was attempted: show the menu (open it again if it is minimized).</summary>
    private void BringBack()
    {
        if (MainWindow is not Window window) return;
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal; // the window resets itself
        window.Topmost = true;
        window.Activate();
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
