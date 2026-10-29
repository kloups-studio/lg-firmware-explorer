# Composants tiers

## Code original de l’application

LG Firmware Explorer est publié sous **GPL-2.0-only**. Le texte complet est dans [LICENSE](LICENSE). Cette licence ne remplace pas celles des composants externes.

## .NET et WPF

- Sources : [dotnet/runtime](https://github.com/dotnet/runtime), [dotnet/wpf](https://github.com/dotnet/wpf).
- Les projets principaux utilisent une licence MIT ; le runtime comprend également des composants avec leurs propres notices.
- La version portable autonome utilise les packs officiels .NET. Le script de publication conserve et vérifie la présence de les licences et notices tierces fournies par les packs utilisés, dans des sous-dossiers versionnés de `licenses/dotnet/`.

Ces fichiers accompagnent la distribution binaire ; le SDK et le runtime ne sont pas copiés dans le dépôt source.

## epk2extract — composant externe non fourni

- Projet : [openlgtv/epk2extract](https://github.com/openlgtv/epk2extract).
- Licence globale annoncée : GNU GPL version 2, texte dans le [COPYING amont](https://github.com/openlgtv/epk2extract/blob/master/COPYING). Certains fichiers ont leurs propres mentions : vérifier celles-ci lors d’une réutilisation.
- Utilisation : processus séparé pour l’extraction.
- Aucun exécutable, DLL, clé ou source amont n’est redistribué dans les releases publiques de cet explorateur.

Les composants Cygwin, GCC/libstdc++, OpenSSL, libiconv, gettext/libintl, LZO et zlib de l’ancienne copie de développement ne sont pas fournis. Une future livraison intégrée devra établir leurs versions, licences, notices et sources requises.

## Unicorn et Python — expérience facultative

- Moteur CPU : [unicorn-engine/unicorn](https://github.com/unicorn-engine/unicorn), version étudiée 2.1.4 ; les détails de licence figurent dans les fichiers COPYING de cette version amont, dont la LGPL pour la bibliothèque.
- Python : [python.org](https://www.python.org/), selon les licences de sa distribution.
- Le dépôt contient notre script d’expérience ; aucun runtime Python ni binaire Unicorn n’est embarqué dans la release publique.

L’expérience ne fonctionne qu’avec un environnement facultatif installé par l’utilisateur. Elle reste en suspens et n’est pas présentée comme un émulateur de télévision abouti.

## Assets, services et automatisation

- Bannière SVG et démonstration : créations originales du projet sous sa licence.
- Badges : rendus par [Shields.io](https://shields.io/) et GitHub ; ces services sont utilisés dans la documentation, pas par l’analyse locale.
- Actions GitHub : outils officiels cités dans [les références](docs/REFERENCES.md), utilisés lors de la compilation hébergée et non embarqués dans l’application.

## Contenu LG

Les firmwares et ressources LG ne sont pas inclus. Les empreintes de pixels des suites de référence sont des valeurs de contrôle, pas les images correspondantes. Aucune autorisation de redistribuer un firmware ou ses ressources n’est accordée par la licence de cet explorateur.
