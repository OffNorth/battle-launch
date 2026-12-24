# Marlow Bay

Jeu mobile 3D en monde ouvert, original (ville, personnages, véhicules, histoire et sons inventés pour ce projet).
Moteur : Godot 4.5 .NET (C#). Cible : Android 7 ou plus, processeur 64 bits (arm64).

## Installer sur un téléphone

1. Copier `MarlowBay.apk` sur le téléphone (ou l'ouvrir depuis le téléchargement).
2. Toucher le fichier. Android demande d'autoriser l'installation depuis cette source : accepter.
3. Lancer « Marlow Bay ». Le jeu est hors ligne et ne demande aucune permission.

L'APK n'est pas dans Git (`*.apk` est ignoré).

## Commandes

| À pied | En véhicule |
|---|---|
| Rond à gauche : marcher | Rond à gauche : direction |
| Glisser à droite : caméra | GAS / BRAKE (freine puis recule) / DRIFT (frein à main) |
| RUN, JUMP | VIEW : vue intérieure |
| Bouton d'action : TALK, DRIVE, START, SHOP... | EXIT : descendre |

Sur ordinateur : ZQSD (position WASD), Maj, Espace, E (action), V (vue), Échap (menu), souris = doigt.

## Ce qu'il y a dans le jeu

- Une ville de 11 × 10 blocs : centre, quartiers, villas, port, plage, campagne, mer.
- 300 habitants avec métier, horaires, caractère et mémoire du joueur ; les plus proches sont affichés.
- Voitures, moto, utilitaire, bateau ; dégâts, circulation avec feux.
- Police : témoins, enquête, poursuite, recherche, arrestation.
- Missions, événements aléatoires, magasins, achats, garage, logements, revenus.
- Jour, nuit et météo ; sauvegarde locale automatique ; 4 niveaux de graphismes et résolution dynamique.

## Organisation

- `core/` : règles du jeu sans moteur (ville, habitants, police, économie, missions).
- `game/` : partie Godot (monde, véhicules, personnages, interface, tests).
- `tools/` : tests des règles, test automatique, fabrication de l'APK, icône.

Aucun fichier 3D, image ou son externe : tout est fabriqué par le code au démarrage.

## Vérifier et fabriquer

```sh
cd tools/CoreTests && dotnet run     # règles du jeu
tools/autotest.sh /tmp/essai         # le jeu se joue tout seul, sans image
tools/autotest.sh /tmp/essai render  # idem avec captures d'écran (Xvfb)
tools/apk.sh                         # APK signé dans build/
```

`tools/apk.sh` attend une clé de signature dans `~/.android/` (jamais dans Git). Pour mettre à jour le jeu
sans le désinstaller, il faut toujours la même clé.
