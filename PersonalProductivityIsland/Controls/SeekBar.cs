using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace PersonalProductivityIsland.Controls;

/// <summary>Playback position. Click or drag to seek when the player supports it.</summary>
public sealed class SeekBar : FrameworkElement
{
    private double _fraction;
    private Brush _fill = Brushes.White;
    private static readonly Brush Track = Frozen(Color.FromArgb(0x40, 255, 255, 255));

    public event Action<double>? Seeked;

    public SeekBar()
    {
        MouseEnter += (_, _) => InvalidateVisual();
        MouseLeave += (_, _) => InvalidateVisual();
    }

    public bool IsDragging { get; private set; }
    public bool CanSeek { get; set; }
    public Brush Fill { get => _fill; set { _fill = value; InvalidateVisual(); } }

    public double Fraction
    {
        get => _fraction;
        set { _fraction = Math.Clamp(value, 0, 1); InvalidateVisual(); }
    }

    protected override void OnRender(DrawingContext dc)
    {
        // Transparent fill makes the full height clickable.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var h = CanSeek && (IsMouseOver || IsDragging) ? 9.0 : 6.0;
        var bar = new Rect(0, (ActualHeight - h) / 2, ActualWidth, h);
        dc.PushClip(new RectangleGeometry(bar, h / 2, h / 2));
        dc.DrawRectangle(Track, null, bar);
        dc.DrawRectangle(_fill, null, new Rect(0, bar.Top, ActualWidth * _fraction, h));
        dc.Pop();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!CanSeek)
            return;
        IsDragging = CaptureMouse();
        Follow(e);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsDragging)
            Follow(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsDragging)
            return;
        Follow(e);
        IsDragging = false;
        ReleaseMouseCapture();
        Seeked?.Invoke(_fraction);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        IsDragging = false;
        InvalidateVisual();
    }

    private void Follow(MouseEventArgs e) => Fraction = e.GetPosition(this).X / Math.Max(1, ActualWidth);

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
