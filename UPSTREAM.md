# Origines et provenance

LG Firmware Explorer est construit autour des travaux du projet OpenLGTV et de son extracteur epk2extract. Une interface Windows, des outils d’analyse, une visualisation des ressources et une cartographie du firmware ont ensuite été développés autour de cette base.

## Relation avec epk2extract

- Amont : [openlgtv/epk2extract](https://github.com/openlgtv/epk2extract).
- L’extracteur est lancé comme **processus séparé**. Ce dépôt est une application distincte ; il n’est pas présenté comme un fork.
- L’interface WPF, les modèles d’analyse, les lecteurs IDB et `.sym`, la galerie, les filtres, les exports, la comparaison et le rapport sont développés dans ce projet.
- L’amont documente la table IDB en blocs de 16 octets et sa limite fondée sur le premier offset. Cela ne démontre pas à lui seul le décodage des pixels ni l’exhaustivité du catalogue.
- La sémantique du décodeur de pixels a été étudiée localement ; voir [la note de format](GRAPHICS_FORMAT.md).

Le fichier amont `idb_extract.c` comporte une mention de droits spécifique. Aucun code de ce fichier n’est incorporé aux sources publiques de ce dépôt.

## État de la copie locale historique

La copie de travail d’epk2extract consultée au démarrage du projet était au commit `a0ccd8a4b4f48d05675a4cddd233f8780ee36767`.

L’ancien exécutable local avait pour SHA-256 :

```text
A4F6CD324A0DC8D5D82306ED9EDFAC5D6B0F2B0764164E3A7AE9BFA913DEAC6F
```

La correspondance reproductible entre ce commit et cet exécutable n’a pas été démontrée. **Cet exécutable et ses DLL ne sont pas inclus dans le dépôt ni dans les releases publiques.** Les notices de cette ancienne livraison ne doivent pas être interprétées comme un dossier de redistribution complet.

## Travaux propres au projet

- Interface WPF avec vues logique, réelle et inventaire.
- Classification expliquée et niveaux de confiance.
- Lecture et décodage IDB RGB555, tests de flux et empreintes de pixels.
- Miniatures, filtres et exports PNG avec provenance.
- Lecture de cartes de symboles LG et recherche d’adresses.
- Regroupement heuristique de chemins source.
- Comparaison SHA-256 et rapports HTML.
- Démonstration originale, contrôles publics et scripts de publication.

Le prototype MIPS est une expérience propre au projet utilisant Unicorn séparément. Il reste suspendu ; aucun menu LG fonctionnel n’a été atteint.

## Ressources et marques

Aucun firmware, exécutable LG, police, image extraite ou clé n’est inclus. Les illustrations du dépôt sont originales ; les données de démonstration sont générées à partir de formes synthétiques. Les noms LG, OpenLGTV et ceux des autres projets servent à identifier leur rôle, sans affiliation revendiquée.
