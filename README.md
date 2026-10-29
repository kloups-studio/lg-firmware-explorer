<div align="center">

<img src="docs/assets/banner.svg" alt="LG Firmware Explorer — Du firmware aux ressources" width="100%">

**Un explorateur Windows pour comprendre ce que contient un firmware LG.**

[![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?logo=windows)](docs/GETTING_STARTED.md)
[![.NET](https://img.shields.io/badge/.NET-8-512BD4?logo=dotnet)](docs/DEVELOPMENT.md)
[![Licence](https://img.shields.io/badge/Licence-GPL--2.0--only-166534)](LICENSE)
[![CI](https://github.com/Kloups-Dev/lg-firmware-explorer/actions/workflows/ci.yml/badge.svg)](https://github.com/Kloups-Dev/lg-firmware-explorer/actions/workflows/ci.yml)
[![Version](https://img.shields.io/github/v/release/Kloups-Dev/lg-firmware-explorer?include_prereleases&label=version)](https://github.com/Kloups-Dev/lg-firmware-explorer/releases)

[**Télécharger**](https://github.com/Kloups-Dev/lg-firmware-explorer/releases) · [Premiers pas](docs/GETTING_STARTED.md) · [Fonctionnalités](#ce-que-vous-pouvez-faire) · [Feuille de route](ROADMAP.md) · [English](README.en.md)

</div>

---

Un firmware contient des paquets, du code, des images et des formats peu documentés. **LG Firmware Explorer** les rassemble dans une interface de bureau : retrouver les fichiers, voir les ressources décodées, rechercher des symboles et conserver un rapport compréhensible.

Le projet est construit autour des travaux **OpenLGTV** et utilise **[epk2extract](https://github.com/openlgtv/epk2extract)** comme moteur d’extraction séparé. Kloups Dev développe l’interface WPF, les outils d’analyse et les exports. [Origines et contributions](UPSTREAM.md).

> **Version 2.3 — préversion publique.** Le paquet Windows inclut l’explorateur, .NET et une démonstration synthétique. Il **n’inclut pas epk2extract ni ses DLL** : l’exploration d’un dossier existant fonctionne directement ; extraire un EPK nécessite [le moteur séparé](docs/ENGINE.md). Aucun firmware, image LG, police LG ou clé de déchiffrement n’est fourni.

## Ce que vous pouvez faire

### Explorer une extraction

Passez de l’arborescence réelle à une organisation par rôle, ou à l’inventaire. Chaque fichier dispose d’un panneau de détails : format détecté, explication, indices disponibles et degré de confiance. Le fichier source peut être identifié par son empreinte SHA-256.

### Voir les ressources graphiques

Parcourez une **galerie de miniatures**, consultez une image en grand et sa palette, recherchez par dimensions, taille, position ou couleur, puis exportez un PNG ou tous les résultats des filtres. L’export en lot ajoute un inventaire et un fichier de provenance.

Le lecteur implémente le format IDB 1.1 / images 16 bits RGB555 étudié sur la référence. Les ressources sont des éléments isolés ; leur assemblage en écrans TV n’est pas reconstitué.

### Rechercher et comparer

- **Symboles** : noms, adresses et plages d’adresses d’une carte LG `.sym` reconnue.
- **Architecture** : regroupement des chemins source retrouvés, par sous-système. Ce classement par mots-clés ne constitue pas un graphe d’appels.
- **Comparaison** : fichiers identiques, modifiés, ajoutés, supprimés ou illisibles entre deux extractions, déterminés par leurs SHA-256. Export CSV complet.

### Garder une analyse lisible

Le bouton **Rapport…** crée un document HTML autonome, consultable hors ligne et imprimable : synthèse, inventaire, explications, indices, limites et empreintes recalculées à l’export. Aucun service en ligne n’est nécessaire pour analyser les fichiers ou consulter le rapport.

## Essayer en quelques minutes

1. Ouvrez les [Releases](https://github.com/Kloups-Dev/lg-firmware-explorer/releases) et téléchargez le ZIP **Windows x64**.
2. Décompressez **tout** le ZIP dans un dossier utilisateur.
3. Lancez `LG Firmware Explorer.exe`.
4. Cliquez sur **Extraction…** et sélectionnez le dossier `Demo/00.00.00-DEMONSTRATION` fourni dans le paquet, ou votre propre extraction.
5. Ouvrez **Graphismes**, puis essayez **Rapport…**.

La démonstration contient uniquement des formes et des données inventées pour le projet. Elle ne reproduit pas l’interface LG. Le programme est fourni sans signature Authenticode : Windows peut afficher un avertissement lié à l’éditeur ou à la réputation du téléchargement. Consultez [l’installation et le dépannage](docs/GETTING_STARTED.md).

**Pour extraire un EPK :** installez votre propre compilation d’epk2extract et ses dépendances dans `Engine/`, puis ouvrez votre firmware et choisissez **Extraire**. Le [guide du moteur](docs/ENGINE.md) décrit les fichiers attendus et les limites des formats chiffrés.

## Ce qui a été vérifié

Le travail de référence porte sur un **LG 42LF2510-ZB, firmware V03.75.00 / Saturn 6**. Les autres modèles et générations LG ne sont pas déclarés compatibles automatiquement.

- **1 309 ressources graphiques** décodées et comparées aux empreintes de pixels d’une seconde implémentation ; l’en-tête en annonce 1 592 : l’exhaustivité reste à établir.
- **36 092 symboles** lus dans la carte de référence et **855 chemins source** regroupés.
- **4 058 contrôles locaux** lors du lot 2.2 : décodeur, miniatures, exports, rapports, comparaison et symboles, avec conservation des fichiers source.
- La CI publique utilise uniquement des données synthétiques. Elle ne télécharge pas de firmware propriétaire et ne remplace pas les essais de référence ou une validation sur télévision.

[Méthode de vérification](docs/VALIDATION.md) · [Détails du format graphique](GRAPHICS_FORMAT.md)

## Périmètre actuel

- Le rendu graphique est **opaque** ; transparence et bit 15 ne sont pas interprétés.
- Le fichier de police `.utf` est détecté, mais ses glyphes ne sont pas décodés.
- Les identifiants version/OTA de l’analyse sont déduits du nom du dossier extrait.
- Une extraction existante n’est pas authentifiée comme provenant du firmware sélectionné.
- L’émulation expérimentale est **en suspens** : aucun menu LG navigable n’est validé. Elle ne fait pas partie du parcours recommandé. [État technique](EMULATION.md).
- Aucune fonction de flash, de reconstruction de firmware ou de connexion à la télévision.

Les couleurs vert/jaune/rouge aident à lire l’analyse. Elles ne certifient pas qu’une modification serait réinjectable.

## Construire et contribuer

L’application est écrite en **C# / WPF sur .NET 8**, pour Windows.

```powershell
dotnet build LGFirmwareExplorer.csproj -c Release
dotnet run --project Tests/GraphicsChecks.csproj -c Release -- --synthetic
dotnet run --project Tests/PublicChecks.csproj -c Release
```

Le dépôt contient également les suites de vérification de référence, à lancer avec vos fichiers locaux. Elles ne sont pas exécutées dans la CI publique.

[Guide de développement](docs/DEVELOPMENT.md) · [Contribuer](CONTRIBUTING.md) · [Signaler un problème](https://github.com/Kloups-Dev/lg-firmware-explorer/issues/new/choose) · [Sécurité](SECURITY.md)

## Projets et crédits

- **[OpenLGTV / epk2extract](https://github.com/openlgtv/epk2extract)** — moteur d’extraction externe et travaux sur les formats LG. Ce dépôt est une application distincte, pas un fork de l’extracteur.
- **[.NET / WPF](https://github.com/dotnet/wpf)** — interface de bureau Windows.
- **[Unicorn Engine](https://github.com/unicorn-engine/unicorn)** — dépendance facultative du prototype MIPS suspendu ; aucun binaire Unicorn n’est inclus dans la préversion publique.
- **[Console Launcher](https://github.com/Kloups-Dev/console-launcher)** — autre projet Kloups Dev, référence de présentation et de lisibilité du dépôt ; aucun moteur d’émulation console n’est utilisé ici.

Les projets historiques OpenLGTV associés à Saturn 6 sont répertoriés dans [les références](docs/REFERENCES.md), avec leur rôle exact. Ils ne sont pas présentés comme des dépendances intégrées.

## Licence

Le code original de LG Firmware Explorer est proposé sous **[GNU GPL version 2 uniquement](LICENSE)**. Les composants externes conservent leurs propres licences : voir [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

Projet indépendant de **[Kloups Dev](https://github.com/Kloups-Dev)**, sans affiliation ni approbation de LG Electronics ou d’OpenLGTV. Les firmwares et ressources LG restent ceux de leurs ayants droit.
