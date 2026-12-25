# Marlow Bay

[![iOS](https://github.com/OffNorth/battle-launch/actions/workflows/ios.yml/badge.svg)](https://github.com/OffNorth/battle-launch/actions/workflows/ios.yml)

Jeu mobile 3D en monde ouvert pour **Android** et **iOS** : une ville en bord de mer où l'on se promène, conduit, vole,
travaille et s'attire des ennuis. Tout est original : ville, personnages, véhicules, marques, histoire et sons.

Version 0.5.0 · Godot 4.5 .NET (C#) · hors ligne, sans compte, sans publicité, sans aucune permission.

![Jet sur la piste de Fort Petrel](docs/jet.jpg)

| | |
|---|---|
| ![Centre-ville](docs/ville.jpg) | ![Fort Petrel](docs/base.jpg) |
| ![Vol de voiture](docs/voiture.jpg) | ![Parachute](docs/parachute.jpg) |
| ![Hélicoptère armé](docs/helicoptere.jpg) | ![Tir](docs/tir.jpg) |

## Dans le jeu

- **Une baie d'environ 4 km × 3 km** : centre-ville, vieille ville, campus, port, villas, plage, collines, lacs, autoroute et ponts.
- **3 200 habitants autonomes** : chacun a un métier, des besoins, des souvenirs et des relations, et décide seul de ses journées.
- **Voitures, motos, camions, bus, bateau, avions et hélicoptères**, avec dégâts, circulation, aérodrome et parachute.
- **Vol de voiture animé** : le conducteur est sorti du véhicule, les passagers s'enfuient.
- **Fort Petrel**, base militaire gardée : jet, hélicoptères armés, véhicules et caisse d'armes.
- **Quatre armes à feu**, vendues en armurerie. La police enquête, poursuit et riposte.
- **Missions, petits boulots, magasins, logements, jour, nuit et météo.**
- **Quatre niveaux de graphismes**, du téléphone modeste au plus récent.

## Installer

| Appareil | Ce qu'il faut | Où le trouver |
|---|---|---|
| Android 7 ou plus, 64 bits | `MarlowBay.apk` | Il n'est pas dans le dépôt : demandez-le ou fabriquez-le (voir plus bas). |
| iPhone, iPad, iOS 15 ou plus | `MarlowBay.ipa`, à signer soi-même | Page [Actions](https://github.com/OffNorth/battle-launch/actions/workflows/ios.yml), dernier passage réussi, fichier **MarlowBay-iOS**. |

Apple refuse les applications non signées. Pour l'iPhone, il faut donc signer l'IPA avec son propre identifiant Apple, par exemple avec
Sideloadly ou AltStore (gratuit, à refaire tous les 7 jours). Les étapes sont dans le
[guide du jeu](marlow-bay/README.md#installer-sur-un-iphone-ou-un-ipad).

## Commandes

| Situation | Commandes |
|---|---|
| À pied | Rond de gauche : marcher. Glisser à droite : caméra. RUN, JUMP, et un bouton d'action qui change selon l'endroit. |
| Armé | Bouton de l'arme pour en changer, puis AIM, FIRE et RELOAD. |
| En voiture | Rond de gauche : direction. GAS, BRAKE, DRIFT, VIEW, EXIT. |
| En hélicoptère | UP et DOWN pour l'altitude, rond de gauche pour avancer et tourner. |
| En avion | GAS, puis rond vers l'arrière pour décoller. Vers l'avant pour piquer, sur les côtés pour virer. |

## Fabriquer le jeu

Il faut Godot 4.5 .NET avec ses modèles d'export, et le SDK .NET 8 (9 ou plus pour Android).

```sh
cd marlow-bay
(cd tools/CoreTests && dotnet run)   # vérifie les règles du jeu
tools/autotest.sh /tmp/essai         # le jeu se joue tout seul et contrôle le résultat
tools/apk.sh                         # APK Android signé, avec sa propre clé
tools/ipa.sh                         # IPA iOS non signé, sur un Mac avec Xcode
```

Sans Mac, l'IPA est fabriqué par GitHub Actions ([`ios.yml`](.github/workflows/ios.yml)).

## Organisation

- [`marlow-bay/core`](marlow-bay/core) : règles du jeu (ville, habitants, police, économie, missions), sans moteur.
- [`marlow-bay/game`](marlow-bay/game) : partie Godot (monde, véhicules, personnages, interface, tests).
- [`marlow-bay/tools`](marlow-bay/tools) : essais et fabrication.
- [`marlow-bay/README.md`](marlow-bay/README.md) : guide complet, IA des habitants, sources et licences des ressources.

## Limites connues

- La version iOS n'a pas encore été essayée sur un vrai iPhone.
- Les tests automatiques ne jouent en entier que la première des 22 missions.
- Certaines ombres sont en escalier, et quelques visages tirent sur l'orange.
