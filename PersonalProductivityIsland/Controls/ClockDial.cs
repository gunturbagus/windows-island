using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PersonalProductivityIsland.Motion;

namespace PersonalProductivityIsland.Controls;

/// <summary>
/// An analog clock set by dragging its hands. As on a real clock, turning the minute hand past
/// twelve moves the hour. Turning the hour hand past twelve switches between day and night.
/// </summary>
public sealed class ClockDial : FrameworkElement
{
    private enum Hand { None, Hour, Minute }

    private const int MinutesPerDay = 24 * 60;
    private const int MinuteSnap = 5;
    private const double HourLength = 0.44;
    private const double MinuteLength = 0.67;

    private static readonly Brush Face = Frozen(Color.FromArgb(0x24, 255, 255, 255));
    private static readonly Brush Marks = Frozen(Color.FromArgb(0x90, 255, 255, 255));
    private static readonly Brush HourBrush = Brushes.White;
    private static readonly Brush MinuteBrush = Frozen(Color.FromRgb(0xFF, 0x9F, 0x0A));
    private static readonly Typeface NumberFont = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    // Angles in degrees, clockwise from twelve. They are not limited to one turn, so a hand never spins back.
    private readonly Spring _hourAngle = new(0);
    private readonly Spring _minuteAngle = new(0);
    private Hand _dragging;
    private double _dragMinutes;
    private int _minutes;
    private bool _animating;
    private TimeSpan _lastFrame;

    public event Action<TimeSpan>? TimeChanged;

    /// <summary>Raised when a hand is let go.</summary>
    public event Action? Released;

    public ClockDial()
    {
        Cursor = Cursors.Hand;
        IsVisibleChanged += (_, _) => { if (!IsVisible) Finish(); };
    }

    /// <summary>Setting this turns the hands to the new time without raising <see cref="TimeChanged"/>.</summary>
    public TimeSpan Time
    {
        get => TimeSpan.FromMinutes(_minutes);
        set
        {
            _minutes = (int)value.TotalMinutes;
            TurnHands();
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var point = e.GetPosition(this);
        _dragging = Nearest(point);
        _dragMinutes = _minutes;
        CaptureMouse();
        Drag(point);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging != Hand.None)
            Drag(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_dragging == Hand.None)
            return;
        ReleaseMouseCapture();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (_dragging == Hand.None)
            return;
        _dragging = Hand.None;
        TurnHands(); // The hand settles on the chosen minute.
        Released?.Invoke();
    }

    private Point Center => new(ActualWidth / 2, ActualHeight / 2);
    private double Radius => Math.Min(ActualWidth, ActualHeight) / 2;

    private Hand Nearest(Point point)
    {
        var hour = Distance(point, Tip(_hourAngle.Value, HourLength));
        var minute = Distance(point, Tip(_minuteAngle.Value, MinuteLength));
        const double grab = 16;
        if (Math.Min(hour, minute) <= grab)
            return hour < minute ? Hand.Hour : Hand.Minute;
        // Away from both tips: the inner part of the face sets the hour, the outer part the minute.
        return Distance(point, Center) < Radius * (HourLength + MinuteLength) / 2 ? Hand.Hour : Hand.Minute;
    }

    private void Drag(Point point)
    {
        var offset = point - Center;
        if (offset.Length < 4)
            return; // The direction is meaningless this close to the middle.
        var angle = Math.Atan2(offset.X, -offset.Y) * 180 / Math.PI;

        int minutes;
        if (_dragging == Hand.Minute)
        {
            _dragMinutes += ShortestTurn(_dragMinutes * 6, angle) / 6;
            minutes = (int)Math.Round(_dragMinutes / MinuteSnap) * MinuteSnap;
        }
        else
        {
            _dragMinutes += ShortestTurn(_dragMinutes / 2, angle) * 2;
            var minute = _minutes % 60 == 59 ? 0 : _minutes % 60; // 23:59 only means "end of the day".
            minutes = (int)Math.Round((_dragMinutes - minute) / 60) * 60 + minute;
        }

        minutes = (minutes % MinutesPerDay + MinutesPerDay) % MinutesPerDay;
        var changed = minutes != _minutes;
        _minutes = minutes;
        TurnHands();
        // The dragged hand stays under the pointer instead of jumping between steps.
        var held = _dragging == Hand.Minute ? _minuteAngle : _hourAngle;
        held.Set(held.Value + ShortestTurn(held.Value, angle));
        InvalidateVisual();
        if (changed)
            TimeChanged?.Invoke(Time);
    }

    /// <summary>Degrees from one angle to another, between -180 and 180.</summary>
    private static double ShortestTurn(double from, double to)
    {
        var turn = (to - from) % 360;
        return turn > 180 ? turn - 360 : turn < -180 ? turn + 360 : turn;
    }

    private void TurnHands()
    {
        if (_dragging != Hand.Hour) Turn(_hourAngle, _minutes / 2.0);
        if (_dragging != Hand.Minute) Turn(_minuteAngle, _minutes % 60 * 6.0);

        if (!IsVisible || !SystemParameters.ClientAreaAnimation)
            Finish();
        else if (!_animating && !(_hourAngle.IsSettled && _minuteAngle.IsSettled))
        {
            _animating = true;
            _lastFrame = TimeSpan.Zero;
            CompositionTarget.Rendering += OnFrame;
        }

        static void Turn(Spring hand, double angle) => hand.MoveTo(hand.Value + ShortestTurn(hand.Value, angle), 0.4, 0.75);
    }

    private void Finish()
    {
        _hourAngle.Snap();
        _minuteAngle.Snap();
        StopAnimating();
        InvalidateVisual();
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var time = ((RenderingEventArgs)e).RenderingTime;
        if (time == _lastFrame)
            return;
        var seconds = _lastFrame == TimeSpan.Zero ? 1.0 / 60 : Math.Min((time - _lastFrame).TotalSeconds, 1.0 / 20);
        _lastFrame = time;
        _hourAngle.Advance(seconds, 0.05);
        _minuteAngle.Advance(seconds, 0.05);
        InvalidateVisual();
        if (_hourAngle.IsSettled && _minuteAngle.IsSettled)
            StopAnimating();
    }

    private void StopAnimating()
    {
        if (!_animating)
            return;
        _animating = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    private Point Tip(double angle, double length)
    {
        var radians = angle * Math.PI / 180;
        return Center + new Vector(Math.Sin(radians), -Math.Cos(radians)) * Radius * length;
    }

    private static double Distance(Point a, Point b) => (a - b).Length;

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawEllipse(Face, null, Center, Radius, Radius);
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (var hour = 1; hour <= 12; hour++)
        {
            var at = Tip(hour * 30, 0.86);
            if (hour % 3 != 0)
            {
                dc.DrawEllipse(Marks, null, at, 1.4, 1.4);
                continue;
            }
            var text = new FormattedText(hour.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, NumberFont, 12, Brushes.White, dpi);
            dc.DrawText(text, new Point(at.X - text.Width / 2, at.Y - text.Height / 2));
        }
        DrawHand(dc, HourBrush, Tip(_hourAngle.Value, HourLength), 5, 7);
        DrawHand(dc, MinuteBrush, Tip(_minuteAngle.Value, MinuteLength), 3, 7);
        dc.DrawEllipse(Brushes.White, null, Center, 4, 4);
    }

    private void DrawHand(DrawingContext dc, Brush brush, Point tip, double width, double knob)
    {
        dc.DrawLine(new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Center, tip);
        dc.DrawEllipse(brush, null, tip, knob, knob);
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
