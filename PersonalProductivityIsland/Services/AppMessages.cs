using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace PersonalProductivityIsland.Services;

/// <summary>An app, or a group of similar apps, whose messages the island can show.</summary>
/// <param name="AppIds">How the Windows app ids of these apps begin.</param>
/// <param name="WebAppName">Name of a website installed as an app from the browser. Its app id differs per computer.</param>
/// <param name="Open">Opens the app; receives the app id that sent the message.</param>
internal sealed record MessageSource(
    string SettingKey, string Name, string MenuText, string Icon, Color Color, string NewMessage, string Separator, string[] AppIds, Action<string> Open, string? WebAppName = null)
{
    public static readonly MessageSource[] All =
    [
        new("whatsapp_messages", "WhatsApp", "Tampilkan pesan WhatsApp", "\uE8BD", Color.FromRgb(0x25, 0xD3, 0x66), "Pesan baru", " ",
            ["5319275A.WhatsAppDesktop"], _ => Launcher.OpenWhatsApp()),
        new("telegram_messages", "Telegram", "Tampilkan pesan Telegram", "\uE724", Color.FromRgb(0x3F, 0xB6, 0xF2), "Pesan baru", " ",
            ["Telegram.TelegramDesktop", "TelegramMessengerLLP.TelegramDesktop"], _ => Launcher.OpenTelegram()),
        // New Outlook, classic Outlook, Windows Mail (not its calendar) and Thunderbird
        new("email_messages", "Email", "Tampilkan email baru", "\uE715", Color.FromRgb(0xF2, 0xF2, 0xF7), "Email baru", " \u00B7 ",
            ["Microsoft.OutlookForWindows", "Microsoft.Office.OUTLOOK", "microsoft.windowscommunicationsapps_8wekyb3d8bbwe!microsoft.windowslive.mail", "Mozilla.Thunderbird"],
            Launcher.OpenApp, "Gmail")
    ];

    public bool IsEnabled => LocalDatabase.LoadSetting(SettingKey) != "off";

    /// <summary>
    /// Gmail in an ordinary tab arrives under the browser's name, and Windows hides which site sent it.
    /// Installed as an app, it has a name of its own.
    /// </summary>
    public bool Matches(string appId, string appName) =>
        Matches(appId) || (WebAppName is not null && appName.Equals(WebAppName, StringComparison.OrdinalIgnoreCase));

    public bool Matches(string appId) => AppIds.Any(id => appId.StartsWith(id, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Announces new messages by reading the Windows notifications of the chosen apps.
/// Text is only read from sources that are switched on, and is never stored.
/// Windows refuses its change event to apps without a package, so this checks at an interval.
/// </summary>
internal sealed class AppMessages
{
    private const string WindowsSettings = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private HashSet<MessageSource> _enabled = [];
    private HashSet<(uint, DateTimeOffset)>? _seen;
    private bool _checking;

    /// <summary>Raised with the source, the id of the app, the sender and the message preview.</summary>
    public event Action<MessageSource, string, string, string>? Received;

    public AppMessages() => _timer.Tick += async (_, _) => await CheckAsync();

    /// <summary>True when Windows blocks the notifications of every one of these apps that it knows, so none can arrive.</summary>
    public static bool IsBlockedByWindows(MessageSource source)
    {
        using var settings = Registry.CurrentUser.OpenSubKey(WindowsSettings);
        var names = settings?.GetSubKeyNames().Where(source.Matches).ToList() ?? [];
        return names.Count > 0 && names.All(name =>
        {
            using var app = settings!.OpenSubKey(name);
            return app?.GetValue("Enabled") is 0;
        });
    }

    /// <summary>Starts or stops reading, following the settings. Returns false when Windows does not give access to notifications.</summary>
    public async Task<bool> ApplySettingsAsync()
    {
        _enabled = MessageSource.All.Where(s => s.IsEnabled).ToHashSet();
        if (_enabled.Count == 0)
        {
            _timer.Stop();
            _seen = null;
            return true;
        }
        try
        {
            if (await UserNotificationListener.Current.RequestAccessAsync() != UserNotificationListenerAccessStatus.Allowed)
                return false;
        }
        catch (COMException)
        {
            return false;
        }
        if (_enabled.Count > 0)
            _timer.Start();
        return true;
    }

    private async Task CheckAsync()
    {
        if (_checking)
            return;
        _checking = true;
        try
        {
            var all = await UserNotificationListener.Current.GetNotificationsAsync(NotificationKinds.Toast);
            var previous = _seen;
            // Every notification counts as seen, so switching a source on later does not bring up old messages.
            _seen = all.Select(n => (n.Id, n.CreationTime)).ToHashSet();
            if (previous is null)
                return; // Messages from before the island started are not news.

            foreach (var message in all.Where(n => !previous.Contains((n.Id, n.CreationTime))).OrderBy(n => n.CreationTime))
            {
                var (appId, appName) = AppOf(message);
                if (_enabled.FirstOrDefault(s => s.Matches(appId, appName)) is not { } source)
                    continue;
                var lines = message.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?
                    .GetTextElements().Select(t => t.Text.Trim().ReplaceLineEndings(source.Separator)).Where(t => t.Length > 0).ToList() ?? [];
                Received?.Invoke(source, appId, lines.ElementAtOrDefault(0) ?? source.Name,
                    lines.Count > 1 ? string.Join(source.Separator, lines.Skip(1)) : source.NewMessage);
            }
        }
        catch (COMException)
        {
            // The notification service is briefly unavailable; the next check tries again.
        }
        finally
        {
            _checking = false;
        }
    }

    private static (string Id, string Name) AppOf(UserNotification notification)
    {
        try
        {
            return notification.AppInfo is { } app ? (app.AppUserModelId ?? "", app.DisplayInfo.DisplayName ?? "") : ("", "");
        }
        catch (Exception e) when (e is COMException or NotImplementedException)
        {
            return ("", ""); // The app that sent it has been removed.
        }
    }
}
