using System.Runtime.InteropServices;

namespace PersonalProductivityIsland.Services;

internal static class NativeMethods
{
    public const int WmHotkey = 0x0312;
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExTransparent = 0x00000020;
    private const int LeftButton = 1;
    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct NativePoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public NativeRect Monitor, Work; public uint Flags; }

    [StructLayout(LayoutKind.Sequential)]
    public struct PowerStatus
    {
        public byte AcLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public int BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetCursorPos(out NativePoint point);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetSystemPowerStatus(out PowerStatus status);

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput { public int Size; public uint Time; }

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hwnd, [Out] char[] name, int max);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    /// <summary>Keeps the island out of Alt+Tab and stops clicks on it from stealing focus.</summary>
    public static void MakeOverlay(IntPtr hwnd) =>
        _ = SetWindowLong(hwnd, GwlExStyle, GetWindowLong(hwnd, GwlExStyle) | WsExToolWindow | WsExNoActivate);

    /// <summary>While on, clicks and the pointer go to the window below.</summary>
    public static void SetClickThrough(IntPtr hwnd, bool on)
    {
        var style = GetWindowLong(hwnd, GwlExStyle);
        var wanted = on ? style | WsExTransparent : style & ~WsExTransparent;
        if (wanted != style)
            _ = SetWindowLong(hwnd, GwlExStyle, wanted);
    }

    /// <summary>True when the button is down, or was pressed since the previous call.</summary>
    public static bool WasLeftButtonPressed() => GetAsyncKeyState(LeftButton) != 0;

    /// <summary>Time since the last mouse or keyboard input.</summary>
    public static TimeSpan IdleTime()
    {
        var info = new LastInput { Size = Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref info) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time)) : TimeSpan.Zero;
    }

    /// <summary>True when a game, video or presentation fills the monitor that <paramref name="self"/> is on.</summary>
    public static bool IsFullScreenAppInFront(IntPtr self)
    {
        var front = GetForegroundWindow();
        // A maximized window also covers the monitor when the taskbar hides itself.
        if (front == IntPtr.Zero || front == self || front == GetShellWindow() || IsZoomed(front))
            return false;

        var monitor = MonitorFromWindow(front, MonitorDefaultToNearest);
        if (monitor != MonitorFromWindow(self, MonitorDefaultToNearest))
            return false;

        var name = new char[64];
        var length = GetClassNameW(front, name, name.Length);
        // The desktop and Task View cover the screen too, but are not apps.
        if (new string(name, 0, length) is "WorkerW" or "Progman" or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow")
            return false;

        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetWindowRect(front, out var w) && GetMonitorInfo(monitor, ref info)
            && w.Left <= info.Monitor.Left && w.Top <= info.Monitor.Top
            && w.Right >= info.Monitor.Right && w.Bottom >= info.Monitor.Bottom;
    }
}
