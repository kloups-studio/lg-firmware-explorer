using System.IO;

namespace LGFirmwareExplorer.Models;

public enum ModificationLevel
{
    Green,
    Yellow,
    Red
}

public sealed record AnalysisItem(
    string Name,
    string Category,
    string Kind,
    string Role,
    string Explanation,
    ModificationLevel Level,
    string Confidence,
    FileSystemInfo? Source = null,
    IReadOnlyList<PropertyEntry>? Details = null)
{
    public string LevelLabel => Level switch
    {
        ModificationLevel.Green => "Vert — exploitable",
        ModificationLevel.Yellow => "Jaune — format à décoder",
        _ => "Rouge — composant critique"
    };

    public string SafetyExplanation => Level switch
    {
        ModificationLevel.Green => "Lecture, copie, recherche et export possibles sur une copie de travail.",
        ModificationLevel.Yellow => "Modification théoriquement possible après décodage complet du format. Ne pas réinjecter en l’état.",
        _ => "Ne pas modifier pour une réinjection : cet élément participe au démarrage ou à l’intégrité du firmware."
    };
}

