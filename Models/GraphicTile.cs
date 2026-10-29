using System.ComponentModel;
using System.Windows.Media.Imaging;

namespace LGFirmwareExplorer.Models;

public sealed class GraphicTile(GraphicResource resource) : INotifyPropertyChanged
{
    public GraphicResource Resource { get; } = resource;
    private BitmapSource? _thumbnail;
    private string _status = "Chargement…";
    public BitmapSource? Thumbnail => _thumbnail;
    public string Status => _status;
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Complete(BitmapSource? bitmap, string status)
    {
        _thumbnail = bitmap;
        _status = status;
        PropertyChanged?.Invoke(this, new(nameof(Thumbnail)));
        PropertyChanged?.Invoke(this, new(nameof(Status)));
    }
}
