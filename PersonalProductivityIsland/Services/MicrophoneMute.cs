using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace PersonalProductivityIsland.Services;

internal readonly record struct Microphone(string Id, bool Muted);

/// <summary>Decides which microphones to mute or release. Does not touch any device itself.</summary>
internal sealed class MutePlan
{
    private readonly HashSet<string> _known = [];
    /// <summary>Muted by the island, so the island also has to release them, even when they come back later.</summary>
    private readonly HashSet<string> _ours = [];

    /// <summary>The island was asked to keep every microphone muted.</summary>
    public bool IsHeld { get; private set; }

    public static bool AllMuted(IReadOnlyCollection<Microphone> microphones) => microphones.Count > 0 && microphones.All(m => m.Muted);

    /// <summary>The changes for a request of the user. Asking for sound releases every microphone, whoever muted it.</summary>
    public List<Microphone> Set(bool muted, IReadOnlyCollection<Microphone> microphones)
    {
        IsHeld = muted && microphones.Count > 0;
        _known.Clear();
        if (IsHeld)
            return Mute(microphones);
        _ours.ExceptWith(microphones.Select(m => m.Id));
        return microphones.Where(m => m.Muted).Select(m => m with { Muted = false }).ToList();
    }

    /// <summary>The changes that keep up with microphones that were connected, or released somewhere else.</summary>
    public List<Microphone> Follow(IReadOnlyCollection<Microphone> microphones)
    {
        if (IsHeld && microphones.Any(m => !m.Muted && _known.Contains(m.Id)))
            IsHeld = false; // Turned on in Windows or with a key on the laptop; that is the user's choice too.
        return IsHeld ? Mute(microphones) : Release(microphones);
    }

    /// <summary>Puts back what the island muted.</summary>
    public List<Microphone> Release(IReadOnlyCollection<Microphone> microphones)
    {
        IsHeld = false;
        var release = microphones.Where(m => m.Muted && _ours.Contains(m.Id)).Select(m => m with { Muted = false }).ToList();
        _ours.ExceptWith(microphones.Select(m => m.Id));
        return release;
    }

    private List<Microphone> Mute(IReadOnlyCollection<Microphone> microphones)
    {
        var mute = microphones.Where(m => !m.Muted).Select(m => m with { Muted = true }).ToList();
        _known.UnionWith(microphones.Select(m => m.Id));
        _ours.UnionWith(mute.Select(m => m.Id));
        return mute;
    }
}

/// <summary>Mutes every microphone in Windows, so no app receives sound. Never opens a microphone itself.</summary>
internal sealed class MicrophoneMute(Dispatcher dispatcher) : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    private readonly object _busy = new();
    private readonly MutePlan _plan = new();
    private (bool Muted, bool Held)? _last;
    private Timer? _timer;
    private bool _disposed;

    /// <summary>Every microphone is muted, by the island or by something else.</summary>
    public bool IsMuted { get; private set; }

    /// <summary>Muted from the island.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>Raised on the window's thread, first with the state at the start and then after each change.</summary>
    public event Action? Changed;

    public void Start() => _timer = new Timer(_ => Check(), null, TimeSpan.Zero, Interval);

    /// <summary>False when Windows did not do it, for example without a microphone.</summary>
    public Task<bool> SetAsync(bool muted) => Task.Run(() =>
    {
        lock (_busy)
            return !_disposed && Apply(m => _plan.Set(muted, m)) is { Count: > 0 } now
                && (muted ? MutePlan.AllMuted(now) : now.All(m => !m.Muted));
    });

    private void Check()
    {
        if (!Monitor.TryEnter(_busy))
            return;
        try
        {
            if (!_disposed)
                Apply(_plan.Follow);
        }
        finally
        {
            Monitor.Exit(_busy);
        }
    }

    /// <summary>Carries out the plan and reports what Windows says afterwards, not what was asked.</summary>
    private List<Microphone> Apply(Func<IReadOnlyCollection<Microphone>, List<Microphone>> plan)
    {
        var microphones = Visit();
        var changes = plan(microphones);
        if (changes.Count > 0)
            microphones = Visit(changes.ToDictionary(c => c.Id, c => c.Muted));

        var state = (MutePlan.AllMuted(microphones), _plan.IsHeld);
        if (state != _last)
        {
            _last = state;
            dispatcher.BeginInvoke(() =>
            {
                (IsMuted, IsHeld) = state;
                Changed?.Invoke();
            });
        }
        return microphones;
    }

    /// <summary>Lists the connected microphones, after applying <paramref name="changes"/> to them.</summary>
    private static List<Microphone> Visit(Dictionary<string, bool>? changes = null)
    {
        var found = new List<Microphone>();
        var opened = new List<object>();
        T? Keep<T>(T? instance) where T : class
        {
            if (instance is not null) opened.Add(instance);
            return instance;
        }
        try
        {
            if (Keep(CoreAudio.CreateEnumerator())?.EnumAudioEndpoints(CoreAudio.Capture, CoreAudio.ActiveDevices, out var devices) is not >= 0
                || Keep(devices) is null || devices!.GetCount(out var count) < 0)
                return found;
            for (var i = 0; i < count; i++)
            {
                if (devices.Item(i, out var device) < 0 || Keep(device) is null || device!.GetId(out var id) < 0
                    || Keep(CoreAudio.Activate<CoreAudio.IAudioEndpointVolume>(device)) is not { } volume)
                    continue;
                if (changes is not null && changes.TryGetValue(id, out var mute))
                {
                    var context = Guid.Empty;
                    volume.SetMute(mute, ref context);
                }
                if (volume.GetMute(out var muted) >= 0)
                    found.Add(new(id, muted));
            }
        }
        catch (COMException)
        {
            // A microphone was unplugged meanwhile; the next check sees what is left.
        }
        finally
        {
            foreach (var instance in opened)
                Marshal.ReleaseComObject(instance);
        }
        return found;
    }

#if DEBUG
    /// <summary>For the snapshot renderer: shows a state without touching a microphone.</summary>
    internal void Preview(bool muted, bool held)
    {
        (IsMuted, IsHeld) = (muted, held);
        Changed?.Invoke();
    }
#endif

    /// <summary>Releases what the island muted, so no microphone stays silent without a sign of it.</summary>
    public void Dispose()
    {
        _timer?.Dispose();
        lock (_busy)
        {
            if (_disposed)
                return;
            _disposed = true;
            var release = _plan.Release(Visit());
            if (release.Count > 0)
                Visit(release.ToDictionary(r => r.Id, r => r.Muted));
        }
    }
}
