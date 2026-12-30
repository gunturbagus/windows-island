using System.Globalization;
using System.Text.RegularExpressions;

namespace PersonalProductivityIsland.Services;

/// <summary>Reads and writes how long something takes, such as "25", "1:30" or "1 jam 20 menit".</summary>
internal static partial class DurationText
{
    public static readonly TimeSpan Longest = new(23, 59, 59);

    /// <summary>A plain number is minutes. Null when the text is not a duration between a second and a day.</summary>
    public static TimeSpan? Parse(string text)
    {
        text = text.Trim().ToLowerInvariant();
        double seconds;
        if (ClockPattern().Match(text) is { Success: true } clock)
        {
            // Like the display: minutes and seconds, or hours in front of both.
            var parts = clock.Groups["n"].Captures.Select(c => int.Parse(c.Value, CultureInfo.InvariantCulture)).ToArray();
            if (parts.Skip(1).Any(p => p > 59))
                return null;
            seconds = parts.Aggregate(0, (sum, part) => sum * 60 + part);
        }
        else if (WordPattern().Match(text) is { Success: true } words && text.Length > 0)
        {
            seconds = Number(words.Groups["h"]) * 3600 + Number(words.Groups["m"]) * 60 + Number(words.Groups["s"]);
        }
        else
        {
            return null;
        }
        return seconds >= 1 && seconds <= Longest.TotalSeconds ? TimeSpan.FromSeconds(Math.Round(seconds)) : null;
    }

    /// <summary>As on a clock: "25:00" or "1:30:00".</summary>
    public static string Clock(TimeSpan time) => time.ToString(time.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture);

    /// <summary>In words: "25 mnt", "1 jam 30 mnt" or "45 dtk".</summary>
    public static string Label(TimeSpan time) => string.Join(' ', new[]
    {
        time.Hours > 0 ? $"{time.Hours} jam" : "", time.Minutes > 0 ? $"{time.Minutes} mnt" : "", time.Seconds > 0 ? $"{time.Seconds} dtk" : ""
    }.Where(part => part.Length > 0));

    private static double Number(Group group) => !group.Success ? 0
        : group.Value == "setengah" ? 0.5
        : double.Parse(group.Value.Replace(',', '.'), CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^(?<n>\d{1,3})(?:[:.](?<n>\d{2})){1,2}$")]
    private static partial Regex ClockPattern();

    [GeneratedRegex(@"^(?:(?<h>\d{1,2}(?:[.,]\d)?|setengah)\s*(?:jam|j|h)\b)?\s*(?:(?<m>\d{1,4}(?:[.,]\d)?)\s*(?:menit|mnt|min|m)?\b)?\s*(?:(?<s>\d{1,5})\s*(?:detik|dtk|d|s)\b)?$")]
    private static partial Regex WordPattern();
}
