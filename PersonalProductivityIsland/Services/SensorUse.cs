namespace PersonalProductivityIsland.Services;

/// <summary>An app that is using the microphone, the camera or both.</summary>
/// <param name="Id">The package or path of the app.</param>
/// <param name="Since">When the island first saw the longest running use.</param>
internal sealed record SensorUse(string Id, string Name, bool Microphone, bool Camera, DateTime Since)
{
    private const int LongestName = 16;

    public string Devices => (Microphone, Camera) switch
    {
        (true, true) => "kamera dan mikrofon",
        (false, true) => "kamera",
        _ => "mikrofon"
    };

    /// <summary>One line for all apps, such as "Zoom +1 · 12:40". An app with the camera goes first.</summary>
    public static string Summarize(IReadOnlyList<SensorUse> uses, DateTime now)
    {
        if (uses.Count == 0)
            return "";
        var first = uses.OrderByDescending(u => u.Camera).ThenByDescending(u => u.Since).First();
        var name = first.Name.Length <= LongestName ? first.Name : first.Name[..(LongestName - 1)].TrimEnd() + "\u2026";
        var others = uses.Count > 1 ? $" +{uses.Count - 1}" : "";
        var time = now > first.Since ? now - first.Since : TimeSpan.Zero;
        return $"{name}{others} \u00B7 " + (time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time:mm\\:ss}" : $"{(int)time.TotalMinutes}:{time:ss}");
    }
}

/// <summary>Decides which uses are news. Apps often close and reopen a device while they start, which counts as one use.</summary>
internal sealed class SensorNews
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(30);

    /// <summary>Per app and device: when its use ended, or null while it is in use.</summary>
    private readonly Dictionary<(string App, bool Camera), DateTime?> _ended = [];
    private bool _started;

    public List<SensorUse> Next(IReadOnlyList<SensorUse> uses, DateTime now)
    {
        var active = uses.SelectMany(Keys).ToHashSet();
        var news = uses.Where(use => Keys(use).Any(key => !_ended.TryGetValue(key, out var ended) || now - ended > Pause)).ToList();
        foreach (var key in _ended.Where(e => e.Value is null && !active.Contains(e.Key)).Select(e => e.Key).ToList())
            _ended[key] = now;
        foreach (var key in active)
            _ended[key] = null;

        // What was already running when the island started only gets the dot.
        var isFirst = !_started;
        _started = true;
        return isFirst ? [] : news;
    }

    private static IEnumerable<(string, bool)> Keys(SensorUse use)
    {
        if (use.Microphone) yield return (use.Id, false);
        if (use.Camera) yield return (use.Id, true);
    }
}
