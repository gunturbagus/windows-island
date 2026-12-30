using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Tests;

public class LowBatteryTests
{
    /// <param name="levels">Battery readings in order; "+" means charging.</param>
    /// <param name="warnings">The readings that should warn.</param>
    [Theory]
    [InlineData("50 21 20 19 20 11 10 9", "20 10")]
    [InlineData("20 23 20", "20")] // Wavering is not a new warning
    [InlineData("20 26 20", "20 20")]
    [InlineData("20 +19 18", "20 18")]
    [InlineData("9 16 18 10", "9 10")]
    [InlineData("+15 +8", "")]
    public void Warns_once_per_step(string levels, string warnings)
    {
        var battery = new LowBattery();
        var warned = levels.Split(' ').Where(l => battery.ShouldWarn(int.Parse(l.TrimStart('+')), l[0] == '+'));
        Assert.Equal(warnings, string.Join(' ', warned));
    }
}
