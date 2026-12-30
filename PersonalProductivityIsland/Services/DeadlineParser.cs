using System.Text.RegularExpressions;
using PersonalProductivityIsland.Models;

namespace PersonalProductivityIsland.Services;

/// <summary>What was found in the text. Day or Time is null when it was not mentioned.</summary>
public sealed record ParsedDeadline(string Title, DateTime? Day, TimeSpan? Time, Repeat Repeat = default);

/// <summary>Reads Indonesian deadlines out of a task, such as "rapat besok jam 2" or "bayar listrik 5 jan".</summary>
public static partial class DeadlineParser
{
    private static readonly string[] Days = ["minggu", "senin", "selasa", "rabu", "kamis", "jumat", "sabtu"];
    public static readonly string[] ShortDays = ["Min", "Sen", "Sel", "Rab", "Kam", "Jum", "Sab"];
    private static readonly TimeSpan EndOfDay = new(23, 59, 0);
    private static readonly string[] Months = ["jan", "feb", "mar", "apr", "mei", "jun", "jul", "agu", "sep", "okt", "nov", "des"];

    [GeneratedRegex(@"\b(\d{1,3})\s*(menit|mnt|jam|hari|minggu)\s+lagi\b", RegexOptions.IgnoreCase)]
    private static partial Regex Relative();

