using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public sealed class ProgramArchitectureService
{
    private static readonly Regex SourcePath = new(@"/(?:[^\x00-\x1F/]+/)+[^/\x00-\x1F]+\.(?:c|cpp|cc|S)", RegexOptions.Compiled);

    private static readonly (string Name, string Role, string Description, string[] Markers)[] Definitions =
    [
        ("Interface et affichage", "Menus, graphismes et qualité d’image", "Affichage, composition graphique, réglages d’image et fenêtres vidéo.", ["/gfx/", "/display/", "/pq/", "/video/", "osd", "ui_"]),
        ("Audio", "Son et sorties audio", "Pilotes audio, traitement du son, volume et amplificateurs.", ["/audio/", "sound", "spdif"]),
        ("Télévision et programmes", "Chaînes, EPG, sous-titres et services", "Réception, guide des programmes, informations de service et sous-titres.", ["/tuner/", "/si/", "/epg", "/subt/", "/channel", "/cm/"]),
        ("Entrées et télécommande", "Commandes de l’utilisateur", "Clavier, télécommande, HDMI et gestion des sources externes.", ["keyboard", "remote", "/input", "/hdmi", "/avblock/"]),
        ("Matériel et pilotes", "Communication avec les composants", "Bus I²C, GPIO, mémoire non volatile et pilotes bas niveau.", ["/drivers/", "/gpio/", "/i2c/", "/nvm/", "/micom"]),
        ("Système", "Base logicielle et tâches", "Mémoire, minuteries, architecture MIPS, adaptation Linux et utilitaires internes.", ["/osa/", "/arch/", "/xlibc/", "/memory", "/util/"]),
        ("Accès conditionnel", "Modules CI et contrôle d’accès", "Gestion du module Common Interface, sessions et ressources associées.", ["/ci/", "/cas/"]),
        ("Multimédia et services", "Lecture et services interactifs", "Moteurs multimédias, MHEG et fonctions de service.", ["/mre/", "/mheg/", "/sumdsvc/"])
    ];

    public ProgramArchitecture? Analyze(string rootPath)
    {
        var symbolFile = new DirectoryInfo(rootPath).EnumerateFiles("*.sym", SearchOption.AllDirectories).FirstOrDefault();
        if (symbolFile is null) return null;

        var paths = ExtractAsciiStrings(symbolFile.FullName)
            .SelectMany(value => SourcePath.Matches(value).Select(match => match.Value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var assigned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var modules = new List<ArchitectureModule>();
        foreach (var definition in Definitions)
        {
            var files = paths.Where(path => !assigned.Contains(path) && definition.Markers.Any(marker => path.Contains(marker, StringComparison.OrdinalIgnoreCase))).ToList();
            foreach (var file in files) assigned.Add(file);
            if (files.Count > 0) modules.Add(new ArchitectureModule(definition.Name, definition.Role, definition.Description, files));
        }

        var other = paths.Where(path => !assigned.Contains(path)).ToList();
        if (other.Count > 0)
            modules.Add(new ArchitectureModule("Autres composants", "Code source non classé", "Chemins techniques présents dans la carte de symboles mais non rattachés à un groupe connu.", other));

        return new ProgramArchitecture(symbolFile.FullName, modules);
    }

    private static IEnumerable<string> ExtractAsciiStrings(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var builder = new StringBuilder();
        foreach (var value in bytes)
        {
            if (value is >= 32 and <= 126) builder.Append((char)value);
            else
            {
                if (builder.Length >= 8) yield return builder.ToString();
                builder.Clear();
            }
        }
        if (builder.Length >= 8) yield return builder.ToString();
    }
}
