using System.Diagnostics;
using System.Globalization;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using PersonalProductivityIsland.Models;
using PersonalProductivityIsland.Motion;
using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland;

public enum IslandPage { Media, Timer, Tasks, Notes, Shelf }

public partial class MainWindow : Window
{
    private enum Activity { None, Media, Timer, Deadline }

    private sealed record AlertContent(
        string Icon, Color Color, string Title, string Detail, double Seconds, string? ActionLabel = null, Action? Action = null,
        string? Sender = null, Action? Snooze = null);

    public static readonly CultureInfo Indonesian = CultureInfo.GetCultureInfo("id-ID");

    private const int HotkeyId = 0x41A3;
    private const uint HotkeyModifiers = 0x0001 | 0x0002 | 0x4000; // Alt, Ctrl, no repeat
    private const uint SpaceKey = 0x20;
    private const string AlignSetting = "island_align";

    private const double TopGap = 8;
    private const double SideGap = 8;
    private const double TextInset = 16;
    /// <summary>Where the island is attached, inside the window. It can grow a full page either way.</summary>
    private const double AnchorX = 430;
    private const double PillHeight = 36;
    private const double BubbleSize = 36;
    private const double BubbleGap = 7;
    private const double NavHeight = 60;
    private const double AlertWidth = 350, SnoozeAlertWidth = 420;
    private const string BrightnessIcon = "\uE706";
    private const double LevelBarWidth = 136;
    private const double DragThreshold = 5;
    private static readonly TimeSpan CollapseDelay = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan UntouchedDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SnoozeDelay = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan DeadlineNotice = TimeSpan.FromMinutes(60);

    private static readonly Color Orange = Color.FromRgb(0xFF, 0x9F, 0x0A);
    private static readonly Color Green = Color.FromRgb(0x30, 0xD1, 0x58);
    private static readonly Color Blue = Color.FromRgb(0x64, 0xD2, 0xFF);
    private static readonly Color Red = Color.FromRgb(0xFF, 0x69, 0x61);

    private readonly Spring _width = new(110);
    private readonly Spring _height = new(PillHeight);
    private readonly Spring _radius = new(PillHeight / 2);
    private readonly Spring _bubble = new(0);
    private readonly Spring _hover = new(0);
    private readonly Spring _level = new(0);
    /// <summary>0 is the left corner of the screen, 0.5 the middle, 1 the right corner.</summary>
    private readonly Spring _align = new(0.5);

    private readonly ContentLayer _compactLayer, _alertLayer, _navLayer, _dateLayer, _labelLayer, _levelLayer;
    private readonly Dictionary<IslandPage, ContentLayer> _pageLayers;

    private readonly MediaService _media;
    private readonly FocusTimer _timer = new();
    private readonly AppMessages _messages = new();
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _pointerWatch = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private readonly DispatcherTimer _alertTimer = new();
    private readonly DispatcherTimer _levelTimer = new() { Interval = TimeSpan.FromSeconds(1.6) };
    private readonly VolumeWatcher _volume;
    private BrightnessWatcher? _brightness;
    private bool _showsBrightness;
    private readonly List<AlertContent> _alerts = [];
    private readonly Stopwatch _outside = new();