    [GeneratedRegex(@"\b(?:(?:jam|pukul|pkl)\s*(?<h>\d{1,2})(?:[.:](?<m>\d{2}))?|(?<h>\d{1,2}):(?<m>\d{2})|(?<h>\d{2})\.(?<m>\d{2}))(?![\d.,:]*\d)(?:\s*(?<p>pagi|siang|sore|malam))?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Clock();

    [GeneratedRegex(@"\b(?<d>\d{1,2})\s+(?<m>jan|feb|mar|apr|mei|jun|jul|agu|agt|ags|sep|okt|nov|des)(?:uari|ruari|et|il|i|ustus|tember|ober|ember)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Date();

    [GeneratedRegex(@"\b(?:(?<w>hari ini|besok|lusa|minggu depan)|(?:hari\s+)?(?<n>senin|selasa|rabu|kamis|jum'?at|sabtu|(?<!\d\s*)minggu)(?!\s+ini\b)(?<next>\s+depan)?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DayName();

    private const string WeekDay = @"(?:hari\s+)?(?:senin|selasa|rabu|kamis|jum'?at|sabtu|minggu)";

    [GeneratedRegex(@"\b(?:se)?tiap\s+(?:(?<work>hari\s+kerja)|(?<part>pagi|siang|sore|malam)|(?:bulan\s+)?(?:tanggal|tgl)\s*(?<date>\d{1,2})|(?<last>akhir\s+bulan)|(?<month>bulan)|(?<days>" + WeekDay + @"(?:\s*(?:,|&|\bdan\b)\s*" + WeekDay + @")*)|(?<daily>hari))\b", RegexOptions.IgnoreCase)]
    private static partial Regex Repeating();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();

    public static ParsedDeadline Parse(string text, DateTime now)
    {
        DateTime? day = null;
        TimeSpan? time = null;
        var rest = text;

        var repeating = Repeating().Match(rest);
        if (repeating.Groups["date"].Success && int.Parse(repeating.Groups["date"].Value) is < 1 or > 31)
            repeating = Match.Empty;
        if (repeating.Success)
            rest = Remove(rest, repeating);
        var part = repeating.Groups["part"].Value; // "tiap malam jam 8" is 20:00

        if (Relative().Match(rest) is { Success: true } relative)
        {
            var amount = int.Parse(relative.Groups[1].Value);
            var unit = relative.Groups[2].Value.ToLowerInvariant();
            if (unit is "hari" or "minggu")
            {
                day = now.Date.AddDays(unit == "hari" ? amount : amount * 7);
            }
            else
            {
                var due = unit == "jam" ? now.AddHours(amount) : now.AddMinutes(amount);
                (day, time) = (due.Date, new TimeSpan(due.Hour, due.Minute, 0));
            }
            rest = Remove(rest, relative);
        }

        if (time is null && Clock().Match(rest) is { Success: true } clock && ToTime(clock, part) is { } found)
        {
            time = found;
            rest = Remove(rest, clock);
        }

        if (day is null && Date().Match(rest) is { Success: true } date && ToDate(date, now) is { } named)
        {
            day = named;
            rest = Remove(rest, date);
        }
        else if (day is null && DayName().Match(rest) is { Success: true } name)
        {
            day = ToDay(name, now.Date);
            rest = Remove(rest, name);
        }

        var repeat = Repeat.Never;
        if (repeating.Success)
        {
            time ??= PartOfDay(part);
            repeat = ToRepeat(repeating, day ?? now.Date);
            day = repeat.FirstFrom(day ?? now.Date, time ?? EndOfDay, now);
        }

        // A time that has already passed today means tomorrow.
        if (time is not null && day is null)
            day = now.Date + time > now ? now.Date : now.Date.AddDays(1);

        var title = Spaces().Replace(rest, " ").Trim(' ', ',', '-');
        return new ParsedDeadline(title.Length > 0 ? title : text.Trim(), day, time, repeat);
    }

    /// <summary>Reads a typed time: 17:30, 17.30, 1730, or just 17.</summary>
    public static TimeSpan? ParseTime(string text)
    {
        var digits = text.Trim().Replace(".", "").Replace(":", "");
        if (digits.Length is < 1 or > 4 || !digits.All(char.IsAsciiDigit))
            return null;
        var value = int.Parse(digits);
        var (hour, minute) = digits.Length <= 2 ? (value, 0) : (value / 100, value % 100);
        return hour < 24 && minute < 60 ? new TimeSpan(hour, minute, 0) : null;
    }

    private static TimeSpan? PartOfDay(string part) => part.ToLowerInvariant() switch
    {
        "pagi" => new TimeSpan(7, 0, 0),
        "siang" => new TimeSpan(12, 0, 0),
        "sore" => new TimeSpan(17, 0, 0),
        "malam" => new TimeSpan(20, 0, 0),
        _ => null
    };

    /// <param name="start">Decides the day when only "tiap minggu" or "tiap bulan" was written.</param>
    private static Repeat ToRepeat(Match match, DateTime start)
    {
        if (match.Groups["work"].Success) return Repeat.Workdays;
        if (match.Groups["last"].Success) return Repeat.Monthly(31);
        if (match.Groups["month"].Success) return Repeat.Monthly(start.Day);
        if (match.Groups["date"].Success) return Repeat.Monthly(int.Parse(match.Groups["date"].Value));
        if (!match.Groups["days"].Success) return Repeat.Daily;

        var names = match.Groups["days"].Value.ToLowerInvariant().Replace("'", "");
        if (names == "minggu") // "tiap minggu" is every week; "tiap hari minggu" is every Sunday.
            return Repeat.Weekly(start.DayOfWeek);
        var code = 0;
        for (var i = 0; i < Days.Length; i++)
            if (names.Contains(Days[i]))
                code |= 1 << i;
        return new Repeat(code);
    }

    private static string Remove(string text, Match match) => text.Remove(match.Index, match.Length);

    private static TimeSpan? ToTime(Match match, string part)
    {
        var hour = int.Parse(match.Groups["h"].Value);
        var minute = match.Groups["m"].Success ? int.Parse(match.Groups["m"].Value) : 0;
        if (hour > 23 || minute > 59)
            return null;
        hour = (match.Groups["p"].Success ? match.Groups["p"].Value : part).ToLowerInvariant() switch
        {
            "pagi" => hour == 12 ? 0 : hour,
            "siang" => hour is >= 1 and <= 6 ? hour + 12 : hour,
            "sore" => hour < 12 ? hour + 12 : hour,
            "malam" => hour == 12 ? 0 : hour is >= 6 and < 12 ? hour + 12 : hour,
            // "jam 2" almost always means the afternoon; "02:00" is taken as written.
            _ => hour is >= 1 and <= 6 && match.Groups["h"].Length == 1 ? hour + 12 : hour
        };
        return new TimeSpan(hour, minute, 0);
    }

    private static DateTime? ToDate(Match match, DateTime now)
    {
        var name = match.Groups["m"].Value.ToLowerInvariant();
        var month = Array.IndexOf(Months, name is "agt" or "ags" ? "agu" : name) + 1;
        var day = int.Parse(match.Groups["d"].Value);
        for (var year = now.Year; year <= now.Year + 1; year++)
        {
            if (day >= 1 && day <= DateTime.DaysInMonth(year, month) && new DateTime(year, month, day) >= now.Date)
                return new DateTime(year, month, day);
        }
        return null;
    }

    private static DateTime ToDay(Match match, DateTime today)
    {
        switch (match.Groups["w"].Value.ToLowerInvariant())
        {
            case "hari ini": return today;
            case "besok": return today.AddDays(1);
            case "lusa": return today.AddDays(2);
            case "minggu depan": return today.AddDays(7);
        }

        var target = Array.IndexOf(Days, match.Groups["n"].Value.ToLowerInvariant().Replace("'", ""));
        if (match.Groups["next"].Success)
        {
            var nextMonday = today.AddDays(7 - ((int)today.DayOfWeek + 6) % 7);
            return nextMonday.AddDays((target + 6) % 7);
        }
        var ahead = (target - (int)today.DayOfWeek + 7) % 7;
        return today.AddDays(ahead == 0 ? 7 : ahead);
    }
}
