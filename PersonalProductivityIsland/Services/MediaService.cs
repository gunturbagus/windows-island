using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using SessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace PersonalProductivityIsland.Services;

public sealed record NowPlaying(
    string Title, string Artist, string SourceApp, bool IsPlaying, bool CanSeek,
    TimeSpan Position, TimeSpan Duration, DateTimeOffset MeasuredAt, ImageSource? Art, Color Accent)
{
    /// <summary>Players report their position only now and then, so it is extrapolated in between.</summary>
    public TimeSpan CurrentPosition
    {
        get
        {
            var position = IsPlaying ? Position + (DateTimeOffset.Now - MeasuredAt) : Position;
            return position < TimeSpan.Zero ? TimeSpan.Zero : position > Duration ? Duration : position;
        }
    }
}

/// <summary>
/// Follows whatever Windows is playing (Spotify, a browser, any player) through the system
/// media session API. No account or API key is involved. Use from the UI thread.
/// </summary>
public sealed class MediaService(Dispatcher dispatcher)
{
    private static readonly Color DefaultAccent = Colors.White;

    private SessionManager? _manager;
    private Session? _session;
    private bool _refreshing;
    private bool _refreshAgain;
    private bool _artStale = true;
    private ImageSource? _art;
    private Color _accent = DefaultAccent;

    public NowPlaying? Current { get; private set; }
    public event Action? Changed;

    public async Task StartAsync()
    {
        try
        {
            _manager = await SessionManager.RequestAsync();
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException)
        {
            return; // Media integration is unavailable; everything else keeps working.
        }

        _manager.SessionsChanged += (_, _) => dispatcher.BeginInvoke(Refresh);
        _manager.CurrentSessionChanged += (_, _) => dispatcher.BeginInvoke(Refresh);
        Refresh();
    }

    public async void Refresh()
    {
        if (_manager is null)
            return;
        if (_refreshing)
        {
            _refreshAgain = true;
            return;
        }

        _refreshing = true;
        try
        {
            do
            {
                _refreshAgain = false;
                await LoadAsync();
            } while (_refreshAgain);
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Current = null; // The player closed while it was being read.
        }
        finally
        {
            _refreshing = false;
        }
        Changed?.Invoke();
    }

    public void TogglePlay() => Send(s => s.TryTogglePlayPauseAsync().AsTask());
    public void Next() => Send(s => s.TrySkipNextAsync().AsTask());
    public void Previous() => Send(s => s.TrySkipPreviousAsync().AsTask());

    public void Seek(double fraction)
    {
        if (Current is not { } now)
            return;
        var position = now.Duration * fraction;
        Current = now with { Position = position, MeasuredAt = DateTimeOffset.Now };
        Changed?.Invoke();
        Send(s => s.TryChangePlaybackPositionAsync(position.Ticks).AsTask());
    }

    private async void Send(Func<Session, Task<bool>> command)
    {
        if (_session is null)
            return;
        try
        {
            await command(_session);
        }
        catch (Exception e) when (e is COMException or InvalidOperationException)
        {
            Refresh();
        }
    }

    private async Task LoadAsync()
    {
        Follow(PickSession());
        if (_session is not { } session)
        {
            Current = null;
            return;
        }

        var properties = await session.TryGetMediaPropertiesAsync();
        if (properties is null || string.IsNullOrWhiteSpace(properties.Title))
        {
            Current = null;
            return;
        }

        if (_artStale || Current?.Title != properties.Title || Current?.Artist != properties.Artist)
        {
            _artStale = false;
            await LoadArtAsync(properties);
        }

        var playback = session.GetPlaybackInfo();
        var timeline = session.GetTimelineProperties();
        var measured = timeline.LastUpdatedTime.Year > 2000 ? timeline.LastUpdatedTime : DateTimeOffset.Now;
        Current = new NowPlaying(
            properties.Title, properties.Artist, session.SourceAppUserModelId,
            IsPlaying(session), playback.Controls.IsPlaybackPositionEnabled,
            timeline.Position - timeline.StartTime, timeline.EndTime - timeline.StartTime, measured, _art, _accent);
    }

