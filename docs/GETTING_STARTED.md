# Premiers pas

## Installer l’explorateur

Le paquet public vise Windows 10/11 x64. Il inclut son runtime .NET ; aucun SDK n’est nécessaire pour le lancer.

1. Téléchargez `LG-Firmware-Explorer-2.3.0-win-x64.zip` depuis les [Releases officielles du projet](https://github.com/Kloups-Dev/lg-firmware-explorer/releases).
2. Décompressez le dossier entier dans un emplacement où vous pouvez écrire.
3. Ouvrez `LG Firmware Explorer.exe`.

Les fichiers du ZIP doivent rester ensemble. L’exécutable n’est pas signé : Windows peut afficher un éditeur inconnu ou un avertissement de réputation. Certaines politiques Windows peuvent bloquer les applications non signées. Le projet ne demande pas de désactiver les protections de Windows.

## Sans firmware : la démonstration

Cliquez sur **Extraction…** et ouvrez `Demo/00.00.00-DEMONSTRATION` dans le paquet. Ce dossier est produit par [`tools/New-Demo.ps1`](../tools/New-Demo.ps1) : ses images sont des formes géométriques originales et ses métadonnées sont fictives. Il ne contient aucun élément extrait d’une TV.

Vous pouvez essayer l’inventaire, les images et l’export du rapport sans configurer le moteur externe.

## Avec une extraction existante

Cliquez sur **Extraction…**, sélectionnez le dossier contenant les fichiers extraits ou son parent avec une seule sous-extraction versionnée. L’application conserve une racine déjà versionnée ; si un parent contient plusieurs versions, ouvrez celle qui vous intéresse.

Un dossier vide n’est pas une extraction exploitable. L’analyse travaille sur les fichiers présents, sans prouver que le dossier est complet.

## Avec un fichier EPK

Installez d’abord [epk2extract](ENGINE.md). Ouvrez ensuite le fichier EPK depuis **Ouvrir**, ou déposez-le dans la fenêtre. L’empreinte SHA-256 identifie le fichier lu. Choisissez **Extraire** pour lancer le moteur externe.

L’extension seule ne prouve pas le format. Les générations chiffrées peuvent nécessiter des éléments que ce projet ne fournit pas. La compatibilité de l’extracteur ne garantit pas que nos lecteurs de ressources comprennent chaque firmware.

## Se repérer

- **Exploration → Logique** : retrouver les fichiers par rôle.
- **Exploration → Fichiers** : consulter les dossiers réellement extraits.
- **Exploration → Inventaire** : sélectionner une ligne et lire ses détails à droite ; les colonnes supplémentaires sont accessibles par défilement horizontal.
- **Graphismes** : galerie, vue Liste, pages, filtres repliables et aperçu. L’export en lot concerne tous les résultats filtrés, pas uniquement la page visible.
- **Symboles** : rechercher un nom ou une adresse comme `0x00830988`.
- **Comparaison** : sélectionner A et B, comparer, puis exporter en CSV.
- **Rapport…** : enregistrer un nouveau fichier HTML hors de l’extraction.

Le rapport s’ouvre dans le navigateur par défaut. S’il ne s’ouvre pas automatiquement, retrouvez le fichier enregistré et ouvrez-le manuellement. Les chemins locaux y figurent : relisez-le avant de le partager.

## Dépannage

**« Moteur incomplet »** : cela concerne l’extraction EPK. Vous pouvez toujours ouvrir un dossier existant avec Extraction…. Consultez la liste attendue dans [ENGINE.md](ENGINE.md).

**« Export hors de l’extraction »** : choisissez un nouveau fichier dans un dossier distinct. Le programme refuse les jonctions de destination et les remplacements de fichiers.

**Image étrange ou fragmentaire** : il peut s’agir d’un morceau de fond, d’un bouton ou d’une autre ressource destinée à être composée. La transparence et l’assemblage des écrans ne sont pas interprétés.

**Aucun aperçu** : le lecteur ne reconnaît pas nécessairement cette version du format. Les métadonnées disponibles restent affichées ; un échec ne signifie pas que le firmware est corrompu.

**UTF non décodé** : c’est une limite connue, pas un réglage à activer.

**Émulation sans menu** : le prototype est suspendu. Aucune navigation dans les menus LG n’est validée.

Pour un autre problème, utilisez [le formulaire de bug](https://github.com/Kloups-Dev/lg-firmware-explorer/issues/new/choose), avec un journal expurgé et sans joindre de firmware.
