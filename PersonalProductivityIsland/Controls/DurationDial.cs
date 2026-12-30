using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PersonalProductivityIsland.Motion;

namespace PersonalProductivityIsland.Controls;

/// <summary>Sets a duration by turning, like a kitchen timer. One turn is an hour, and further turns add hours.</summary>
public sealed class DurationDial : FrameworkElement
{
    private const double Longest = 23 * 60 + 59;
    private const double Track = 9;

    private static readonly Brush TrackBrush = Frozen(Color.FromArgb(0x24, 255, 255, 255));
    private static readonly Brush FullBrush = Frozen(Color.FromArgb(0x55, 0xFF, 0x9F, 0x0A)); // Under the arc once an hour is full
    private static readonly Brush ArcBrush = Frozen(Color.FromRgb(0xFF, 0x9F, 0x0A));
    private static readonly Brush Marks = Frozen(Color.FromArgb(0x90, 255, 255, 255));

    private readonly Spring _shown = new(0); // Minutes
    private double _minutes, _turned;
    private bool _dragging, _animating;
    private TimeSpan _lastFrame;

    public event Action<TimeSpan>? DurationChanged;

    public DurationDial()
    {
        Cursor = Cursors.Hand;
        IsVisibleChanged += (_, _) => { if (!IsVisible) Finish(); };
    }

    /// <summary>Setting this turns the dial without raising <see cref="DurationChanged"/>.</summary>
    public TimeSpan Duration
    {
        get => TimeSpan.FromMinutes(_minutes);
        set
        {
            _minutes = value.TotalMinutes;
            _shown.MoveTo(_minutes, 0.4, 0.8);
            Animate();
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _dragging = CaptureMouse();
        _turned = _minutes;
        Drag(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging)
            Drag(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!_dragging)
            return;
        ReleaseMouseCapture();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _dragging = false;
        Duration = Duration; // Settles on the chosen minute.
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        Choose(Math.Floor(_minutes) + Math.Sign(e.Delta));
        Duration = Duration;
        e.Handled = true;
    }

    private Point Center => new(ActualWidth / 2, ActualHeight / 2);
    private double Radius => Math.Min(ActualWidth, ActualHeight) / 2 - Track / 2 - 2;

    private void Drag(Point point)
    {
        var offset = point - Center;
        if (offset.Length < 6)
            return; // The direction is meaningless this close to the middle.
        var minute = Math.Atan2(offset.X, -offset.Y) * 30 / Math.PI;
        var turn = (minute - _turned) % 60;
        turn = turn > 30 ? turn - 60 : turn < -30 ? turn + 60 : turn;
        // Stops at both ends instead of jumping from nothing to an hour.
        _turned = Math.Clamp(_turned + turn, 0, Longest);
        Choose(Math.Round(_turned));
        _shown.Set(_turned);
        InvalidateVisual();
    }

    private void Choose(double minutes)
    {
        minutes = Math.Clamp(minutes, 0, Longest);
        if (Math.Abs(minutes - _minutes) < 0.001)
            return;
        _minutes = minutes;
        DurationChanged?.Invoke(Duration);
    }

    private void Animate()
    {
        if (!IsVisible || !SystemParameters.ClientAreaAnimation)
            Finish();
        else if (!_animating && !_shown.IsSettled)
        {
            _animating = true;
            _lastFrame = TimeSpan.Zero;
            CompositionTarget.Rendering += OnFrame;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var time = ((RenderingEventArgs)e).RenderingTime;
        if (time == _lastFrame)
            return;
        var seconds = _lastFrame == TimeSpan.Zero ? 1.0 / 60 : Math.Min((time - _lastFrame).TotalSeconds, 1.0 / 20);
        _lastFrame = time;
        _shown.Advance(seconds, 0.02);
        InvalidateVisual();
        if (_shown.IsSettled)
            StopAnimating();
    }

    private void Finish()
    {
        _shown.Snap();
        StopAnimating();
        InvalidateVisual();
    }

    private void StopAnimating()
    {
        if (!_animating)
            return;
        _animating = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    private Point At(double minute, double radius)
    {
        var angle = minute * Math.PI / 30;
        return Center + new Vector(Math.Sin(angle), -Math.Cos(angle)) * radius;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var minutes = Math.Max(0, _shown.Value);
        dc.DrawEllipse(Brushes.Transparent, null, Center, ActualWidth / 2, ActualHeight / 2); // The middle can be dragged too.
        dc.DrawEllipse(null, new Pen(minutes >= 60 ? FullBrush : TrackBrush, Track), Center, Radius, Radius);
        for (var minute = 0; minute < 60; minute += 5)
        {
            var size = minute % 15 == 0 ? 1.8 : 1.1;
            dc.DrawEllipse(Marks, null, At(minute, Radius - 13), size, size);
        }

        var part = minutes % 60;
        if (part > 0.05)
        {
            var arc = new StreamGeometry();
            using (var path = arc.Open())
            {
                path.BeginFigure(At(0, Radius), false, false);
                path.ArcTo(At(part, Radius), new Size(Radius, Radius), 0, part > 30, SweepDirection.Clockwise, true, false);
            }
            arc.Freeze();
            dc.DrawGeometry(null, new Pen(ArcBrush, Track) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
        }
        dc.DrawEllipse(Brushes.White, null, At(part, Radius), 7.5, 7.5);
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
