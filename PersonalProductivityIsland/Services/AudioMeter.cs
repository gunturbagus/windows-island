using System.Runtime.InteropServices;

namespace PersonalProductivityIsland.Services;

/// <summary>Reads the current output level of the default speakers. It never records audio.</summary>
internal static class AudioMeter
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(5);
    private static CoreAudio.IAudioMeterInformation? _meter;
    private static DateTime _acquiredAt;

    public static double GetPeak()
    {
        // Reacquired regularly so it follows a change of speakers or headphones.
        if (DateTime.UtcNow - _acquiredAt > RefreshInterval)
            Acquire();
        return _meter is not null && _meter.GetPeakValue(out var peak) >= 0 ? peak : 0;
    }

    private static void Acquire()
    {
        _acquiredAt = DateTime.UtcNow;
        if (_meter is not null)
            Marshal.ReleaseComObject(_meter);
        _meter = null;

        // Without an audio device the equalizer simply stays flat.
        if (CoreAudio.DefaultSpeakers() is not { } device)
            return;
        _meter = CoreAudio.Activate<CoreAudio.IAudioMeterInformation>(device);
        Marshal.ReleaseComObject(device);
    }
}
