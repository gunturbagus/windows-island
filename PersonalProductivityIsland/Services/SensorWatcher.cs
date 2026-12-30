using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace PersonalProductivityIsland.Services;

/// <summary>Reports which apps use the microphone or the camera. Never opens either device itself.</summary>
internal sealed class SensorWatcher(Dispatcher dispatcher) : IDisposable
{
    public const string Setting = "sensor_use";
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private readonly object _checking = new();
    private Dictionary<(string App, bool Camera), DateTime> _since = [];
    private List<SensorUse>? _last;
    private CameraActivity? _camera;
    private Timer? _timer;

    /// <summary>Raised on the window's thread with every app in use, first when watching starts and then after each change.</summary>
    public event Action<IReadOnlyList<SensorUse>>? Changed;

    public static bool IsEnabled => LocalDatabase.LoadSetting(Setting) != "off";

    /// <summary>Starts or stops watching, following the setting.</summary>
    public void ApplySetting()
    {
        Dispose();
        if (IsEnabled)
        {
            _camera = new CameraActivity();
            _timer = new Timer(_ => Check(), null, Interval, Interval); // The first wait lets the camera report arrive.
        }
        else
        {
            Changed?.Invoke([]);
        }
    }

    private void Check()
    {
        if (!Monitor.TryEnter(_checking))
            return; // The previous check is still busy.
        try
        {
            if (_camera is not { } camera)
                return;
            var now = DateTime.Now;
            var since = new Dictionary<(string App, bool Camera), DateTime>();
            var names = new Dictionary<string, string>();
            foreach (var (process, isCamera) in RecordingProcesses().Select(p => (p, false)).Concat(camera.Processes.Select(p => (p, true))))
            {
                if (AppIdentity.Of(process) is not { } app)
                    continue;
                names[app.Id] = app.Name;
                since[(app.Id, isCamera)] = _since.GetValueOrDefault((app.Id, isCamera), now);
            }
            _since = since;
            var uses = names.Select(app => new SensorUse(app.Key, app.Value, since.ContainsKey((app.Key, false)), since.ContainsKey((app.Key, true)),
                since.Where(s => s.Key.App == app.Key).Min(s => s.Value))).ToList();
            if (_last is not null && uses.SequenceEqual(_last))
                return;
            _last = uses;
            dispatcher.BeginInvoke(() =>
            {
                if (_camera == camera)
                    Changed?.Invoke(uses);
            });
        }
        finally
        {
            Monitor.Exit(_checking);
        }
    }

    /// <summary>Processes with a running stream from any microphone.</summary>
    private static HashSet<int> RecordingProcesses()
    {
        var found = new HashSet<int>();
        var opened = new List<object>();
        T? Keep<T>(T? instance) where T : class
        {
            if (instance is not null) opened.Add(instance);
            return instance;
        }
        try
        {
            if (Keep(CoreAudio.CreateEnumerator())?.EnumAudioEndpoints(CoreAudio.Capture, CoreAudio.ActiveDevices, out var microphones) is not >= 0
                || Keep(microphones) is null || microphones!.GetCount(out var count) < 0)
                return found;
            for (var i = 0; i < count; i++)
            {
                if (microphones.Item(i, out var microphone) < 0 || Keep(microphone) is null
                    || Keep(CoreAudio.Activate<CoreAudio.IAudioSessionManager2>(microphone!)) is not { } manager
                    || manager.GetSessionEnumerator(out var sessions) < 0 || Keep(sessions) is null || sessions!.GetCount(out var total) < 0)
                    continue;
                for (var s = 0; s < total; s++)
                {
                    if (sessions.GetSession(s, out var session) >= 0 && Keep(session) is not null
                        && session!.GetState(out var state) >= 0 && state == CoreAudio.SessionActive
                        && session.GetProcessId(out var process) >= 0 && process != 0)
                        found.Add(process);
                }
            }
        }
        catch (COMException)
        {
            // A microphone was unplugged during the check; the next one sees what is left.
        }
        finally
        {
            foreach (var instance in opened)
                Marshal.ReleaseComObject(instance);
        }
        return found;
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
        lock (_checking)
        {
            _camera?.Dispose();
            _camera = null;
            _since = [];
            _last = null;
        }
    }
}
