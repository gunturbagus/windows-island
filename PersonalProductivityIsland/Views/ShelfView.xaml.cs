using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PersonalProductivityIsland.Models;
using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Views;

/// <summary>Holds files for a moment, on the way from one folder or app to another.</summary>
public partial class ShelfView : UserControl
{
    private const string SettingKey = "shelf";
    private const double HeaderHeight = 56; // Margin above, title row and margin below it
    private const double EmptyHeight = 118;
    private const double TileHeight = 96;
    private const int Columns = 4, VisibleRows = 2;
    private const int ThumbnailSize = 96; // Twice the displayed size, for sharp results on dense screens

    private readonly ObservableCollection<ShelfItem> _items = [];
    private Point _pressedAt;
    private bool _pressed;

    /// <summary>Raised when the page needs another size.</summary>
    public event Action? Changed;

    /// <summary>True while files are being dragged off the shelf, so the island does not take them back in.</summary>
    public bool IsDraggingOut { get; private set; }

    public ShelfView()
    {
        InitializeComponent();
        Items.ItemsSource = _items;
        Clear.Click += (_, _) => { _items.Clear(); OnItemsChanged(); };
        All.PreviewMouseLeftButtonDown += Tile_Press;
        All.PreviewMouseMove += (_, e) => { if (IsDragStarting(e)) DragOut(All, _items.ToList()); };
    }

    public void Load()
    {
        try
        {
            foreach (var path in JsonSerializer.Deserialize<string[]>(LocalDatabase.LoadSetting(SettingKey) ?? "[]") ?? [])
                Place(path);
        }
        catch (JsonException)
        {
            // An unreadable list only means an empty shelf.
        }
        UpdateLayoutForItems();
    }

    public void Add(IEnumerable<string> paths)
    {
        foreach (var path in paths)
            Place(path);
        OnItemsChanged();
    }

    /// <summary>Takes files off the shelf that were moved or deleted since.</summary>
    public async Task RemoveMissingAsync()
    {
        var items = _items.ToList();
        var missing = await Task.Run(() => items.Where(i => !i.Exists).ToList()); // Slow for network folders
        if (missing.Count == 0)
            return;
        foreach (var item in missing)
            _items.Remove(item);
        OnItemsChanged();
    }

    /// <summary>Shows that dropping now adds the files.</summary>
    public void ShowDropTarget(bool active)
    {
        Outline.Stroke = active ? Brushes.White : new SolidColorBrush(Color.FromArgb(0x59, 255, 255, 255));
        Outline.Fill = active ? (Brush)FindResource("Fill") : Brushes.Transparent;
        Hint.Text = active ? "Lepaskan untuk menaruh di rak" : "Seret file atau folder ke sini";
        List.Opacity = active ? 0.55 : 1;
    }

    private void Place(string path)
    {
        if (_items.Any(i => i.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
            return;
        var item = new ShelfItem(path);
        _items.Add(item);
        _ = LoadImageAsync(item);
    }

    private static async Task LoadImageAsync(ShelfItem item) =>
        item.Image = await Task.Run(() => FileThumbnail.Load(item.Path, ThumbnailSize));

    private void OnItemsChanged()
    {
        LocalDatabase.SaveSetting(SettingKey, JsonSerializer.Serialize(_items.Select(i => i.Path)));
        UpdateLayoutForItems();
        Changed?.Invoke();
    }

    private void UpdateLayoutForItems()
    {
        var any = _items.Count > 0;
        Empty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        List.Visibility = Clear.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        All.Visibility = _items.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        var rows = Math.Min(VisibleRows, (_items.Count + Columns - 1) / Columns);
        Height = HeaderHeight + (any ? rows * TileHeight : EmptyHeight);
    }

    // ---- Dragging out ----

    private void Tile_Press(object sender, MouseButtonEventArgs e)
    {
        _pressedAt = e.GetPosition(this);
        _pressed = true;
    }

    private bool IsDragStarting(MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
            _pressed = false;
        var moved = e.GetPosition(this) - _pressedAt;
        return _pressed && (Math.Abs(moved.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(moved.Y) > SystemParameters.MinimumVerticalDragDistance);
    }

    private void Tile_Move(object sender, MouseEventArgs e)
    {
        if (IsDragStarting(e))
            DragOut((UIElement)sender, [ItemOf(sender)]);
    }

    /// <summary>
    /// Follows the rules of Explorer: the place where the files land decides whether they are moved or copied.
    /// The island never deletes a file itself.
    /// </summary>
    private async void DragOut(UIElement source, List<ShelfItem> items)
    {
        _pressed = false;
        source.ReleaseMouseCapture();
        var files = new System.Collections.Specialized.StringCollection();
        files.AddRange(items.Where(i => i.Exists).Select(i => i.Path).ToArray());
        if (files.Count == 0)
        {
            await RemoveMissingAsync();
            return;
        }

        var data = new DataObject();
        data.SetFileDropList(files);
        DragDropEffects result;
        IsDraggingOut = true;
        try
        {
            result = DragDrop.DoDragDrop(source, data, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
        }
        finally
        {
            IsDraggingOut = false;
        }

        if (result != DragDropEffects.None)
        {
            foreach (var item in items)
                _items.Remove(item);
            OnItemsChanged();
            return;
        }
        // Explorer also reports "none" after moving files itself. Then they are gone from their old place.
        await Task.Delay(TimeSpan.FromSeconds(1));
        await RemoveMissingAsync();
    }

    // ---- Other actions ----

    private static ShelfItem ItemOf(object element) => (ShelfItem)((FrameworkElement)element).DataContext;

    private void Tile_Open(object sender, MouseButtonEventArgs e) => Launcher.OpenFile(ItemOf(sender).Path);

    private void Tile_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            Launcher.OpenFile(ItemOf(sender).Path);
        else if (e.Key == Key.Delete)
            Remove_Click(sender, e);
        else
            return;
        e.Handled = true;
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        _items.Remove(ItemOf(sender));
        OnItemsChanged();
    }
}
