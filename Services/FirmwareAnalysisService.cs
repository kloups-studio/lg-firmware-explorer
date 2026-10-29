using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public sealed class FirmwareAnalysisService
{
    private static readonly Regex ExtractedRootPattern = new(
        @"^(?<version>\d+(?:\.\d+){2,3})-(?<ota>.+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public FirmwareAnalysis Analyze(string outputPath, bool isPartial = false)
    {
        var output = new DirectoryInfo(outputPath);
        if (!output.Exists)
            throw new DirectoryNotFoundException("Le dossier d’extraction est introuvable.");

        var versions = output.EnumerateDirectories().Where(d => ExtractedRootPattern.IsMatch(d.Name)).ToList();
        if (!ExtractedRootPattern.IsMatch(output.Name) && versions.Count > 1)
            throw new InvalidDataException("Plusieurs versions sont présentes : choisissez le dossier d’une seule extraction.");
        var root = ExtractedRootPattern.IsMatch(output.Name) ? output : versions.SingleOrDefault() ?? output;

        var match = ExtractedRootPattern.Match(root.Name);
        var version = match.Success ? match.Groups["version"].Value : "Non déterminée";
        var otaId = match.Success ? match.Groups["ota"].Value : "Non déterminé";
        var items = root.EnumerateFiles("*", SearchOption.AllDirectories)
            .OrderBy(file => file.FullName, StringComparer.CurrentCultureIgnoreCase)
            .Select(Classify)
            .ToList();

        return new FirmwareAnalysis(root.FullName, version, otaId, items, isPartial);
    }

    private static AnalysisItem Classify(FileInfo file)
    {
        var name = file.Name;
        var lower = name.ToLowerInvariant();

        if (lower == "kern.pak")
            return AnalyzeKernel(file);
        if (lower.StartsWith("kern.pak."))
            return Item(file, "Démarrage et noyau", "Noyau décompressé", "Étape intermédiaire du noyau",
                "Charge utile créée pendant le retrait de l’enveloppe et la décompression du noyau.", ModificationLevel.Red, "Confirmé");
        if (name.Equals("RELEASE", StringComparison.OrdinalIgnoreCase))
            return AnalyzeRelease(file);
        if (lower.EndsWith(".sym"))
            return Item(file, "Application LG", "Symboles de développement", "Carte technique de l’application",
                "Contient des noms de modules et des chemins de code source utiles pour comprendre les sous-systèmes internes.", ModificationLevel.Green, "Confirmé");
        if (lower.EndsWith(".lr"))
            return AnalyzeImageDatabase(file);
        if (lower.EndsWith(".utf"))
            return AnalyzeFont(file);
        if (lower.EndsWith(".pak"))
            return AnalyzePackage(file);
        if (lower.EndsWith(".unlzo") || lower.EndsWith(".unpaked"))
            return Item(file, CategoryFromName(lower), "Contenu décompressé", "Étape intermédiaire d’extraction",
                "Copie décompressée produite par epk2extract. Elle sert à accéder au contenu, pas à être réinjectée telle quelle.", ModificationLevel.Red, "Confirmé");

        return Item(file, "Autres éléments", "Format non déterminé", "Élément à identifier",
            "Le fichier est présent dans l’extraction mais son rôle exact n’est pas encore confirmé.", ModificationLevel.Yellow, "Inconnu");
    }

    private static AnalysisItem AnalyzeKernel(FileInfo file)
    {
        var details = new List<PropertyEntry>();
        var explanation = "Image de démarrage u-boot contenant le noyau Linux de la télévision.";
        var confidence = "Probable";

        var header = ReadPrefix(file.FullName, 64);
        if (header.Length >= 64 && BinaryPrimitives.ReadUInt32BigEndian(header) == 0x27051956)
        {
            var timestamp = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(8));
            var loadAddress = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(16));
            var entryPoint = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(20));
            var imageName = Encoding.ASCII.GetString(header, 32, 32).TrimEnd('\0', ' ');
            details.Add(new PropertyEntry("Signature", "u-boot legacy uImage"));
            if (!string.IsNullOrWhiteSpace(imageName)) details.Add(new PropertyEntry("Nom interne", imageName));
            details.Add(new PropertyEntry("Adresse de chargement", $"0x{loadAddress:X8}"));
            details.Add(new PropertyEntry("Point d’entrée", $"0x{entryPoint:X8}"));
            if (timestamp > 0)
                details.Add(new PropertyEntry("Date interne", DateTimeOffset.FromUnixTimeSeconds(timestamp).LocalDateTime.ToString("dd/MM/yyyy HH:mm:ss")));
            confidence = "Confirmé";
        }

        return Item(file, "Démarrage et noyau", "Image de noyau Linux", "Démarrage de la télévision",
            explanation, ModificationLevel.Red, confidence, details);
    }

    private static AnalysisItem AnalyzeRelease(FileInfo file)
    {
        var details = new List<PropertyEntry>();
        var header = ReadPrefix(file.FullName, 24);
        var isElf = header.Length >= 20 && header[0] == 0x7F && header[1] == (byte)'E' && header[2] == (byte)'L' && header[3] == (byte)'F';
        if (isElf)
        {
            details.Add(new PropertyEntry("Format", header[4] == 1 ? "ELF 32 bits" : "ELF 64 bits"));
            details.Add(new PropertyEntry("Boutisme", header[5] == 1 ? "Little endian" : "Big endian"));
            var machine = header[5] == 1
                ? BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(18))
                : BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(18));
            details.Add(new PropertyEntry("Architecture", machine == 8 ? "MIPS" : $"Code machine {machine}"));
        }

        return Item(file, "Application LG", isElf ? "Exécutable ELF MIPS" : "Exécutable principal",
            "Application principale de la télévision",
            "Regroupe une grande partie de la logique, des pilotes et des fonctions d’interface dans un exécutable monolithique.",
            ModificationLevel.Red, isElf ? "Confirmé" : "Probable", details);
    }

    private static AnalysisItem AnalyzeImageDatabase(FileInfo file)
    {
        var prefix = Encoding.ASCII.GetString(ReadPrefix(file.FullName, 512));
        var version = Regex.Match(prefix, @"IDB_VERSION=(?<value>[^\r\n]+)").Groups["value"].Value.Trim();
        var count = Regex.Match(prefix, @"IDB_NUM_IMG=(?<value>\d+)").Groups["value"].Value;
        var details = new List<PropertyEntry>();
        if (version.Length > 0) details.Add(new PropertyEntry("Version IDB", version));
        if (count.Length > 0) details.Add(new PropertyEntry("Images annoncées", count));

        var explanation = count.Length > 0
            ? $"Base propriétaire LG dont l’en-tête annonce {count} images. Le nom suggère des ressources européennes prévues pour une interface de 1366 pixels."
            : "Base propriétaire LG contenant vraisemblablement des ressources graphiques de l’interface.";
        return Item(file, "Ressources graphiques", "Base d’images LG", "Images et éléments visuels de l’interface",
            explanation, ModificationLevel.Yellow, count.Length > 0 ? "Confirmé partiellement" : "Probable", details);
    }

    private static AnalysisItem AnalyzeFont(FileInfo file)
    {
        var header = ReadPrefix(file.FullName, 4);
        var hasUtfSignature = header.Length >= 3 && header[0] == (byte)'U' && header[1] == (byte)'T' && header[2] == (byte)'F';
        var details = hasUtfSignature
            ? new[] { new PropertyEntry("Signature", "UTF") }
            : Array.Empty<PropertyEntry>();
        return Item(file, "Polices et affichage", "Ressource de police LG", "Glyphes et caractères affichés",
            "Le nom et la structure sont cohérents avec une police ou un atlas de glyphes européen au format propriétaire LG.",
            ModificationLevel.Yellow, hasUtfSignature ? "Confirmé partiellement" : "Probable", details);
    }

    private static AnalysisItem AnalyzePackage(FileInfo file)
    {
        var category = CategoryFromName(file.Name.ToLowerInvariant());
        var role = category switch
        {
            "Application LG" => "Conteneur de l’application principale",
            "Ressources graphiques" => "Conteneur des ressources visuelles",
            "Polices et affichage" => "Conteneur des éléments d’affichage",
            _ => "Conteneur interne du firmware"
        };
        return Item(file, category, "Paquet PAK", role,
            "Bloc interne du firmware. Son contenu peut être extrait, mais sa reconstruction exige de préserver compression, tailles et intégrité.",
            ModificationLevel.Red, "Probable");
    }

    private static string CategoryFromName(string lowerName)
    {
        if (lowerName.StartsWith("kern")) return "Démarrage et noyau";
        if (lowerName.StartsWith("lgap")) return "Application LG";
        if (lowerName.StartsWith("lgre")) return "Ressources graphiques";
        if (lowerName.StartsWith("lgfo")) return "Polices et affichage";
        return "Autres éléments";
    }

    private static AnalysisItem Item(
        FileInfo file,
        string category,
        string kind,
        string role,
        string explanation,
        ModificationLevel level,
        string confidence,
        IReadOnlyList<PropertyEntry>? details = null) =>
        new(file.Name, category, kind, role, explanation, level, confidence, file, details);

    private static byte[] ReadPrefix(string path, int count)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var buffer = new byte[Math.Min(count, (int)Math.Min(stream.Length, int.MaxValue))];
        var read = stream.Read(buffer, 0, buffer.Length);
        return read == buffer.Length ? buffer : buffer[..read];
    }
}

