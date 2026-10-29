using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public static class GraphicExportService
{
    public static BitmapSource CreateBitmap(DecodedGraphic decoded)
    {
        var bitmap = BitmapSource.Create(decoded.Width, decoded.Height, 96, 96,
            PixelFormats.Bgra32, null, decoded.BgraPixels, checked(decoded.Width * 4));
        bitmap.Freeze();
        return bitmap;
    }

    public static string ValidateDestination(string destination,string extractionRoot)
    {
        var target = Path.GetFullPath(destination);
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(extractionRoot));
        if (target.Equals(root, StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choisissez un dossier d’export en dehors de l’extraction.");
        // Refuse links/junctions so an apparently separate folder cannot point into the extraction.
        for (var directory = new DirectoryInfo(Path.GetDirectoryName(target)!); directory is not null; directory = directory.Parent)
            if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Choisissez un dossier d’export sans lien ni jonction.");
        return target;
    }

    public static void ExportPng(string destination, BitmapSource bitmap, string extractionRoot)
    {
        var target=ValidateDestination(destination,extractionRoot);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        // Encode before opening the destination; CreateNew never replaces an existing file.
        using var buffer = new MemoryStream();
        encoder.Save(buffer);
        using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        buffer.Position = 0;
        buffer.CopyTo(output);
    }
}
