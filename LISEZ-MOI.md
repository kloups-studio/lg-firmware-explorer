# LG Firmware Explorer

Interface Windows locale pour le moteur open source `openlgtv/epk2extract`.

## Principes

- interface WPF/.NET 8 sans dépendance tierce ;
- dépôt `epk2extract` laissé intact ;
- moteur et bibliothèques Cygwin copiés dans `Engine/` au moment de la publication ;
- aucune fonction de flash, de reconditionnement, de réseau ou d’IA ;
- historique local dans `%LOCALAPPDATA%\LGFirmwareExplorer\history.json`.

## Parcours utilisateur

1. ouvrir ou déposer un firmware EPK ;
2. vérifier le fichier et calculer son empreinte SHA-256 ;
3. extraire les paquets sans modifier la source ;
4. analyser automatiquement l’extraction ;
5. explorer une vue logique ou l’arborescence réelle ;
6. consulter les modules Graphismes, Architecture et Inspection.

L’analyse distingue les faits confirmés, les rôles probables et les formats inconnus. Les éléments sont classés en vert (lecture et export), jaune (format propriétaire à décoder) ou rouge (composant critique). Ces couleurs concernent le travail sur une copie ; elles ne valident jamais la réinjection d’un firmware modifié.

Les extractions existantes sont réutilisables. En cas de résultat partiel, les fichiers disponibles sont tout de même analysés. Aucun dossier existant n’est supprimé ou remplacé silencieusement.

## Modules d’analyse

- **Graphismes** : catalogue de la base IDB, décodage local des images 16 bits, dimensions, palettes RGB565, tailles et positions des ressources.
- **Architecture** : regroupement des chemins techniques de `RELEASE.sym` par sous-système.
- **Inspection** : inventaire des formats, rôles, niveaux et degrés de confiance.

Le module Graphismes affiche les pixels réellement décodés depuis `IDB_1366s_eu.lr`. Il ne reconstitue pas les écrans complets ni leur comportement : chaque aperçu est une ressource isolée, et non une émulation ou la véritable interface interactive du firmware. Les glyphes du fichier UTF restent signalés comme non décodés.

## Construire

```powershell
dotnet build -c Release
```

## Publier

```powershell
dotnet publish -c Release -r win-x64 --self-contained false
```

Le dossier publié doit contenir un sous-dossier `Engine` avec `epk2extract.exe`, ses clés, une copie de la licence GPL v2 et notamment les DLL Cygwin suivantes :

- `cygwin1.dll` ;
- `cyggcc_s-seh-1.dll` ;
- `cygstdc++-6.dll` ;
- `cygcrypto-3.dll` ;
- `cygiconv-2.dll` ;
- `cygintl-8.dll` ;
- `cyglzo2-2.dll` ;
- `cygz.dll`.

## Lot Graphismes — 28 octobre 2026

Recherche par numéro, dimensions `314x135`, position `0x63C0`, taille en octets,
format ou couleur `#RRGGBB`. Les mots sont combinés. Filtres par dimensions et
format, tri par surface, taille compressée ou nombre de couleurs. La palette
complète est consultable dans le panneau défilant.

L’export PNG conserve les dimensions et les pixels du décodeur, sans écraser un
fichier existant et hors de l’extraction. Le nom suggéré contient l’index, les
dimensions et la position IDB ; le journal indique le fichier source.

Le décodage reste expérimental : RGB565 opaque, transparence non interprétée,
fidélité visuelle non validée. Sur la référence V03.75.00, les 1 309 ressources
indexées passent les contrôles structurels, sur 1 592 images annoncées par
l’en-tête. L’exhaustivité n’est pas confirmée. Parmi elles, 534 utilisent le cache
avant remplissage : sa valeur initiale zéro est une hypothèse visible dans
l’aperçu. Aucun comportement matériel n’a été vérifié. La police UTF reste non
décodée. Les images du firmware ne sont pas fournies avec le logiciel.

### Vérification reproductible

```powershell
dotnet run --project Tests/GraphicsChecks.csproj -c Release -- "CHEMIN_EXTRACTION_REFERENCE_V03.75.00"
```

La vérification nécessite votre propre extraction du firmware de référence. Elle
contrôle le catalogue, tous les décodages, les filtres, les tris, un aller-retour
PNG, les refus d’écriture/écrasement, les entrées malformées et les empreintes de
l’extraction avant/après. Elle ne valide pas le rendu de la télévision.

Prochains lots : comparaison de deux extractions, étude démontrable du format UTF,
indexation des fonctions/adresses de RELEASE.sym, puis compatibilité des projets.
