using System.Runtime.InteropServices;
using System.Windows;

namespace SwewolfStartMenu.Services;

/// <summary>What the menu needs to know about the Windows taskbar (on the primary screen).</summary>
public static class Taskbar
{
    /// <summary>
    /// The part of the screen the menu should fill: all of it, or all but the taskbar. A taskbar that hides itself
    /// takes no room, so a thin strip is left free at its edge; otherwise it could not be brought up.
    /// </summary>
    public static Rect MenuArea(bool keepTaskbar)
    {
        var screen = new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
        if (!keepTaskbar) return screen;

        var area = SystemParameters.WorkArea;
        var data = new AppBarData { Size = Marshal.SizeOf<AppBarData>() };
        if (((long)SHAppBarMessage(GetState, ref data) & AutoHide) == 0) return area;
        if (SHAppBarMessage(GetTaskbarPos, ref data) == IntPtr.Zero) return area;

        const double strip = 2;
        switch (data.Edge)
        {
            case 0: area.X += strip; area.Width -= strip; break;  // left
            case 1: area.Y += strip; area.Height -= strip; break; // top
            case 2: area.Width -= strip; break;                   // right
            default: area.Height -= strip; break;                 // bottom
        }
        return area;
    }

    /// <summary>True when the window the user is working in now belongs to another program.</summary>
    public static bool AnotherProgramIsInFront()
    {
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero) return false; // in between two windows, or the screen is locked
        GetWindowThreadProcessId(window, out uint processId);
        return processId != (uint)Environment.ProcessId;
    }

    /// <summary>True while a mouse button is held down, in any program.</summary>
    public static bool MouseButtonIsDown() => GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0; // left, right

    public static bool MouseIsOver(Window window)
    {
        if (!GetCursorPos(out var cursor)) return false;
        var point = window.PointFromScreen(new Point(cursor.X, cursor.Y));
        return point.X >= 0 && point.Y >= 0 && point.X < window.ActualWidth && point.Y < window.ActualHeight;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    private struct CursorPoint { public int X, Y; }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out CursorPoint point);

    private const uint GetState = 4, GetTaskbarPos = 5;
    private const long AutoHide = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public int Size;
        public IntPtr Window;
        public uint CallbackMessage;
        public uint Edge;
        public int Left, Top, Right, Bottom;
        public IntPtr LParam;
    }

    [DllImport("shell32.dll")]
    private static extern IntPtr SHAppBarMessage(uint message, ref AppBarData data);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
}
