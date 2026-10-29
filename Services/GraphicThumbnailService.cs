using System.Windows.Media;
using System.Windows.Media.Imaging;
using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public static class GraphicThumbnailService
{
    public static BitmapSource Create(string path, GraphicResource resource, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var decoded = new GraphicsCatalogService().Decode(path, resource);
        token.ThrowIfCancellationRequested();
        // Reduce the pixels before retaining the bitmap. A page never retains full-size decodes.
        var scale = Math.Min(1d, Math.Min(112d / decoded.Width, 72d / decoded.Height));
        var width = Math.Max(1, (int)Math.Round(decoded.Width * scale));
        var height = Math.Max(1, (int)Math.Round(decoded.Height * scale));
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            token.ThrowIfCancellationRequested();
            for (var x = 0; x < width; x++)
            {
                var source = ((long)y * decoded.Height / height * decoded.Width + (long)x * decoded.Width / width) * 4;
                Buffer.BlockCopy(decoded.BgraPixels, checked((int)source), pixels, (y * width + x) * 4, 4);
            }
        }
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
    }
}
