using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Tests;

public class MessageSourceTests
{
    [Theory]
    [InlineData("5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App", "WhatsApp", "WhatsApp")]
    [InlineData("Telegram.TelegramDesktop", "Telegram", "Telegram")]
    [InlineData("Microsoft.OutlookForWindows_8wekyb3d8bbwe!Microsoft.OutlookforWindows", "Outlook", "Email")]
    [InlineData("microsoft.windowscommunicationsapps_8wekyb3d8bbwe!microsoft.windowslive.mail", "Mail", "Email")]
    [InlineData("microsoft.windowscommunicationsapps_8wekyb3d8bbwe!microsoft.windowslive.calendar", "Calendar", null)]
    [InlineData("Chrome._crx_example.UserData.Default", "Gmail", "Email")]
    [InlineData("Chrome", "Google Chrome", null)] // Text of ordinary websites is never read
    [InlineData("", "", null)]
    public void Recognises_only_the_chosen_apps(string appId, string appName, string? expected) =>
        Assert.Equal(expected, MessageSource.All.FirstOrDefault(s => s.Matches(appId, appName))?.Name);
}