    private NowPlaying? _nowPlaying;
    private readonly ImageBrush _glassBrush = new() { ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
    private GlassSampler? _glass;
    private Int32Rect _glassArea;
    private Rect _sampledArea = Rect.Empty;
    private TrayIcon? _tray;
    private AlertContent? _alert;
    private IslandPage _page = IslandPage.Media;
    private Activity _primary, _secondary;
    private bool _expanded, _hovering, _pointerEntered, _hiddenByUser, _animating;
    private TimeSpan _lastFrame;
    private DateTime _lastDeadlineCheck = DateTime.Now;
    private bool? _onPower;
    private readonly LowBattery _laptopBattery = new();
    private readonly HeadsetWatcher _headsets;
    private readonly WiredHeadsetWatcher _wiredHeadsets;
    private int _ticks;
    private IntPtr _hwnd;

    private NativeMethods.NativePoint _pressPoint;
    private double _grabOffset;
    private bool _pressed, _dragged;

    public MainWindow()
    {
        InitializeComponent();
        LocalDatabase.Initialize();

        _compactLayer = new ContentLayer(Compact);
        _alertLayer = new ContentLayer(Alert);
        _navLayer = new ContentLayer(Nav);
        _dateLayer = new ContentLayer(IdleDate);
        _labelLayer = new ContentLayer(HoverText);
        _levelLayer = new ContentLayer(Level);
        _pageLayers = new()
        {
            [IslandPage.Media] = new ContentLayer(Media),
            [IslandPage.Timer] = new ContentLayer(Timer),
            [IslandPage.Tasks] = new ContentLayer(Tasks),
            [IslandPage.Notes] = new ContentLayer(Notes),
            [IslandPage.Shelf] = new ContentLayer(Shelf)
        };

        _media = new MediaService(Dispatcher);
        _media.Changed += () => { _nowPlaying = _media.Current; Media.Update(_nowPlaying); Refresh(); };
        Media.Connect(_media);
        Media.Update(null);

        _timer.Restore();
        Timer.Connect(_timer, () => { Timer.Update(); Refresh(); });
        Timer.Update();

        Tasks.Reload();
        Tasks.Changed += Refresh;
        Notes.Load();
        Notes.Changed += Refresh;
        Shelf.Load();
        Shelf.Changed += Refresh;

        _clock.Tick += (_, _) => OnClock();
        _pointerWatch.Tick += (_, _) => WatchPointer();
        _alertTimer.Tick += (_, _) => DismissAlert();
        _volume = new VolumeWatcher(Dispatcher);
        _volume.Changed += ShowVolume;
        _headsets = new HeadsetWatcher(Dispatcher);
        _headsets.Connected += OnHeadsetConnected;
        _wiredHeadsets = new WiredHeadsetWatcher(Dispatcher);
        _wiredHeadsets.Connected += name => OnHeadsetConnected(name ?? "Headset kabel", null);
        _headsets.BatteryLow += (name, percent) => ShowLowBattery(name, percent);
        _levelTimer.Tick += (_, _) => { _levelTimer.Stop(); Refresh(); };

        Root.MouseEnter += (_, _) => SetHover(true);
        Root.MouseLeftButtonDown += OnPress;
        Root.MouseMove += OnDrag;
        Root.MouseLeftButtonUp += OnRelease;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Collapse(); e.Handled = true; } };
        Deactivated += (_, _) => Collapse();

