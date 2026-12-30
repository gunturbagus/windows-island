using System.Runtime.InteropServices;

namespace PersonalProductivityIsland.Services;

/// <summary>Reports changes of the built-in screen's brightness, which Windows announces to the window.</summary>
internal sealed class BrightnessWatcher : IDisposable
{
    private const int PowerBroadcast = 0x0218, SettingChanged = 0x8013;
    private static readonly Guid Brightness = new("aded5e82-b909-4619-9949-f5d71dac0bcb");

    private readonly IntPtr _registration;
    private int? _last;

    /// <summary>Brightness from 0 to 1.</summary>
    public event Action<double>? Changed;

    public BrightnessWatcher(IntPtr window)
    {
        var setting = Brightness;
        _registration = RegisterPowerSettingNotification(window, ref setting, 0);
    }

    /// <summary>Call for every message the window receives.</summary>
    public void OnMessage(int message, IntPtr wParam, IntPtr lParam)
    {
        if (message != PowerBroadcast || wParam.ToInt64() != SettingChanged || lParam == IntPtr.Zero)
            return;
        var change = Marshal.PtrToStructure<PowerSetting>(lParam);
        if (change.Setting != Brightness || change.Value is < 0 or > 100)
            return;
        // Windows sends the current value right after registering; that is not a change.
        var isChange = _last is not null && _last != change.Value;
        _last = change.Value;
        if (isChange)
            Changed?.Invoke(change.Value / 100.0);
    }

    public void Dispose()
    {
        if (_registration != IntPtr.Zero)
            UnregisterPowerSettingNotification(_registration);
    }

    /// <summary>POWERBROADCAST_SETTING, with the 4-byte value this setting carries.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PowerSetting
    {
        public Guid Setting;
        public uint Length;
        public int Value;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr RegisterPowerSettingNotification(IntPtr recipient, ref Guid setting, int flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterPowerSettingNotification(IntPtr registration);
}
