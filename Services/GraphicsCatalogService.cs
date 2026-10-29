using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public sealed class GraphicsCatalogService
{
    private static readonly byte[] HeaderEnd = Encoding.ASCII.GetBytes("IDB_HDR_ENDMARK\n");

    public GraphicsCatalog? Analyze(string rootPath)
    {
        var root = new DirectoryInfo(rootPath);
        var idb = root.EnumerateFiles("*.lr", SearchOption.AllDirectories).FirstOrDefault();
        if (idb is null) return null;

        var font = root.EnumerateFiles("*.utf", SearchOption.AllDirectories).FirstOrDefault();
        var data = File.ReadAllBytes(idb.FullName);
        var text = Encoding.ASCII.GetString(data, 0, Math.Min(data.Length, 512));
        var version = Regex.Match(text, @"IDB_VERSION=(?<v>[^\r\n]+)").Groups["v"].Value.Trim();
        _ = int.TryParse(Regex.Match(text, @"IDB_NUM_IMG=(?<n>\d+)").Groups["n"].Value, out var declaredCount);

        var tableStart = IndexOf(data, HeaderEnd);
        if (version != "1.1" || declaredCount <= 0 || tableStart < 0) return new GraphicsCatalog(idb.FullName, version, declaredCount, [], font?.FullName, ReadFontSignature(font));
        tableStart += HeaderEnd.Length;
        if (tableStart + 16 > data.Length) return new GraphicsCatalog(idb.FullName, version, declaredCount, [], font?.FullName, ReadFontSignature(font));

        var firstOffset = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(tableStart + 12, 4));
        if (firstOffset < tableStart + 16 || firstOffset > data.Length || (firstOffset - tableStart) % 16 != 0)
            throw new InvalidDataException("Limites de la table IDB invalides.");
        var tableEnd = (int)firstOffset;
        var images = new List<GraphicResource>();
        var imageIndex = 0;
        var invalidEntries = 0;
        for (var position = tableStart; position + 16 <= tableEnd; position += 16)
        {
            var size = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(position + 8, 4));
            var offset = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(position + 12, 4));
            if (size == 0) continue;
            imageIndex++;
            if (offset < tableEnd || (ulong)offset + size > (ulong)data.Length)
            {
                invalidEntries++;
                continue;
            }
            images.Add(ReadImageHeader(data, imageIndex, offset, size));
        }

        return new GraphicsCatalog(idb.FullName, version, declaredCount, images, font?.FullName, ReadFontSignature(font), invalidEntries);
    }

    public DecodedGraphic Decode(string imageDatabasePath, GraphicResource resource)
    {
        using var stream = new FileStream(imageDatabasePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (resource.PackedSize <= 0 || resource.PackedSize > 128 * 1024 * 1024)
            throw new InvalidDataException("Taille de ressource invalide.");

        if (resource.Offset < 0 || resource.Offset > stream.Length || resource.PackedSize > stream.Length - resource.Offset)
            throw new InvalidDataException("Ressource en dehors du fichier IDB.");
        stream.Position = resource.Offset;
        var blob = new byte[checked((int)resource.PackedSize)];
        stream.ReadExactly(blob);
        if (blob.Length < 12 || blob[0] != (byte)'1' || blob[1] != (byte)'6')
            throw new InvalidDataException("Ressource graphique 16 bits non reconnue.");

        var width = BinaryPrimitives.ReadUInt16BigEndian(blob.AsSpan(2, 2));
        var height = BinaryPrimitives.ReadUInt16BigEndian(blob.AsSpan(4, 2));
        var paletteCount = BinaryPrimitives.ReadUInt16BigEndian(blob.AsSpan(6, 2));
        var paletteEnd = checked(8 + paletteCount * 2);
        if (width == 0 || height == 0 || paletteEnd + 4 > blob.Length)
            throw new InvalidDataException("En-tête graphique incomplet.");

        var palette = new ushort[paletteCount];
        for (var index = 0; index < palette.Length; index++)
            palette[index] = BinaryPrimitives.ReadUInt16BigEndian(blob.AsSpan(8 + index * 2, 2));

        var expectedPixels = BinaryPrimitives.ReadUInt32BigEndian(blob.AsSpan(paletteEnd, 4));
        if (expectedPixels > 16 * 1024 * 1024 || expectedPixels != (uint)width * height)
            throw new InvalidDataException("Dimensions et nombre de pixels incohérents.");

        var colors = new ushort[checked((int)expectedPixels)];
        Span<byte> cache = stackalloc byte[256];
        cache.Clear();
        Span<byte> referencedIndices = stackalloc byte[63];
        var cacheWrite = 0;
        var input = paletteEnd + 4;
        var output = 0;

        while (input < blob.Length && output < colors.Length)
        {
            var command = blob[input++];
            var mode = command & 0xC0;
            if (mode == 0x00)
            {
                var count = command & 0x3F;
                var paletteIndex = ReadByte(blob, ref input);
                var color = ReadPalette(palette, paletteIndex);
                WriteRun(colors, ref output, color, count);
            }
            else if (mode == 0x40)
            {
                var count = command & 0x3F;
                for (var index = 0; index < count; index++)
                {
                    var paletteIndex = ReadByte(blob, ref input);
                    WriteColor(colors, ref output, ReadPalette(palette, paletteIndex));
                    cache[cacheWrite] = paletteIndex;
                    cacheWrite = (cacheWrite + 1) & 0xFF;
                }
            }
            else if (mode == 0x80)
            {
                var count = command & 0x3F;
                var reference = ReadByte(blob, ref input);
                // The firmware snapshots all indices before appending them to the ring.
                // Read from the given slot itself, not the following slot.
                for (var index = 0; index < count; index++)
                    referencedIndices[index] = cache[(reference + index) & 0xFF];
                for (var index = 0; index < count; index++)
                {
                    var paletteIndex = referencedIndices[index];
                    WriteColor(colors, ref output, ReadPalette(palette, paletteIndex));
                    cache[cacheWrite] = paletteIndex;
                    cacheWrite = (cacheWrite + 1) & 0xFF;
                }
            }
            else if ((command & 0x20) != 0)
            {
                var count = command & 0x1F;
                for (var index = 0; index < count; index++)
                {
                    if (input + 2 > blob.Length) throw new InvalidDataException("Flux graphique tronqué.");
                    var color = BinaryPrimitives.ReadUInt16BigEndian(blob.AsSpan(input, 2));
                    input += 2;
                    WriteColor(colors, ref output, color);
                }
            }
            else
            {
                var paletteIndex = ((command & 0x1F) << 8) | ReadByte(blob, ref input);
                WriteColor(colors, ref output, ReadPalette(palette, paletteIndex));
            }
        }

        if (output != colors.Length || input != blob.Length)
            throw new InvalidDataException($"Décodage incomplet : {output:N0} pixels sur {colors.Length:N0}.");

        var pixels = new byte[checked(colors.Length * 4)];
        for (var index = 0; index < colors.Length; index++)
        {
            var value = colors[index];
            pixels[index * 4] = (byte)((value & 0x1F) * 255 / 31);
            pixels[index * 4 + 1] = (byte)(((value >> 5) & 0x1F) * 255 / 31);
            pixels[index * 4 + 2] = (byte)(((value >> 10) & 0x1F) * 255 / 31);
            pixels[index * 4 + 3] = 255;
        }

        return new DecodedGraphic(width, height, pixels);
    }

    private static byte ReadByte(byte[] data, ref int position)
    {
        if (position >= data.Length) throw new InvalidDataException("Flux graphique tronqué.");
        return data[position++];
    }

    private static ushort ReadPalette(ushort[] palette, int index)
    {
        if ((uint)index >= palette.Length) throw new InvalidDataException($"Index de palette invalide : {index}.");
        return palette[index];
    }

    private static void WriteColor(ushort[] colors, ref int position, ushort color)
    {
        if (position >= colors.Length) throw new InvalidDataException("Le flux graphique dépasse les dimensions annoncées.");
        colors[position++] = color;
    }

    private static void WriteRun(ushort[] colors, ref int position, ushort color, int count)
    {
        if (position + count > colors.Length) throw new InvalidDataException("Le flux graphique dépasse les dimensions annoncées.");
        Array.Fill(colors, color, position, count);
        position += count;
    }

    private static GraphicResource ReadImageHeader(byte[] data, int index, uint offset, uint size)
    {
        var start = checked((int)offset);
        var end = checked((int)Math.Min((long)offset + size, data.Length));
        if (start + 8 > end || data[start] != (byte)'1' || data[start + 1] != (byte)'6')
            return new GraphicResource(index, 0, 0, 0, size, offset, [], "Non reconnu");

        var width = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(start + 2, 2));
        var height = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(start + 4, 2));
        var paletteSize = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(start + 6, 2));
        if (8L + paletteSize * 2L + 4 > size || width == 0 || height == 0)
            return new GraphicResource(index, width, height, paletteSize, size, offset, [], "En-tête invalide");
        var colors = new List<string>();
        var paletteEnd = Math.Min(start + 8 + paletteSize * 2, end);
        for (var p = start + 8; p + 1 < paletteEnd; p += 2)
        {
            var rgb555 = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(p, 2));
            var red = (rgb555 >> 10) & 0x1F;
            var green = (rgb555 >> 5) & 0x1F;
            var blue = rgb555 & 0x1F;
            colors.Add($"#{red * 255 / 31:X2}{green * 255 / 31:X2}{blue * 255 / 31:X2}");
        }

        return new GraphicResource(index, width, height, paletteSize, size, offset, colors);
    }

    private static int IndexOf(byte[] data, byte[] pattern)
    {
        for (var i = 0; i <= data.Length - pattern.Length; i++)
        {
            var match = true;
            for (var j = 0; j < pattern.Length; j++)
                if (data[i + j] != pattern[j]) { match = false; break; }
            if (match) return i;
        }
        return -1;
    }

    private static string ReadFontSignature(FileInfo? font)
    {
        if (font is null) return "Absente";
        using var stream = font.OpenRead();
        Span<byte> header = stackalloc byte[4];
        return stream.Read(header) == 4 && header[0] == (byte)'U' && header[1] == (byte)'T' && header[2] == (byte)'F'
            ? "UTF (format LG détecté)"
            : "Format non déterminé";
    }
}
