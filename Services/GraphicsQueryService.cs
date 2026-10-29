using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public static class GraphicsQueryService
{
    public static IReadOnlyList<GraphicResource> Filter(IEnumerable<GraphicResource> images,
        string query, int sizeFilter, int formatFilter, int sort)
    {
        var tokens = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var filtered = images.Where(image => tokens.All(token =>
            $"{image.Name} {image.Width}x{image.Height} {image.Dimensions} {image.Format} 0x{image.Offset:X} {image.PackedSize} {string.Join(' ', image.Colors)}"
                .Contains(token, StringComparison.OrdinalIgnoreCase)));
        filtered = sizeFilter switch
        {
            1 => filtered.Where(i => i.Width <= 64 && i.Height <= 64 && i.Width > 0 && i.Height > 0),
            2 => filtered.Where(i => i.Width > 0 && i.Height > 0 && (i.Width > 64 || i.Height > 64) && i.Width <= 256 && i.Height <= 256),
            3 => filtered.Where(i => i.Width > 256 || i.Height > 256),
            _ => filtered
        };
        filtered = formatFilter switch
        {
            1 => filtered.Where(i => i.IsSupported),
            2 => filtered.Where(i => !i.IsSupported),
            _ => filtered
        };
        return (sort switch
        {
            1 => filtered.OrderByDescending(i => (long)i.Width * i.Height).ThenBy(i => i.Index),
            2 => filtered.OrderByDescending(i => i.PackedSize).ThenBy(i => i.Index),
            3 => filtered.OrderByDescending(i => i.PaletteSize).ThenBy(i => i.Index),
            _ => filtered.OrderBy(i => i.Index)
        }).ToList();
    }
}
