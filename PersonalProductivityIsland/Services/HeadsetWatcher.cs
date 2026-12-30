using System.Runtime.InteropServices;
using System.Windows.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace PersonalProductivityIsland.Services;

/// <summary>Reports when a Bluetooth headset or speaker connects, and when its battery runs low.</summary>
internal sealed class HeadsetWatcher : IDisposable
{
    private const string ContainerKey = "System.Devices.Aep.ContainerId";
    private const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2"; // What Windows shows in its Bluetooth settings
    private const int BatteryAttempts = 6; // A headset reports its battery a few seconds after connecting.

    private sealed record Headset(string Name, Guid Container, LowBattery Low);

    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _batteryTimer = new() { Interval = TimeSpan.FromMinutes(1) };
    private readonly Dictionary<string, Headset> _connected = []; // Only used on the UI thread
    private DeviceWatcher? _watcher;
    private volatile bool _ready;

    /// <summary>Name and battery percentage. Raised again when the battery becomes known a moment later.</summary>
    public event Action<string, int?>? Connected;
    public event Action<string, int>? BatteryLow;

    public HeadsetWatcher(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _batteryTimer.Tick += async (_, _) => await CheckBatteriesAsync();
    }

    public void Start()
    {
        try
        {
            _watcher = DeviceInformation.CreateWatcher(
                BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
                [ContainerKey], DeviceInformationKind.AssociationEndpoint);
            _watcher.Added += (_, device) =>
            {
                var isNew = _ready; // Headsets that were connected before the island started are not news.
                _dispatcher.BeginInvoke(async () => await OnAddedAsync(device, isNew));
            };
            _watcher.Removed += (_, device) => _dispatcher.BeginInvoke(() => OnRemoved(device.Id));
            _watcher.Updated += (_, _) => { }; // Without a handler the watcher does not report removals.
            _watcher.EnumerationCompleted += (_, _) => _ready = true;
            _watcher.Start();
        }
        catch (COMException)
        {
            _watcher = null; // This computer has no Bluetooth.
        }
    }

    private async Task OnAddedAsync(DeviceInformation device, bool isNew)
    {
        try
        {
            using (var bluetooth = await BluetoothDevice.FromIdAsync(device.Id))
                if (bluetooth?.ClassOfDevice.MajorClass != BluetoothMajorClass.AudioVideo)
                    return; // Phones, mice and the like connect all the time.
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException)
        {
            return;
        }

        var container = device.Properties.TryGetValue(ContainerKey, out var value) && value is Guid id ? id : Guid.Empty;
        var headset = new Headset(device.Name, container, new LowBattery());
        _connected[device.Id] = headset;
        _batteryTimer.Start();
        if (!isNew)
            return;

        int? shown = null;
        for (var attempt = 0; attempt < BatteryAttempts && IsConnected(device.Id, headset); attempt++)
        {
            var battery = await ReadBatteryAsync(container);
            if (attempt == 0 || (battery is not null && battery != shown))
                Connected?.Invoke(headset.Name, shown = battery);
            await Task.Delay(TimeSpan.FromSeconds(1));
        }
    }

    private bool IsConnected(string id, Headset headset) => _connected.TryGetValue(id, out var current) && ReferenceEquals(current, headset);

    private void OnRemoved(string id)
    {
        _connected.Remove(id);
        if (_connected.Count == 0)
            _batteryTimer.Stop();
    }

    private async Task CheckBatteriesAsync()
    {
        foreach (var headset in _connected.Values.ToList())
            if (await ReadBatteryAsync(headset.Container) is { } battery && headset.Low.ShouldWarn(battery))
                BatteryLow?.Invoke(headset.Name, battery);
    }

    /// <summary>Null when the headset does not report its battery to Windows.</summary>
    internal static async Task<int?> ReadBatteryAsync(Guid container)
    {
        if (container == Guid.Empty)
            return null;
        try
        {
            var parts = await DeviceInformation.FindAllAsync($"System.Devices.ContainerId:=\"{container:B}\"", [BatteryKey], DeviceInformationKind.Device);
            return parts.Select(p => p.Properties.TryGetValue(BatteryKey, out var level) && level is byte percent and <= 100 ? percent : (int?)null)
                .FirstOrDefault(level => level is not null);
        }
        catch (COMException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        _batteryTimer.Stop();
        if (_watcher?.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
            _watcher.Stop();
    }
}
