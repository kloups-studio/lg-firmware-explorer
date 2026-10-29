## LG Firmware Explorer — préversion Windows x64

Explorateur local de firmware : galerie de miniatures, inventaire expliqué, recherche de symboles, comparaison SHA-256 et rapport HTML autonome.

### Télécharger et essayer

1. Téléchargez le ZIP Windows et décompressez-le entièrement.
2. Lancez `LG Firmware Explorer.exe`.
3. Ouvrez `Demo/00.00.00-DEMONSTRATION` avec **Extraction…**, ou sélectionnez votre propre extraction.

Le runtime .NET est inclus. L’application n’est pas signée : Windows peut afficher un avertissement de réputation. Le fichier `.sha256` permet de vérifier l’archive téléchargée.

### Périmètre du paquet

**epk2extract et ses DLL ne sont pas inclus.** L’exploration, les images, les symboles, la comparaison et les rapports sont utilisables sur des dossiers existants. L’extraction d’un EPK nécessite [l’installation séparée du moteur](https://github.com/Kloups-Dev/lg-firmware-explorer/blob/main/docs/ENGINE.md).

La démonstration utilise des formes et des adresses inventées. Aucun firmware, contenu LG, police ou clé n’est fourni.

### Limites connues

Rendu RGB555 opaque, glyphes UTF non décodés, compatibilité générale LG non établie et émulation des menus suspendue. Aucun flash ni repack. Les essais de référence concernent V03.75.00 ; les contrôles publics utilisent des données synthétiques.

[Premiers pas](https://github.com/Kloups-Dev/lg-firmware-explorer/blob/main/docs/GETTING_STARTED.md) · [Historique](https://github.com/Kloups-Dev/lg-firmware-explorer/blob/main/CHANGELOG.md) · [Crédits](https://github.com/Kloups-Dev/lg-firmware-explorer/blob/main/THIRD_PARTY_NOTICES.md)
