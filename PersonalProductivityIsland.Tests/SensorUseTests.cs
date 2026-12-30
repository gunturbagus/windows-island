using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Tests;

public class SensorUseTests
{
    private static readonly DateTime Now = new(2027, 1, 12, 9, 0, 0);

    private static SensorUse Use(string name, string devices, int secondsAgo = 0) =>
        new(name, name, devices.Contains('m'), devices.Contains('c'), Now.AddSeconds(-secondsAgo));

    /// <param name="steps">"seconds:devices" in order, for one app.</param>
    [Theory]
    [InlineData("0: 5:m", "5")]
    [InlineData("0:m 5:m", "")] // Already running when the island started
    [InlineData("0: 5:m 7: 9:m", "5")] // Reopened right away
    [InlineData("0: 5:m 7: 60:m", "5 60")]
    [InlineData("0: 5:m 600:m 601: 603:m", "5")] // A long use that reopens is not new either
    [InlineData("0: 5:m 20:mc", "5 20")] // The camera joins
    [InlineData("0: 5:mc 20:m", "5")]
    public void Announces_each_use_once(string steps, string expected)
    {
        var news = new SensorNews();
        var announced = new List<string>();
        foreach (var step in steps.Split(' '))
        {
            var (time, devices) = (step.Split(':')[0], step.Split(':')[1]);
            if (news.Next(devices == "" ? [] : [Use("Zoom", devices)], Now.AddSeconds(int.Parse(time))).Count > 0)
                announced.Add(time);
        }
        Assert.Equal(expected, string.Join(' ', announced));
    }

    [Fact]
    public void Another_app_is_announced_alone()
    {
        var news = new SensorNews();
        news.Next([Use("Zoom", "m")], Now);
        Assert.Equal("Kamera", Assert.Single(news.Next([Use("Zoom", "m"), Use("Kamera", "c")], Now)).Name);
    }

    [Theory]
    [InlineData(5, "Zoom \u00B7 0:05")]
    [InlineData(760, "Zoom \u00B7 12:40")]
    [InlineData(3725, "Zoom \u00B7 1:02:05")]
    [InlineData(-3, "Zoom \u00B7 0:00")]
    public void Shows_how_long(int seconds, string expected) => Assert.Equal(expected, SensorUse.Summarize([Use("Zoom", "m", seconds)], Now));

    [Fact]
    public void Camera_goes_first_and_long_names_are_cut()
    {
        Assert.Equal("Zoom +1 \u00B7 1:00", SensorUse.Summarize([Use("Perekam", "m", 5), Use("Zoom", "c", 60)], Now));
        Assert.Equal("Adobe Photoshop\u2026 \u00B7 0:00", SensorUse.Summarize([Use("Adobe Photoshop Express", "c")], Now));
        Assert.Equal("", SensorUse.Summarize([], Now));
    }

    [Fact]
    public void Finds_the_app_of_a_process()
    {
        var app = AppIdentity.Of(Environment.ProcessId);
        Assert.Equal(Environment.ProcessPath, app?.Id, ignoreCase: true);
        Assert.NotEqual("", app?.Name);
        Assert.Null(AppIdentity.Of(3)); // Process ids are multiples of four.
    }
}
