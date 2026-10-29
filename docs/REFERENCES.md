# Projets utilisés et références

## Utilisé pour l’extraction

**[openlgtv/epk2extract](https://github.com/openlgtv/epk2extract)** est le moteur externe. Son README décrit EPK1/2/3, les formats internes et les dépendances de compilation. Le lecteur amont `src/tools/idb_extract.c` a servi de référence pour l’organisation de la table de blocs ; aucune copie de ce fichier n’est incluse ici.

Le décodeur de pixels C# a été développé et corrigé à partir d’observations de format et d’une analyse locale de la routine `GdDecodeImage`. Les instructions machine et les ressources LG ne sont pas distribuées. Voir [GRAPHICS_FORMAT.md](../GRAPHICS_FORMAT.md).

## Utilisé pour l’application

- **[dotnet/wpf](https://github.com/dotnet/wpf)** et **[dotnet/runtime](https://github.com/dotnet/runtime)** : framework et runtime Windows. Les paquets autonomes conservent les notices .NET fournies par les packs de publication.
- **[unicorn-engine/unicorn](https://github.com/unicorn-engine/unicorn)** : moteur CPU du prototype expérimental Python. Version locale étudiée : 2.1.4. Aucun runtime Python ni binaire Unicorn n’est fourni dans le paquet public.

## Références historiques OpenLGTV

Ces projets sont des pistes de contexte pour les anciens téléviseurs. Ils ne sont pas des dépendances embarquées, et leur mention ne valide pas leur compatibilité avec un appareil précis.

- **[openlgtv/lgmod_s6](https://github.com/openlgtv/lgmod_s6)** : projet historique associé à la famille Saturn 6.
- **[openlgtv/s6_s7_modules](https://github.com/openlgtv/s6_s7_modules)** : modules et travaux associés aux générations S6/S7.
- **[svn2github/LGMOD](https://github.com/svn2github/LGMOD)** : miroir historique de LGMOD.
- **[Wiki epk2extract](https://github.com/openlgtv/epk2extract/wiki)** : documentation du projet amont.

Aucun code de ces projets de modification TV n’est intégré aux outils d’exploration. Le présent projet ne fournit pas de flash ou de repack.

## Référence de présentation

**[Kloups-Dev/console-launcher](https://github.com/Kloups-Dev/console-launcher)** est un autre projet de l’organisation. Sa documentation a servi de référence pour distinguer fonctions présentes, limites, téléchargement et feuille de route. Les deux applications ont des objectifs et des technologies différents.

## Dépendances de compilation hébergée

Les workflows utilisent les actions officielles **[checkout](https://github.com/actions/checkout)**, **[setup-dotnet](https://github.com/actions/setup-dotnet)** et **[upload-artifact](https://github.com/actions/upload-artifact)**, épinglées à un commit. La publication de release utilise GitHub CLI fourni par le runner.
