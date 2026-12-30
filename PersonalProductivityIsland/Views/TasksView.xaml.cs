using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using PersonalProductivityIsland.Models;
using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Views;

/// <summary>A class, not a record: equal rows would make screen readers keep using the previous, removed row.</summary>
public sealed class TaskRow(long id, string title, string due, bool isDone, bool isLate)
{
    public long Id => id;
    public string Title => title;
    public string Due => due;
    public bool IsDone => isDone;
    public bool IsLate => isLate;
    public override string ToString() => $"{title}, {due}";
}

public partial class TasksView : UserControl
{
    private const double HeaderHeight = 103;
    private const double ListMargin = 8;
    private const double PickerHeight = 252;
    private const double RowHeight = 46;
    private const int MaxVisibleRows = 5;
    private const int CalendarCells = 42;
    private static readonly TimeSpan EndOfDay = new(23, 59, 0);
    private static readonly TimeSpan TimeStep = TimeSpan.FromMinutes(15);

    private DateTime _day = DateTime.Today;
    private DateTime _month;
    private TimeSpan _time = EndOfDay;
    private ParsedDeadline? _typed;
    private Repeat _repeat;
    /// <summary>The task being changed, or null while a new one is written.</summary>
    private TaskItem? _editing;
    private bool _writingTime;
    private bool _pickerPinned;
    private int _wheel;

    public event Action? Changed;
    public IReadOnlyList<TaskItem> Tasks { get; private set; } = [];

