using System.Windows;
using System.Windows.Controls;
using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Views;

public partial class TimerView : UserControl
{
    private static readonly int[] PresetMinutes = [5, 15, 25, 45, 60];
    private FocusTimer _timer = null!;

    public TimerView() => InitializeComponent();

    public void Connect(FocusTimer timer, Action changed)
    {
        _timer = timer;
        foreach (var minutes in PresetMinutes)
        {
            var button = new Button
            {
                Content = $"{minutes} mnt", Margin = new Thickness(4, 0, 4, 0), Padding = new Thickness(0),
                Style = (Style)FindResource("Pill")
            };
            button.Click += (_, _) => { _timer.Start(TimeSpan.FromMinutes(minutes)); changed(); };
            Presets.Children.Add(button);
        }
        Pause.Click += (_, _) => { _timer.TogglePause(); changed(); };
        Stop.Click += (_, _) => { _timer.Stop(); changed(); };
    }

    public void Update()
    {
        Setup.Visibility = _timer.IsActive ? Visibility.Collapsed : Visibility.Visible;
        Running.Visibility = _timer.IsActive ? Visibility.Visible : Visibility.Collapsed;
        Ring.Fraction = _timer.Fraction;
        Clock.Text = _timer.Display;
        Pause.Content = _timer.IsPaused ? "\uF5B0" : "\uF8AE";
        Status.Text = _timer.IsPaused ? "Dijeda" : $"Selesai pukul {DateTime.Now + _timer.Remaining:HH:mm}";
    }
}
