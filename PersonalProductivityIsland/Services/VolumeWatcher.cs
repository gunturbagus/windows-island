using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace PersonalProductivityIsland.Services;

/// <summary>Reports when the volume of the default speakers changes, whatever changed it.</summary>
internal sealed class VolumeWatcher(Dispatcher dispatcher) : CoreAudio.IAudioEndpointVolumeCallback, IDisposable
{
    private CoreAudio.IAudioEndpointVolume? _endpoint;
    private string? _deviceId;
    private (float Level, bool Muted) _last;

    /// <summary>Level from 0 to 1, and whether the sound is muted. Raised on the UI thread.</summary>
    public event Action<double, bool>? Changed;

    /// <summary>Call regularly, so it follows a change of speakers or headphones. Switching does not count as a change.</summary>
    public void FollowDevice()
    {
        var device = CoreAudio.DefaultSpeakers();
        string? id = null;
        device?.GetId(out id);
        if (id != _deviceId)
        {
            Release();
            _endpoint = device is null ? null : CoreAudio.Activate<CoreAudio.IAudioEndpointVolume>(device);
            if (_endpoint is not null)
            {
                _endpoint.GetMasterVolumeLevelScalar(out var level);
                _endpoint.GetMute(out var muted);
                _last = (level, muted);
                _endpoint.RegisterControlChangeNotify(this);
                _deviceId = id;
            }
        }
        if (device is not null)
            Marshal.ReleaseComObject(device);
    }

    /// <summary>Called by Windows on a thread of its own.</summary>
    int CoreAudio.IAudioEndpointVolumeCallback.OnNotify(IntPtr data)
    {
        var change = Marshal.PtrToStructure<CoreAudio.VolumeNotification>(data);
        dispatcher.BeginInvoke(() =>
        {
            // Some apps set the same volume again and again; only a volume key at either end is worth showing.
            var now = (change.Level, change.Muted);
            if (now == _last && change.Level is > 0 and < 1)
                return;
            _last = now;
            Changed?.Invoke(change.Level, change.Muted);
        });
        return 0;
    }

    private void Release()
    {
        _deviceId = null;
        if (_endpoint is null)
            return;
        _endpoint.UnregisterControlChangeNotify(this);
        Marshal.ReleaseComObject(_endpoint);
        _endpoint = null;
    }

    public void Dispose() => Release();
}