    private Session? PickSession() =>
        _manager!.GetSessions().FirstOrDefault(IsPlaying) ?? _manager.GetCurrentSession();

    private static bool IsPlaying(Session session) =>
        session.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

    private void Follow(Session? session)
    {
        if (session?.SourceAppUserModelId == _session?.SourceAppUserModelId && (session is null) == (_session is null))
            return;

        if (_session is not null)
        {
            _session.MediaPropertiesChanged -= OnPropertiesChanged;
            _session.PlaybackInfoChanged -= OnPlaybackChanged;
            _session.TimelinePropertiesChanged -= OnTimelineChanged;
        }
        _session = session;
        _artStale = true;
        if (_session is not null)
        {
            _session.MediaPropertiesChanged += OnPropertiesChanged;
            _session.PlaybackInfoChanged += OnPlaybackChanged;
            _session.TimelinePropertiesChanged += OnTimelineChanged;
        }
    }

    // These arrive on a background thread.
    private void OnPlaybackChanged(Session s, PlaybackInfoChangedEventArgs e) => dispatcher.BeginInvoke(Refresh);
    private void OnTimelineChanged(Session s, TimelinePropertiesChangedEventArgs e) => dispatcher.BeginInvoke(Refresh);
    private void OnPropertiesChanged(Session s, MediaPropertiesChangedEventArgs e) => dispatcher.BeginInvoke(() =>
    {
        _artStale = true; // The cover often arrives after the title.
        Refresh();
    });

    private async Task LoadArtAsync(GlobalSystemMediaTransportControlsSessionMediaProperties properties)
    {
        _art = null;
        _accent = DefaultAccent;
        if (properties.Thumbnail is null)
            return;

        try
        {
            using var source = await properties.Thumbnail.OpenReadAsync();
            using var memory = new MemoryStream();
            await source.AsStreamForRead().CopyToAsync(memory);
            memory.Position = 0;

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelHeight = 192;
            image.StreamSource = memory;
            image.EndInit();
            image.Freeze();
            _art = image;
            _accent = AccentOf(image);
        }
        catch (Exception e) when (e is COMException or IOException or NotSupportedException or FileFormatException)
        {
            // A song without a readable cover still shows its title.
        }
    }

    /// <summary>The cover's most colourful tone, lifted until it is readable on black.</summary>
    internal static Color AccentOf(BitmapSource image)
    {
        var small = new FormatConvertedBitmap(
            new TransformedBitmap(image, new ScaleTransform(24.0 / image.PixelWidth, 24.0 / image.PixelHeight)),
            PixelFormats.Bgra32, null, 0);
        var stride = small.PixelWidth * 4;
        var pixels = new byte[stride * small.PixelHeight];
        small.CopyPixels(pixels, stride, 0);

        double r = 0, g = 0, b = 0, total = 0;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            int max = Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2]));
            int min = Math.Min(pixels[i], Math.Min(pixels[i + 1], pixels[i + 2]));
            var weight = Math.Pow((max - min) / 255.0, 2) + 0.0005;
            b += pixels[i] * weight;
            g += pixels[i + 1] * weight;
            r += pixels[i + 2] * weight;
            total += weight;
        }
        r /= total; g /= total; b /= total;

        var brightest = Math.Max(1, Math.Max(r, Math.Max(g, b)));
        var gain = Math.Max(1, 225 / brightest);
        // A little white keeps deep blues and reds legible.
        byte Lift(double c) => (byte)Math.Min(255, Math.Min(255, c * gain) * 0.82 + 255 * 0.18);
        return Color.FromRgb(Lift(r), Lift(g), Lift(b));
    }
}
