using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace PersonalProductivityIsland.Services;

/// <summary>Reports when a headset is plugged into the audio jack or a USB port.</summary>
internal sealed class WiredHeadsetWatcher(Dispatcher dispatcher) : CoreAudio.IMMNotificationClient, IDisposable
{
    private const int Active = 1, Headphones = 3, Headset = 5;
    private static readonly TimeSpan Settling = TimeSpan.FromSeconds(3); // A plug makes and breaks contact while going in.
    private static readonly CoreAudio.PropertyKey FormFactor = new("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E", 0);
    private static readonly CoreAudio.PropertyKey Bus = new("A45C254E-DF1C-4EFD-8020-67D146A850E0", 24);
    private static readonly CoreAudio.PropertyKey Hardware = new("B3F8FA53-0004-438E-9003-51A46E139BFC", 6);

    private readonly Dictionary<string, DateTime> _announced = [];
    private CoreAudio.IMMDeviceEnumerator? _devices;

    /// <summary>The name of a USB headset, or null for the audio jack, which does not know what is plugged in.</summary>
    public event Action<string?>? Connected;

    public void Start()
    {
        _devices = CoreAudio.CreateEnumerator();
        _devices?.RegisterEndpointNotificationCallback(this);
    }

    // Windows calls these on a thread of its own, where the audio API may not be used.
    int CoreAudio.IMMNotificationClient.OnDeviceStateChanged(string id, int state)
    {
        if (state == Active)
            dispatcher.BeginInvoke(() => OnActive(id));
        return 0;
    }

    int CoreAudio.IMMNotificationClient.OnDeviceAdded(string id) => 0;
    int CoreAudio.IMMNotificationClient.OnDeviceRemoved(string id) => 0;
    int CoreAudio.IMMNotificationClient.OnDefaultDeviceChanged(int flow, int role, string? id) => 0;
    int CoreAudio.IMMNotificationClient.OnPropertyValueChanged(string id, CoreAudio.PropertyKey key) => 0;

    private void OnActive(string id)
    {
        if (_devices is null || (_announced.TryGetValue(id, out var last) && DateTime.UtcNow - last < Settling)
            || _devices.GetDevice(id, out var device) < 0 || device is null)
            return;
        CoreAudio.IPropertyStore? store = null;
        try
        {
            if (device.OpenPropertyStore(0, out store) < 0 || store is null)
                return;
            var form = Read(store, FormFactor, v => v.AsNumber());
            var bus = Read(store, Bus, v => v.AsText()) ?? "";
            if (form is not (Headphones or Headset) || bus.StartsWith("BTH", StringComparison.OrdinalIgnoreCase))
                return; // Bluetooth headsets are announced by HeadsetWatcher, with their battery.
            _announced[id] = DateTime.UtcNow;
            Connected?.Invoke(bus.Equals("USB", StringComparison.OrdinalIgnoreCase) ? Read(store, Hardware, v => v.AsText()) : null);
        }
        finally
        {
            if (store is not null) Marshal.ReleaseComObject(store);
            Marshal.ReleaseComObject(device);
        }
    }

    private static T? Read<T>(CoreAudio.IPropertyStore store, CoreAudio.PropertyKey key, Func<CoreAudio.PropertyValue, T?> convert)
    {
        if (store.GetValue(ref key, out var value) < 0)
            return default;
        var result = convert(value);
        _ = CoreAudio.PropVariantClear(ref value);
        return result;
    }

    public void Dispose()
    {
        if (_devices is null)
            return;
        _devices.UnregisterEndpointNotificationCallback(this);
        Marshal.ReleaseComObject(_devices);
        _devices = null;
    }
}
