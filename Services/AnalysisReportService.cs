using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public static class AnalysisReportService
{
    private static string H(object? value) => WebUtility.HtmlEncode(value?.ToString() ?? "Non disponible");

    public static async Task ExportAsync(string destination, FirmwareAnalysis analysis, string? firmwarePath,
        GraphicsCatalog? graphics, ProgramArchitecture? architecture, CancellationToken token = default)
    {
        var target = GraphicExportService.ValidateDestination(destination, analysis.RootPath);
        if (firmwarePath is not null && Path.GetFullPath(firmwarePath).Equals(target, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Le rapport doit être distinct du firmware source.");
        token.ThrowIfCancellationRequested();
        var b = new StringBuilder("<!doctype html><html lang=\"fr\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\"><title>Rapport LG Firmware Explorer</title><style>body{font:15px/1.55 'Segoe UI',sans-serif;color:#202020;max-width:1100px;margin:36px auto;padding:0 24px}h1{font-size:26px}h2{font-size:20px;margin-top:32px;border-bottom:1px solid #ddd}h3{font-size:17px}table{border-collapse:collapse;width:100%;margin:12px 0}th,td{border:1px solid #ddd;padding:8px;text-align:left;vertical-align:top;overflow-wrap:anywhere}th{background:#f4f4f4}code{font-size:12px;overflow-wrap:anywhere}p{overflow-wrap:anywhere}.notice{background:#f5f5f5;border-left:3px solid #667;padding:12px}small{color:#555}@media print{body{margin:0;max-width:none}h2,h3{break-after:avoid}tr{break-inside:avoid}}</style><body><h1>Rapport d’analyse du firmware</h1>");
        b.Append($"<p>LG Firmware Explorer {H(typeof(AnalysisReportService).Assembly.GetName().Version?.ToString(3))} · Exporté le {H(DateTimeOffset.Now.ToString("dd/MM/yyyy HH:mm:ss zzz"))}</p>");
        b.Append($"<h2>Vue d’ensemble</h2><table><tr><th>Version déduite du dossier</th><td>{H(analysis.Version)}</td></tr><tr><th>Identifiant OTA déduit du dossier</th><td>{H(analysis.OtaId)}</td></tr><tr><th>État de l’analyse</th><td>{(analysis.IsPartial ? "Partielle : extraction potentiellement incomplète" : "Analyse terminée ; exhaustivité de l’extraction non vérifiée")}</td></tr><tr><th>Dossier analysé</th><td>{H(analysis.RootPath)}</td></tr><tr><th>Inventaire</th><td>{analysis.Items.Count} fichiers · {analysis.GreenCount} exploitables · {analysis.YellowCount} à décoder · {analysis.RedCount} critiques</td></tr></table>");
        b.Append("<p class=\"notice\">La version et l’identifiant OTA proviennent du nom du dossier. Le modèle exact de télévision et la compatibilité avec d’autres LG ne sont pas établis par ce rapport. Les empreintes ci-dessous décrivent les fichiers lus au moment de l’export ; elles ne prouvent pas à elles seules que cette extraction provient du firmware sélectionné. Aucun fichier du firmware n’est modifié.</p>");
        b.Append("<h2>Fichier firmware sélectionné</h2>");
        if (firmwarePath is not null)
        {
            var identity = await IdentifyAsync(firmwarePath, token);
            b.Append($"<p>{H(firmwarePath)}</p><p>Taille : {H(identity.Size)} octets<br>SHA-256 : <code>{H(identity.Hash)}</code></p>");
            if (identity.Error is not null) b.Append($"<p>Lecture non confirmée : {H(identity.Error)}</p>");
        }
        else b.Append("<p>Aucun fichier source associé.</p>");
        b.Append("<h2>Ressources graphiques</h2>");
        if (graphics is null) b.Append("<p>Aucune base d’images analysée.</p>");
        else
        {
            b.Append($"<p>Base : {H(graphics.ImageDatabasePath)}<br>Format IDB : {H(graphics.Version)}<br>{graphics.Images.Count:N0} ressources indexées, dont {graphics.Images.Count(i => i.IsSupported):N0} annoncées décodables par le lecteur. En-tête : {graphics.DeclaredCount:N0} images annoncées. Entrées hors limites ignorées : {graphics.InvalidEntryCount}.</p>");
            b.Append("<p>Le catalogue est un inventaire de métadonnées ; cet export ne vérifie pas individuellement le décodage de chaque image. Le rendu actuel utilise RGB555 opaque. Bit 15, transparence et composition des écrans non interprétés ; rendu sur télévision non validé.</p>");
            if (graphics.Images.Count != graphics.DeclaredCount) b.Append("<p><strong>Le nombre indexé diffère de l’en-tête : exhaustivité non confirmée.</strong></p>");
            b.Append($"<p>Ressource UTF : {H(graphics.FontPath)}. Glyphes non décodés ; rôle de police à confirmer.</p>");
        }
        b.Append("<h2>Organisation du programme</h2>");
        if (architecture is null) b.Append("<p>Aucun regroupement de chemins source disponible.</p>");
        else
        {
            b.Append($"<p>{architecture.SourceFileCount:N0} chemins source référencés, répartis dans {architecture.Modules.Count} groupes. Classement par mots-clés dans les chemins ; ce ne sont ni les sources complètes ni des dépendances ou relations d’appel démontrées.</p><ul>");
            foreach (var module in architecture.Modules) b.Append($"<li>{H(module.Name)} : {module.SourceFiles.Count} chemins</li>");
            b.Append("</ul>");
        }
        b.Append("<h2>Inventaire et explications</h2><p>Les niveaux décrivent les possibilités d’exploration et les précautions. Ils ne valident aucune modification ni réinjection dans une télévision. Les rôles peuvent être déduits d’un nom de fichier ; les indices disponibles sont explicités pour chaque élément.</p>");
        foreach (var item in analysis.Items)
        {
            token.ThrowIfCancellationRequested();
            var path = item.Source?.FullName;
            var relative = path is null ? item.Name : Path.GetRelativePath(analysis.RootPath, path);
            b.Append($"<h3>{H(relative)}</h3><table><tr><th>Format / groupe</th><td>{H(item.Kind)} / {H(item.Category)}</td></tr><tr><th>Rôle interprété</th><td>{H(item.Role)}</td></tr><tr><th>Confiance de l’analyseur</th><td>{H(item.Confidence)}</td></tr><tr><th>Niveau</th><td>{H(item.LevelLabel)}</td></tr><tr><th>Explication</th><td>{H(item.Explanation)}</td></tr><tr><th>Précaution</th><td>{H(item.SafetyExplanation)}</td></tr>");
            b.Append($"<tr><th>Base de l’identification</th><td>{H(AnalysisEvidenceService.Describe(item))}</td></tr>");
            if (item.Details is not null) foreach (var detail in item.Details) b.Append($"<tr><th>{H(detail.Name)}</th><td>{H(detail.Value)}</td></tr>");
            if (path is not null)
            {
                var identity = await IdentifyAsync(path, token);
                b.Append($"<tr><th>Taille actuelle (octets)</th><td>{H(identity.Size)}</td></tr><tr><th>SHA-256 actuel</th><td><code>{H(identity.Hash)}</code></td></tr>");
                if (identity.Error is not null) b.Append($"<tr><th>Lecture non confirmée</th><td>{H(identity.Error)}</td></tr>");
            }
            b.Append("</table>");
        }
        b.Append("<h2>Limites actuelles</h2><ul><li>Menus TV non émulés ; développement de l’émulation en suspens.</li><li>Police UTF non décodée.</li><li>Aucune reconstruction flashable ni validation sur le téléviseur.</li><li>La compatibilité avec d’autres plateformes LG doit être étudiée séparément.</li></ul><p><small>Analyse locale, en lecture seule. Les chemins de ce rapport peuvent contenir des informations personnelles : vérifiez-les avant de partager le fichier.</small></p></body></html>");
        token.ThrowIfCancellationRequested();
        var bytes = Encoding.UTF8.GetBytes(b.ToString());
        // No cancellation during the final write: a completed export is a complete standalone document.
        using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        output.Write(bytes);
    }

    private static async Task<(long? Size, string? Hash, string? Error)> IdentifyAsync(string path, CancellationToken token)
    {
        try
        {
            var before = new FileInfo(path);
            var size = before.Length;
            var modified = before.LastWriteTimeUtc;
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, true);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
            before.Refresh();
            if (before.Length != size || before.LastWriteTimeUtc != modified)
                return (null, null, "Le fichier a changé pendant la lecture.");
            return (size, hash, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { return (null, null, ex.Message); }
    }
}
