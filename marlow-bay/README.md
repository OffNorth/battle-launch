# Marlow Bay

Jeu mobile 3D en monde ouvert, original (ville, personnages, véhicules, histoire et sons inventés pour ce projet).
Moteur : Godot 4.5 .NET (C#). Cible : Android 7 ou plus, processeur 64 bits (arm64).

## Installer sur un téléphone

1. Copier `MarlowBay.apk` sur le téléphone (ou l'ouvrir depuis le téléchargement).
2. Toucher le fichier. Android demande d'autoriser l'installation depuis cette source : accepter.
3. Lancer « Marlow Bay ». Il n'y a rien à autoriser. L'accès au réseau ne sert qu'au menu « Play online ».

L'APK n'est pas dans Git (`*.apk` est ignoré).

## Installer sur un iPhone ou un iPad

La version iOS (iOS 15 ou plus) est fabriquée par GitHub sur un Mac, à chaque changement du jeu : page **Actions** du dépôt, dernier passage
« iOS » réussi, fichier **MarlowBay-iOS** en bas de page (il faut être connecté à GitHub). C'est un zip qui contient `MarlowBay.ipa`.

Apple n'accepte que des applications signées, et cet IPA ne l'est pas. Il faut le signer avec son propre identifiant Apple :

- avec un ordinateur et Sideloadly ou AltStore : gratuit, à refaire tous les 7 jours ;
- ou avec Xcode sur un Mac et un compte développeur Apple payant : valable un an, et nécessaire pour l'App Store ou TestFlight.

## Jouer à plusieurs (8 au plus)

**Sur le même Wi-Fi, ou sur le partage de connexion d'un des téléphones :**

1. Le premier joueur ouvre **MENU → Play online → Host on Wi-Fi → Create the game**. Un code de 4 ou 6 signes s'affiche.
2. Les autres ouvrent **MENU → Play online → Join with a code** et le tapent. Sur iPhone, accepter l'accès au réseau local.
3. Le jeu de l'hôte doit rester ouvert à l'écran. S'il s'interrompt un moment, les autres tentent de revenir tout seuls.

Certains Wi-Fi publics (hôtel, école) empêchent les appareils de se parler : passer alors par un partage de connexion.

**Par Internet :** voir [`server/README.md`](server/README.md).

Bouton **SAY** : phrases toutes faites. **RIDE** : monter avec un ami. Dans le menu : *Go to…* pour le rejoindre, *Name* pour tirer un autre surnom,
*Look* pour changer d'allure. L'hôte choisit si les joueurs peuvent se blesser.

| Partagé entre les joueurs | Propre à chaque téléphone |
|---|---|
| Joueurs, tenues, véhicules conduits ou laissés, avions, tirs, explosions | Passants, circulation, police, missions |
| Heure, météo, feux de circulation (ceux de l'hôte) | Argent, achats, sauvegarde |

`core/Relay.cs` met les joueurs en relation, `core/Snap.cs` décrit et lisse les mouvements, `game/Online.cs` fait le lien avec la ville. Les messages
reçus sont vérifiés (taille, bornes, débit). Aucun texte libre ne circule : ni nom réel, ni discussion, ni donnée personnelle.

## Commandes

| À pied | En véhicule |
|---|---|
| Rond à gauche : marcher | Volant à gauche : il part d'où le pouce se pose |
| Glisser à droite : caméra | GAS / BRAKE (freine puis recule) / DRIFT (frein à main) ; on glisse de l'un à l'autre sans lever le pouce |
| RUN, JUMP | VIEW : vue intérieure |
| Bouton d'action : TALK, DRIVE, FLY, START, SHOP... | EXIT : descendre |
| Bouton de l'arme : changer d'arme ; AIM, FIRE, RELOAD | |

| Hélicoptère | Avion |
|---|---|
| UP / DOWN : monter, descendre | GAS / BRAKE : puissance ; au sol, BRAKE freine |
| Rond vers l'avant : avancer ; côtés : tourner | Rond vers l'arrière : monter ; vers l'avant : piquer ; côtés : virer |
| FIRE (appareils de la base) : canon de bord | Décollage : GAS, puis rond vers l'arrière une fois lancé |

À plus de 16 m de haut, EXIT devient BAIL : saut en parachute, dirigé avec le rond.

Sur ordinateur : ZQSD (position WASD), Maj, Espace, E (action), V (vue), F (tir), Échap (menu), souris = doigt. En vol : Espace pour
la puissance ou monter, Maj pour réduire ou descendre.

## Ce qu'il y a dans le jeu

- Une baie d'environ 4 km × 3 km aux rues courbes : centre, quartiers, vieille ville, campus, usines, villas, port,
  plage et campagne ; boulevards, ronds-points, grands carrefours à feux, autoroute avec bretelles et viaducs, pont sur la
  baie, rivière, trois lacs, collines et route de crête.
- 3 200 habitants autonomes (voir plus bas) ; les plus proches sont affichés, les autres continuent leur vie.
- Voitures, motos, moto-cross, camion, bus, taxi, ambulance, pick-up, buggy, bateau ; dégâts, circulation avec feux.
- Deux avions et deux hélicoptères pilotables. L'aérodrome de Gannet (sud-est) vend l'avion léger et l'hélicoptère civil ; un avion
  et un hélicoptère tournent au-dessus de la ville.
- Fort Petrel (nord) : base militaire gardée. Sommation à l'entrée, puis tirs ; jet et hélicoptères armés, véhicules, caisse d'armes.
- Armes à feu : pistolet, pistolet-mitrailleur, fusil à pompe, fusil d'assaut, vendus en armurerie. Tirer attire la police, qui riposte.
- Prendre une voiture occupée : le joueur ouvre la portière et fait sortir le conducteur ; les passagers s'enfuient.
- Courses en taxi et services rendus à des habitants qui en ont vraiment besoin.
- À terre ou arrêté, un écran laisse choisir : repartir tout près (**Respawn**), recommencer le travail perdu, la clinique (moitié prix)
  ou son logement (gratuit). Rien n'est payé avant le choix.
- Conduite : adhérence calculée pour chaque roue selon le sol et la charge, transfert de masse, boîte automatique, dérapage au frein à main
  rattrapable, traces et fumée de pneus. Chaque véhicule a son caractère, du bus à la moto-cross.
- Aide au volant (réglage **Steering help**) : quand on ne tourne presque pas, la voiture suit la courbe et sa file, et ralentit avant un
  virage intenable. Un geste franc rend tout le volant au joueur ; rien au frein à main ni hors de la route. **Steering** choisit le volant
  au pouce, deux flèches ou l'inclinaison du téléphone.
- Police : une faute de conduite vue par une patrouille vaut un contrôle (payer, discuter ou refuser). Un crime déclenche une enquête ou
  une poursuite : sommations d'abord, tir seulement face à une arme ou un crime grave. On peut se rendre (**GIVE UP**). Plus la recherche monte, plus les
  moyens suivent : interception, barrages, herses, hélicoptère à projecteur. Sortir de la zone fouillée, visible sur la carte, fait oublier plus vite.
- Passants : bond de côté devant une voiture, mains en l'air devant une arme, attroupement autour d'un accident, parapluie sous la pluie.
- Cape Speedway (circuit, 1,3 km) et Old Quarry Motocross : bouton **RACE** au pupitre. Trois tours contre cinq pilotes, avec mise et prix, ou
  contre la montre, gratuit ; véhicule prêté si besoin. Le circuit a sa sortie d'autoroute (**Speedway Interchange**), annoncée par panneaux
  dans les deux sens, comme les autres échangeurs.
- Gull Harbor Terminal (port à conteneurs), Seacliff Marina (bateau à prendre au ponton), Northcape Fair (fête foraine), avec leur personnel.
- Missions, événements aléatoires, magasins, achats, garage, logements, revenus.
- Jour, nuit et météo ; sauvegarde locale automatique ; 4 niveaux de graphismes et résolution dynamique.

## L'IA des habitants

Écrite pour ce jeu dans `core/Mind.cs`, `core/Citizens.cs` et `core/Favors.cs`. Elle tourne hors ligne, sans serveur ni
modèle de langage. Pour chaque habitant :

1. des besoins montent avec le temps (faim, fatigue, solitude, ennui, blessure, amour, argent...) ;
2. chaque envie reçoit une note selon ces besoins, le caractère, l'heure, le métier et l'ambition de la personne ;
3. un planificateur cherche la suite d'actions la moins chère pour satisfaire l'envie la plus forte
   (gagner de l'argent, puis acheter à manger, puis cuisiner) ;
4. chaque action a un effet réel : stocks des magasins, argent, dettes, vols, plaintes, arrestations, couples, rumeurs.

Chacun garde un journal, des souvenirs, des lieux préférés et des avis sur les autres, sauvegardés avec la partie.

## Animations

71 mouvements, presque tous captés sur de vraies personnes (`assets/motion.bin`, fabriqué par `tools/assets/motion.py`). Le jeu leur donne du poids
dans `game/HumanStep.cs` :

- marche, petite foulée, course et sprint se fondent selon la vitesse, pieds en phase ;
- un changement de geste garde l'élan du précédent, sans saut d'image ;
- le corps se penche dans les virages, à l'accélération et au freinage ; sur place, on pivote à petits pas ;
- chaque pied se pose sur le terrain, le genou plie pour cela (personnages à moins de 24 m) ;
- saut sur place, saut en course, chute, réception accroupie ou roulade selon la hauteur et la vitesse ;
- un coup reçu pousse le buste ; on tombe en avant ou en arrière selon son origine, et on se relève en conséquence ;
- la moitié des habitants fait ses gestes en miroir, pour la variété.

Au niveau Low, les personnages gardent une animation calculée plus simple.

## Organisation

- `core/` : règles du jeu sans moteur (ville, habitants, police, économie, missions).
- `game/` : partie Godot (monde, véhicules, personnages, interface, tests).
- `tools/` : tests des règles, test automatique, fabrication de l'APK, icône.

Le décor, les véhicules et les sons sont fabriqués par le code. Les matières, les corps et les gestes viennent de sources
libres, préparées par `tools/assets/` et rangées dans `assets/` :

| Quoi | Source | Licence |
|---|---|---|
| Matières (murs, sols, feuillages) | ambientCG | CC0 |
| Corps, visages, cheveux, vêtements | MakeHuman (éléments système) et données MPFB | CC0 |
| Animations | Quaternius, Universal Animation Library 1 et 2 | CC0 |
| Police de l'interface | Barlow Semi Condensed (Fontsource) | OFL 1.1, texte dans `assets/fonts/OFL.txt` |
| Gestes et démarches | Carnegie Mellon, base de capture de mouvement (mocap.cs.cmu.edu) | usage libre |

## Niveaux de graphismes

- **Low** : modèles et couleurs d'origine, les plus légers.
- **Medium, High, Ultra** : matières photographiées, éclairage calculé, personnages détaillés ; la distance de vue, les ombres
  et le nombre d'habitants et de voitures augmentent avec le niveau.

**Best for this phone** (réglage de départ) cherche tout seul : il monte d'un cran quand tout est fluide depuis 40 secondes et qu'il reste assez de
mémoire, redescend si l'image peine ou si la mémoire manque, et retient la limite trouvée (`core/Tuner.cs`). Choisir un niveau précis l'arrête.

À partir de Medium, une finition lisse les bords et ajoute de la netteté ; High et Ultra y ajoutent un halo autour des lumières
(`game/Finish.cs`). Elle travaille sur l'image terminée et ne crée aucun tampon 3D.

Passer de Low à un autre niveau refait la ville derrière un écran de chargement. Un niveau est à l'essai pendant deux minutes :
si le jeu s'arrête brutalement, il repart avec un niveau plus léger (`Trial`). Ni MSAA ni lueur du moteur : sur Android, le rendu OpenGL de
Godot 4.5 peut alors remplir la mémoire. `tools/crash.sh <dossier>` tue le jeu pendant l'essai et vérifie la reprise.

La résolution baisse d'elle-même si le téléphone peine.

## Vérifier et fabriquer

```sh
cd tools/CoreTests && dotnet run     # règles du jeu
tools/autotest.sh /tmp/essai         # le jeu se joue tout seul, sans image
tools/autotest.sh /tmp/essai render  # idem avec captures d'écran (Xvfb)
PARTS=m tools/autotest.sh /tmp/essai # seulement les animations (gestes, sauts, pieds sur la pente)
PARTS=c tools/autotest.sh /tmp/essai # seulement la conduite (pouce simulé, murs, trottoirs, commandes)
PARTS=p tools/autotest.sh /tmp/essai # seulement le coût des calculs, mesuré sur l'ordinateur et non sur un téléphone
tools/online.sh /tmp/essai wifi      # deux jeux complets jouent ensemble (net : par le serveur)
tools/apk.sh                         # APK signé dans build/
tools/ipa.sh                         # IPA non signé dans build/ (sur un Mac avec Xcode)
```

`tools/apk.sh` attend une clé de signature dans `~/.android/` (jamais dans Git). Pour mettre à jour le jeu
sans le désinstaller, il faut toujours la même clé.