        Refresh();
        SnapMotion();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.MakeOverlay(_hwnd);
        _glass = GlassSampler.TryCreate(_hwnd, Dispatcher, ShowGlass);
        if (_glass is not null)
            IsVisibleChanged += (_, _) => _glass.SetPaused(!IsVisible);
        HwndSource.FromHwnd(_hwnd)?.AddHook(OnMessage);
        NativeMethods.RegisterHotKey(_hwnd, HotkeyId, HotkeyModifiers, SpaceKey);
        PlaceWindow();
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        _tray = new TrayIcon(Expand, SetHiddenByUser, SetShowsMessages, Close);
        _messages.Received += OnMessageReceived;
        _ = _messages.ApplySettingsAsync();
        _headsets.Start();
        _wiredHeadsets.Start();
        _volume.FollowDevice();
        _brightness = new BrightnessWatcher(_hwnd);
        _brightness.Changed += ShowBrightness;
        _clock.Start();
        _ = _media.StartAsync();
    }

    protected override void OnClosed(EventArgs e)
    {
        Notes.SaveDraft();
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
        _tray?.Dispose();
        _volume.Dispose();
        _headsets.Dispose();
        _wiredHeadsets.Dispose();
        _brightness?.Dispose();
        _glass?.Dispose();
        base.OnClosed(e);
    }

    // ---- What to show ----------------------------------------------------

    private TaskItem? NextDeadline()
    {
        var now = DateTime.Now;
        return Tasks.Tasks.Where(t => !t.IsDone && t.RemindAt > now && t.RemindAt - now <= DeadlineNotice)
            .MinBy(t => t.RemindAt);
    }

    /// <summary>Recomputes activities, content and shape. Safe to call at any time.</summary>
    private void Refresh()
    {
        var active = new List<Activity>(3);
        if (_nowPlaying?.IsPlaying == true) active.Add(Activity.Media);
        if (_timer.IsActive) active.Add(Activity.Timer);
        if (NextDeadline() is not null) active.Add(Activity.Deadline);
        _primary = active.ElementAtOrDefault(0);
        _secondary = active.ElementAtOrDefault(1);

        UpdateCompact();
        UpdateBubble();

        _levelLayer.Show(ShowsLevel);
        _compactLayer.Show(_alert is null && !_expanded && !ShowsLevel);
        var compactHover = _alert is null && !_expanded && !ShowsLevel && _hovering;
        _dateLayer.Show(compactHover && _primary == Activity.None);
        _labelLayer.Show(compactHover && _primary != Activity.None);
        _alertLayer.Show(_alert is not null);
        _navLayer.Show(_expanded && _alert is null);
        foreach (var (page, layer) in _pageLayers)
            layer.Show(_expanded && _alert is null && page == _page);

        Highlight(NavMedia, IslandPage.Media);
        Highlight(NavTimer, IslandPage.Timer);
        Highlight(NavTasks, IslandPage.Tasks);
        Highlight(NavNotes, IslandPage.Notes);
        Highlight(NavShelf, IslandPage.Shelf);

        Retarget();
    }

    private void Highlight(Button button, IslandPage page) =>
        button.Foreground = (Brush)FindResource(page == _page ? "Ink" : "InkSoft");

    private void UpdateCompact()
    {
        var now = DateTime.Now;
        IdleTime.Visibility = Visible(_primary == Activity.None);
        IdleTime.Text = now.ToString("HH:mm");
        IdleDate.Text = now.ToString("dddd, d MMMM", Indonesian);
        CompactArt.Visibility = CompactBars.Visibility = Visible(_primary == Activity.Media);
        CompactRing.Visibility = CompactValue.Visibility = Visible(_primary is Activity.Timer or Activity.Deadline);
        CompactLeft.Visibility = CompactRight.Visibility = Visible(_primary != Activity.None);
        CompactBars.IsActive = _primary == Activity.Media;

        switch (_primary)
        {
            case Activity.Media:
                CompactArt.Background = ArtBrush();
                CompactBars.Fill = new SolidColorBrush(_nowPlaying!.Accent);
                SetLabel(_nowPlaying.Title);
                break;
            case Activity.Timer:
                ShowValue(_timer.Fraction, _timer.Display, Orange);
                SetLabel(_timer.IsPaused ? "Dijeda" : "Timer");
                break;
            case Activity.Deadline when NextDeadline() is { } task:
                ShowValue((task.RemindAt - now) / DeadlineNotice, MinutesLeft(task), Red);
                SetLabel(task.Title);
                break;
        }
    }

    private void SetLabel(string text) => HoverText.Text = text;

    private void ShowValue(double fraction, string text, Color color)
    {
        CompactRing.Color = color;
        CompactRing.Fraction = fraction;
        CompactValue.Text = text;
        CompactValue.Foreground = new SolidColorBrush(color);
    }

    private void UpdateBubble()
    {
        if (_secondary == Activity.None)
            return; // Keep the old content while the bubble slides away.

        BubbleArt.Visibility = Visible(_secondary == Activity.Media);
        BubbleRing.Visibility = Visible(_secondary != Activity.Media);
        if (_secondary == Activity.Media)
        {
            BubbleArt.Background = ArtBrush();
        }
        else if (_secondary == Activity.Timer)
        {
            BubbleRing.Color = Orange;
            BubbleRing.Fraction = _timer.Fraction;
        }
        else if (NextDeadline() is { } task)
        {
            BubbleRing.Color = Red;
            BubbleRing.Fraction = (task.RemindAt - DateTime.Now) / DeadlineNotice;
        }
    }

    private Brush ArtBrush() => _nowPlaying?.Art is { } art
        ? new ImageBrush(art) { Stretch = Stretch.UniformToFill }
        : (Brush)FindResource("FillHover");

    private static string MinutesLeft(TaskItem task) => $"{Math.Ceiling((task.RemindAt - DateTime.Now).TotalMinutes):0} mnt";
    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    // ---- Shape and motion ------------------------------------------------

    private void Retarget()
    {
        double w, h, r;
        if (_alert is not null)
            (w, h, r) = (Alert.Width, Alert.Height, Alert.Height / 2);
        else if (_expanded)
            (w, h, r) = (Media.Width, PageHeight() + NavHeight, 38);
        else if (ShowsLevel)
            (w, h, r) = (Level.Width, Level.Height, Level.Height / 2);
        else
        {
            w = (_primary, _hovering) switch
            {
                (Activity.None, false) => 84,
                (Activity.None, true) => 230,
                (_, true) => 300,
                (Activity.Media, _) => 176,
                _ => 160
            };
            h = _hovering ? PillHeight + 4 : PillHeight;
            r = h / 2;
        }

        // Opening is lively; closing settles faster and bounces less.
        var growing = h > _height.Value + 20;
        var (response, damping) = growing ? (0.44, 0.70) : (0.38, 0.80);
        _width.MoveTo(w, response, damping);
        _height.MoveTo(h, response, damping);
        _radius.MoveTo(r, response, 1);
        _hover.MoveTo(_hovering && !_expanded ? 1 : 0, 0.42, 0.9);
        _bubble.MoveTo(_secondary != Activity.None && !_expanded && !ShowsLevel && _alert is null ? 1 : 0, 0.42, 0.72);

        Animate();
    }

    private void Animate()
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            SnapMotion(); // Windows is set to reduce animations.
            return;
        }
        if (!_animating && !IsSettled())
        {
            _animating = true;
            _lastFrame = TimeSpan.Zero;
            CompositionTarget.Rendering += OnFrame;
        }
    }

    private double PageHeight() => _page switch
    {
        IslandPage.Media => Media.Height,
        IslandPage.Timer => Timer.Height,
        IslandPage.Tasks => Tasks.Height,
        IslandPage.Shelf => Shelf.Height,
        _ => Notes.Height
    };

    private IEnumerable<ContentLayer> Layers => _pageLayers.Values.Append(_compactLayer).Append(_alertLayer).Append(_navLayer).Append(_dateLayer).Append(_labelLayer).Append(_levelLayer);

    private bool IsSettled() =>
        _width.IsSettled && _height.IsSettled && _radius.IsSettled && _bubble.IsSettled && _hover.IsSettled && _level.IsSettled && _align.IsSettled
        && Layers.All(l => l.IsSettled);

    private void OnFrame(object? sender, EventArgs e)
    {
        var time = ((RenderingEventArgs)e).RenderingTime;
        if (time == _lastFrame)
            return; // WPF can raise this more than once per frame.
        // Capped so a stall does not make the island jump.
        var seconds = _lastFrame == TimeSpan.Zero ? 1.0 / 60 : Math.Min((time - _lastFrame).TotalSeconds, 1.0 / 20);
        _lastFrame = time;
        AdvanceMotion(seconds);

        if (IsSettled())
        {
            CompositionTarget.Rendering -= OnFrame;
            _animating = false;
            DrawShape(); // Shrinks the glass sample to the final size.
        }
    }

    internal void AdvanceMotion(double seconds)
    {
        _width.Advance(seconds, 0.05);
        _height.Advance(seconds, 0.05);
        _radius.Advance(seconds, 0.05);
        _bubble.Advance(seconds, 0.001);
        _hover.Advance(seconds, 0.001);
        _level.Advance(seconds, 0.001);
        _align.Advance(seconds, 0.0002);
        foreach (var layer in Layers)
            layer.Advance(seconds);
        DrawShape();
    }

    internal void SnapMotion()
    {
        foreach (var spring in new[] { _width, _height, _radius, _bubble, _hover, _level, _align })
            spring.Snap();
        foreach (var layer in Layers)
            layer.Snap();
        DrawShape();
    }

    /// <summary>Width of the island plus the bubble next to it.</summary>
    private double TotalWidth => Math.Max(_width.Value, 1) + _bubble.Value * (BubbleSize + BubbleGap);

    /// <summary>The island inside the window. In a corner it grows away from the screen edge.</summary>
    private Rect ShapeRect() =>
        new(AnchorX - _align.Value * TotalWidth, TopGap, Math.Max(_width.Value, 1), Math.Max(_height.Value, 1));

    private void DrawShape()
    {
        var rect = ShapeRect();
        var radius = Math.Min(_radius.Value, rect.Height / 2);
        var island = new RectangleGeometry(rect, radius, radius);
        Clipped.Clip = island;

        var b = _bubble.Value;
        var bubbleScale = 0.5 + 0.5 * b;
        var bubbleCenter = rect.Right - BubbleSize / 2 + b * (BubbleSize + BubbleGap);
        Geometry outline = island;
        if (b > 0.01)
        {
            // Merged into one outline, so the bubble appears to split off from the island.
            var r = BubbleSize / 2 * bubbleScale;
            outline = Geometry.Combine(island, new EllipseGeometry(new Point(bubbleCenter, TopGap + BubbleSize / 2), r, r), GeometryCombineMode.Union, null);
        }
        outline.Freeze();
        Shape.Data = Glass.Data = outline;

        // Content is laid out around the anchor and follows the middle of the island.
        ContentShift.X = rect.Left + rect.Width / 2 - AnchorX;
        Compact.Width = rect.Width;
        Compact.Height = Math.Min(rect.Height, PillHeight + 4);
        LevelFill.Width = LevelBarWidth * Math.Clamp(_level.Value, 0, 1);
        Nav.Margin = new Thickness(0, rect.Bottom - NavHeight + 6, 0, 0);
        IdleTimeShift.X = _hover.Value * Math.Max(0, rect.Width / 2 - TextInset - IdleTime.ActualWidth / 2);

        Bubble.Visibility = Visible(b > 0.01);
        BubbleScale.ScaleX = BubbleScale.ScaleY = bubbleScale;
        BubbleShift.X = bubbleCenter - AnchorX;

        var area = SystemParameters.WorkArea;
        var left = area.Left + SideGap + _align.Value * (area.Width - 2 * SideGap) - AnchorX;
        if (_hwnd != IntPtr.Zero && Math.Abs(Left - left) > 0.01)
        {
            Left = left;
            AlignGlass();
        }

        SampleGlass(left);
    }

    private void SampleGlass(double windowLeft)
    {
        if (_glass is null || _hwnd == IntPtr.Zero)
            return;
        var visible = ShapeRect();
        visible.Width = TotalWidth;
        visible.Offset(windowLeft, Top);
        if (_animating && _sampledArea.Contains(visible))
            return; // One sample lasts the whole movement; reading the screen every frame costs smoothness.

        // Covers where the island is heading, plus the bounce, so the glass is ready before it gets there.
        const double margin = 24;
        var width = Math.Max(TotalWidth, _width.Target + _bubble.Target * (BubbleSize + BubbleGap));
        var height = TopGap + Math.Max(_height.Value, _height.Target) + margin;
        _sampledArea = new Rect(windowLeft + AnchorX - _align.Value * width - margin, Top, width + 2 * margin, height);
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        _glass.SetArea(Rect.Transform(_sampledArea, new Matrix(dpi, 0, 0, dpi, 0, 0)));
    }

    /// <summary>Keeps the image lined up with the screen while the window moves.</summary>
    private void AlignGlass()
    {
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        _glassBrush.Viewport = new Rect(_glassArea.X / dpi - Left, _glassArea.Y / dpi - Top, _glassArea.Width / dpi, _glassArea.Height / dpi);
    }

    private void ShowGlass(BitmapSource image, Int32Rect area)
    {
        _glassArea = area;
        _glassBrush.ImageSource = image;
        AlignGlass();
        if (Glass.Fill is null)
        {
            Glass.Fill = _glassBrush;
            Shape.Fill = new SolidColorBrush(Color.FromArgb(0x38, 0x12, 0x12, 0x16));
        }
    }

    // ---- Interaction -----------------------------------------------------

    private void SetHover(bool hovering)
    {
        if (_hovering == hovering)
            return;
        _hovering = hovering;
        _outside.Reset();
        if (hovering)
            _pointerWatch.Start();
        Refresh();
    }

    /// <summary>
    /// Polls instead of relying on MouseLeave, which is unreliable when the shape
    /// shrinks away from under a pointer that is not moving.
    /// </summary>
    private void WatchPointer()
    {
        if (_pressed || Mouse.Captured is not null)
            return;
        if (_expanded && _animating)
        {
            // The edge is moving, so where the pointer is now says nothing about intent.
            _pointerEntered = false;
            _outside.Reset();
            return;
        }

        var area = ShapeRect();
        if (_bubble.Value > 0.5)
            area.Width += BubbleGap + BubbleSize;
        area.Inflate(4, 4);
        NativeMethods.GetCursorPos(out var cursor);
        if (area.Contains(PointFromScreen(new Point(cursor.X, cursor.Y))))
        {
            _outside.Reset();
            _pointerEntered = true;
            return;
        }

        if (!_expanded)
        {
            SetHover(false);
            if (_alert is null)
                _pointerWatch.Stop();
            return;
        }

        if (IsActive && Keyboard.FocusedElement is TextBox)
            return; // Still typing. Clicking elsewhere or pressing Esc closes it.
        _outside.Start();
        // Opened with the shortcut, or resized away from the pointer: leave time to reach it.
        if (_outside.Elapsed > (_pointerEntered ? CollapseDelay : UntouchedDelay))
            Collapse();
    }

    private void OnPress(object sender, MouseButtonEventArgs e)
    {
        if (_expanded || _alert is not null)
            return;
        _pressed = Root.CaptureMouse();
        _dragged = false;
        NativeMethods.GetCursorPos(out _pressPoint);
        _grabOffset = e.GetPosition(Root).X - ShapeRect().Left;
    }

    private void OnDrag(object sender, MouseEventArgs e)
    {
        if (!_pressed)
            return;
        NativeMethods.GetCursorPos(out var cursor);
        var moved = (cursor.X - _pressPoint.X) / VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (!_dragged && Math.Abs(moved) < DragThreshold)
            return;
        _dragged = true;
        var area = SystemParameters.WorkArea;
        var x = cursor.X / VisualTreeHelper.GetDpi(this).DpiScaleX - _grabOffset - area.Left - SideGap;
        _align.Set(Math.Clamp(x / Math.Max(1, area.Width - 2 * SideGap - TotalWidth), 0, 1));
        DrawShape();
    }

    private void OnRelease(object sender, MouseButtonEventArgs e)
    {
        if (!_pressed)
            return;
        _pressed = false;
        Root.ReleaseMouseCapture();

        if (_dragged)
        {
            // Snaps to the nearest corner, or to the middle.
            var target = Math.Round(_align.Value * 2) / 2;
            _align.MoveTo(target, 0.45, 0.72);
            Animate();
            LocalDatabase.SaveSetting(AlignSetting, target.ToString(CultureInfo.InvariantCulture));
            return;
        }

        var onBubble = _bubble.Value > 0.5 && e.GetPosition(Root).X > ShapeRect().Right;
        Open(PageFor(onBubble ? _secondary : _primary));
    }

    private IslandPage PageFor(Activity activity) => activity switch
    {
        Activity.Media => IslandPage.Media,
        Activity.Timer => IslandPage.Timer,
        Activity.Deadline => IslandPage.Tasks,
        _ => _page
    };

    private void Expand() => Open(PageFor(_primary));

    internal void Open(IslandPage page)
    {
        _alert = null;
        _alertTimer.Stop();
        _page = page;
        _expanded = true;
        _hovering = true;
        _outside.Reset();
        _pointerWatch.Start();
        if (page == IslandPage.Tasks)
            Tasks.Reload();
        if (page == IslandPage.Shelf)
            _ = Shelf.RemoveMissingAsync();
        Refresh();
        if (_hwnd == IntPtr.Zero)
            return;

        // Only pages with a text field take the keyboard away from the current app.
        if (page is IslandPage.Tasks or IslandPage.Notes)
        {
            Activate();
            Dispatcher.BeginInvoke(DispatcherPriority.Input, page == IslandPage.Tasks ? Tasks.FocusInput : Notes.FocusInput);
        }
        else if (IsActive)
        {
            Keyboard.ClearFocus();
        }
    }

    internal void Collapse()
    {
        if (!_expanded)
            return;
        _expanded = false;
        _hovering = false;
        _outside.Reset();
        _pointerWatch.Stop();
        Keyboard.ClearFocus();
        Notes.SaveDraft();
        Refresh();
        ShowNextAlert();
    }

    private void Nav_Click(object sender, RoutedEventArgs e) => Open(
        sender == NavMedia ? IslandPage.Media
        : sender == NavTimer ? IslandPage.Timer
        : sender == NavTasks ? IslandPage.Tasks
        : sender == NavShelf ? IslandPage.Shelf
        : IslandPage.Notes);

    private void WhatsApp_Click(object sender, RoutedEventArgs e)
    {
        Launcher.OpenWhatsApp();
        Collapse();
    }

    // ---- Files dragged onto the island -----------------------------------

    /// <summary>The shelf opens as soon as files are dragged over the island, whatever it was showing.</summary>
    private void Root_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            return; // Text, for example, goes to the text fields.
        e.Handled = true;
        // Never "move": the app the files come from would then delete them.
        e.Effects = Shelf.IsDraggingOut ? DragDropEffects.None
            : e.AllowedEffects.HasFlag(DragDropEffects.Copy) ? DragDropEffects.Copy
            : e.AllowedEffects & DragDropEffects.Link;
        if (e.Effects == DragDropEffects.None)
            return;
        if (!_expanded || _page != IslandPage.Shelf)
            Open(IslandPage.Shelf);
        Shelf.ShowDropTarget(true);
    }

    private void Root_DragLeave(object sender, DragEventArgs e) => Shelf.ShowDropTarget(false);

    private void Root_Drop(object sender, DragEventArgs e)
    {
        Shelf.ShowDropTarget(false);
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            return;
        Root_DragOver(sender, e);
        Shelf.ShowDropTarget(false);
        if (e.Effects != DragDropEffects.None && e.Data.GetData(DataFormats.FileDrop) is string[] files)
            Shelf.Add(files);
    }

    // ---- Alerts ----------------------------------------------------------

    private void Notify(AlertContent alert)
    {
        // A chatty sender updates one alert instead of queuing many.
        if (alert.Sender is not null)
        {
            _alerts.RemoveAll(a => a.Sender == alert.Sender);
            if (_alert?.Sender == alert.Sender)
            {
                ShowAlert(alert);
                return;
            }
        }
        _alerts.Add(alert);
        ShowNextAlert();
    }

    /// <summary>Alerts wait their turn, and never interrupt an open island.</summary>
    private void ShowNextAlert()
    {
        if (_alert is not null || _expanded || _alerts.Count == 0)
            return;
        var next = _alerts[0];
        _alerts.RemoveAt(0);
        ShowAlert(next);
    }

    private void ShowAlert(AlertContent next)
    {
        _alertTimer.Stop();
        _alert = next;
        AlertIcon.Text = next.Icon;
        AlertDisc.Background = new SolidColorBrush(next.Color);
        AlertTitle.Text = next.Title;
        AlertDetail.Text = next.Detail;
        AlertSnooze.Visibility = Visible(next.Snooze is not null);
        Alert.Width = next.Snooze is null ? AlertWidth : SnoozeAlertWidth;
        AlertAction.Content = next.ActionLabel;
        AlertAction.Visibility = Visible(next.ActionLabel is not null);
        _alertTimer.Interval = TimeSpan.FromSeconds(next.Seconds);
        _alertTimer.Start();
        Refresh();
    }

    private void DismissAlert()
    {
        _alertTimer.Stop();
        _alert = null;
        Refresh();
        ShowNextAlert();
    }

    /// <summary>A message opens from anywhere on the alert; other alerts only act on their button.</summary>
    private void Alert_Click(object sender, MouseButtonEventArgs e)
    {
        if (_alert?.Sender is not null)
            AlertAction_Click(sender, e);
    }

    private void OnMessageReceived(MessageSource source, string appId, string sender, string text) => Notify(new(
        source.Icon, source.Color, sender, text, 6, "Buka", () => source.Open(appId), $"{source.Name}/{sender}"));

    private async void SetShowsMessages(MessageSource source, bool show)
    {
        LocalDatabase.SaveSetting(source.SettingKey, show ? "on" : "off");
        var allowed = await _messages.ApplySettingsAsync();
        if (show && (!allowed || AppMessages.IsBlockedByWindows(source)))
            Notify(new(source.Icon, source.Color, $"Notifikasi {source.Name} mati", "Aktifkan di Setelan Windows", 12,
                "Buka", Launcher.OpenNotificationSettings));
    }

    private void AlertAction_Click(object sender, RoutedEventArgs e)
    {
        var action = _alert?.Action;
        DismissAlert();
        action?.Invoke();
    }

    private void AlertSnooze_Click(object sender, RoutedEventArgs e)
    {
        var snooze = _alert?.Snooze;
        DismissAlert();
        snooze?.Invoke();
    }

    // ---- Volume and brightness -------------------------------------------

    /// <summary>Shown for a moment after each change. An alert or an open island stays in front.</summary>
    private bool ShowsLevel => _levelTimer.IsEnabled && _alert is null && !_expanded;

    private void ShowVolume(double level, bool muted) => ShowLevel(
        muted ? "\uE74F" : level < 0.005 ? "\uE992" : level < 0.34 ? "\uE993" : level < 0.67 ? "\uE994" : "\uE995", level, muted);

    private void ShowBrightness(double level) => ShowLevel(BrightnessIcon, level);

    private void ShowLevel(string icon, double level, bool dimmed = false)
    {
        // Going from volume to brightness starts over; steps of the same one glide.
        var continues = ShowsLevel && _showsBrightness == (icon == BrightnessIcon);
        _showsBrightness = icon == BrightnessIcon;
        LevelIcon.Text = icon;
        LevelValue.Text = $"{level * 100:0}";
        LevelFill.Opacity = dimmed ? 0.35 : 1;
        _level.MoveTo(level, 0.22, 1);
        if (!continues)
            _level.Snap(); // The bar appears at the right place, then follows each step.
        _levelTimer.Stop();
        _levelTimer.Start();
        Refresh();
    }

    // ---- Clock -----------------------------------------------------------

    private void OnClock()
    {
        if (_timer.CheckFinished())
        {
            SystemSounds.Exclamation.Play();
            var total = _timer.Total;
            Notify(new("\uEA8F", Orange, "Waktu habis", $"Timer {total.TotalMinutes:0} menit selesai", 12,
                "Ulangi", () => { _timer.Start(total); Timer.Update(); Refresh(); }));
        }

        if (_expanded)
        {
            if (_page == IslandPage.Media) Media.Tick();
            if (_page == IslandPage.Timer) Timer.Update();
        }
        else if (_timer.IsActive)
        {
            UpdateCompact();
            UpdateBubble();
        }

        if (++_ticks % 4 != 0)
            return;

        CheckDeadlines();
        CheckPower();
        Refresh();
        if (_ticks % 8 == 0)
        {
            _media.Refresh(); // Catches players that do not announce a change.
            _volume.FollowDevice();
        }
        UpdateVisibility();
    }

    private void CheckDeadlines()
    {
        var now = DateTime.Now;
        foreach (var task in Tasks.Tasks.Where(t => !t.IsDone && t.RemindAt > _lastDeadlineCheck && t.RemindAt <= now).ToList())
        {
            SystemSounds.Asterisk.Play();
            Notify(new("\uEA8F", Red, task.Title, task.SnoozedUntil is null ? "Deadline sekarang" : $"Deadline {task.Deadline:HH:mm}", 12,
                "Selesai", () => Tasks.Complete(task.Id), Snooze: () => Tasks.Snooze(task.Id, SnoozeDelay)));
        }
        _lastDeadlineCheck = now;
    }

    private void CheckPower()
    {
        const byte noBattery = 128, unknown = 255;
        if (!NativeMethods.GetSystemPowerStatus(out var power) || power.BatteryFlag == unknown
            || (power.BatteryFlag & noBattery) != 0 || power.AcLineStatus > 1)
            return;

        var plugged = power.AcLineStatus == 1;
        if (plugged && _onPower == false)
            Notify(new("\uE945", Green, "Mengisi daya", $"Baterai {power.BatteryLifePercent}%", 3));
        _onPower = plugged;

        if (power.BatteryLifePercent <= 100 && _laptopBattery.ShouldWarn(power.BatteryLifePercent, plugged))
            ShowLowBattery("Laptop", power.BatteryLifePercent, power.BatteryLifeTime);
    }

    // ---- Devices ---------------------------------------------------------

    /// <param name="secondsLeft">Negative when Windows has no estimate.</param>
    private void ShowLowBattery(string title, int percent, int secondsLeft = -1)
    {
        var left = TimeSpan.FromSeconds(Math.Max(0, secondsLeft));
        var estimate = left < TimeSpan.FromMinutes(1) ? ""
            : left.TotalHours >= 1 ? $" \u00B7 sekitar {(int)left.TotalHours} jam {left.Minutes} menit" : $" \u00B7 sekitar {left.Minutes} menit";
        SystemSounds.Asterisk.Play();
        Notify(new("\uE851", percent <= 10 ? Red : Orange, title, $"Baterai tersisa {percent}%{estimate}", 8));
    }

    private void OnHeadsetConnected(string name, int? battery) => Notify(new(
        "\uE7F6", Blue, name, battery is null ? "Tersambung" : $"Tersambung \u00B7 baterai {battery}%", 4, Sender: $"headset/{name}"));

    // ---- Window ----------------------------------------------------------

    private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        _brightness?.OnMessage(message, wParam, lParam);
        if (message == NativeMethods.WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            if (_expanded) Collapse();
            else if (IsVisible) Expand();
        }
        return IntPtr.Zero;
    }

    private void SetHiddenByUser(bool hidden)
    {
        _hiddenByUser = hidden;
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        var hide = _hiddenByUser || (!_expanded && NativeMethods.IsFullScreenAppInFront(_hwnd));
        if (hide && IsVisible) Hide();
        else if (!hide && !IsVisible) Show();
    }

    private void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(PlaceWindow);

    private void PlaceWindow()
    {
        var saved = LocalDatabase.LoadSetting(AlignSetting);
        if (double.TryParse(saved, NumberStyles.Float, CultureInfo.InvariantCulture, out var align))
            _align.Set(Math.Clamp(align, 0, 1));
        var area = SystemParameters.WorkArea;
        Top = area.Top;
        DrawShape();
    }

