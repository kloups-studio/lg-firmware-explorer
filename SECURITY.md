# Sécurité

## Signaler une vulnérabilité

Utilisez le [signalement privé GitHub](https://github.com/Kloups-Dev/lg-firmware-explorer/security/advisories/new) lorsqu’il est disponible. Évitez de publier les détails d’une exploitation ou des données sensibles dans une issue publique.

Décrivez la version concernée, le composant, l’effet observé et les étapes minimales. Fournissez un exemple synthétique lorsque possible. N’envoyez pas de firmware ni de clés. Aucun délai contractuel de réponse n’est annoncé pour ce projet indépendant.

## Périmètre

Les signalements concernent la dernière préversion et le code de la branche principale. Les anciennes livraisons locales ne constituent pas des versions maintenues séparément. Les composants externes ont leurs propres canaux de sécurité.

## Modèle d’usage

L’application lit des fichiers binaires fournis par l’utilisateur et peut lancer epk2extract comme processus externe. Elle ne constitue pas une barrière de sécurité pour l’analyse de fichiers hostiles. N’utilisez pas de privilèges administrateur pour l’exploration normale.

Le prototype MIPS intercepte des appels système dans un environnement virtuel limité. Cette conception ne doit pas être considérée comme une garantie de confinement de code non fiable.

Les rapports HTML, CSV et journaux peuvent révéler des chemins locaux et des identifiants de firmware. Vérifiez leur contenu avant de les partager. Les empreintes permettent de comparer des fichiers ; elles ne prouvent pas à elles seules leur innocuité ou leur authenticité.
