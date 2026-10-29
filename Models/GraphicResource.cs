namespace LGFirmwareExplorer.Models;

public sealed record GraphicResource(
    int Index,
    int Width,
    int Height,
    int PaletteSize,
    long PackedSize,
    long Offset,
    IReadOnlyList<string> Colors,
    string Format = "16 / RGB555")
{
    public string Name => $"Image {Index:D4}";
    public string Dimensions => Width > 0 && Height > 0 ? $"{Width} × {Height}" : "Non déterminées";
    public bool IsSupported => Format == "16 / RGB555" && Width > 0 && Height > 0;
    public string Summary => $"{Dimensions}  •  {PaletteSize} couleurs  •  {PackedSize:N0} octets  •  {Format}";
}

public sealed record GraphicsCatalog(
    string ImageDatabasePath,
    string Version,
    int DeclaredCount,
    IReadOnlyList<GraphicResource> Images,
    string? FontPath,
    string FontSignature,
    int InvalidEntryCount = 0);

public sealed record DecodedGraphic(int Width, int Height, byte[] BgraPixels);
