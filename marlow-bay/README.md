# Marlow Bay

Jeu 3D en monde ouvert pour Android (Unity 6, C#, URP). Création originale : ville, histoire, personnages, véhicules,
sons et modèles sont propres à ce projet. Tous les modèles 3D, textures et sons sont générés par le code.

## État réel

| Élément | État |
| --- | --- |
| Logique (ville, trajets, 300 PNJ, police, économie, missions, sauvegarde) | **testée** : `dotnet run --project Tools/CoreTests` |
| Code Unity (rendu, conduite, interface, build) | **compile sans erreur** contre les bibliothèques d'Unity 6000.0.23f1 et uGUI 2.0 ; signatures URP 17.0.3 vérifiées dans les sources |
| Ouverture dans Unity 6, rendu, conduite, prise en main | **jamais essayés** |
| APK | **pas encore produit** : l'éditeur démarre en ligne de commande mais refuse de compiler sans licence Unity activée |
| 30 / 60 images par seconde | objectifs, **non mesurés** |

Attendez-vous à des réglages au premier lancement (conduite, caméra, lumière, taille des boutons).

## Produire l'APK

Avec Unity Hub :
1. Installer Unity **6000.0.23f1** avec *Android Build Support*, *SDK & NDK Tools* et *OpenJDK*.
2. Ouvrir le dossier `marlow-bay`, passer la plateforme sur Android (*File > Build Profiles*).
3. Menu **Marlow Bay > Setup project** : crée la scène, les matériaux et les réglages URP. Bouton Play pour essayer
   (flèches ou WASD/ZQSD selon le clavier, E, Espace, V, Maj, clic droit pour la caméra).
4. Menu **Marlow Bay > Build Android APK** : le fichier arrive dans `Build/MarlowBay.apk`.

Avec GitHub : ajouter les secrets `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, puis lancer l'action
« Marlow Bay APK » (elle n'apparaît que lorsque le fichier est sur la branche par défaut).

Sans clé de signature, l'APK est signé avec la clé de débogage : installable, non publiable. Pour une vraie clé, définir
`MB_KEYSTORE`, `MB_KEYSTORE_PASS`, `MB_KEY_ALIAS`, `MB_KEY_PASS`.

## Installer sur le téléphone

Android 8 ou plus, processeur 64 bits. Copier l'APK sur le téléphone, l'ouvrir, autoriser « Installer des applications
inconnues » pour l'application utilisée. Ou, par USB : `adb install -r Build/MarlowBay.apk`.

## Contenu

- **Ville** de 1,1 × 1 km sans chargement : centre, quartiers, plage, port, voie rapide, campagne, villas.
- **Personnage** : marche, course, saut, nage, tenues. **Véhicules** : 7 à conduire, dégâts, peinture, moteur, vue intérieure.
- **PNJ** : 300 habitants avec métier, domicile, caractère, besoins, relations, souvenirs et objectif.
- **Police** : patrouilles, témoins, enquêtes, poursuites, recherche, arrestation.
- **Missions** : 6 principales, 3 secondaires, 4 de conduite, événements aléatoires, 20 balises à trouver.
- **Économie** : véhicules, 5 propriétés, tenues, commerces. **Sauvegarde** locale automatique avec copie de secours.

## Écarts avec le cahier des charges

- Style géométrique simple, pas de réalisme photographique : il faudrait des modèles et animations d'artistes.
- Pas d'*occlusion culling* : celui d'Unity se précalcule sur une scène fixe, or la ville est construite au lancement.
  À la place : chargement par blocs, version simplifiée au loin, distances d'affichage par type d'objet, brouillard.
- Les commerces s'ouvrent par un menu à la porte, sans intérieur visitable.
- La résolution dynamique dépend du téléphone (surtout Vulkan).

## Organisation

```
Assets/Scripts/Core   règles du jeu, sans Unity (testables seules)
Assets/Scripts/Game   rendu, physique, commandes, interface
Assets/Editor         préparation du projet et build de l'APK
Tools/CoreTests       tests de la logique
Tools/CompileCheck    vérification des types sans l'éditeur
```
