using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public static class GraphicBatchExportService
{
    private sealed record Row(int Index,int Width,int Height,long Offset,string Format,string File,string Hash,string State,string Error);
    public static GraphicBatchResult Export(GraphicsCatalog catalog,IReadOnlyList<GraphicResource> images,string parent,string extractionRoot,IProgress<string>? progress=null,CancellationToken cancellation=default)
    {
        cancellation.ThrowIfCancellationRequested();
        if(!Directory.Exists(parent))throw new DirectoryNotFoundException("Le dossier d’export est introuvable.");
        var folder=Path.Combine(parent,$"Images_IDB_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..8]}");
        GraphicExportService.ValidateDestination(Path.Combine(folder,"inventaire.csv"),extractionRoot);
        // Keep a read-only handle for the entire export so the source cannot be replaced mid-batch.
        using var source=new FileStream(catalog.ImageDatabasePath,FileMode.Open,FileAccess.Read,FileShare.Read);
        var sourceHash=Convert.ToHexString(SHA256.HashData(source));
        if(Directory.Exists(folder))throw new IOException("Le dossier d’export existe déjà.");
        Directory.CreateDirectory(folder);
        var rows=new List<Row>();var service=new GraphicsCatalogService();int exported=0,failed=0;bool cancelled=false;
        foreach(var image in images)
        {
            if(cancellation.IsCancellationRequested){cancelled=true;break;}
            var name=$"Image_{image.Index:D4}_{image.Width}x{image.Height}_0x{image.Offset:X}.png";
            try
            {
                var decoded=service.Decode(catalog.ImageDatabasePath,image);
                var bitmap=GraphicExportService.CreateBitmap(decoded);var path=Path.Combine(folder,name);
                GraphicExportService.ExportPng(path,bitmap,extractionRoot);
                using var png=File.OpenRead(path);var pngHash=Convert.ToHexString(SHA256.HashData(png));
                rows.Add(new(image.Index,image.Width,image.Height,image.Offset,image.Format,name,pngHash,"Exporté",""));exported++;
            }
            catch(Exception ex) when(ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or OverflowException)
            {rows.Add(new(image.Index,image.Width,image.Height,image.Offset,image.Format,"","","Échec",ex.Message));failed++;}
            progress?.Report($"Export : {rows.Count:N0}/{images.Count:N0} ressources");
        }
        using(var writer=new StreamWriter(new FileStream(Path.Combine(folder,"inventaire.csv"),FileMode.CreateNew,FileAccess.Write,FileShare.None),new UTF8Encoding(true)))
        {
            writer.WriteLine("Index;Largeur;Hauteur;Offset IDB;Format;PNG;SHA256 PNG;État;Erreur");
            foreach(var row in rows)writer.WriteLine(string.Join(";",new[]{row.Index.ToString(),row.Width.ToString(),row.Height.ToString(),$"0x{row.Offset:X}",row.Format,row.File,row.Hash,row.State,row.Error}.Select(ExtractionComparisonService.CsvCell)));
        }
        var metadata=new{Source=catalog.ImageDatabasePath,SourceSha256=sourceHash,DateUtc=DateTimeOffset.UtcNow,Requested=images.Count,Exported=exported,Failed=failed,NotProcessed=images.Count-rows.Count,Cancelled=cancelled,Rendering="Ressources isolées, RGB555 opaque ; transparence et composition TV non interprétées."};
        using(var output=new FileStream(Path.Combine(folder,"provenance.json"),FileMode.CreateNew,FileAccess.Write,FileShare.None))JsonSerializer.Serialize(output,metadata,new JsonSerializerOptions{WriteIndented=true});
        return new(folder,exported,failed,images.Count,cancelled);
    }
}
