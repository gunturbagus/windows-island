using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Tests;

public class StandbyTests
{
    /// <param name="steps">One step per 100 ms: "." away, "o" on the line, "x" on the line with the button down, "d" away with the button down.</param>
    [Theory]
    [InlineData(".ooo...", -1)] // Only passing by
    [InlineData(".oooooo", 5)]
    [InlineData(".oo.oooooo", 8)] // Leaving starts over
    [InlineData(".oxoooooooo", -1)] // Clicks the tab below
    [InlineData(".oxooo.oooooo", 11)]
    [InlineData("ddxxxxxx", 6)] // Drags files onto it
    public void Opens_only_for_a_pointer_that_waits(string steps, int expected)
    {
        var edge = new EdgeDwell();
        var start = new DateTime(2027, 1, 12, 9, 0, 0);
        var opened = -1;
        for (var i = 0; i < steps.Length && opened < 0; i++)
            if (edge.Opens(steps[i] is 'o' or 'x', steps[i] is 'x' or 'd', start.AddMilliseconds(i * 100)))
                opened = i;
        Assert.Equal(expected, opened);
    }

    [Fact]
    public void Every_scene_comes_up_and_none_repeats()
    {
        var round = new ShuffledRound(6);
        var played = Enumerable.Range(0, 600).Select(_ => round.Next()).ToList();
        Assert.All(played.Chunk(6), r => Assert.Equal(6, r.Distinct().Count()));
        Assert.DoesNotContain(played.Zip(played.Skip(1)), pair => pair.First == pair.Second);
    }

    [Fact]
    public void Waits_a_few_minutes() => Assert.All(Enumerable.Range(0, 100).Select(_ => Standby.NextWait().TotalMinutes), m => Assert.InRange(m, 3, 6));
}
