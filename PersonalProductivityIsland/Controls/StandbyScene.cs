using System.Windows;
using System.Windows.Media;

namespace PersonalProductivityIsland.Controls;

/// <summary>Short drawn animations for an idle island. Costs nothing while none is playing.</summary>
public sealed class StandbyScene : FrameworkElement
{
    private const double W = 132, H = 36, Floor = 29;
    private const double FrameTime = 1.0 / 30;

    private static readonly Color White = Color.FromRgb(0xF5, 0xF5, 0xF7), Orange = Color.FromRgb(0xFF, 0x9F, 0x0A), Cyan = Color.FromRgb(0x64, 0xD2, 0xFF),
        Green = Color.FromRgb(0x30, 0xD1, 0x58), Pink = Color.FromRgb(0xFF, 0x8F, 0xA3), Dark = Color.FromRgb(0x16, 0x16, 0x1A), Gray = Color.FromRgb(0x8E, 0x8E, 0x98);

    private static readonly (double Seconds, Action<DrawingContext, double> Draw)[] Scenes =
        [(7.9, CatWalks), (7, CatSleeps), (7.5, Robot), (7, Circuit), (7, Rocket), (7.6, Snake)];

    private int _scene = -1;
    private double _time;
    private TimeSpan _lastFrame, _lastDrawn;

    public StandbyScene() => (Width, Height, IsHitTestVisible) = (W, H, false);

    public static int Count => Scenes.Length;
    public bool IsPlaying { get; private set; }
    public event Action? Finished;

    public void Play(int scene)
    {
        Stop();
        (_scene, _time, _lastFrame, _lastDrawn) = (scene, 0, TimeSpan.Zero, TimeSpan.Zero);
        IsPlaying = true;
        CompositionTarget.Rendering += OnFrame;
        InvalidateVisual();
    }

    /// <summary>Freezes the picture, which stays while the island fades it out.</summary>
    public void Stop()
    {
        if (!IsPlaying)
            return;
        IsPlaying = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    /// <summary>For the snapshot renderer.</summary>
    internal void ShowAt(int scene, double part)
    {
        (_scene, _time) = (scene, part * Scenes[scene].Seconds);
        InvalidateVisual();
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (_lastFrame == TimeSpan.Zero)
            _lastFrame = _lastDrawn = now;
        _time += Math.Min((now - _lastFrame).TotalSeconds, 0.1);
        _lastFrame = now;
        if (_time >= Scenes[_scene].Seconds)
        {
            Stop();
            Finished?.Invoke();
            return;
        }
        if ((now - _lastDrawn).TotalSeconds < FrameTime * 0.9)
            return;
        _lastDrawn = now;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_scene >= 0)
            Scenes[_scene].Draw(dc, _time);
    }

    // ---- Helpers ---------------------------------------------------------

    private static double Ease(double t, double from, double to)
    {
        var x = Math.Clamp((t - from) / (to - from), 0, 1);
        return x * x * (3 - 2 * x);
    }

    private static Brush Fill(Color color, double opacity = 1) => new SolidColorBrush(color) { Opacity = Math.Clamp(opacity, 0, 1) };

    private static Pen Line(Color color, double width, double opacity = 1) =>
        new(Fill(color, opacity), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };

    private static void Dot(DrawingContext dc, Brush brush, double x, double y, double r) => dc.DrawEllipse(brush, null, new Point(x, y), r, r);

    private static Geometry Path(string data) => Geometry.Parse(data);

    private static bool Blinks(double t, params double[] at) => at.Any(b => t >= b && t < b + 0.14);

    // ---- Cat -------------------------------------------------------------

