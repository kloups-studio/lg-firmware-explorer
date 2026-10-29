# Correction du codec graphique, 28 octobre 2026

## Origine du défaut

L’ancien décodeur respectait le nombre de pixels mais utilisait RGB565 au lieu
de trois canaux sur 5 bits. Sa commande 0x80 lisait le cache à partir du slot
suivant, puis modifiait le cache pendant la lecture de la référence. Il pouvait
ainsi produire des motifs qui n’appartenaient pas à l’image. Les anciens tests
structurels ne validaient pas les couleurs ni la sémantique de ces références.

## Preuve locale

Analyse statique en lecture seule du fichier ELF32 MIPS RELEASE et des adresses
associées par RELEASE.sym, extraction V03.75.00 / HE_DTV_GP_M_AAAAABAA.
Aucune exécution ni modification du firmware. Aucune instruction machine ni
ressource LG n’est incluse dans les sources du logiciel.

- `GdDecodeImage`, 0x00830988–0x0083162C : reconnaissance du préfixe ASCII 16.
- 0x00830F38–0x00830FC4 : largeur, hauteur et palette, valeurs big endian.
- 0x00830FF4–0x00831004 : remise à zéro des 256 octets de cache.
- 0x00831184–0x00831208 : commande 0x40, indices littéraux ajoutés au cache.
- 0x0083120C–0x00831264 : copie de tous les indices depuis le slot indiqué,
  avec bouclage modulo 256, avant mise à jour du cache.
- 0x00831268–0x008312D0 : ajout des indices copiés au cache puis conversion
  par la palette. La référence ne commence pas au slot suivant.
- `GdGetColorRGB`, 0x00833AA8 : présence de masques 0x7C00, 0x03E0 et 0x001F
  pour une conversion RGB555. La répartition RGB555 est en outre cohérente
  avec les dégradés gris et les icônes observés dans cette base IDB.

Les commandes 0x00 répètent une couleur ; 0xC0 donne un index large ; 0xE0
contient des mots de couleur directs. Seules les commandes 0x40 et 0x80
alimentent le cache. Les répétitions restent hors du cache.

## Vérification et limites

Les 1 309 ressources reconnues consomment exactement tous leurs octets et
produisent largeur × hauteur pixels. Une implémentation Python indépendante a
produit les empreintes BGRA attendues conservées dans Tests/Fixtures ; les tests
C# confrontent chaque ressource à son empreinte. Ces empreintes ne contiennent
pas les ressources LG. Les cas synthétiques testent séparément le début de
référence, le chevauchement lecture/écriture, le bouclage, le cache initial nul,
les canaux rouge/vert/bleu, les répétitions, les couleurs directes et les grands
indices. L’export PNG est relu pour vérifier les pixels.

La conversion des composantes 5 bits vers 8 bits utilise une mise à l’échelle
0–255 ; elle n’est pas une mesure de la colorimétrie matérielle de la TV.
Le bit 15 est ignoré, la transparence reste non interprétée et le rendu est
opaque. L’exhaustivité de l’IDB et la composition des écrans ne sont pas validées.
