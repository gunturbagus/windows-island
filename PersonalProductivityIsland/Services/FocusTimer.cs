using System.Globalization;

namespace PersonalProductivityIsland.Services;

/// <summary>A countdown that survives a restart of the app.</summary>
public sealed class FocusTimer
{
    private const string SettingKey = "focus_timer";
    private DateTime _endsAt;
    private TimeSpan _pausedRemaining;

    /// <summary>Includes time that was added later.</summary>
    public TimeSpan Total { get; private set; }

    /// <summary>The duration it was started with.</summary>
    public TimeSpan Planned { get; private set; }

    /// <summary>May be empty.</summary>
    public string Name { get; private set; } = "";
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
    public string Display => DurationText.Clock(TimeSpan.FromSeconds(Math.Ceiling(Remaining.TotalSeconds)));

    public void Start(TimeSpan duration, string name = "")
    {
        Total = Planned = duration;
        Name = name;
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

    public void Add(TimeSpan time)
    {
        if (!IsActive) return;
        var room = DurationText.Longest - Remaining;
        time = time < room ? time : room;
        Total += time;
        _endsAt += time;
        _pausedRemaining += time;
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
        var parts = LocalDatabase.LoadSetting(SettingKey)?.Split('|', 6);
        if (parts is not { Length: 4 or 6 }
            || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var total)
            || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var end)
            || !long.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var paused))
            return;

        Total = TimeSpan.FromTicks(total);
        _endsAt = new DateTime(end, DateTimeKind.Utc);
        _pausedRemaining = TimeSpan.FromTicks(paused);
        Planned = parts.Length == 6 && long.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out var planned) ? TimeSpan.FromTicks(planned) : Total;
        Name = parts.ElementAtOrDefault(5) ?? "";
        IsPaused = parts[0] == "paused";
        IsActive = IsPaused || parts[0] == "running";
    }

    private void Save()
    {
        var state = !IsActive ? "off" : IsPaused ? "paused" : "running";
        LocalDatabase.SaveSetting(SettingKey, string.Create(CultureInfo.InvariantCulture,
            $"{state}|{Total.Ticks}|{_endsAt.Ticks}|{_pausedRemaining.Ticks}|{Planned.Ticks}|{Name}"));
    }
}
