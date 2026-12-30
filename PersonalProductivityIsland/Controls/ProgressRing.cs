using System.Windows;
using System.Windows.Media;

namespace PersonalProductivityIsland.Controls;

/// <summary>A ring that empties clockwise as <see cref="Fraction"/> goes from 1 to 0.</summary>
public sealed class ProgressRing : FrameworkElement
{
    private double _fraction = 1;
    private Color _color = Colors.White;

    public double Thickness { get; set; } = 3;
    public Color Color { get => _color; set { if (_color != value) { _color = value; InvalidateVisual(); } } }

    public double Fraction
    {
        get => _fraction;
        set
        {
            var clamped = Math.Clamp(value, 0, 1);
            if (Math.Abs(clamped - _fraction) < 0.0005)
                return;
            _fraction = clamped;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var radius = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2;
        if (radius <= 0)
            return;

        var track = Color.FromArgb(70, _color.R, _color.G, _color.B);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(track), Thickness), center, radius, radius);

        var pen = new Pen(new SolidColorBrush(_color), Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (_fraction >= 0.999)
        {
            dc.DrawEllipse(null, pen, center, radius, radius);
            return;
        }
        if (_fraction <= 0.001)
            return;

        // Starts at the point already used up and runs clockwise back to twelve o'clock.
        var angle = (1 - _fraction) * 2 * Math.PI;
        var start = new Point(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));
        var arc = new StreamGeometry();
        using (var c = arc.Open())
        {
            c.BeginFigure(start, false, false);
            c.ArcTo(new Point(center.X, center.Y - radius), new Size(radius, radius), 0, _fraction > 0.5, SweepDirection.Clockwise, true, true);
        }
        dc.DrawGeometry(null, pen, arc);
    }
}
