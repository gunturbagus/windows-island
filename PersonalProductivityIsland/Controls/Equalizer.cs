using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Controls;

/// <summary>Five small bars that follow the real output level of the PC.</summary>
public sealed class Equalizer : FrameworkElement
{
    private const int Bars = 5;
    private static readonly double[] Weight = [0.55, 0.85, 1.0, 0.8, 0.5];

    private readonly double[] _levels = new double[Bars];
    private readonly DispatcherTimer _timer;
    private double _phase;
    private bool _isActive;
    private Brush _fill = Brushes.White;

    public Equalizer()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(66) };
        _timer.Tick += (_, _) => Step();
        IsVisibleChanged += (_, _) => UpdateTimer();
    }

    public Brush Fill { get => _fill; set { _fill = value; InvalidateVisual(); } }

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive == value)
                return;
            _isActive = value;
            UpdateTimer();
        }
    }

    private void UpdateTimer()
    {
        if (_isActive && IsVisible)
        {
            _timer.Start();
            return;
        }
        _timer.Stop();
        Array.Clear(_levels);
        InvalidateVisual();
    }

    private void Step()
    {
        _phase += 0.066;
        // Perceived loudness is closer to the square root of the peak.
        var level = Math.Sqrt(AudioMeter.GetPeak());
        var changed = false;
        for (var i = 0; i < Bars; i++)
        {
            var wobble = 0.65 + 0.35 * Math.Sin(_phase * (7 + i * 2.3) + i * 1.9);
            var target = level * Weight[i] * wobble;
            var next = _levels[i] + (target - _levels[i]) * (target > _levels[i] ? 0.7 : 0.4);
            changed |= Math.Abs(next - _levels[i]) > 0.01;
            _levels[i] = next;
        }
        if (changed)
            InvalidateVisual(); // Silence costs nothing.
    }

    protected override void OnRender(DrawingContext dc)
    {
        var slot = ActualWidth / Bars;
        var width = slot * 0.6;
        for (var i = 0; i < Bars; i++)
        {
            var height = width + (ActualHeight - width) * Math.Clamp(_levels[i], 0, 1);
            dc.DrawRoundedRectangle(_fill, null,
                new Rect(i * slot + (slot - width) / 2, (ActualHeight - height) / 2, width, height), width / 2, width / 2);
        }
    }
}