#if DEBUG
    // Entry points for the snapshot renderer.
    internal void SetPreview(NowPlaying? now, bool hovering = false)
    {
        _nowPlaying = now;
        _hovering = hovering;
        Media.Update(now);
        Refresh();
    }

    internal void StartPreviewTimer(TimeSpan duration) { _timer.Start(duration); Timer.Update(); Refresh(); }
    internal void StopPreviewTimer() { _timer.Stop(); Timer.Update(); Refresh(); }
    internal void PreviewAlert() => Notify(new("\uE945", Green, "Mengisi daya", "Baterai 82%", 3));
    internal void PreviewActionAlert() => Notify(new("\uEA8F", Orange, "Waktu habis", "Timer 25 menit selesai", 12, "Ulangi"));
    internal void SetPreviewAlign(double align) { _align.Set(align); DrawShape(); }
    internal void PreviewMessage(int source, string sender, string text) => OnMessageReceived(MessageSource.All[source], "", sender, text);
    internal void PreviewShelf(IEnumerable<string> files) => Shelf.Add(files);
    internal void PreviewHeadset(string name, int? battery) => OnHeadsetConnected(name, battery);
    internal void PreviewLowBattery(string title, int percent, int secondsLeft) => ShowLowBattery(title, percent, secondsLeft);
    internal void PreviewDeadline() => Notify(new("\uEA8F", Red, "Bayar tagihan internet", "Deadline sekarang", 12, "Selesai", Snooze: () => { }));
    internal void PreviewVolume(double level, bool muted) => ShowVolume(level, muted);
    internal void PreviewBrightness(double level) => ShowBrightness(level);
    internal void EndPreviewVolume() { _levelTimer.Stop(); Refresh(); }
    internal void EndPreviewAlert() => DismissAlert();
    internal void PreviewTaskText(string text) => Tasks.NewTitle.Text = text;
    internal void ReloadTasks() => Tasks.Reload();
#endif
}
