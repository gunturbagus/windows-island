using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Tests;

public class MutePlanTests
{
    /// <summary>"laptop headset-" is a live laptop microphone and a muted headset.</summary>
    private static List<Microphone> Mics(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(m => new Microphone(m.TrimEnd('-'), m.EndsWith('-'))).ToList();

    private static string Text(IEnumerable<Microphone> changes) => string.Join(' ', changes.Select(m => m.Id + (m.Muted ? "-" : "")));

    [Theory]
    [InlineData("", false)]
    [InlineData("laptop- headset", false)]
    [InlineData("laptop- headset-", true)]
    public void Counts_as_muted_only_when_nothing_can_hear(string mics, bool expected) => Assert.Equal(expected, MutePlan.AllMuted(Mics(mics)));

    [Fact]
    public void Mutes_and_releases_every_microphone()
    {
        var plan = new MutePlan();
        Assert.Equal("laptop-", Text(plan.Set(true, Mics("laptop headset-"))));
        Assert.True(plan.IsHeld);
        Assert.Equal("laptop headset", Text(plan.Set(false, Mics("laptop- headset-"))));
        Assert.False(plan.IsHeld);
    }

    [Fact]
    public void A_microphone_connected_while_muted_is_muted_too()
    {
        var plan = new MutePlan();
        plan.Set(true, Mics("laptop"));
        Assert.Equal("headset-", Text(plan.Follow(Mics("laptop- headset"))));
        Assert.True(plan.IsHeld);
    }

    [Fact]
    public void Turning_it_on_in_Windows_wins()
    {
        var plan = new MutePlan();
        plan.Set(true, Mics("laptop headset"));
        Assert.Equal("headset", Text(plan.Follow(Mics("laptop headset-"))));
        Assert.False(plan.IsHeld);
        Assert.Empty(plan.Follow(Mics("laptop headset")));
    }

    [Fact]
    public void A_headset_that_was_away_during_the_release_is_released_when_it_returns()
    {
        var plan = new MutePlan();
        plan.Set(true, Mics("laptop headset"));
        plan.Follow(Mics("laptop-"));
        plan.Set(false, Mics("laptop-"));
        Assert.Equal("headset", Text(plan.Follow(Mics("laptop headset-"))));
        Assert.Empty(plan.Follow(Mics("laptop headset-"))); // Muted by someone else from now on
    }

    [Fact]
    public void Closing_only_puts_back_what_the_island_muted()
    {
        var plan = new MutePlan();
        plan.Set(true, Mics("laptop headset-"));
        Assert.Equal("laptop", Text(plan.Release(Mics("laptop- headset-"))));
    }

    [Fact]
    public void Leaves_a_mute_from_elsewhere_alone() => Assert.Empty(new MutePlan().Follow(Mics("laptop-")));

    [Fact]
    public void Nothing_is_held_without_a_microphone()
    {
        var plan = new MutePlan();
        Assert.Empty(plan.Set(true, []));
        Assert.False(plan.IsHeld);
    }
}
