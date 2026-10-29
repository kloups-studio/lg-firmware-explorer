using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public sealed class ExtractionComparisonService
{
    private sealed record Snapshot(string Path,long? Size,string? Hash,string? Error);
    private static readonly Regex VersionFolder=new(@"^\d+(?:\.\d+){2,3}-.+$",RegexOptions.CultureInvariant);
    public static string ResolveRoot(string path)
    {
        var root=new DirectoryInfo(path);
        if(!root.Exists)throw new DirectoryNotFoundException("Le dossier d’extraction est introuvable.");
        if(VersionFolder.IsMatch(root.Name))return root.FullName;
        var children=root.EnumerateDirectories().Where(d=>VersionFolder.IsMatch(d.Name)).Take(2).ToList();
        return children.Count==1?children[0].FullName:root.FullName;
    }
    private static Dictionary<string,FileInfo> Inventory(string root,ICollection<string> warnings,CancellationToken cancellation)
    {
        var result=new Dictionary<string,FileInfo>(StringComparer.OrdinalIgnoreCase);var pending=new Stack<DirectoryInfo>();pending.Push(new(root));
        while(pending.TryPop(out var directory))
        {
            cancellation.ThrowIfCancellationRequested();
            if((directory.Attributes&FileAttributes.ReparsePoint)!=0){warnings.Add("Lien ignoré : "+directory.FullName);continue;}
            foreach(var item in directory.EnumerateFileSystemInfos())
            {
                if((item.Attributes&FileAttributes.ReparsePoint)!=0){warnings.Add("Lien ignoré : "+item.FullName);continue;}
                if(item is DirectoryInfo child)pending.Push(child);
                else if(item is FileInfo file)result.Add(System.IO.Path.GetRelativePath(root,file.FullName),file);
            }
        }
        return result;
    }
    public async Task<ExtractionComparison> CompareAsync(string a,string b,IProgress<string>? progress=null,CancellationToken cancellation=default)
    {
        var rootA=ResolveRoot(a);var rootB=ResolveRoot(b);var warnings=new List<string>();
        var filesA=Inventory(rootA,warnings,cancellation);var filesB=Inventory(rootB,warnings,cancellation);
        var snapshotsA=new Dictionary<string,Snapshot>(StringComparer.OrdinalIgnoreCase);var snapshotsB=new Dictionary<string,Snapshot>(StringComparer.OrdinalIgnoreCase);
        int completed=0,total=filesA.Count+filesB.Count;var progressClock=System.Diagnostics.Stopwatch.StartNew();
        async Task ReadAll(Dictionary<string,FileInfo> files,Dictionary<string,Snapshot> target,string label)
        {
            foreach(var pair in files)
            {
                cancellation.ThrowIfCancellationRequested();
                try
                {
                    var file=pair.Value;file.Refresh();var size=file.Length;var modified=file.LastWriteTimeUtc;
                    await using var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.Read,128*1024,true);
                    var hash=Convert.ToHexString(await SHA256.HashDataAsync(stream,cancellation));file.Refresh();
                    if(file.Length!=size||file.LastWriteTimeUtc!=modified)throw new IOException("Fichier modifié pendant la lecture.");
                    target.Add(pair.Key,new(pair.Key,size,hash,null));
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
                {target.Add(pair.Key,new(pair.Key,null,null,ex.Message));}
                completed++;
                if(completed==1||completed==total||progressClock.ElapsedMilliseconds>=100){progress?.Report($"Vérification {label} : {completed:N0}/{total:N0} fichiers");progressClock.Restart();}
            }
        }
        await ReadAll(filesA,snapshotsA,"A");await ReadAll(filesB,snapshotsB,"B");
        var rows=new List<ComparedFile>();
        foreach(var path in filesA.Keys.Union(filesB.Keys,StringComparer.OrdinalIgnoreCase).OrderBy(p=>p,StringComparer.OrdinalIgnoreCase))
        {
            cancellation.ThrowIfCancellationRequested();snapshotsA.TryGetValue(path,out var left);snapshotsB.TryGetValue(path,out var right);
            var state=left?.Error is not null||right?.Error is not null?FileDifference.Error:left is null?FileDifference.Added:right is null?FileDifference.Removed:left.Hash==right.Hash?FileDifference.Identical:FileDifference.Modified;
            rows.Add(new(path,state,left?.Size,right?.Size,left?.Hash,right?.Hash,string.Join(" ; ",new[]{left?.Error,right?.Error}.Where(e=>e is not null))));
        }
        return new(rootA,rootB,DateTimeOffset.UtcNow,rows,warnings);
    }
    public static string CsvCell(string? value)
    {
        value??="";
        if(value.TrimStart().StartsWith('=')||value.TrimStart().StartsWith('+')||value.TrimStart().StartsWith('-')||value.TrimStart().StartsWith('@'))value="'"+value;
        return "\""+value.Replace("\"","\"\"")+"\"";
    }
    public static void ExportCsv(ExtractionComparison result,string destination)
    {
        GraphicExportService.ValidateDestination(destination,result.RootA);GraphicExportService.ValidateDestination(destination,result.RootB);
        using var writer=new StreamWriter(new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None),new UTF8Encoding(true));
        writer.WriteLine("Dossier A;Dossier B;Date UTC;Chemin relatif;État;Taille A;Taille B;SHA256 A;SHA256 B;Erreur");
        foreach(var item in result.Files)
            writer.WriteLine(string.Join(";",new[]{result.RootA,result.RootB,result.ComparedAt.ToString("O"),item.RelativePath,item.State,item.SizeA?.ToString(),item.SizeB?.ToString(),item.HashA,item.HashB,item.Error}.Select(CsvCell)));
        foreach(var warning in result.Warnings)writer.WriteLine(string.Join(";",new[]{result.RootA,result.RootB,result.ComparedAt.ToString("O"),"","Avertissement","","","","",warning}.Select(CsvCell)));
    }
}