    public TasksView()
    {
        InitializeComponent();
        foreach (var name in new[] { "Sen", "Sel", "Rab", "Kam", "Jum", "Sab", "Min" })
            WeekDays.Children.Add(new TextBlock { Text = name, Style = (Style)FindResource("Soft"), FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        for (var i = 0; i < CalendarCells; i++)
        {
            var cell = new RadioButton { GroupName = "day", Margin = new Thickness(1), Style = (Style)FindResource("Chip"), Background = Brushes.Transparent };
            cell.Click += (_, _) =>
            {
                var day = (DateTime)cell.Tag;
                _repeat = _repeat.MovedTo(day);
                SetDeadline(day, day + _time > DateTime.Now ? _time : EndOfDay);
            };
            Days.Children.Add(cell);
        }

        Add.Click += (_, _) => AddTask();
        for (var i = 0; i < 5; i++)
        {
            var chip = new RadioButton { GroupName = "repeat", Margin = new Thickness(i == 0 ? 0 : 5, 0, 0, 0), Padding = new Thickness(9, 0, 9, 0), Style = (Style)FindResource("Chip") };
            chip.Click += (_, _) => SetRepeat((Repeat)chip.Tag);
            Repeats.Children.Add(chip);
        }
        TogglePicker.Click += (_, _) =>
        {
            if (_editing is not null) { StopWriting(); return; }
            _pickerPinned = Picker.Visibility != Visibility.Visible;
            ShowPicker(_pickerPinned);
        };
        MonthBack.Click += (_, _) => MoveMonth(-1);
        MonthForward.Click += (_, _) => MoveMonth(1);
        Calendar.MouseWheel += (_, e) => { MoveMonth(-Notches(e)); e.Handled = true; };
        Dial.TimeChanged += time => { _time = time; ShowTime(); };
        Dial.Released += KeepAhead;
        Dial.MouseWheel += (_, e) => { StepTime(Notches(e)); e.Handled = true; };
        HalfDay.Click += (_, _) =>
        {
            var time = OtherHalf(_time);
            SetDeadline(_day + time > DateTime.Now ? _day : NextDay(time), time);
        };
        NewTitle.KeyDown += OnEnter;
        NewTitle.TextChanged += (_, _) => ReadTitle();
        Time.KeyDown += OnEnter;
        Time.TextChanged += (_, _) => ReadTime();
        Time.PreviewMouseWheel += (_, e) => { StepTime(Notches(e)); e.Handled = true; };
        Time.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Up or Key.Down)) return;
            StepTime(e.Key == Key.Up ? 1 : -1);
            e.Handled = true;
        };
        Time.GotKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(Time.SelectAll);
        Time.LostKeyboardFocus += (_, _) =>
        {
            if (DeadlineParser.ParseTime(Time.Text) is not null)
                ShowDeadline(); // "1730" becomes "17:30". An invalid time stays visible, in red.
        };
        IsVisibleChanged += (_, _) => { if (IsVisible && (_editing is not null || NewTitle.Text.Length == 0)) StopWriting(); };
        ResetDeadline();
    }

    public void FocusInput() => NewTitle.Focus();

    public void Reload()
    {
        Tasks = LocalDatabase.GetTasks();
        var now = DateTime.Now;
        Items.ItemsSource = Tasks.Select(t =>
        {
            var late = !t.IsDone && t.Deadline < now;
            var due = $"{DayName(t.Deadline.Date)}, {t.Deadline:HH:mm}";
            var snoozed = late && t.SnoozedUntil > now;
            var text = snoozed ? $"Ditunda sampai {t.SnoozedUntil:HH:mm}" : late ? $"Terlambat, {due.ToLower(MainWindow.Indonesian)}" : due;
            return new TaskRow(t.Id, t.Title, text + RepeatSuffix(t.Repeat), t.IsDone, late && !snoozed);
        }).ToList();
        ShowSummary();
        ShowPicker(Picker.Visibility == Visibility.Visible);
    }

    /// <summary>Swaps the list for the calendar and clock, and resizes the island to fit.</summary>
    private void ShowPicker(bool show)
    {
        if (show && IsVisible && Picker.Visibility != Visibility.Visible)
            Picker.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        Picker.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        List.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        Empty.Visibility = !show && Tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Height = HeaderHeight + (show ? PickerHeight : Math.Clamp(Tasks.Count, 1, MaxVisibleRows) * RowHeight + ListMargin);
        Changed?.Invoke();
    }

    public void Complete(long id)
    {
        // A repeating task moves on to its next day instead of being finished.
        if (Tasks.FirstOrDefault(t => t.Id == id) is { Repeat.IsNever: false } task)
            LocalDatabase.UpdateTask(id, task.Title, task.Repeat.After(task.Deadline, DateTime.Now), false, task.Repeat);
        else
            LocalDatabase.SetTaskDone(id, true);
        Reload();
    }

    public void Snooze(long id, TimeSpan delay)
    {
        LocalDatabase.SnoozeTask(id, DateTime.Now + delay);
        Reload();
    }

    private void Edit(TaskItem task)
    {
        _editing = task;
        NewTitle.Text = task.Title;
        // A day or time that is part of the saved title must not replace the saved deadline.
        _typed = DeadlineParser.Parse(task.Title, DateTime.Now);
        Add.Content = "Simpan";
        TogglePicker.Content = "\uE711";
        TogglePicker.ToolTip = "Batal mengubah";
        AutomationProperties.SetName(TogglePicker, "Batal mengubah");
        ResetDeadline();
        ShowPicker(true);
        NewTitle.Focus();
        NewTitle.CaretIndex = NewTitle.Text.Length;
    }

    /// <summary>Goes back to the list with an empty field.</summary>
    private void StopWriting()
    {
        _editing = null;
        _pickerPinned = false;
        Add.Content = "Tambah";
        TogglePicker.Content = "\uE787";
        TogglePicker.ToolTip = "Pilih tanggal dan jam";
        AutomationProperties.SetName(TogglePicker, "Pilih tanggal dan jam");
        NewTitle.Clear();
        ResetDeadline();
        ShowPicker(false);
    }

    private void OnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        AddTask();
        e.Handled = true;
    }

    private void AddTask()
    {
        var title = (_typed is null || NewTitle.Text == _editing?.Title ? NewTitle.Text : _typed.Title).Trim();
        if (title.Length == 0)
        {
            NewTitle.Focus();
            return;
        }
        if (DeadlineParser.ParseTime(Time.Text) is null)
        {
            Time.Focus();
            return;
        }
        var deadline = _day + _time;
        if (_editing is { } task) // Moving a finished task to a later moment reopens it.
            LocalDatabase.UpdateTask(task.Id, title, deadline, task.IsDone && (deadline == task.Deadline || deadline <= DateTime.Now), _repeat);
        else
            LocalDatabase.AddTask(title, deadline, _repeat);
        StopWriting();
        NewTitle.Focus();
        Reload();
    }

    // ---- Deadline ----

    /// <summary>Where the choices start: the saved deadline while editing, otherwise the end of today.</summary>
    private void ResetDeadline()
    {
        _repeat = _editing?.Repeat ?? Repeat.Never;
        SetDeadline(_editing?.Deadline.Date ?? DateTime.Today, _editing?.Deadline.TimeOfDay ?? EndOfDay);
    }

    private void SetDeadline(DateTime day, TimeSpan time)
    {
        _day = day;
        _time = time;
        _month = new DateTime(day.Year, day.Month, 1);
        ShowDeadline();
    }

    /// <summary>Follows a day or time typed in the title. Clicking a choice afterwards still wins.</summary>
    private void ReadTitle()
    {
        var parsed = DeadlineParser.Parse(NewTitle.Text, DateTime.Now);
        var changed = parsed.Day != _typed?.Day || parsed.Time != _typed?.Time || parsed.Repeat != (_typed?.Repeat ?? Repeat.Never);
        _typed = parsed;
        if (changed)
        {
            _repeat = parsed.Repeat.IsNever ? _editing?.Repeat ?? Repeat.Never : parsed.Repeat;
            if (parsed.Repeat.IsNever && parsed.Day is { } day)
                _repeat = _repeat.MovedTo(day);
            SetDeadline(parsed.Day ?? _editing?.Deadline.Date ?? DateTime.Today, parsed.Time ?? _editing?.Deadline.TimeOfDay ?? EndOfDay);
        }
        var writing = NewTitle.Text.Length > 0 || _pickerPinned || _editing is not null;
        if (writing != (Picker.Visibility == Visibility.Visible))
            ShowPicker(writing);
        ShowSummary();
    }

    private void ReadTime()
    {
        if (_writingTime)
            return;
        var time = DeadlineParser.ParseTime(Time.Text);
        if (time is null)
            Time.Foreground = (Brush)FindResource("Red");
        else
            Time.ClearValue(ForegroundProperty);
        if (time is not null)
        {
            _time = time.Value;
            ShowClock();
        }
        ShowSummary();
    }

    private void SetRepeat(Repeat repeat)
    {
        _repeat = repeat;
        SetDeadline(repeat.FirstFrom(_day, _time, DateTime.Now), _time);
    }

    private void ShowRepeats()
    {
        Repeat[] choices = [Repeat.Never, Repeat.Daily, Repeat.Workdays,
            _repeat.IsWeekly ? _repeat : Repeat.Weekly(_day.DayOfWeek), _repeat.IsMonthly ? _repeat : Repeat.Monthly(_day.Day)];
        for (var i = 0; i < choices.Length; i++)
        {
            var chip = (RadioButton)Repeats.Children[i];
            chip.Tag = choices[i];
            chip.Content = choices[i].Label;
            chip.IsChecked = choices[i] == _repeat;
        }
    }

    private static string RepeatSuffix(Repeat repeat) => repeat.IsNever ? "" : $" \u00B7 {repeat.Label.ToLower(MainWindow.Indonesian)}";

    /// <summary>A clock face does not say day or night, so a time that has passed means the next one.</summary>
    private void KeepAhead()
    {
        if (_day + _time > DateTime.Now)
            return;
        if (_day + OtherHalf(_time) > DateTime.Now)
            SetDeadline(_day, OtherHalf(_time));
        else
            SetDeadline(NextDay(_time), _time);
    }

    /// <summary>The next day on which the time is still ahead and the repetition, if any, applies.</summary>
    private DateTime NextDay(TimeSpan time) => _repeat.IsNever
        ? DateTime.Today.AddDays(DateTime.Today + time > DateTime.Now ? 0 : 1)
        : _repeat.FirstFrom(DateTime.Today, time, DateTime.Now);

    private static TimeSpan OtherHalf(TimeSpan time) => TimeSpan.FromMinutes((time.TotalMinutes + 12 * 60) % (24 * 60));

    /// <summary>Whole wheel notches. Touchpads send many small steps, which are added up first.</summary>
    private int Notches(MouseWheelEventArgs e)
    {
        _wheel += e.Delta;
        var notches = _wheel / Mouse.MouseWheelDeltaForOneLine;
        _wheel %= Mouse.MouseWheelDeltaForOneLine;
        return notches;
    }

    private void StepTime(int steps)
    {
        if (steps == 0)
            return;
        // Lands on whole quarters: 23:59 goes down to 23:45.
        var quarters = _time / TimeStep;
        var next = (steps > 0 ? Math.Floor(quarters) + steps : Math.Ceiling(quarters) + steps) * TimeStep;
        var day = TimeSpan.FromDays(1);
        SetDeadline(_day, next < TimeSpan.Zero ? next + day : next >= day ? next - day : next);
    }

    private void MoveMonth(int months)
    {
        var month = _month.AddMonths(months);
        if (months == 0 || month.AddMonths(1) <= DateTime.Today)
            return;
        _month = month;
        ShowCalendar();
    }

    private void ShowDeadline()
    {
        ShowCalendar();
        ShowRepeats();
        ShowTime();
    }

    private void ShowTime()
    {
        _writingTime = true;
        Time.Text = _time.ToString(@"hh\:mm");
        Time.ClearValue(ForegroundProperty);
        _writingTime = false;
        ShowClock();
        ShowSummary();
    }

    private void ShowClock()
    {
        Dial.Time = _time;
        HalfDay.Content = _time.Hours switch { < 4 => "Malam", < 11 => "Pagi", < 15 => "Siang", < 18 => "Sore", _ => "Malam" };
    }

    private void ShowCalendar()
    {
        var today = DateTime.Today;
        MonthName.Text = _month.ToString("MMMM yyyy", MainWindow.Indonesian);
        MonthBack.IsEnabled = _month > today;
        var busy = Tasks.Where(t => !t.IsDone).Select(t => t.Deadline.Date).ToHashSet();
        var first = _month.AddDays(-(((int)_month.DayOfWeek + 6) % 7)); // Weeks start on Monday.
        for (var i = 0; i < CalendarCells; i++)
        {
            var cell = (RadioButton)Days.Children[i];
            var day = first.AddDays(i);
            cell.Tag = day;
            cell.Visibility = day.Month == _month.Month ? Visibility.Visible : Visibility.Hidden;
            cell.IsEnabled = day >= today;
            cell.IsChecked = day == _day;
            if (day == today && day != _day)
                cell.Foreground = (Brush)FindResource("Orange");
            else
                cell.ClearValue(ForegroundProperty);

            var label = new Grid();
            label.Children.Add(new TextBlock { Text = day.Day.ToString(), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            if (busy.Contains(day)) // A dot marks days that already have an open task.
                label.Children.Add(new System.Windows.Shapes.Ellipse { Width = 3.5, Height = 3.5, Fill = (Brush)FindResource("Orange"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -4) });
            cell.Content = label;
            AutomationProperties.SetName(cell, day.ToString("dddd d MMMM", MainWindow.Indonesian));
        }
    }

    /// <summary>While a task is being written this shows its deadline, otherwise how many are open.</summary>
    private void ShowSummary()
    {
        var open = Tasks.Count(t => !t.IsDone);
        Summary.Text = NewTitle.Text.Trim().Length > 0 ? $"{DayName(_day)}, {_time:hh\\:mm}{RepeatSuffix(_repeat)}"
            : Tasks.Count == 0 ? "" : open == 0 ? "Semua selesai" : $"{open} belum selesai";
    }

    private static string DayName(DateTime day) => (day - DateTime.Today).Days switch
    {
        -1 => "Kemarin",
        0 => "Hari ini",
        1 => "Besok",
        _ => day.ToString("ddd d MMM", MainWindow.Indonesian)
    };

    private void Tick_Click(object sender, RoutedEventArgs e)
    {
        var box = (CheckBox)sender;
        var id = ((TaskRow)box.DataContext).Id;
        if (box.IsChecked == true)
        {
            Complete(id);
            return;
        }
        LocalDatabase.SetTaskDone(id, false);
        Reload();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        var id = ((TaskRow)((Button)sender).DataContext).Id;
        if (Tasks.FirstOrDefault(t => t.Id == id) is { } task)
            Edit(task);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        LocalDatabase.DeleteTask(((TaskRow)((Button)sender).DataContext).Id);
        Reload();
    }
}
