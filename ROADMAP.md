# Feuille de route

Cette page distingue les fonctions livrées des pistes de recherche. Une case ouverte n’est pas une promesse de compatibilité ni une date de sortie.

## Disponible — 2.3

- [x] Ouverture d’un firmware, SHA-256 et intégration d’epk2extract externe.
- [x] Ouverture directe d’une extraction existante, sans moteur.
- [x] Arborescence physique, groupes logiques et inventaire intégré.
- [x] Galerie paginée, filtres, palettes, export PNG individuel ou en lot.
- [x] Recherche de symboles et regroupement des chemins source.
- [x] Comparaison de deux extractions par SHA-256.
- [x] Rapport HTML autonome et imprimable.
- [x] Documentation, données synthétiques et vérifications publiques sans firmware.

## Prochaines améliorations utiles

- [ ] Valider les comportements avec plusieurs extractions réelles distinctes.
- [ ] Mieux expliquer les formats et les preuves, avec accès direct aux éléments concernés.
- [ ] Améliorer la navigation dans les grandes galeries et le confort du zoom.
- [ ] Compléter l’identification du firmware à partir de signatures vérifiées, au-delà du nom du dossier.
- [ ] Ajouter une prévisualisation texte/hexadécimale bornée, en lecture seule.
- [ ] Préparer un moteur Windows redistribuable avec source exacte, correctifs, dépendances et notices établis.

## Recherche de formats

- [ ] Comprendre le bit 15 et la transparence avant d’ajouter un rendu alpha.
- [ ] Expliquer l’écart entre les 1 592 entrées annoncées et les 1 309 ressources indexées sur la référence.
- [ ] Démontrer puis documenter le format UTF avant de présenter des glyphes décodés.
- [ ] Relier les symboles aux sous-systèmes lorsque des indices vérifiables le permettent.

Pour considérer un format pris en charge : documenter les preuves, les limites, des cas synthétiques, les contrôles d’entrée et des essais sur des données de référence obtenues séparément.

## En suspens

L’émulation native du programme LG est conservée comme expérience technique. Le démarrage bloque avant les menus ; les pilotes et l’environnement de la TV ne sont pas reproduits. Aucun travail actif sur une simulation de menus n’est annoncé.

## Hors périmètre

Flash de la TV, création de firmware réinjectable, distribution de firmwares ou de clés, promesse de compatibilité universelle LG, et reproduction fictive d’un menu présentée comme une émulation réelle.
