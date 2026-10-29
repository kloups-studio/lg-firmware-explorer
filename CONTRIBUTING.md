# Contribuer

Merci de commencer par les [limites actuelles](README.md#périmètre-actuel) et la [feuille de route](ROADMAP.md).

## Proposer une amélioration

Ouvrez une demande décrivant le problème utilisateur, un exemple concret et le résultat attendu. Pour un bug : version de l’application et de Windows, étapes, résultat observé et journal expurgé.

Ne joignez pas de firmware, de binaire LG, d’image extraite, de police, de clé ou de rapport contenant des chemins personnels. Un générateur de cas minimal synthétique est préférable.

## Développer

1. Créez une branche dédiée dans votre copie du dépôt.
2. Faites une modification limitée et explicable.
3. Suivez les commandes du [guide de développement](docs/DEVELOPMENT.md).
4. Adaptez les contrôles lorsque le format ou le comportement analysé change.
5. Mettez à jour les documents affectés et ouvrez une pull request.

## Principes de revue

- Préserver les fichiers source et les extractions existantes.
- Borner tailles, offsets et mémoire pour tout nouveau lecteur.
- Afficher les erreurs de lecture ; ne pas les convertir en succès.
- Distinguer faits, indices, hypothèses et inconnues.
- Expliquer les formats à partir de preuves, sans importer de code propriétaire.
- Garder une interface Windows sobre et un chemin d’usage clair.
- Laisser les détails techniques dans les panneaux qui en ont besoin.
- Ne pas ajouter de flash, de reconstruction de firmware ou de téléchargement de clés.

## Code et licence

Utilisez C# nullable, les conventions du fichier et des noms explicites. Séparez le traitement de formats des gestionnaires WPF. Un changement de décodeur doit avoir des cas synthétiques pertinents, pas seulement une comparaison avec lui-même.

Les contributions originales sont proposées sous GPL-2.0-only, comme le projet. Citez toute source externe et vérifiez sa licence avant de reprendre du code. N’ajoutez pas de dépendance ou de binaire sans sa provenance et ses obligations de distribution.
