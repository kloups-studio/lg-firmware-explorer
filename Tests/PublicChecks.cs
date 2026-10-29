using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using LGFirmwareExplorer.Models;
using LGFirmwareExplorer.Services;

internal static class PublicChecks
{
    private static int checks;
    private static void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
    private static void Reject<T>(Action action, string name) where T : Exception
    { try { action(); } catch (T) { checks++; return; } throw new Exception("Not rejected: " + name); }

    [STAThread]
    static void Main()
    {
        var scratch = Path.Combine(Path.GetTempPath(), "LGFirmwareExplorer-public-" + Guid.NewGuid().ToString("N"));
        var root = Path.Combine(scratch, "00.00.00-SYNTHETIC");
        Directory.CreateDirectory(root);
        var image = new byte[] { 49, 54, 0, 2, 0, 2, 0, 3, 0x7C, 0, 3, 0xE0, 0, 0x1F, 0, 0, 0, 4, 0x44, 0, 1, 2, 0 };
        var header = Encoding.ASCII.GetBytes("IDB_VERSION=1.1\nIDB_NUM_IMG=1\nIDB_HDR_ENDMARK\n");
        var database = new byte[header.Length + 16 + image.Length];
        header.CopyTo(database, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(database.AsSpan(header.Length + 8), (uint)image.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(database.AsSpan(header.Length + 12), (uint)(header.Length + 16));
        image.CopyTo(database, header.Length + 16);
        var imagePath = Path.Combine(root, "original-synthetic.lr");
        File.WriteAllBytes(imagePath, database);
        var before = SHA256.HashData(database);
        var service = new GraphicsCatalogService();
        var catalog = service.Analyze(root)!;
        Check(catalog.Images.Count == 1 && catalog.InvalidEntryCount == 0, "synthetic IDB indexing");
        var resource = catalog.Images[0];
        var decoded = service.Decode(imagePath, resource);
        Check(decoded.BgraPixels.SequenceEqual(new byte[] { 0, 0, 255, 255, 0, 255, 0, 255, 255, 0, 0, 255, 0, 0, 255, 255 }), "RGB555 reference colours");
        var thumbnail = GraphicThumbnailService.Create(imagePath, resource);
        Check(thumbnail.IsFrozen && thumbnail.PixelWidth == 2 && thumbnail.PixelHeight == 2, "small thumbnails retain native size");
        Check(GraphicsQueryService.Filter(catalog.Images, "2x2", 0, 0, 0).Count == 1, "dimension search");
        Check(GraphicsQueryService.Filter(catalog.Images, "missing", 0, 0, 0).Count == 0, "empty filter");
        Reject<InvalidDataException>(() => service.Decode(imagePath, resource with { Offset = -1 }), "negative resource offset");
        Reject<InvalidDataException>(() => service.Decode(imagePath, resource with { PackedSize = long.MaxValue }), "huge resource size");
        var png = Path.Combine(scratch, "image.png");
        GraphicExportService.ExportPng(png, GraphicExportService.CreateBitmap(decoded), root);
        var pngHash = SHA256.HashData(File.ReadAllBytes(png));
        Reject<IOException>(() => GraphicExportService.ExportPng(png, thumbnail, root), "PNG never overwrites");
        Check(pngHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(png))), "existing PNG preserved");
        Reject<InvalidOperationException>(() => GraphicExportService.ExportPng(Path.Combine(root, "blocked.png"), thumbnail, root), "extraction export guard");
        var batch = GraphicBatchExportService.Export(catalog, catalog.Images, scratch, root);
        Check(batch.Exported == 1 && batch.Failed == 0, "synthetic batch export");
        Check(File.Exists(Path.Combine(batch.Directory, "provenance.json")) && File.Exists(Path.Combine(batch.Directory, "inventaire.csv")), "batch provenance and inventory");
        var analyzer = new FirmwareAnalysisService();
        var analysis = analyzer.Analyze(root);
        Check(analysis.RootPath == root && analyzer.Analyze(scratch).RootPath == root, "version root selected explicitly");
        var report = Path.Combine(scratch, "report.html");
        AnalysisReportService.ExportAsync(report, analysis, null, catalog, null).GetAwaiter().GetResult();
        var html = File.ReadAllText(report);
        Check(html.Contains(Convert.ToHexString(before)) && html.Contains("Aucun fichier source associé"), "report hashes without source firmware");
        var reportHash = SHA256.HashData(File.ReadAllBytes(report));
        Reject<IOException>(() => AnalysisReportService.ExportAsync(report, analysis, null, catalog, null).GetAwaiter().GetResult(), "report never overwrites");
        Check(reportHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(report))), "existing report preserved");
        Reject<InvalidOperationException>(() => AnalysisReportService.ExportAsync(Path.Combine(root, "blocked.html"), analysis, null, catalog, null).GetAwaiter().GetResult(), "report extraction guard");
        var evil = new AnalysisItem("<script>bad</script>", "unknown", "<img src=x>", "&role", "<b>text</b>", ModificationLevel.Yellow, "Inconnu");
        var unsafeAnalysis = new FirmwareAnalysis(root, "<script>", "&", [evil], true);
        var escaped = Path.Combine(scratch, "escaped.html");
        AnalysisReportService.ExportAsync(escaped, unsafeAnalysis, null, null, null).GetAwaiter().GetResult();
        var safe = File.ReadAllText(escaped);
        Check(!safe.Contains("<script>") && !safe.Contains("<img src=x>") && safe.Contains("&lt;script&gt;"), "HTML escaping of untrusted strings");
        var compareB = Path.Combine(scratch, "B"); Directory.CreateDirectory(compareB);
        File.WriteAllBytes(Path.Combine(compareB, "original-synthetic.lr"), database);
        File.WriteAllText(Path.Combine(root, "changed.txt"), "AAAA");
        File.WriteAllText(Path.Combine(compareB, "changed.txt"), "AAAB");
        File.WriteAllText(Path.Combine(compareB, "=formula.txt"), "added");
        var comparison = new ExtractionComparisonService().CompareAsync(root, compareB).GetAwaiter().GetResult();
        Check(comparison.Files.Count(f => f.Difference == FileDifference.Identical) == 1, "comparison identity");
        Check(comparison.Files.Count(f => f.Difference == FileDifference.Modified) == 1, "same-size modification");
        Check(comparison.Files.Count(f => f.Difference == FileDifference.Added) == 1, "added file");
        var csv = Path.Combine(scratch, "comparison.csv"); ExtractionComparisonService.ExportCsv(comparison, csv);
        Check(File.ReadAllText(csv).Contains("'=formula.txt"), "spreadsheet formula filename protected");
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        Reject<OperationCanceledException>(() => AnalysisReportService.ExportAsync(Path.Combine(scratch, "cancelled.html"), analysis, null, catalog, null, cancelled.Token).GetAwaiter().GetResult(), "report cancellation");
        Check(!File.Exists(Path.Combine(scratch, "cancelled.html")), "cancel leaves no report");
        Reject<OperationCanceledException>(() => GraphicThumbnailService.Create(imagePath, resource, cancelled.Token), "thumbnail cancellation");
        Check(before.SequenceEqual(SHA256.HashData(File.ReadAllBytes(imagePath))), "synthetic input unchanged");
        Console.WriteLine($"PASS {checks} public checks; only original synthetic data; no firmware required");
    }
}
