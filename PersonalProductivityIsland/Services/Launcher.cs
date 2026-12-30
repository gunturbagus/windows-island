using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;

namespace PersonalProductivityIsland.Services;

internal static class Launcher
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "PersonalProductivityIsland";

    public static void OpenSpotify() => Open("spotify:", "https://open.spotify.com/");
    public static void OpenWhatsApp() => Open("whatsapp:", "https://web.whatsapp.com/");

    public static void OpenTelegram() => Open("tg://", "https://web.telegram.org/");

    /// <summary>Opens an installed app by its Windows app id.</summary>
    public static void OpenApp(string appId) => Open($@"shell:AppsFolder\{appId}", "https://outlook.live.com/mail/");

    /// <summary>Opens a file or folder with its usual app.</summary>
    public static void OpenFile(string path) => Open(path, null);

    public static void OpenNotificationSettings() => Open("ms-settings:notifications", "ms-settings:");

    private static void Open(string uri, string? fallback)
    {
        foreach (var target in new[] { uri, fallback })
        {
            if (target is null)
                return;
            try
            {
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
                return;
            }
            catch (Win32Exception)
            {
                // Desktop app not installed: try the web version.
            }
        }
    }

    public static bool RunsAtStartup
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunValue) is not null;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value)
                key.SetValue(RunValue, $"\"{Environment.ProcessPath}\"");
            else
                key.DeleteValue(RunValue, throwOnMissingValue: false);
        }
    }
}
