using System.Text.Json;

namespace PersonalProductivityIsland.Services;

/// <param name="Name">Empty for a timer that is only known by its duration.</param>
internal sealed record SavedTimer(string Name, int Seconds)
{
    public TimeSpan Duration => TimeSpan.FromSeconds(Seconds);
}

/// <summary>The timers the user keeps, shortest first. Starts with a few common ones, which can be removed too.</summary>
internal static class SavedTimers
{
    private const string SettingKey = "saved_timers";
    private static readonly int[] FirstMinutes = [5, 15, 25, 45, 60];

    public static List<SavedTimer> Load()
    {
        try
        {
            if (LocalDatabase.LoadSetting(SettingKey) is { } saved && JsonSerializer.Deserialize<List<SavedTimer>>(saved) is { } timers)
                return timers;
        }
        catch (JsonException)
        {
            // Unreadable, so start over.
        }
        return FirstMinutes.Select(minutes => new SavedTimer("", minutes * 60)).ToList();
    }

    /// <summary>Saving the same timer twice keeps one.</summary>
    public static void Add(SavedTimer timer) => Save(Load().Where(t => t != timer).Append(timer));

    public static void Remove(SavedTimer timer) => Save(Load().Where(t => t != timer));

    private static void Save(IEnumerable<SavedTimer> timers) =>
        LocalDatabase.SaveSetting(SettingKey, JsonSerializer.Serialize(timers.OrderBy(t => t.Seconds).ThenBy(t => t.Name)));
}
