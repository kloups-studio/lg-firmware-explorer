> Développement mis en suspens à la demande de l’utilisateur le 29 octobre 2026.
> Les outils d’exploration continuent indépendamment. Aucun menu LG navigable.
> Le paquet public ne fournit ni Python ni Unicorn ; ces dépendances restent facultatives et séparées.

# Émulation expérimentale — recherche en suspens

Module Émulation accessible dans Outils, intégré à l’interface WPF, télécommande cliquable, écran de la
mémoire vidéo et détails de session repliables. Ouvrir le firmware existant ou
choisir l’extraction contenant RELEASE et RELEASE.sym, puis cliquer Démarrer.

Le moteur Unicorn 2.1.4 exécute les instructions ELF32 MIPS little endian dans
une mémoire virtuelle. Python 3.11 local est utilisé ; à défaut, python.exe doit
être accessible. Le script n’exécute pas le programme LG sur Windows et ne
transmet pas ses appels système au système hôte. Les ouvertures de fichiers
sont virtuelles et en lecture seule, limitées au dossier d’extraction. Les appels
non pris en charge arrêtent la session. Le démarrage complet, les threads et
les pilotes MStar ne sont pas implémentés intégralement. Une limite de calcul
borne la session ; Arrêter ferme le moteur.

Le profil vidéo fournit une mémoire RGB555 1366×768. Ce profil est expérimental,
non démontré compatible avec les appels d’affichage du firmware. Seules les
écritures du programme dans cette mémoire peuvent produire une image ; aucun
menu ni résultat de navigation n’est synthétisé par l’interface.

Les touches utilisent UI_MAIN_SendKeyToUI identifiée dans RELEASE.sym. Le code
LG est appelé dans le contexte de la session ; son retour seul ne prouve pas
qu’un menu a changé. Les codes proviennent de la table de débogage ASCII à
0x1000A65C pour la référence V03.75.00 : Haut 40, Bas 41, Gauche 07, Droite 06,
OK 44, Menu 43, Q.Menu 45, Sortie 5B, volume 03/02, chaînes 00/01, source 0B,
muet 09, chiffres 10–19 (valeurs hexadécimales). Le code Retour 28 est une
hypothèse, explicitement signalée dans l’infobulle. Les adresses et codes ne
valent pas comme preuve pour une autre version du firmware.

## État vérifié le 29 octobre 2026

Le premier prototype bloquait à 4 756 instructions sur une écriture à
0x10A74000. Un programme MIPS synthétique a reproduit le problème : le hook
UC_HOOK_MEM_WRITE de Unicorn 2.1.4 perturbait les branchements avec écriture
dans le delay slot. Ce hook a été supprimé ; l’affichage compare désormais
périodiquement des copies de la mémoire vidéo. Les zones mémoire sont mappées
par plages contiguës pour éviter des milliers d’appels de chargement.

Les messages UTF-8 et plusieurs services Linux de démarrage sont corrigés :
terminal sans TTY (ENOTTY), limites virtuelles de ressources, opérations minimales
sur les signaux et identification virtuelle du système. Ces services ne sont
pas une implémentation complète du noyau Linux ou de ses threads.

L’exécution de référence atteint maintenant 6 267 instructions et la demande
`/proc/mtd` dans `__libc_open` (0x00B5079C). Le moteur s’arrête car les informations
sur les partitions flash ne sont pas fournies. Les paquets de mise à jour EPK
ne démontrent pas à eux seuls la disposition réelle de toute la flash ; aucune
table de partitions fictive n’a été ajoutée pour masquer cette dépendance.

Aucun menu ni navigation LG ne fonctionne encore dans cette session. La
réception d’une image issue du programme et l’entrée dans une boucle d’événements
LG sont désormais nécessaires avant d’activer la télécommande. Retour reste
désactivé car son code n’est pas confirmé. Les erreurs ouvrent automatiquement
les détails ; les événements d’une ancienne session ne modifient plus la nouvelle.

Douze tests ciblés passent : branchements MIPS, mapping, terminal, limites,
messages UTF-8, protection des fichiers, état des touches, copie de framebuffer
synthétique, arrêt/redémarrage du processus et reproduction du blocage réel.
Le test synthétique d’image ne valide pas un écran de la TV.

Vérification reproductible :
`python Tests/test_emulation.py CHEMIN_EXTRACTION CHEMIN_RUNTIME_UNICORN`

La copie stable du Bureau n’est pas remplacée. Aucun firmware, police ni image
LG n’est distribué. La prochaine étape de recherche porte sur les dépendances
MTD et sur les périphériques nécessaires au démarrage des menus.

## Dépendance

Unicorn : https://github.com/unicorn-engine/unicorn, version Python 2.1.4.
Le paquet et ses notices sont conservés dans Emulation/runtime. Cette livraison
est locale ; compléter le dossier de sources et licences correspondant aux
bibliothèques avant toute distribution publique.

Pour installer la dépendance dans une nouvelle publication locale :
`python -m pip install --target CHEMIN_PUBLICATION/Emulation/runtime unicorn==2.1.4`
