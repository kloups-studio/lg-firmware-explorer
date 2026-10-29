using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LGFirmwareExplorer.Models;
using LGFirmwareExplorer.Services;

internal static class ToolsChecks
{
    private static int checks;
    private static void Check(bool value,string name){if(!value)throw new Exception(name);checks++;}
    private static void Reject<T>(Action action,string name) where T:Exception
    {try{action();}catch(T){checks++;return;}throw new Exception("Not rejected: "+name);}
    private sealed class ImmediateProgress<T>(Action<T> report):IProgress<T>{public void Report(T value)=>report(value);}
    [STAThread]
    static void Main(string[] args)
    {
        if(args.Length!=1)throw new ArgumentException("Indiquer l’extraction de référence.");
        var root=Path.GetFullPath(args[0]);var scratch=Path.Combine(AppContext.BaseDirectory,"cases-tools-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(scratch);
        var before=Directory.GetFiles(root,"*",SearchOption.AllDirectories).ToDictionary(f=>f,f=>SHA256.HashData(File.ReadAllBytes(f)));
        var sym=Directory.GetFiles(root,"RELEASE.sym",SearchOption.AllDirectories).Single();var catalog=SymbolSearchService.Read(sym);
        Check(catalog.Symbols.Count==36092&&catalog.SkippedCount==0,"all reference symbols parsed");
        var decode=SymbolSearchService.Filter(catalog.Symbols,"GdDecodeImage");Check(decode.Count==1&&decode[0].Address==0x830988&&decode[0].EndAddress==0x83162C,"reference address");
        Check(SymbolSearchService.Filter(catalog.Symbols,"0x00830A00").Any(s=>s.Name=="GdDecodeImage"),"address inside range");
        Check(SymbolSearchService.Filter(catalog.Symbols,"gddecodeimage").Count==1,"case insensitive");
        Check(SymbolSearchService.Filter(catalog.Symbols,"no-such-symbol-99").Count==0,"empty symbol search");
        foreach(var hashed in new[]{false,true})foreach(var dwarf in new[]{false,true})
        {
            var path=Path.Combine(scratch,$"synthetic-{hashed}-{dwarf}.sym");File.WriteAllBytes(path,MakeSymbols(hashed,dwarf));var parsed=SymbolSearchService.Read(path);
            Check(parsed.Symbols.Count==2&&parsed.Symbols[0].Name=="alpha"&&parsed.Symbols[1].Address==0x2000,"symbol variants");
        }
        var bad=Path.Combine(scratch,"bad.sym");File.WriteAllBytes(bad,new byte[28]);Reject<InvalidDataException>(()=>SymbolSearchService.Read(bad),"unknown signature");
        var data=MakeSymbols(false,false);BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(28),uint.MaxValue);File.WriteAllBytes(bad,data);var partial=SymbolSearchService.Read(bad);Check(partial.Symbols.Count==1&&partial.SkippedCount==1,"invalid name offset");
        data=MakeSymbols(false,false);File.WriteAllBytes(bad,data[..^1]);Reject<InvalidDataException>(()=>SymbolSearchService.Read(bad),"truncated symbols");
        using(var cancelled=new CancellationTokenSource()){cancelled.Cancel();Reject<OperationCanceledException>(()=>SymbolSearchService.Read(sym,cancelled.Token),"symbol cancellation");}
        Console.WriteLine($"Symbols: {catalog.Symbols.Count} entries and malformed/hashed/debug variants checked");

        var parentA=Path.Combine(scratch,"A");var parentB=Path.Combine(scratch,"B");var a=Path.Combine(parentA,"03.75.00-OTA_A");var b=Path.Combine(parentB,"03.76.00-OTA_B");Directory.CreateDirectory(Path.Combine(a,"sub"));Directory.CreateDirectory(Path.Combine(b,"sub"));
        foreach(var folder in new[]{a,b}){File.WriteAllText(Path.Combine(folder,"same.txt"),"same");File.WriteAllText(Path.Combine(folder,"sub","été.txt"),"été");}
        File.WriteAllText(Path.Combine(a,"modified.bin"),"ABCD");File.WriteAllText(Path.Combine(b,"modified.bin"),"ABCE");
        File.WriteAllText(Path.Combine(a,"deleted.txt"),"old");File.WriteAllText(Path.Combine(b,"added.txt"),"new");File.WriteAllText(Path.Combine(b,"=formula.csv"),"data");
        var service=new ExtractionComparisonService();var result=service.CompareAsync(parentA,parentB).GetAwaiter().GetResult();
        Check(result.RootA==a&&result.RootB==b,"automatic version root");
        Check(result.Files.Count(f=>f.Difference==FileDifference.Identical)==2,"identical content");
        Check(result.Files.Single(f=>f.RelativePath=="modified.bin").Difference==FileDifference.Modified,"same-size modified content");
        Check(result.Files.Single(f=>f.RelativePath=="deleted.txt").Difference==FileDifference.Removed,"removed from B");
        Check(result.Files.Count(f=>f.Difference==FileDifference.Added)==2,"added in B");
        Check(result.Files.All(f=>!f.RelativePath.StartsWith("03.")),"version prefix excluded");
        var csv=Path.Combine(scratch,"comparison.csv");ExtractionComparisonService.ExportCsv(result,csv);var csvBytes=File.ReadAllBytes(csv);Check(csvBytes.Take(3).SequenceEqual(new byte[]{239,187,191}),"UTF8 CSV BOM");Check(File.ReadAllText(csv).Contains("'="),"spreadsheet formula escaped");
        Reject<IOException>(()=>ExtractionComparisonService.ExportCsv(result,csv),"CSV never overwrites");Check(File.ReadAllBytes(csv).SequenceEqual(csvBytes),"CSV preserved");
        Reject<InvalidOperationException>(()=>ExtractionComparisonService.ExportCsv(result,Path.Combine(a,"blocked.csv")),"CSV cannot write to A");
        Reject<InvalidOperationException>(()=>ExtractionComparisonService.ExportCsv(result,Path.Combine(b,"blocked.csv")),"CSV cannot write to B");
        using(var locked=new FileStream(Path.Combine(a,"modified.bin"),FileMode.Open,FileAccess.ReadWrite,FileShare.None))
        {var errors=service.CompareAsync(a,b).GetAwaiter().GetResult();Check(errors.Files.Single(f=>f.RelativePath=="modified.bin").Difference==FileDifference.Error,"unreadable file not claimed identical");}
        using(var cancelled=new CancellationTokenSource())
        {
            var progress=new ImmediateProgress<string>(_=>cancelled.Cancel());Reject<OperationCanceledException>(()=>service.CompareAsync(a,b,progress,cancelled.Token).GetAwaiter().GetResult(),"comparison cancellation while hashing");
        }
        var same=service.CompareAsync(root,root).GetAwaiter().GetResult();Check(same.Files.Count==11&&same.Files.All(f=>f.Difference==FileDifference.Identical),"real extraction against itself");
        Console.WriteLine("Comparison: added/removed/modified, same-size changes, unreadable files, cancellation, CSV checked");

        var graphics=new GraphicsCatalogService().Analyze(root)!;var selection=graphics.Images.Take(3).ToList();selection.Add(selection[0] with {Index=99999,Offset=long.MaxValue,PackedSize=1});
        var batch=Task.Run(()=>GraphicBatchExportService.Export(graphics,selection,scratch,root)).GetAwaiter().GetResult();
        Check(batch.Exported==3&&batch.Failed==1&&batch.Requested==4&&!batch.Cancelled,"batch partial failure counted");Check(Directory.GetFiles(batch.Directory,"*.png").Length==3,"exact filtered selection exported");
        using(var metadata=JsonDocument.Parse(File.ReadAllText(Path.Combine(batch.Directory,"provenance.json"))))
        {Check(metadata.RootElement.GetProperty("Requested").GetInt32()==4&&metadata.RootElement.GetProperty("Failed").GetInt32()==1,"batch provenance");Check(metadata.RootElement.GetProperty("SourceSha256").GetString()==Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(graphics.ImageDatabasePath))),"IDB source hash");}
        Check(File.ReadAllLines(Path.Combine(batch.Directory,"inventaire.csv")).Length==5,"batch inventory includes failed row");
        using(var cancellation=new CancellationTokenSource())
        {
            var progress=new ImmediateProgress<string>(_=>cancellation.Cancel());
            var stopped=Task.Run(()=>GraphicBatchExportService.Export(graphics,graphics.Images.Take(3).ToList(),scratch,root,progress,cancellation.Token)).GetAwaiter().GetResult();
            Check(stopped.Cancelled&&stopped.Exported==1&&Directory.GetFiles(stopped.Directory,"*.png").Length==1,"batch cancellation preserves completed images");
            using var meta=JsonDocument.Parse(File.ReadAllText(Path.Combine(stopped.Directory,"provenance.json")));Check(meta.RootElement.GetProperty("NotProcessed").GetInt32()==2,"not processed count");
        }
        Reject<InvalidOperationException>(()=>GraphicBatchExportService.Export(graphics,graphics.Images.Take(1).ToList(),Path.GetDirectoryName(graphics.ImageDatabasePath)!,root),"batch cannot write inside extraction");
        using(var cancellation=new CancellationTokenSource()){cancellation.Cancel();Reject<OperationCanceledException>(()=>GraphicBatchExportService.Export(graphics,selection,scratch,root,null,cancellation.Token),"batch cancellation before writes");}
        foreach(var file in before)Check(file.Value.SequenceEqual(SHA256.HashData(File.ReadAllBytes(file.Key))),"reference unchanged");
        Console.WriteLine($"PASS {checks} focused checks; source files unchanged; scratch={scratch}");
    }
    private static byte[] MakeSymbols(bool hashed,bool dwarf)
    {
        using var memory=new MemoryStream();using var writer=new BinaryWriter(memory,Encoding.ASCII,true);writer.Write(new byte[20]);
        writer.Write(0x1000u);writer.Write(0x1010u);writer.Write(4u);writer.Write(0x2000u);writer.Write(0x2004u);writer.Write(10u);
        writer.Write(hashed?2u:0u);if(hashed)writer.Write(new byte[8]);
        writer.Write(dwarf?1u:0u);if(dwarf){writer.Write(1u);writer.Write(4u);writer.Write(new byte[12]);writer.Write(0u);}
        writer.Write(Encoding.ASCII.GetBytes("alpha\0Beta\0"));var data=memory.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(data,0xB12791EE);BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(8),(uint)data.Length-20);BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(12),2);BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(16),(uint)data.Length-44);return data;
    }
}
