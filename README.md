# Marlow Bay

[![iOS](https://github.com/OffNorth/battle-launch/actions/workflows/ios.yml/badge.svg)](https://github.com/OffNorth/battle-launch/actions/workflows/ios.yml)

Jeu mobile 3D en monde ouvert pour **Android** et **iOS** : une ville en bord de mer où l'on se promène, conduit, vole,
travaille et s'attire des ennuis. Tout est original : ville, personnages, véhicules, marques, histoire et sons.

Version 0.10.0 · Godot 4.5 .NET (C#) · seul hors ligne ou jusqu'à 8 joueurs, sans compte, sans publicité.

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
- **À plusieurs, jusqu'à 8** : on rejoint une partie avec un code, sur le même Wi-Fi ou par Internet avec un petit serveur.
- **Fort Petrel**, base militaire gardée : jet, hélicoptères armés, véhicules et caisse d'armes.
- **Quatre armes à feu**, vendues en armurerie. La police enquête, poursuit et riposte.
- **Une police graduée** : contrôle routier et contravention pour une faute de conduite, sommations, reddition et menottes, puis barrages, herses et hélicoptère.
- **Un circuit et un terrain de motocross** : courses contre cinq pilotes ou contre la montre, avec sortie d'autoroute dédiée. Un port à conteneurs, une marina et une fête foraine.
- **Une conduite pensée pour le doigt** : une aide, que l'on peut couper, suit la route et ralentit avant les virages trop serrés.
- **Des passants qui réagissent** : ils sautent de côté, lèvent les mains, s'attroupent, sortent leur parapluie.
- **Des gestes issus de vraies captures de mouvement** : on saute, on roule après une grande chute, on se penche dans les virages, les pieds suivent la pente.
- **Missions, petits boulots, magasins, logements, jour, nuit et météo.**
- **Quatre niveaux de graphismes**, et un réglage automatique qui cherche le plus beau niveau que le téléphone tient.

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
| À terre ou arrêté | Gros bouton *Respawn* ou *Pay the fine and leave*. À terre, on peut aussi recommencer le travail en cours ou se réveiller à la clinique ou chez soi. |
| Face à la police | S'arrêter et attendre pour un contrôle ; GIVE UP pour se rendre. |
| En voiture | Volant au pouce, flèches ou inclinaison (Menu > Settings > Steering). GAS, BRAKE, DRIFT, VIEW, EXIT. |
| En hélicoptère | UP et DOWN pour l'altitude, rond de gauche pour avancer et tourner. |
| En avion | GAS, puis rond vers l'arrière pour décoller. Vers l'avant pour piquer, sur les côtés pour virer. |

## Jouer à plusieurs

MENU, puis **Play online**.

- **Même Wi-Fi ou partage de connexion** : un joueur choisit *Host on Wi-Fi* et lit son code, les autres le tapent dans *Join with a code*. Aucun serveur.
- **Par Internet** : il faut mettre en ligne le petit [serveur](marlow-bay/server/README.md), puis donner son adresse au jeu.

On se voit à pied, au volant et en vol. On peut monter avec un ami, prendre sa voiture, le rejoindre d'une touche, lui parler avec des phrases
toutes faites, et se tirer dessus si l'hôte l'autorise. Les passants, la circulation, la police et les missions restent propres à chaque téléphone.
Le jeu n'utilise le réseau que dans ce menu.

## Fabriquer le jeu

Il faut Godot 4.5 .NET avec ses modèles d'export, et le SDK .NET 8 (9 ou plus pour Android).

```sh
cd marlow-bay
(cd tools/CoreTests && dotnet run)   # vérifie les règles du jeu
tools/autotest.sh /tmp/essai         # le jeu se joue tout seul et contrôle le résultat
tools/online.sh /tmp/essai wifi       # deux jeux complets jouent ensemble
tools/apk.sh                         # APK Android signé, avec sa propre clé
tools/ipa.sh                         # IPA iOS non signé, sur un Mac avec Xcode
```

Sans Mac, l'IPA est fabriqué par GitHub Actions ([`ios.yml`](.github/workflows/ios.yml)).

## Organisation

- [`marlow-bay/core`](marlow-bay/core) : règles du jeu (ville, habitants, police, économie, missions), sans moteur.
- [`marlow-bay/game`](marlow-bay/game) : partie Godot (monde, véhicules, personnages, interface, tests).
- [`marlow-bay/tools`](marlow-bay/tools) : essais et fabrication.
- [`marlow-bay/server`](marlow-bay/server) : serveur facultatif pour jouer par Internet.
- [`marlow-bay/README.md`](marlow-bay/README.md) : guide complet, IA des habitants, sources et licences des ressources.

## Limites connues

- Le jeu à plusieurs a été essayé entre deux jeux sur une même machine, pas encore entre deux vrais téléphones.
- La conduite est réglée sur des mesures et des essais automatiques, pas encore au doigt sur un téléphone ; la commande par inclinaison n'a été essayée qu'avec un capteur simulé.
- La version iOS n'a pas encore été essayée sur un vrai iPhone.
- Les tests automatiques ne jouent en entier que la première des 22 missions.
- Le réglage automatique des graphismes est essayé sur un téléphone simulé, pas encore sur plusieurs vrais modèles.
- Quelques visages tirent sur l'orange.
