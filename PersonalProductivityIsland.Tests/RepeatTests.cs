using System.Globalization;
using PersonalProductivityIsland.Models;

namespace PersonalProductivityIsland.Tests;

public class RepeatTests
{
    private const int Daily = 0b1111111, Workdays = 0b0111110, EndOfMonth = -31;

    [Theory]
    [InlineData(EndOfMonth, "2027-01-31 09:00", "2027-01-31 08:00", "2027-02-28 09:00")] // Short month
    [InlineData(EndOfMonth, "2027-02-28 09:00", "2027-02-28 10:00", "2027-03-31 09:00")] // Back to the 31st
    [InlineData(Daily, "2026-12-20 07:00", "2026-12-30 16:00", "2026-12-31 07:00")] // Long overdue
    [InlineData(Daily, "2026-12-31 20:00", "2026-12-30 16:00", "2027-01-01 20:00")] // Finished early
    [InlineData(Workdays, "2027-01-01 09:00", "2027-01-01 09:05", "2027-01-04 09:00")] // Over the weekend
    public void Moves_to_the_next_occurrence(int code, string deadline, string now, string expected) =>
        Assert.Equal(At(expected), new Repeat(code).After(At(deadline), At(now)));

    [Fact]
    public void Follows_a_newly_chosen_day()
    {
        var saturday = new DateTime(2027, 1, 2);
        Assert.Equal(Repeat.Weekly(DayOfWeek.Saturday), Repeat.Weekly(DayOfWeek.Monday).MovedTo(saturday));
        Assert.Equal(Repeat.Monthly(2), Repeat.Monthly(12).MovedTo(saturday));
        Assert.Equal(Repeat.Never, Repeat.Workdays.MovedTo(saturday));
        Assert.Equal(Repeat.Daily, Repeat.Daily.MovedTo(saturday));
    }

    private static DateTime At(string text) => DateTime.Parse(text, CultureInfo.InvariantCulture);
}
