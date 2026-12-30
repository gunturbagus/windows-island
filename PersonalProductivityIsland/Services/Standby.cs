namespace PersonalProductivityIsland.Services;

/// <summary>Settings and small decisions for the time when the island has nothing to show.</summary>
internal static class Standby
{
    public const string LineSetting = "standby_line", SceneSetting = "standby_scenes";
    private static readonly TimeSpan ShortestWait = TimeSpan.FromMinutes(3), LongestWait = TimeSpan.FromMinutes(6);

    public static bool UsesLine => LocalDatabase.LoadSetting(LineSetting) != "off";
    public static bool PlaysScenes => LocalDatabase.LoadSetting(SceneSetting) != "off";
    public static void Save(string setting, bool on) => LocalDatabase.SaveSetting(setting, on ? "on" : "off");

    public static TimeSpan NextWait() => ShortestWait + (LongestWait - ShortestWait) * Random.Shared.NextDouble();
}

/// <summary>Random order in which every item comes up once per round, and never twice in a row.</summary>
internal sealed class ShuffledRound(int count)
{
    private readonly Queue<int> _left = new();
    private int _last = -1;

    public int Next()
    {
        if (_left.Count == 0)
        {
            var round = Enumerable.Range(0, count).ToArray();
            Random.Shared.Shuffle(round);
            if (count > 1 && round[0] == _last)
                (round[0], round[^1]) = (round[^1], round[0]);
            foreach (var item in round)
                _left.Enqueue(item);
        }
        return _last = _left.Dequeue();
    }
}

/// <summary>
/// Tells a pointer that waits on the line from one that only passes on its way to a browser tab.
/// Clicking there is meant for the window below, so it keeps the island closed until the pointer has left.
/// </summary>
internal sealed class EdgeDwell
{
    private static readonly TimeSpan Needed = TimeSpan.FromMilliseconds(350);
    private DateTime? _since;
    private bool _wasDown, _ignored;

    /// <param name="pressed">The button is down, or went down since the previous call.</param>
    public bool Opens(bool inside, bool pressed, DateTime now)
    {
        if (!inside)
        {
            (_since, _ignored, _wasDown) = (null, false, pressed);
            return false;
        }
        // Already held on arrival: something is being dragged here, perhaps files for the shelf.
        if (pressed && !_wasDown)
            _ignored = true;
        _wasDown = pressed;
        _since ??= now;
        if (_ignored || now - _since < Needed)
            return false;
        _since = null;
        return true;
    }
}
