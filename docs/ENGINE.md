# Installer le moteur d’extraction

## Deux composants distincts

**LG Firmware Explorer** analyse et affiche les fichiers. **epk2extract**, développé par OpenLGTV, extrait les formats qu’il prend en charge. L’application lance cet exécutable séparément, sous les droits de l’utilisateur.

Le paquet public de l’explorateur n’inclut pas de moteur ni de DLL Cygwin. Les binaires copiés pendant le développement local n’ont pas une correspondance complète démontrée avec leurs sources et notices ; ils ne sont donc pas redistribués ici.

## Construire epk2extract

Consultez le [README officiel](https://github.com/openlgtv/epk2extract#readme) et ses instructions Cygwin. L’amont demande notamment GCC/G++, Git, CMake, Make, les développements LZO, zlib et OpenSSL. Utilisez une installation Cygwin x64 et construisez l’extracteur depuis ses sources :

```sh
git clone https://github.com/openlgtv/epk2extract.git
cd epk2extract
./build.sh
```

Le script amont décrit la création d’un dossier `build_cygwin/` avec les bibliothèques nécessaires. Cette méthode de compilation est documentée par l’amont ; la reconstruction exacte de la copie binaire locale historique n’a pas été démontrée.

Placez votre exécutable et ses bibliothèques compatibles dans `Engine/`, à côté de `LG Firmware Explorer.exe`. Le profil d’intégration actuel vérifie la présence de :

```text
Engine/
  epk2extract.exe
  cygwin1.dll
  cyggcc_s-seh-1.dll
  cygstdc++-6.dll
  cygcrypto-3.dll
  cygiconv-2.dll
  cygintl-8.dll
  cyglzo2-2.dll
  cygz.dll
```

Ces noms correspondent au profil Cygwin utilisé en développement. Une autre chaîne de compilation peut produire des dépendances différentes : ne renommez pas une DLL pour contourner cette vérification. Cette intégration devra être adaptée et vérifiée si le profil change.

Conservez les licences et les sources correspondant à votre propre compilation. Le dépôt de l’explorateur n’ajoute pas de clés et ne télécharge pas le moteur automatiquement.

## Formats et clés

L’amont distingue EPK1 non chiffré et les générations EPK2/EPK3 avec chiffrement/signature. Le projet ne fournit pas les clés requises pour les formats chiffrés, ni de procédure pour les récupérer. Le cas de référence est un EPK1.

La liste de formats prise en charge par l’extracteur est plus large que celle de nos lecteurs IDB et `.sym`. Consultez les deux périmètres avant de conclure à une compatibilité.

## Pour les personnes qui redistribuent

Un paquet contenant epk2extract doit traiter sa licence GPL-2.0, ses sources correspondantes, les éventuels correctifs et les obligations propres à chacune des DLL. Fournir seulement un lien vers la branche actuelle de l’amont ne démontre pas la provenance d’un ancien exécutable.

Les scripts de publication de ce dépôt **excluent** `Engine/` et les runtimes expérimentaux. Le chemin simple pour utiliser l’application sans moteur est [l’ouverture d’une extraction existante](GETTING_STARTED.md#avec-une-extraction-existante).