    /// <param name="look">0 looks ahead, 1 looks at the person.</param>
    private static void CatHead(DrawingContext dc, double x, double y, double look, bool closed)
    {
        var fur = Fill(White);
        dc.PushTransform(new TranslateTransform(x, y));
        dc.DrawGeometry(fur, Line(White, 1), Path("M-5,-1 L-4.6,-7.2 L-1,-4.6 Z M5,-1 L4.6,-7.2 L1,-4.6 Z"));
        dc.DrawGeometry(Fill(Pink), null, Path("M-4,-3.6 L-3.8,-5.8 L-2.2,-4.6 Z M4,-3.6 L3.8,-5.8 L2.2,-4.6 Z"));
        dc.DrawEllipse(fur, null, new Point(0, 0), 5.8, 5);
        var shift = 1.5 * (1 - look);
        foreach (var eye in new[] { -2.3, 2.3 })
        {
            if (closed)
                dc.DrawLine(Line(Dark, 1), new Point(eye + shift - 1, 0), new Point(eye + shift + 1, 0));
            else
                dc.DrawEllipse(Fill(Dark), null, new Point(eye + shift, -0.2), 0.95, 1.3);
        }
        dc.DrawEllipse(Fill(Pink), null, new Point(shift, 1.9), 0.9, 0.65);
        dc.Pop();
    }

    private static void CatWalks(DrawingContext dc, double t)
    {
        // Follows a ball of yarn, stops to look at you, then gives it a push and runs after it.
        var x = -24 + 76 * Ease(t, 0, 2.8) + 118 * Ease(t, 5.7, 8.2);
        var ball = 4 + 76 * Ease(t, 0, 2.6) + 125 * Ease(t, 5.5, 7.6);
        var speed = (Ease(t, 0, 2.8) is > 0.02 and < 0.98) || t > 5.8 ? 1 : 0;
        var look = Ease(t, 3, 3.4) - Ease(t, 5, 5.4);

        dc.PushTransform(new RotateTransform(ball * 9, ball, Floor - 4));
        Dot(dc, Fill(Orange), ball, Floor - 4, 4.4);
        var thread = Line(Dark, 0.7, 0.55);
        dc.DrawGeometry(null, thread, Path(FormattableString.Invariant($"M{ball - 3.6},{Floor - 5.5} Q{ball},{Floor - 2.5} {ball + 3.7},{Floor - 5.2} M{ball - 3},{Floor - 1.6} Q{ball + 1},{Floor - 4.4} {ball + 1.6},{Floor - 8}")));
        dc.Pop();

        var bob = speed * Math.Abs(Math.Sin(t * 9)) * 0.9;
        var y = Floor - 9 - bob;
        var tail = Math.Sin(t * (speed > 0 ? 5 : 3)) * 3;
        dc.DrawGeometry(null, Line(White, 2.4), Path(FormattableString.Invariant($"M{x - 7},{y} C{x - 13},{y} {x - 11 + tail / 2},{y - 8} {x - 14 + tail},{y - 11}")));
        for (var leg = 0; leg < 4; leg++)
        {
            var hip = x + (leg < 2 ? -6 : 5) + leg % 2 * 2;
            var swing = speed * Math.Sin(t * 9 + (leg is 0 or 3 ? 0 : Math.PI)) * 3.2;
            // One paw pushes the ball.
            if (leg == 3)
                swing += 6 * (Ease(t, 5.2, 5.45) - Ease(t, 5.55, 5.8));
            dc.DrawLine(Line(leg % 2 == 0 ? Color.FromRgb(0xC9, 0xC9, 0xD2) : White, 2.4), new Point(hip, y + 2), new Point(hip + swing, Floor - 1.2 - Math.Max(0, swing) * 0.3));
        }
        dc.DrawRoundedRectangle(Fill(White), null, new Rect(x - 9, y - 4, 19, 8.4), 4.2, 4.2);
        CatHead(dc, x + 11.5, y - 4.5, look, Blinks(t, 1.6, 3.8, 4.4));
        if (t is > 3.7 and < 5.2)
            Heart(dc, x + 21, y - 10 - 3 * Ease(t, 3.7, 5.2), Ease(t, 3.7, 4) * (1 - Ease(t, 4.8, 5.2)));
    }

