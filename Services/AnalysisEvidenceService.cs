using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public static class AnalysisEvidenceService
{
    public static string Describe(AnalysisItem item)
    {
        if (item.Name.EndsWith(".pak", StringComparison.OrdinalIgnoreCase) && !item.Name.Equals("kern.pak", StringComparison.OrdinalIgnoreCase))
            return "Rôle déduit du nom du paquet ; cette classification ne vérifie pas son contenu.";
        if (item.Name.EndsWith(".sym", StringComparison.OrdinalIgnoreCase))
            return "Classification par extension .sym. La lecture détaillée de sa table est disponible dans l’outil Symboles.";
        if (item.Details?.Count > 0)
            return "Indices lus dans le fichier, détaillés ci-dessous. Le rôle interprété peut également dépendre de son nom.";
        return "Classification fondée sur le nom ou l’extension ; sans signature détaillée ici, le rôle doit être confirmé.";
    }
}
