using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using PersonalProductivityIsland.Models;
using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Views;

public partial class NotesView : UserControl
{
    private readonly DispatcherTimer _draftTimer = new() { Interval = TimeSpan.FromMilliseconds(650) };

    public event Action? Changed;

    public NotesView()
    {
        InitializeComponent();
        _draftTimer.Tick += (_, _) => SaveDraft();
        Save.Click += (_, _) => SaveNote();
        Input.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.Control) return;
            SaveNote();
            e.Handled = true;
        };
    }

    public void FocusInput() => Input.Focus();

    public void Load()
    {
        Input.Text = LocalDatabase.LoadDraft();
        Input.TextChanged += (_, _) => { _draftTimer.Stop(); _draftTimer.Start(); };
        Reload();
    }

    public void SaveDraft()
    {
        _draftTimer.Stop();
        LocalDatabase.SaveDraft(Input.Text);
    }

    private void SaveNote()
    {
        var content = Input.Text.Trim();
        if (content.Length > 0)
        {
            LocalDatabase.AddNote(content);
            Input.Clear();
            SaveDraft();
            Reload();
        }
        Input.Focus();
    }

    private void Reload()
    {
        var notes = LocalDatabase.GetNotes();
        Items.ItemsSource = notes;
        Empty.Visibility = notes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Height = notes.Count == 0 ? 244 : 346;
        Changed?.Invoke();
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(((NoteItem)((Button)sender).DataContext).Content);
        }
        catch (COMException)
        {
            // Another app is holding the clipboard; clicking again works.
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        LocalDatabase.DeleteNote(((NoteItem)((Button)sender).DataContext).Id);
        Reload();
    }
}
