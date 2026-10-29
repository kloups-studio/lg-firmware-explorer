namespace LGFirmwareExplorer.Models;

public sealed record FirmwareSymbol(uint Address,uint EndAddress,string Name)
{
    public string AddressText=>$"0x{Address:X8}";
    public string EndText=>$"0x{EndAddress:X8}";
    public string SizeText=>EndAddress>Address?$"{EndAddress-Address:N0} octets":"—";
}
public sealed record SymbolCatalog(string SourcePath,IReadOnlyList<FirmwareSymbol> Symbols,int SkippedCount);
public enum FileDifference { Identical,Modified,Added,Removed,Error }
public sealed record ComparedFile(string RelativePath,FileDifference Difference,long? SizeA,long? SizeB,string? HashA,string? HashB,string? Error)
{
    public string State=>Difference switch {FileDifference.Identical=>"Identique",FileDifference.Modified=>"Modifié",FileDifference.Added=>"Ajouté",FileDifference.Removed=>"Supprimé",_=>"Erreur"};
    public string SizeAText=>SizeA is long a?$"{a:N0}":"—";
    public string SizeBText=>SizeB is long b?$"{b:N0}":"—";
}
public sealed record ExtractionComparison(string RootA,string RootB,DateTimeOffset ComparedAt,IReadOnlyList<ComparedFile> Files,IReadOnlyList<string> Warnings);
public sealed record GraphicBatchResult(string Directory,int Exported,int Failed,int Requested,bool Cancelled);
