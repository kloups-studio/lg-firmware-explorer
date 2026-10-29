# Ce que les vérifications prouvent

## CI publique

La CI travaille sur des exemples inventés pour le projet : flux de pixels, dossiers temporaires, métadonnées et rapports. Aucun firmware n’est téléchargé et aucun matériel LG n’est nécessaire.

Les contrôles du décodeur vérifient notamment RGB555, répétitions, cache initial nul, références en bloc, chevauchement et bouclage du cache. Les contrôles publics d’exploration ajoutent une base synthétique, les miniatures, les exports, les erreurs de lecture et la protection des destinations.

Le build et ces contrôles démontrent des comportements limités du code. Ils ne démontrent pas le rendu exact d’une TV ni la prise en charge de tous ses formats.

## Référence locale V03.75.00

La référence de développement est une extraction du firmware d’un LG 42LF2510-ZB / Saturn 6. Les éléments propriétaires ne sont pas présents dans le dépôt.

Le lot 2.2 a totalisé **4 058 contrôles** :

- 2 659 contrôles graphiques, dont 1 309 comparaisons d’empreintes BGRA avec une implémentation indépendante ;
- 50 contrôles des symboles, de la comparaison et des exports ;
- 1 349 contrôles d’exploration, incluant 1 309 miniatures, le rapport, les empreintes et la préservation des fichiers.

La base annonce 1 592 images et le catalogue en indexe 1 309. Cet écart est conservé dans l’interface et les rapports. Il n’est pas interprété comme une preuve d’exhaustivité.

Les symboles et chemins de référence comptent respectivement 36 092 entrées et 855 chemins uniques. Les symboles peuvent inclure des données : ils ne sont pas tous présentés comme des fonctions.

## Comparaison

Les ajouts, suppressions et modifications ont été vérifiés avec des dossiers synthétiques, y compris des changements de même taille. La seule extraction LG réelle disponible a également été comparée à elle-même. Une comparaison de deux versions LG réelles différentes reste à réaliser.

## Interface et exports

L’interface a été vérifiée localement pour la galerie, la navigation et l’inventaire intégré. L’export du rapport HTML a également été utilisé et confirmé manuellement. La CI ne remplace pas ces observations de fenêtre.

Les rapports recalculent les SHA-256 au moment de l’export et signalent les lectures impossibles. Une empreinte ne prouve pas qu’une extraction existante correspond au firmware actuellement sélectionné.

## Non validé

Transparence, bit 15, glyphes UTF, composition complète d’un écran LG, menu navigable, reconstruction flashable, compatibilité universelle et fonctionnement sur télévision. Ne pas convertir un résultat de compilation en affirmation sur ces points.
