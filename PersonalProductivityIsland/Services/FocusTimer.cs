using System.Globalization;

namespace PersonalProductivityIsland.Services;

/// <summary>A countdown that survives a restart of the app.</summary>
public sealed class FocusTimer
{
    private const string SettingKey = "focus_timer";
    private DateTime _endsAt;
    private TimeSpan _pausedRemaining;

    public TimeSpan Total { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsPaused { get; private set; }

    public TimeSpan Remaining
    {
        get
        {
            if (!IsActive) return TimeSpan.Zero;
            var left = IsPaused ? _pausedRemaining : _endsAt - DateTime.UtcNow;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    public double Fraction => Total > TimeSpan.Zero ? Remaining / Total : 0;

    /// <summary>Rounded up, so a 5 minute timer starts at 5:00 and ends exactly at 0:00.</summary>
    public string Display
    {
        get
        {
            var left = TimeSpan.FromSeconds(Math.Ceiling(Remaining.TotalSeconds));
            return left.TotalHours >= 1 ? left.ToString(@"h\:mm\:ss") : left.ToString(@"m\:ss");
        }
    }

    public void Start(TimeSpan duration)
    {
        Total = duration;
        _endsAt = DateTime.UtcNow + duration;
        IsActive = true;
        IsPaused = false;
        Save();
    }

    public void TogglePause()
    {
        if (!IsActive) return;
        if (IsPaused)
            _endsAt = DateTime.UtcNow + _pausedRemaining;
        else
            _pausedRemaining = Remaining;
        IsPaused = !IsPaused;
        Save();
    }

    public void Stop()
    {
        IsActive = false;
        IsPaused = false;
        Save();
    }

    /// <summary>Returns true once, when the countdown reaches zero.</summary>
    public bool CheckFinished()
    {
        if (!IsActive || IsPaused || Remaining > TimeSpan.Zero)
            return false;
        Stop();
        return true;
    }

    public void Restore()
    {
        var parts = LocalDatabase.LoadSetting(SettingKey)?.Split('|');
        if (parts is not { Length: 4 }
            || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var total)
            || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var end)
            || !long.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var paused))
            return;

        Total = TimeSpan.FromTicks(total);
        _endsAt = new DateTime(end, DateTimeKind.Utc);
        _pausedRemaining = TimeSpan.FromTicks(paused);
        IsPaused = parts[0] == "paused";
        IsActive = IsPaused || parts[0] == "running";
    }

    private void Save()
    {
        var state = !IsActive ? "off" : IsPaused ? "paused" : "running";
        LocalDatabase.SaveSetting(SettingKey, string.Create(CultureInfo.InvariantCulture,
            $"{state}|{Total.Ticks}|{_endsAt.Ticks}|{_pausedRemaining.Ticks}"));
    }
}
