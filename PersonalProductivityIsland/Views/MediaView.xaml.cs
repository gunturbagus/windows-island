using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Views;

public partial class MediaView : UserControl
{
    private NowPlaying? _now;

    public MediaView() => InitializeComponent();

    public void Connect(MediaService media)
    {
        Prev.Click += (_, _) => media.Previous();
        Play.Click += (_, _) => media.TogglePlay();
        Next.Click += (_, _) => media.Next();
        Seek.Seeked += media.Seek;
        OpenSpotify.Click += (_, _) => Launcher.OpenSpotify();
    }

    public void Update(NowPlaying? now)
    {
        _now = now;
        Player.Visibility = now is null ? Visibility.Collapsed : Visibility.Visible;
        Empty.Visibility = now is null ? Visibility.Visible : Visibility.Collapsed;
        Bars.IsActive = now?.IsPlaying == true;
        if (now is null)
            return;

        SongTitle.Text = now.Title;
        Artist.Text = now.Artist;
        Art.Background = now.Art is null ? null : new ImageBrush(now.Art) { Stretch = Stretch.UniformToFill };
        Play.Content = now.IsPlaying ? "\uF8AE" : "\uF5B0";
        Seek.CanSeek = now.CanSeek && now.Duration > TimeSpan.Zero;
        Bars.Fill = Seek.Fill = new SolidColorBrush(now.Accent);
        Tick();
    }

    public void Tick()
    {
        if (_now is null)
            return;
        var known = _now.Duration > TimeSpan.Zero;
        Elapsed.Visibility = Left.Visibility = known ? Visibility.Visible : Visibility.Hidden;
        if (!known)
        {
            Seek.Fraction = 0;
            return;
        }
        var position = Seek.IsDragging ? _now.Duration * Seek.Fraction : _now.CurrentPosition;
        if (!Seek.IsDragging)
            Seek.Fraction = position / _now.Duration;
        Elapsed.Text = Format(position);
        Left.Text = "-" + Format(_now.Duration - position);
    }

    private static string Format(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
}
