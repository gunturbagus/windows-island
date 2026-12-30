using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Models;

/// <summary>
/// When a task comes back. Stored as one number: 0 is never, a positive value has one bit per
/// weekday (Sunday is bit 0), and a negative value is a day of the month.
/// </summary>
public readonly record struct Repeat(int Code)
{
    public static readonly Repeat Never = new(0);
    public static readonly Repeat Daily = new(0b1111111);
    public static readonly Repeat Workdays = new(0b0111110);

    public static Repeat Weekly(DayOfWeek day) => new(1 << (int)day);
    public static Repeat Monthly(int day) => new(-day);

    public bool IsNever => Code == 0;
    public bool IsMonthly => Code < 0;
    public bool IsWeekly => Code > 0 && (Code & (Code - 1)) == 0;

    /// <summary>In a month without that day, such as the 31st in February, the last day counts.</summary>
    public bool Includes(DateTime day) => IsMonthly
        ? day.Day == Math.Min(-Code, DateTime.DaysInMonth(day.Year, day.Month))
        : (Code & (1 << (int)day.DayOfWeek)) != 0;

    /// <summary>The first matching day, starting at the given one, whose time is still ahead.</summary>
    public DateTime FirstFrom(DateTime day, TimeSpan time, DateTime now)
    {
        if (!IsNever)
            while (!Includes(day) || day + time <= now)
                day = day.AddDays(1);
        return day;
    }

    public DateTime After(DateTime deadline, DateTime now) =>
        FirstFrom(deadline.Date.AddDays(1), deadline.TimeOfDay, now) + deadline.TimeOfDay;

    /// <summary>Adapts to a newly chosen day. Weekly and monthly move along; other patterns end if the day does not fit.</summary>
    public Repeat MovedTo(DateTime day) =>
        IsMonthly ? Monthly(day.Day) : IsWeekly ? Weekly(day.DayOfWeek) : Includes(day) ? this : Never;

    public string Label
    {
        get
        {
            if (IsNever) return "Sekali";
            if (this == Daily) return "Tiap hari";
            if (this == Workdays) return "Hari kerja";
            if (IsMonthly) return $"Tiap tgl {-Code}";
            var code = Code;
            var days = Enumerable.Range(1, 7).Select(i => i % 7).Where(i => (code & (1 << i)) != 0).Select(i => DeadlineParser.ShortDays[i]);
            return "Tiap " + string.Join(", ", days);
        }
    }
}
