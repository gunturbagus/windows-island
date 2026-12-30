using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Tests;

[Collection("Database")]
public class TimerTests
{
    [Theory]
    [InlineData("25", "0:25:00")]
    [InlineData(" 90 ", "1:30:00")]
    [InlineData("1:30", "0:01:30")] // Read the way it is displayed
    [InlineData("1.30", "0:01:30")]
    [InlineData("90:00", "1:30:00")]
    [InlineData("1:30:00", "1:30:00")]
    [InlineData("45 detik", "0:00:45")]
    [InlineData("90 dtk", "0:01:30")]
    [InlineData("3 menit", "0:03:00")]
    [InlineData("3m 30s", "0:03:30")]
    [InlineData("1 jam 20 menit", "1:20:00")]
    [InlineData("1 jam 20", "1:20:00")]
    [InlineData("1j 5 mnt 10 dtk", "1:05:10")]
    [InlineData("1,5 jam", "1:30:00")]
    [InlineData("Setengah jam", "0:30:00")]
    [InlineData("23:59:59", "23:59:59")]
    public void Reads_durations(string text, string expected) => Assert.Equal(TimeSpan.Parse(expected), DurationText.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("0:00")]
    [InlineData("1:75")]
    [InlineData("1:")]
    [InlineData("24 jam")]
    [InlineData("99999")]
    [InlineData("besok")]
    [InlineData("-5")]
    public void Refuses_other_text(string text) => Assert.Null(DurationText.Parse(text));

    [Theory]
    [InlineData("0:25:00", "25:00", "25 mnt")]
    [InlineData("1:30:00", "1:30:00", "1 jam 30 mnt")]
    [InlineData("0:01:30", "1:30", "1 mnt 30 dtk")]
    [InlineData("0:00:45", "0:45", "45 dtk")]
    public void Writes_durations(string time, string clock, string label)
    {
        var duration = TimeSpan.Parse(time);
        Assert.Equal((clock, label), (DurationText.Clock(duration), DurationText.Label(duration)));
        Assert.Equal(duration, DurationText.Parse(clock));
        Assert.Equal(duration, DurationText.Parse(label));
    }

    [Fact]
    public void Keeps_saved_timers()
    {
        LocalDatabase.Initialize();
        Assert.Equal([5, 15, 25, 45, 60], SavedTimers.Load().Select(t => t.Seconds / 60));
        var noodles = new SavedTimer("Mi | instan", 180);
        SavedTimers.Add(noodles);
        SavedTimers.Add(noodles);
        SavedTimers.Remove(new("", 300));
        Assert.Equal([noodles, new("", 900)], SavedTimers.Load().Take(2));
        Assert.Equal(5, SavedTimers.Load().Count);
    }

    [Fact]
    public void Name_and_added_time_survive_a_restart()
    {
        LocalDatabase.Initialize();
        var timer = new FocusTimer();
        timer.Start(TimeSpan.FromMinutes(3), "Mi | instan");
        timer.TogglePause();
        timer.Add(TimeSpan.FromMinutes(5));
        var restored = new FocusTimer();
        restored.Restore();
        Assert.Equal("Mi | instan", restored.Name);
        Assert.Equal((TimeSpan.FromMinutes(8), TimeSpan.FromMinutes(3)), (restored.Total, restored.Planned));
        Assert.InRange(restored.Remaining.TotalMinutes, 7.9, 8);

        LocalDatabase.SaveSetting("focus_timer", "paused|600000000|0|600000000"); // Written by 3.9
        restored.Restore();
        Assert.Equal(("", TimeSpan.FromMinutes(1)), (restored.Name, restored.Planned));
    }
}
