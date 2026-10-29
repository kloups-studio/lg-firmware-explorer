using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;
using LGFirmwareExplorer.Models;
using LGFirmwareExplorer.Services;

internal static class Program
{
    static int checks;
    static void Check(bool value, string name) { if(!value) throw new Exception(name); checks++; }
    static void Reject<T>(Action action, string name) where T:Exception
    { try { action(); } catch(T) { checks++; return; } throw new Exception("Not rejected: "+name); }
    static void CheckSynthetic(GraphicsCatalogService service,string scratch)
    {
        void Sample(string name,ushort[] palette,byte[] commands,ushort[] expected)
        {
            var data=new byte[12+palette.Length*2+commands.Length];
            data[0]=(byte)'1';data[1]=(byte)'6';
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(2),(ushort)expected.Length);
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(4),1);
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(6),(ushort)palette.Length);
            for(int i=0;i<palette.Length;i++) BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(8+i*2),palette[i]);
            BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(8+palette.Length*2),(uint)expected.Length);
            commands.CopyTo(data,12+palette.Length*2);
            var path=Path.Combine(scratch,name+".blob");File.WriteAllBytes(path,data);
            var decoded=service.Decode(path,new(1,expected.Length,1,palette.Length,data.Length,0,[]));
            var pixels=expected.SelectMany(v=>new byte[]{(byte)((v&31)*255/31),(byte)((v>>5&31)*255/31),(byte)((v>>10&31)*255/31),255}).ToArray();
            Check(decoded.BgraPixels.SequenceEqual(pixels),name);
        }
        const ushort r=0x7C00,g=0x03E0,b=0x001F;
        Sample("literal-rgb555",[r,g,b],[0x43,0,1,2],[r,g,b]);
        Sample("cache-start-and-snapshot",[r,g,b],[0x43,0,1,2,0x85,1],[r,g,b,g,b,r,r,r]);
        Sample("zero-initial-cache",[r],[0x81,0],[r]);
        Sample("run",[r,g],[3,1],[g,g,g]);
        Sample("raw",[],[0xE3,0x7C,0,3,0xE0,0,0x1F],[r,g,b]);
        var longPalette=new ushort[257];longPalette[256]=g;
        Sample("wide-palette-index",longPalette,[0xC1,0],[g]);
        var literals=Enumerable.Range(0,256).Select(i=>(byte)(i%3)).ToArray();
        var stream=new List<byte>();
        for(int i=0;i<256;i+=63){int n=Math.Min(63,256-i);stream.Add((byte)(0x40|n));stream.AddRange(literals.Skip(i).Take(n));}
        stream.AddRange(new byte[]{0x84,254});
        var palette3=new ushort[]{r,g,b};
        Sample("cache-wrap",palette3,stream.ToArray(),literals.Select(i=>palette3[i]).Concat(new[]{palette3[literals[254]],palette3[literals[255]],r,g}).ToArray());
    }
    [STAThread]
    static void Main(string[] args)
    {
        if(args.Length == 1 && args[0] == "--synthetic")
        {
            var temporary=Path.Combine(Path.GetTempPath(),"LGFirmwareExplorer-checks-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporary);
            CheckSynthetic(new GraphicsCatalogService(),temporary);
            Console.WriteLine($"PASS {checks} synthetic codec checks; no firmware required");
            return;
        }
        if(args.Length != 1) throw new ArgumentException("Indiquer le dossier d’extraction de référence V03.75.00.");
        var root = Path.GetFullPath(args[0]);
        var scratch = Path.Combine(AppContext.BaseDirectory,"cases-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        var analysis = new FirmwareAnalysisService().Analyze(root);
        var before = Directory.GetFiles(root,"*",SearchOption.AllDirectories).ToDictionary(p=>p,p=>SHA256.HashData(File.ReadAllBytes(p)));
        var service = new GraphicsCatalogService();
        var catalog = service.Analyze(analysis.RootPath)!;
        Check(catalog.Images.Count==1309 && catalog.DeclaredCount==1592,"reference count");
        var expectedHashes = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","pixel-sha256.json")))!;
        foreach(var image in catalog.Images)
        {
            var d = service.Decode(catalog.ImageDatabasePath,image);
            Check(d.BgraPixels.Length==d.Width*d.Height*4,"pixel length");
            Check(Convert.ToHexString(SHA256.HashData(d.BgraPixels)).Equals(expectedHashes[image.Index.ToString()],StringComparison.OrdinalIgnoreCase),"independent pixel oracle");
        }
        Console.WriteLine($"Reference: {catalog.Images.Count} decoded and matching independent pixel hashes; {catalog.InvalidEntryCount} invalid entries");
        CheckSynthetic(service,scratch);
        var first = catalog.Images[0];
        Check(GraphicsQueryService.Filter(catalog.Images,$"{first.Width}x{first.Height}",0,0,0).Contains(first),"dimension search");
        Check(GraphicsQueryService.Filter(catalog.Images,$"0x{first.Offset:X}",0,0,0).Contains(first),"offset search");
        Check(GraphicsQueryService.Filter(catalog.Images,first.Colors[0].ToLowerInvariant(),0,0,0).Contains(first),"palette search");
        Check(GraphicsQueryService.Filter(catalog.Images,"impossible-no-resource",0,0,0).Count==0,"no results");
        var sizes=Enumerable.Range(1,3).SelectMany(n=>GraphicsQueryService.Filter(catalog.Images,"",n,0,0)).ToList();
        Check(sizes.Count==catalog.Images.Count && sizes.Distinct().Count()==sizes.Count,"size partition");
        Check(GraphicsQueryService.Filter(catalog.Images,"",0,2,0).Count==0,"unsupported filter");
        for(int sort=1;sort<=3;sort++)
        {
            var sorted=GraphicsQueryService.Filter(catalog.Images,"",0,0,sort);
            Func<GraphicResource,long> key=sort switch {1=>i=>(long)i.Width*i.Height,2=>i=>i.PackedSize,_=>i=>i.PaletteSize};
            Check(sorted.Zip(sorted.Skip(1)).All(pair=>key(pair.First)>=key(pair.Second)),"sort");
        }
        var decoded=service.Decode(catalog.ImageDatabasePath,first);
        var bitmap=GraphicExportService.CreateBitmap(decoded);
        var png=Path.Combine(scratch,"export.png");
        GraphicExportService.ExportPng(png,bitmap,analysis.RootPath);
        using(var stream=File.OpenRead(png))
        {
            var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
            var pixels=new byte[decoded.BgraPixels.Length]; frame.CopyPixels(pixels,decoded.Width*4,0);
            Check(frame.PixelWidth==decoded.Width && frame.PixelHeight==decoded.Height && pixels.SequenceEqual(decoded.BgraPixels),"PNG pixel round trip");
        }
        var pngHash=SHA256.HashData(File.ReadAllBytes(png));
        Reject<IOException>(()=>GraphicExportService.ExportPng(png,bitmap,analysis.RootPath),"overwrite");
        Check(pngHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(png))),"existing PNG preserved");
        Reject<InvalidOperationException>(()=>GraphicExportService.ExportPng(Path.Combine(analysis.RootPath,"blocked.png"),bitmap,analysis.RootPath),"extraction protected");
        Reject<InvalidDataException>(()=>service.Decode(catalog.ImageDatabasePath,first with {Offset=-1}),"negative offset");
        Reject<InvalidDataException>(()=>service.Decode(catalog.ImageDatabasePath,first with {Offset=long.MaxValue}),"large offset");
        Reject<InvalidDataException>(()=>service.Decode(catalog.ImageDatabasePath,first with {PackedSize=long.MaxValue}),"large size");
        var caseFolder=Path.Combine(scratch,"bad-idb");Directory.CreateDirectory(caseFolder);
        var bytes=File.ReadAllBytes(catalog.ImageDatabasePath);
        var table=System.Text.Encoding.ASCII.GetString(bytes,0,512).IndexOf("IDB_HDR_ENDMARK\n",StringComparison.Ordinal)+"IDB_HDR_ENDMARK\n".Length;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(table+12),uint.MaxValue);
        File.WriteAllBytes(Path.Combine(caseFolder,"bad.lr"),bytes);
        Reject<InvalidDataException>(()=>service.Analyze(caseFolder),"malformed table");
        var blob=File.ReadAllBytes(catalog.ImageDatabasePath).AsSpan((int)first.Offset,(int)first.PackedSize).ToArray();
        var blobPath=Path.Combine(scratch,"blob");File.WriteAllBytes(blobPath,blob[..^1]);
        Reject<InvalidDataException>(()=>service.Decode(blobPath,first with {Offset=0}),"truncated stream");
        blob[0]=(byte)'X';File.WriteAllBytes(blobPath,blob);
        Reject<InvalidDataException>(()=>service.Decode(blobPath,first with {Offset=0}),"unknown format");
        var architecture=new ProgramArchitectureService().Analyze(analysis.RootPath)!;
        Check(architecture.SourceFileCount==855,"architecture regression");
        foreach(var file in before) Check(file.Value.SequenceEqual(SHA256.HashData(File.ReadAllBytes(file.Key))),"source unchanged");
        Console.WriteLine($"PASS {checks} checks; original extraction unchanged; scratch={scratch}");
    }
}

