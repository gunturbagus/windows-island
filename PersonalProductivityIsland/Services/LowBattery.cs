namespace PersonalProductivityIsland.Services;

/// <summary>Decides when a falling battery deserves a warning: once at 20% and once at 10%.</summary>
public sealed class LowBattery
{
    private const int NotLow = int.MaxValue;
    private const int Margin = 5; // Keeps a level that wavers around a step from warning again.
    private int _warnedAt = NotLow;

    public bool ShouldWarn(int percent, bool charging = false)
    {
        var step = percent <= 10 ? 10 : percent <= 20 ? 20 : NotLow;
        if (charging)
        {
            _warnedAt = NotLow;
            return false;
        }
        if (_warnedAt != NotLow && percent > _warnedAt + Margin)
            _warnedAt = step;
        if (step >= _warnedAt)
            return false;
        _warnedAt = step;
        return true;
    }
}