    private static void Heart(DrawingContext dc, double x, double y, double size)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new ScaleTransform(size, size));
        dc.DrawGeometry(Fill(Pink), null, Path("M0,3.4 C-6,-0.8 -2.6,-4.4 0,-1.7 C2.6,-4.4 6,-0.8 0,3.4 Z"));
        dc.Pop();
        dc.Pop();
    }

    private static void CatSleeps(DrawingContext dc, double t)
    {
        var breath = Math.Sin(t * 2.1) * 0.7;
        dc.DrawRoundedRectangle(Fill(Cyan, 0.55), null, new Rect(40, Floor - 3.4, 44, 5), 2.5, 2.5);
        dc.DrawGeometry(Fill(White), null, Path(FormattableString.Invariant(
            $"M45,{Floor - 3} C43,{Floor - 15 - breath} 57,{Floor - 18 - breath} 66,{Floor - 15 - breath} C76,{Floor - 13} 79,{Floor - 7} 77,{Floor - 3} Z")));
        var flick = t is > 4.6 and < 5.4 ? Math.Sin((t - 4.6) * 16) * 2.4 : 0;
        dc.DrawGeometry(null, Line(Color.FromRgb(0xC9, 0xC9, 0xD2), 2.4), Path(FormattableString.Invariant($"M76,{Floor - 5} C80,{Floor - 2.5} 68,{Floor - 2} 62,{Floor - 4.4 - Math.Abs(flick)}")));
        CatHead(dc, 50, Floor - 7.5 + breath * 0.3, 0.6, !(t is > 4.8 and < 5.3));
        for (var i = 0; i < 3; i++)
        {
            var life = (t / 2.7 + i / 3.0) % 1;
            var size = 1.3 + 1.7 * life;
            dc.PushTransform(new TranslateTransform(58 + 34 * life, 13 - 7 * life + Math.Sin(life * 9) * 1.2));
            dc.DrawGeometry(null, Line(Cyan, 1.2, Math.Sin(life * Math.PI)), new PathGeometry([new PathFigure(new Point(-size, -size),
                [new PolyLineSegment([new Point(size, -size), new Point(-size, size), new Point(size, size)], true)], false)]));
            dc.Pop();
        }
    }

    // ---- Technology ------------------------------------------------------

    private static void Robot(DrawingContext dc, double t)
    {
        const double x = W / 2;
        var y = 21 + 32 * (1 - Ease(t, 0.1, 0.9)) + 32 * Ease(t, 6.8, 7.4) + Math.Sin(t * 3) * 0.6;
        var look = -4 * Ease(t, 1.4, 1.7) + 8 * Ease(t, 2.5, 2.9) - 4 * Ease(t, 3.7, 4);
        var happy = t is > 4.2 and < 6.7;
        var glow = 0.5 + 0.5 * Math.Sin(t * 6);

        dc.DrawLine(Line(Gray, 1.6), new Point(x, y - 9), new Point(x, y - 13));
        Dot(dc, Fill(Orange, 0.25 * glow), x, y - 14.5, 4.5);
        Dot(dc, Fill(Orange, 0.6 + 0.4 * glow), x, y - 14.5, 2);

        // One hand waves while it is happy.
        var wave = happy ? Math.Sin(t * 11) * 3 : 0;
        var up = Ease(t, 4.2, 4.5) - Ease(t, 6.4, 6.7);
        dc.DrawLine(Line(Gray, 2.6), new Point(x - 17, y + 4), new Point(x - 22, y + 8));
        dc.DrawLine(Line(Gray, 2.6), new Point(x + 17, y + 4), new Point(x + 22 + wave * up, y + 8 - 15 * up));
        Dot(dc, Fill(White), x - 22, y + 8, 2.4);
        Dot(dc, Fill(White), x + 22 + wave * up, y + 8 - 15 * up, 2.4);

        dc.DrawRoundedRectangle(Fill(Gray), null, new Rect(x - 18, y - 3, 36, 7), 2.5, 2.5);
        dc.DrawRoundedRectangle(Fill(White), null, new Rect(x - 16, y - 9.5, 32, 21), 7, 7);
        dc.DrawRoundedRectangle(Fill(Dark), null, new Rect(x - 12.5, y - 6, 25, 13.5), 5, 5);
        foreach (var side in new[] { -5.0, 5.0 })
        {
            var eye = new Point(x + side + look * 0.7, y - 0.2);
            if (happy)
                dc.DrawGeometry(null, Line(Cyan, 1.8), Path(FormattableString.Invariant($"M{eye.X - 2.6},{eye.Y + 1.2} Q{eye.X},{eye.Y - 3.6} {eye.X + 2.6},{eye.Y + 1.2}")));
            else if (Blinks(t, 1.1, 2.1, 3.3))
                dc.DrawLine(Line(Cyan, 1.5), new Point(eye.X - 2, eye.Y), new Point(eye.X + 2, eye.Y));
            else
                dc.DrawEllipse(Fill(Cyan), null, eye, 2.1, 2.9);
        }
        if (happy)
            dc.DrawGeometry(null, Line(Cyan, 1.3), Path(FormattableString.Invariant($"M{x - 2},{y + 3.6} Q{x},{y + 5.6} {x + 2},{y + 3.6}")));
    }

    private static readonly (Color Color, Point[] Points)[] Traces =
    [
        (Cyan, [new(53, 14), new(38, 14), new(32, 8), new(14, 8)]), (Green, [new(53, 18), new(10, 18)]), (Orange, [new(53, 22), new(38, 22), new(32, 28), new(16, 28)]),
        (Orange, [new(79, 14), new(94, 14), new(100, 8), new(118, 8)]), (Cyan, [new(79, 18), new(122, 18)]), (Green, [new(79, 22), new(94, 22), new(100, 28), new(116, 28)])
    ];

    private static void Circuit(DrawingContext dc, double t)
    {
        for (var i = 0; i < Traces.Length; i++)
        {
            var (color, points) = Traces[i];
            var drawn = Ease(t, 0.3 + i * 0.12, 1.3 + i * 0.12);
            var end = points[0];
            for (var p = 1; p <= 40 * drawn; p++)
            {
                var next = Along(points, p / 40.0);
                dc.DrawLine(Line(color, 1.3, 0.35), end, next);
                end = next;
            }
            if (drawn < 1)
                continue;
            dc.DrawEllipse(null, Line(color, 1.2, 0.8), end, 2, 2);
            // Signals run out to one side and in from the other.
            for (var s = 0; s < 2; s++)
            {
                var part = ((t * 0.75 + i * 0.29 + s * 0.5) % 1 + 1) % 1;
                for (var trail = 0; trail < 5; trail++)
                {
                    var at = part - trail * 0.035;
                    if (at < 0) break;
                    var point = Along(points, i < 3 ? 1 - at : at);
                    Dot(dc, Fill(color, 1 - trail * 0.2), point.X, point.Y, 1.9 - trail * 0.25);
                }
            }
        }
        var pulse = 0.5 + 0.5 * Math.Sin(t * 5);
        dc.DrawRoundedRectangle(Fill(Dark), Line(White, 1.4), new Rect(53, 7.5, 26, 21), 4, 4);
        dc.DrawRoundedRectangle(Fill(Cyan, 0.25 + 0.6 * pulse), null, new Rect(59.5, 13, 13, 10), 2.5, 2.5);
        for (var pin = 58; pin <= 74; pin += 4)
        {
            dc.DrawLine(Line(White, 1.2, 0.7), new Point(pin, 5), new Point(pin, 7));
            dc.DrawLine(Line(White, 1.2, 0.7), new Point(pin, 29), new Point(pin, 31));
        }
    }

    private static Point Along(Point[] points, double part)
    {
        var left = part * points.Zip(points.Skip(1), (a, b) => (b - a).Length).Sum();
        for (var i = 1; i < points.Length; i++)
        {
            var step = points[i] - points[i - 1];
            if (left <= step.Length || i == points.Length - 1)
                return points[i - 1] + step * Math.Min(1, left / step.Length);
            left -= step.Length;
        }
        return points[^1];
    }

    private static void Rocket(DrawingContext dc, double t)
    {
        for (var i = 0; i < 16; i++)
        {
            var depth = 0.4 + i * 37 % 10 / 10.0;
            var starX = W + 8 - (i * 53 + t * 62 * depth) % (W + 16);
            var starY = 4 + i * 17 % 29;
            dc.DrawLine(Line(White, 0.9 + depth * 0.4, 0.25 + 0.45 * depth), new Point(starX, starY), new Point(starX + 5 * depth * depth, starY));
        }
        // A planet drifts by, and the rocket speeds off at the end.
        var planet = W + 14 - t * 24;
        Dot(dc, Fill(Color.FromRgb(0xBF, 0x8C, 0xFF)), planet, 13, 6);
        dc.PushTransform(new RotateTransform(-18, planet, 13));
        dc.DrawEllipse(null, Line(Orange, 1.3, 0.9), new Point(planet, 13), 10, 2.6);
        dc.Pop();

        var x = -24 + 82 * Ease(t, 0, 1.8) + 110 * Ease(t, 5.6, 6.9);
        var y = 19 + Math.Sin(t * 2.2) * 4.5;
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new RotateTransform(Math.Cos(t * 2.2) * 9));
        var flame = 7 + 3 * Math.Sin(t * 41) + 2 * Math.Sin(t * 27) + 6 * Ease(t, 5.4, 5.9);
        dc.DrawGeometry(Fill(Orange), null, Path(FormattableString.Invariant($"M-9,-3 Q{-9 - flame},0 -9,3 Z")));
        dc.DrawGeometry(Fill(Color.FromRgb(0xFF, 0xE0, 0x8A)), null, Path(FormattableString.Invariant($"M-9,-1.6 Q{-9 - flame * 0.55},0 -9,1.6 Z")));
        dc.DrawGeometry(Fill(Color.FromRgb(0xFF, 0x69, 0x61)), null, Path("M-9,-4 L-12,-8.5 L-3,-5 Z M-9,4 L-12,8.5 L-3,5 Z"));
        dc.DrawGeometry(Fill(White), null, Path("M-9,-4.4 C-2,-6.6 7,-6 13,0 C7,6 -2,6.6 -9,4.4 Z"));
        dc.DrawEllipse(Fill(Cyan), Line(Gray, 1), new Point(3.6, 0), 2.4, 2.4);
        dc.Pop();
        dc.Pop();
    }

    private static readonly Point[] SnakePath =
        [new(-34, 10), new(38, 10), new(38, 26), new(62, 26), new(62, 10), new(90, 10), new(90, 22), new(112, 22), new(112, 14), new(172, 14)];
    private static readonly double[] Dots = [0.2, 0.31, 0.39, 0.47, 0.56, 0.65, 0.74];

    private static void Snake(DrawingContext dc, double t)
    {
        const double cell = 4;
        var length = SnakePath.Zip(SnakePath.Skip(1), (a, b) => (b - a).Length).Sum();
        var head = Math.Floor(t / 7.4 * length / cell) * cell; // Moves cell by cell, like on an old phone.
        foreach (var dot in Dots)
        {
            var at = Math.Round(dot * length / cell) * cell;
            if (at <= head) continue;
            var p = Along(SnakePath, at / length);
            Dot(dc, Fill(Orange, 0.75 + 0.25 * Math.Sin(t * 8 + at)), p.X, p.Y, 1.8);
        }
        var size = 6 + Dots.Count(d => Math.Round(d * length / cell) * cell <= head);
        for (var i = size - 1; i >= 0; i--)
        {
            var at = head - i * cell;
            if (at < 0) continue;
            var p = Along(SnakePath, Math.Min(1, at / length));
            dc.DrawRoundedRectangle(Fill(Green, i == 0 ? 1 : 0.9 - 0.5 * i / size), null, new Rect(p.X - 1.8, p.Y - 1.8, 3.6, 3.6), 0.8, 0.8);
        }
        var front = Along(SnakePath, Math.Min(1, head / length));
        Dot(dc, Fill(Dark), front.X + 0.3, front.Y - 0.5, 0.8);
    }
}
