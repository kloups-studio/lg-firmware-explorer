# Développer et construire

## Prérequis

- Windows x64 pour WPF et les tests graphiques.
- SDK .NET 8, ou SDK plus récent capable de cibler .NET 8.
- Git et PowerShell pour les scripts de dépôt.
- epk2extract uniquement pour les essais d’extraction.

Le cœur WPF ne référence aucun paquet NuGet tiers. Le prototype Python nécessite ses propres dépendances facultatives ; elles ne sont pas nécessaires au build de l’explorateur.

## Commandes usuelles

```powershell
dotnet restore LGFirmwareExplorer.csproj
dotnet build LGFirmwareExplorer.csproj -c Release --no-restore
dotnet run --project Tests/GraphicsChecks.csproj -c Release -- --synthetic
dotnet run --project Tests/PublicChecks.csproj -c Release
```

Générer une démonstration originale :

```powershell
./tools/New-Demo.ps1 -Destination ./artifacts/Demo
dotnet run --project LGFirmwareExplorer.csproj -- --extraction ./artifacts/Demo/00.00.00-DEMONSTRATION --graphics
```

Créer le ZIP Windows autonome :

```powershell
./tools/Publish.ps1 -Version 2.3.0
```

Le ZIP et son fichier `.sha256` sont écrits dans `artifacts/`. Le script publie dans un nouveau dossier, copie les documents de distribution, génère la démonstration, contrôle le contenu et crée l’archive. Il n’intègre pas les moteurs externes.

## Organisation du code

- `MainWindow.xaml` et ses fichiers partiels : navigation et interactions WPF.
- `Models/` : résultats d’analyse, ressources, symboles et comparaison.
- `Services/FirmwareAnalysisService.cs` : classification et racine de l’extraction.
- `Services/GraphicsCatalogService.cs` : lecture IDB et décodage RGB555.
- `Services/GraphicThumbnailService.cs` : miniatures bornées.
- `Services/GraphicExportService.cs` et `GraphicBatchExportService.cs` : export des pixels et provenance.
- `Services/SymbolSearchService.cs` : table binaire et recherche.
- `Services/ExtractionComparisonService.cs` : inventaire comparé et CSV.
- `Services/AnalysisReportService.cs` : rapport HTML autonome.
- `Services/EngineService.cs` : exécution séparée d’epk2extract.
- `Emulation/menu_runner.py` : prototype MIPS suspendu ; voir ses limites avant usage.
- `Tests/` : contrôles publics synthétiques et suites privées de référence.
- `tools/` : génération de démonstration, contrôle du dépôt et publication.

## Vérifications de référence facultatives

Ces commandes attendent des fichiers que le dépôt ne fournit pas :

```powershell
dotnet run --project Tests/GraphicsChecks.csproj -c Release -- "DOSSIER_EXTRACTION_REFERENCE"
dotnet run --project Tests/ToolsChecks.csproj -c Release -- "DOSSIER_EXTRACTION_REFERENCE"
dotnet run --project Tests/ExplorationChecks.csproj -c Release -- "DOSSIER_EXTRACTION_REFERENCE" "FIRMWARE.epk" "DOSSIER_TEMPORAIRE_NEUF"
```

Les valeurs attendues de ces suites concernent la référence V03.75.00. Elles ne sont pas des tests de compatibilité universelle. Le test du prototype nécessite également Python/Unicorn et reste facultatif.

## Livraison et CI

La CI Windows construit l’application, exécute les vérifications synthétiques et contrôle les fichiers suivis. Une publication de tag `v*` lance la préparation du paquet et crée une **préversion** GitHub. Le tag doit correspondre à la version du `.csproj`.

Le paquet est sans signature Authenticode. Aucun badge ou passage de CI ne doit être décrit comme une validation sur téléviseur.

Utilisez `tools/Check-PublicContent.ps1` avant d’ajouter des fichiers. La liste d’exclusion protège les cas courants, mais une vérification humaine de la provenance reste nécessaire pour toute nouvelle ressource.
