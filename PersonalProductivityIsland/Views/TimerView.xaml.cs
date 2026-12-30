using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Views;

public partial class TimerView : UserControl
{
    private const double SetupHeight = 160, RunningHeight = 158, ContentWidth = 352;
    private const double SavedRow = 38, SavedRows = 2;

    private FocusTimer _timer = null!;
    private Action _changed = null!;
    private TimeSpan _duration = TimeSpan.FromMinutes(25);
    private bool _writing;

    public TimerView() => InitializeComponent();

    public void Connect(FocusTimer timer, Action changed)
    {
        _timer = timer;
        _changed = changed;
        if (timer.Total > TimeSpan.Zero)
            _duration = timer.Total; // Offers the last one again.

        Dial.DurationChanged += duration => Choose(duration, true);
        Time.TextChanged += (_, _) => { if (!_writing) Choose(DurationText.Parse(Time.Text), false); };
        Time.GotKeyboardFocus += (_, _) => Time.SelectAll();
        Time.LostKeyboardFocus += (_, _) => Choose(DurationText.Parse(Time.Text) ?? _duration, true);
        foreach (var field in new[] { Time, TimerName })
        {
            // The island does not take the keyboard from the current app until a field is clicked.
            field.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (field.IsKeyboardFocused)
                    return;
                Window.GetWindow(this)?.Activate();
                field.Focus();
                e.Handled = field == Time; // Keeps the whole time selected, ready to type over.
            };
            field.KeyDown += (_, e) => { if (e.Key == Key.Enter && Begin.IsEnabled) { StartChosen(); e.Handled = true; } };
        }

        Begin.Click += (_, _) => StartChosen();
        Keep.Click += (_, _) => SaveChosen();
        Pause.Click += (_, _) => { _timer.TogglePause(); changed(); };
        Stop.Click += (_, _) => { _timer.Stop(); changed(); };
        AddOne.Click += (_, _) => { _timer.Add(TimeSpan.FromMinutes(1)); changed(); };
        AddFive.Click += (_, _) => { _timer.Add(TimeSpan.FromMinutes(5)); changed(); };
        Restart.Click += (_, _) => { _timer.Start(_timer.Planned, _timer.Name); changed(); };

        Choose(_duration, true);
        ShowSaved();
    }

    /// <param name="duration">Null while the typed text is not a duration.</param>
    /// <param name="write">False while the user is typing, so the text is left alone.</param>
    private void Choose(TimeSpan? duration, bool write)
    {
        var isValid = duration > TimeSpan.Zero;
        Begin.IsEnabled = Keep.IsEnabled = isValid;
        Begin.Opacity = Keep.Opacity = isValid ? 1 : 0.4;
        if (isValid)
            _duration = duration!.Value;
        if (write)
        {
            _writing = true;
            Time.Text = DurationText.Clock(duration ?? _duration);
            _writing = false;
        }
        if (duration is { } chosen && Math.Abs((Dial.Duration - chosen).TotalSeconds) >= 1)
            Dial.Duration = chosen;
        ShowEnd();
    }

    private void ShowEnd() => EndsAt.Text = (DateTime.Now + _duration).ToString("HH:mm");

    private void StartChosen() => Start(_duration, TimerName.Text.Trim());

    private void Start(TimeSpan duration, string name)
    {
        Keyboard.ClearFocus();
        TimerName.Clear();
        _timer.Start(duration, name);
        Choose(duration, true);
        _changed();
    }

    private void SaveChosen()
    {
        var timer = new SavedTimer(TimerName.Text.Trim(), (int)_duration.TotalSeconds);
        SavedTimers.Add(timer);
        TimerName.Clear();
        ShowSaved();
        _changed();
        UpdateLayout();
        Saved.Children.OfType<FrameworkElement>().FirstOrDefault(item => timer.Equals(item.Tag))?.BringIntoView();
    }

    private void ShowSaved()
    {
        Saved.Children.Clear();
        foreach (var timer in SavedTimers.Load())
            Saved.Children.Add(MakeSaved(timer));
        Saved.Measure(new Size(ContentWidth, double.PositiveInfinity));
        SavedList.Height = Math.Clamp(Saved.DesiredSize.Height, 0, SavedRow * SavedRows);
        FitHeight();
    }

    private Grid MakeSaved(SavedTimer timer)
    {
        var length = DurationText.Label(timer.Duration);
        var text = new TextBlock { Text = timer.Name.Length > 0 ? $"{timer.Name} \u00B7 {length}" : length, MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis };
        var start = new Button { Content = text, Style = (Style)FindResource("Pill"), Height = 32, FontSize = 12.5, Padding = new Thickness(11, 0, 11, 0) };
        AutomationProperties.SetName(start, $"Mulai {text.Text}");
        start.Click += (_, _) => Start(timer.Duration, timer.Name);
        start.KeyDown += (_, e) => { if (e.Key == Key.Delete) Remove(); };

        // Appears on the corner while the pointer is over the timer.
        var remove = new Button
        {
            Content = "\uE711", Style = (Style)FindResource("Glyph"), Width = 18, Height = 18, FontSize = 8, Background = new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x60)),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -3, -4, 0),
            Focusable = false, Visibility = Visibility.Hidden, ToolTip = "Hapus dari daftar"
        };
        AutomationProperties.SetName(remove, $"Hapus {text.Text}");
        remove.Click += (_, _) => Remove();

        var item = new Grid { Tag = timer, Margin = new Thickness(0, 4, 6, 2), Background = Brushes.Transparent, Children = { start, remove } };
        item.MouseEnter += (_, _) => remove.Visibility = Visibility.Visible;
        item.MouseLeave += (_, _) => remove.Visibility = Visibility.Hidden;
        return item;

        void Remove()
        {
            SavedTimers.Remove(timer);
            ShowSaved();
            _changed();
        }
    }

    private void FitHeight() => Height = _timer.IsActive ? RunningHeight : SetupHeight + SavedList.Height;

    public void Update()
    {
        Setup.Visibility = _timer.IsActive ? Visibility.Collapsed : Visibility.Visible;
        Running.Visibility = _timer.IsActive ? Visibility.Visible : Visibility.Collapsed;
        FitHeight();
        ShowEnd();
        Ring.Fraction = _timer.Fraction;
        Clock.Text = _timer.Display;
        Pause.Content = _timer.IsPaused ? "\uF5B0" : "\uF8AE";
        var end = _timer.IsPaused ? "Dijeda" : $"Selesai pukul {DateTime.Now + _timer.Remaining:HH:mm}";
        Status.Text = _timer.Name.Length == 0 ? end : $"{(_timer.IsPaused ? end : end[^5..])} \u00B7 {_timer.Name}";
    }

#if DEBUG
    internal void PreviewSetup(string time, string name) { Time.Text = time; TimerName.Text = name; }
    internal void PreviewSave() => SaveChosen();
#endif
}
