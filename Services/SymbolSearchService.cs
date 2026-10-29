using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Text;
using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public static class SymbolSearchService
{
    public static SymbolCatalog Read(string path,CancellationToken cancellation=default)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<28||stream.Length>128*1024*1024)throw new InvalidDataException("Taille de carte de symboles non prise en charge.");
        var bytes=new byte[(int)stream.Length];stream.ReadExactly(bytes);
        uint Read(int offset)
        {
            if(offset<0||offset>bytes.Length-4)throw new InvalidDataException("Carte de symboles tronquée.");
            return BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset,4));
        }
        if(Read(0)!=0xB12791EE)throw new InvalidDataException("La signature de ce fichier n’est pas celle d’une carte LG reconnue.");
        var size=Read(8);var count=Read(12);var tail=Read(16);
        if(size+20UL!=(ulong)bytes.Length||count>1000000||tail+12UL*count!=size)throw new InvalidDataException("Dimensions de la carte de symboles incohérentes.");
        var position=checked(20+(int)count*12);
        var hash=Read(position);position+=4;
        if(hash==2)position=checked(position+(int)((count+1)&~1u)*4);
        else if(hash!=0)throw new InvalidDataException("Version de table de hachage non reconnue.");
        var dwarf=Read(position);position+=4;
        if(dwarf==1)
        {
            var lists=Read(position);var dataSize=Read(position+4);
            var end=(ulong)position+8+lists*8UL+dataSize;
            if(end>(ulong)bytes.Length)throw new InvalidDataException("Données de débogage tronquées.");
            position=(int)end;
        }
        else if(dwarf==0)position-=4;
        else throw new InvalidDataException("Version des données de débogage non reconnue.");
        if(position>=bytes.Length)throw new InvalidDataException("Table des noms absente.");
        var symbols=new List<FirmwareSymbol>((int)count);var skipped=0;
        var names=new Dictionary<int,string>();long nameCharacters=0;
        for(var index=0;index<count;index++)
        {
            cancellation.ThrowIfCancellationRequested();var record=20+(int)index*12;
            var nameOffset=(ulong)position+Read(record+8);
            if(nameOffset>=(ulong)bytes.Length){skipped++;continue;}
            var start=(int)nameOffset;var length=Array.IndexOf(bytes,(byte)0,start,Math.Min(65537,bytes.Length-start))-start;
            if(length<=0||length>65536){skipped++;continue;}
            if(!names.TryGetValue(start,out var name))
            {
                nameCharacters+=length;
                if(nameCharacters>32*1024*1024)throw new InvalidDataException("La table des noms dépasse la limite de mémoire de l’index.");
                name=Encoding.ASCII.GetString(bytes,start,length);names.Add(start,name);
            }
            symbols.Add(new FirmwareSymbol(Read(record),Read(record+4),name));
        }
        return new SymbolCatalog(Path.GetFullPath(path),symbols,skipped);
    }
    public static IReadOnlyList<FirmwareSymbol> Filter(IEnumerable<FirmwareSymbol> symbols,string query)
    {
        var tokens=query.Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        return symbols.Where(symbol=>tokens.All(token=>
        {
            var address=token.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?token[2..]:token;
            var inRange=token.StartsWith("0x",StringComparison.OrdinalIgnoreCase)&&uint.TryParse(address,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var value)&&
                value>=symbol.Address&&value<symbol.EndAddress;
            return symbol.Name.Contains(token,StringComparison.OrdinalIgnoreCase)||symbol.AddressText.Contains(token,StringComparison.OrdinalIgnoreCase)||symbol.EndText.Contains(token,StringComparison.OrdinalIgnoreCase)||inRange;
        })).OrderBy(s=>s.Address).ThenBy(s=>s.Name,StringComparer.Ordinal).ToList();
    }
}
