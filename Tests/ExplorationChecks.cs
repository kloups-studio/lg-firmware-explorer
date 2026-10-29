using System.IO;
using System.Security.Cryptography;
using LGFirmwareExplorer.Models;
using LGFirmwareExplorer.Services;

internal static class ExplorationChecks
{
    private static int _checks;
    private static void Check(bool value, string name) { if (!value) throw new Exception(name); _checks++; }
    private static void Reject<T>(Action action, string name) where T : Exception
    { try { action(); } catch (T) { _checks++; return; } throw new Exception("Not rejected: " + name); }
    [STAThread]
    static void Main(string[] args)
    {
        var reference = Path.GetFullPath(args[0]);
        var source = Path.GetFullPath(args[1]);
        var scratch = Path.GetFullPath(args[2]);
        Directory.CreateDirectory(scratch);
        var before = Directory.GetFiles(reference, "*", SearchOption.AllDirectories).Append(source)
            .ToDictionary(p => p, p => SHA256.HashData(File.ReadAllBytes(p)));
        var analyzer = new FirmwareAnalysisService();
        var analysis = analyzer.Analyze(reference);
        var direct = analyzer.Analyze(analysis.RootPath);
        Check(direct.RootPath == analysis.RootPath && direct.Items.Count == analysis.Items.Count && direct.Items.Count == 11, "nested version root retains all files");
        var plain = Path.Combine(scratch, "plain"); Directory.CreateDirectory(Path.Combine(plain, "child")); File.WriteAllText(Path.Combine(plain, "root.bin"), "root");
        Check(analyzer.Analyze(plain).Items.Count == 1 && analyzer.Analyze(plain).RootPath == plain, "plain root does not silently descend");
        var ambiguous = Path.Combine(scratch, "ambiguous"); Directory.CreateDirectory(Path.Combine(ambiguous, "03.75.00-A")); Directory.CreateDirectory(Path.Combine(ambiguous, "03.76.00-B"));
        Reject<InvalidDataException>(() => analyzer.Analyze(ambiguous), "ambiguous versions");
        var graphics = new GraphicsCatalogService().Analyze(analysis.RootPath)!;
        var architecture = new ProgramArchitectureService().Analyze(analysis.RootPath);
        var report = Path.Combine(scratch, "rapport-reference.html");
        AnalysisReportService.ExportAsync(report, analysis, source, graphics, architecture).GetAwaiter().GetResult();
        var html = File.ReadAllText(report);
        Check(html.Contains("03.75.00") && html.Contains("HE_DTV_GP_M_AAAAABAA") && html.Contains("<!doctype html>"), "reference identity");
        foreach (var path in analysis.Items.Select(i => i.Source!.FullName).Append(source)) Check(html.Contains(Convert.ToHexString(before[path])), "traceable current hash " + Path.GetFileName(path));
        Check(html.Contains("exhaustivité non confirmée") && html.Contains("Glyphes non décodés") && html.Contains("ne prouvent pas"), "report caveats");
        var unchanged = SHA256.HashData(File.ReadAllBytes(report));
        Reject<IOException>(() => AnalysisReportService.ExportAsync(report, analysis, source, graphics, architecture).GetAwaiter().GetResult(), "no report replacement");
        Check(unchanged.SequenceEqual(SHA256.HashData(File.ReadAllBytes(report))), "existing report unchanged");
        Reject<InvalidOperationException>(() => AnalysisReportService.ExportAsync(Path.Combine(analysis.RootPath, "report.html"), analysis, source, graphics, architecture).GetAwaiter().GetResult(), "root protection");
        Reject<InvalidOperationException>(() => AnalysisReportService.ExportAsync(source, analysis, source, graphics, architecture).GetAwaiter().GetResult(), "source protection");
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        var absent = Path.Combine(scratch, "cancelled.html");
        Reject<OperationCanceledException>(() => AnalysisReportService.ExportAsync(absent, analysis, source, graphics, architecture, cancelled.Token).GetAwaiter().GetResult(), "report cancellation");
        Check(!File.Exists(absent), "cancel leaves no report");
        var missing = new AnalysisItem("<script>alert(1)</script>", "Unknown", "<img src=x>", "&role", "<b>untrusted</b>", ModificationLevel.Yellow, "Inconnu", new FileInfo(Path.Combine(scratch, "missing.bin")));
        var synthetic = new FirmwareAnalysis(plain, "<script>", "\"&", [missing], true);
        var escaped = Path.Combine(scratch, "escaped.html");
        AnalysisReportService.ExportAsync(escaped, synthetic, null, null, null).GetAwaiter().GetResult();
        html = File.ReadAllText(escaped);
        Check(!html.Contains("<script>") && !html.Contains("<img src=x>") && html.Contains("&lt;script&gt;"), "untrusted text escaped");
        Check(html.Contains("Lecture non confirmée") && html.Contains("Partielle"), "missing files not confirmed");
        foreach (var resource in graphics.Images)
        {
            var thumb = GraphicThumbnailService.Create(graphics.ImageDatabasePath, resource);
            Check(thumb.IsFrozen && thumb.PixelWidth is > 0 and <= 112 && thumb.PixelHeight is > 0 and <= 72, "bounded thumbnail " + resource.Index);
        }
        Reject<OperationCanceledException>(() => GraphicThumbnailService.Create(graphics.ImageDatabasePath, graphics.Images[0], cancelled.Token), "thumbnail cancellation");
        foreach (var file in before) Check(file.Value.SequenceEqual(SHA256.HashData(File.ReadAllBytes(file.Key))), "source unchanged " + Path.GetFileName(file.Key));
        Console.WriteLine($"PASS {_checks} checks; {graphics.Images.Count} thumbnails; report={report}; sources unchanged");
    }
}
