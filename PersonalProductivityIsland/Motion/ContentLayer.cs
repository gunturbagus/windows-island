using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace PersonalProductivityIsland.Motion;

/// <summary>Fades one piece of island content in or out with a blur and a slight scale.</summary>
public sealed class ContentLayer
{
    private const double InDelay = 0.07;
    private const double InDuration = 0.30;
    private const double OutDuration = 0.15;
    private const double MaxBlur = 14;

    private readonly FrameworkElement _element;
    private readonly ScaleTransform _scale = new(1, 1);
    private readonly BlurEffect _blur = new() { RenderingBias = RenderingBias.Performance };
    private double _progress;
    private double _delay;
    private bool _shown;

    public ContentLayer(FrameworkElement element)
    {
        _element = element;
        element.RenderTransformOrigin = new Point(0.5, 0);
        element.RenderTransform = _scale;
        Apply();
    }

    public bool IsSettled => _progress == (_shown ? 1 : 0);

    public void Show(bool shown)
    {
        if (shown == _shown)
            return;
        _shown = shown;
        _delay = shown && _progress == 0 ? InDelay : 0;
        Apply();
    }

    public void Snap()
    {
        _progress = _shown ? 1 : 0;
        Apply();
    }

    public void Advance(double seconds)
    {
        if (IsSettled)
            return;

        if (_delay > 0)
        {
            _delay -= seconds;
            return;
        }

        _progress = _shown
            ? Math.Min(1, _progress + seconds / InDuration)
            : Math.Max(0, _progress - seconds / OutDuration);
        Apply();
    }

    private void Apply()
    {
        var eased = 1 - Math.Pow(1 - _progress, 3);
        _element.Visibility = _progress > 0 || _shown ? Visibility.Visible : Visibility.Collapsed;
        _element.IsHitTestVisible = _shown;
        _element.Opacity = eased;
        _scale.ScaleX = _scale.ScaleY = 0.86 + 0.14 * eased;

        if (_progress is > 0 and < 1)
        {
            _blur.Radius = MaxBlur * (1 - eased);
            _element.Effect = _blur;
        }
        else
        {
            _element.Effect = null;
        }
    }
}
