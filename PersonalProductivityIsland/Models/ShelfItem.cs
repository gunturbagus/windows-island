using System.ComponentModel;
using System.IO;
using System.Windows.Media;

namespace PersonalProductivityIsland.Models;

/// <summary>A file or folder on the shelf. Only its location is kept; the file itself stays where it is.</summary>
public sealed class ShelfItem(string path) : INotifyPropertyChanged
{
    private ImageSource? _image;

    public string Path { get; } = path;
    public string Name { get; } = System.IO.Path.GetFileName(path.TrimEnd('\\')) is { Length: > 0 } name ? name : path;

    public ImageSource? Image
    {
        get => _image;
        set
        {
            _image = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Image)));
        }
    }

    public bool Exists => File.Exists(Path) || Directory.Exists(Path);
    public override string ToString() => Name;

    public event PropertyChangedEventHandler? PropertyChanged;
}
