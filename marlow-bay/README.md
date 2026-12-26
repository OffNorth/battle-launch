# Marlow Bay

Jeu 3D en monde ouvert, original (ville, personnages, véhicules, histoire et sons inventés pour ce projet).
Moteur : Godot 4.5 .NET (C#). Android 7 ou plus (arm64), iPhone et iPad (iOS 15 ou plus), PC Windows 64 bits. Les trois jouent ensemble en ligne.

## Installer sur un téléphone

1. Copier `MarlowBay.apk` sur le téléphone (ou l'ouvrir depuis le téléchargement).
2. Toucher le fichier. Android demande d'autoriser l'installation depuis cette source : accepter.
3. Lancer « Marlow Bay ». Il n'y a rien à autoriser. L'accès au réseau ne sert qu'au menu « Play online », qui lit
   l'adresse du serveur public sur GitHub.

L'APK n'est pas dans Git (`*.apk` est ignoré).

## Installer sur un iPhone ou un iPad

La version iOS (iOS 15 ou plus) est fabriquée par GitHub sur un Mac, à chaque changement du jeu : page **Actions** du dépôt, dernier passage
« iOS » réussi, fichier **MarlowBay-iOS** en bas de page (il faut être connecté à GitHub). C'est un zip qui contient `MarlowBay.ipa`.

Apple n'accepte que des applications signées, et cet IPA ne l'est pas. Il faut le signer avec son propre identifiant Apple :

- avec un ordinateur et Sideloadly ou AltStore : gratuit, à refaire tous les 7 jours ;
- ou avec Xcode sur un Mac et un compte développeur Apple payant : valable un an, et nécessaire pour l'App Store ou TestFlight.

## Installer sur un PC

Windows 10 ou 11, 64 bits. Dézipper `MarlowBay-PC.zip`, garder ensemble tous les fichiers du dossier, lancer `MarlowBay.exe`. Le programme n'est pas
signé : Windows peut afficher « Windows a protégé votre ordinateur » ; **Informations complémentaires**, puis **Exécuter quand même**. Pour héberger une
partie sur le Wi-Fi, accepter la demande du pare-feu (réseaux privés).

## Histoire et vie en ligne

L'écran d'accueil propose l'histoire (hors ligne) ou le jeu en ligne. Ce sont deux vies séparées : argent, garage, niveau et missions de l'une ne
touchent jamais l'autre.

## Jouer à plusieurs (8 au plus)

Android, iPhone et PC entrent dans les mêmes parties ; la liste des joueurs indique l'appareil de chacun.

**Sur le même Wi-Fi, ou sur le partage de connexion d'un des téléphones :**

1. Le premier joueur ouvre **MENU → Play online → Host on Wi-Fi → Create the game**. Un code de 4 ou 6 signes s'affiche.
2. Les autres ouvrent **MENU → Play online → Join with a code** et le tapent. Sur iPhone, accepter l'accès au réseau local.
3. Le jeu de l'hôte doit rester ouvert à l'écran. S'il s'interrompt un moment, les autres tentent de revenir tout seuls.

Certains Wi-Fi publics (hôtel, école) empêchent les appareils de se parler : passer alors par un partage de connexion.

**Par Internet :** un serveur se lance d'un double-clic sur un PC Windows, ouvert à tous sans toucher à la box ; le jeu trouve son adresse tout seul.
Voir [`server/README.md`](server/README.md).

Bouton **SAY** : phrases toutes faites. **RIDE** : monter avec un ami. Dans le menu : *Go to…* pour le rejoindre, *Name* pour tirer un autre surnom.
L'hôte choisit si les joueurs peuvent se blesser.

**Jobs and races**, dans le menu en ligne :

- travaux d'équipe à 2-4 (fuite, convoi, livraisons, évasion) et braquages jusqu'à 5, avec rôles, approche et partage du butin ;
- courses à 6 au plus (rue, circuit, accélération, montagne, endurance, équipes, contre la montre, tracé libre), avec limite de classe ; drift seul, en équipe ou en duel ; coupe en trois manches ;
- réapparition, relève d'un coéquipier à terre, retour dans la partie après une coupure, mode spectateur ;
- niveau, réputation, défis du jour et de la semaine, saison, équipes, amis, classements.

Par Internet s'ajoutent les salons publics, la recherche rapide et les classements communs. Le serveur arbitre les parties : il calcule l'avancement,
le classement et qui a droit à une récompense, une seule fois. L'argent lui-même reste enregistré sur l'appareil du joueur.

Ce qui n'existe pas : discussion vocale, comptes et sauvegarde en ligne, paris entre joueurs.

| Partagé entre les joueurs | Propre à chaque appareil |
|---|---|
| Joueurs, allure, véhicules préparés, avions, tirs, explosions, police qui poursuit | Passants, circulation, missions de l'histoire, ballon et score de foot |
| Heure, météo, feux de circulation (ceux de l'hôte), travaux en commun | Argent, achats, sauvegarde |

`core/Relay.cs` met les joueurs en relation, `core/Snap.cs` décrit et lisse les mouvements, `game/Online.cs` fait le lien avec la ville. Les messages
reçus sont vérifiés (taille, bornes, débit). `core/Contracts.cs`, `core/Match.cs` et `core/Umpire.cs` portent les travaux et l'arbitrage, communs au jeu et au
serveur. Le texte libre n'est possible que dans une partie privée ; ailleurs, seulement des phrases toutes faites. Aucun nom réel ne circule.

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

**Sur PC** (liste complète dans **Settings → Controls**, qui suit le clavier ou la manette) :

| Action | Clavier et souris | Manette |
|---|---|---|
| Marcher, conduire | ZQSD (position WASD) ou flèches | stick gauche, RT, LT |
| Regarder, viser, tirer | souris, clic droit, clic gauche | stick droit, LT, RT |
| Action, courir, sauter ou frein à main | E, Maj, Espace | X, RB, A |
| Mode glisse, vue, arme | G, V, molette | Y, clic du stick droit, Y |
| Téléphone, carte, parler, menu | Tab, M, T, Échap | croix bas, Back, croix haut, Start |

Toutes ces touches se changent dans **Settings → Controls** (deux par action au clavier ou à la souris, deux à la manette) ; une touche déjà
prise est échangée, et **Reset all keys** remet tout comme au début.

F11 : plein écran ou fenêtre. À la manette, le stick gauche déplace le pointeur dans les menus et A valide.

## Ce qu'il y a dans le jeu

- Une baie d'environ 4 km × 3 km aux rues courbes : centre, quartiers, vieille ville, campus, usines, villas, port,
  plage et campagne ; boulevards, ronds-points, grands carrefours à feux, autoroute avec bretelles et viaducs, pont sur la
  baie, rivière, trois lacs, collines et route de crête.
- 3 200 habitants autonomes (voir plus bas) ; les plus proches sont affichés, les autres continuent leur vie.
- 22 voitures et utilitaires d'après de vrais modèles 3D (habitacle, volant, jantes, feux), dont six nouveautés : Stinger, Thunderbolt, Kiri RM, Tozzo, Caracal '84 et Goblin V12.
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
  Six niveaux. La police cherche d'après un signalement affiché sous les étoiles (visage, tenue, véhicule, arme) : changer de tenue, de coiffure ou de
  voiture, cacher son visage (casquette, lunettes, masque) ou ranger son arme éteint l'indice ; quand plus aucun ne tient, on ne la croise plus qu'au
  risque d'être reconnu de tout près, et elle abandonne deux fois plus vite.
- Passants : bond de côté devant une voiture, mains en l'air devant une arme, attroupement autour d'un accident, parapluie sous la pluie.
- Cape Speedway (circuit, 1,3 km) et Old Quarry Motocross : bouton **RACE** au pupitre. Trois tours contre cinq pilotes, avec mise et prix, ou
  contre la montre, gratuit ; véhicule prêté si besoin. Le circuit a sa sortie d'autoroute (**Speedway Interchange**), annoncée par panneaux
  dans les deux sens, comme les autres échangeurs.
- Gull Harbor Terminal (port à conteneurs), Seacliff Marina (bateau à prendre au ponton), Northcape Fair (fête foraine), avec leur personnel.
- Ebisu Minami, dans la montagne : circuit de drift inspiré du tracé japonais, avec tribunes et garages. Score par angle, vitesse, durée et enchaînements ;
  passages notés, tandems, championnat, contre-la-montre contre son propre fantôme, zones de drift sur les routes. Appel du pied, frein à main ou
  embrayage (lâcher puis reprendre les gaz) lancent la glisse.
- Atelier : moteur, turbo, boîte, différentiel, transmission, pneus, freins, poids, suspension, carrosserie, aileron, jantes, peinture, motifs, néons.
  Les pièces changent la conduite, l'allure et le bruit ; banc de puissance.
- Neon Quarter : quartier de tours et d'écrans lumineux au nord-est, relié à la ville par Halo Heights ; ses rues sont ouvertes à la circulation ; quatre personnages invités s'y promènent (aussi dans Skins → Guests)
- Halo Heights : grand quartier entre le centre et Neon Quarter ; dix rues, 3,8 km, plus de cent lieux (tours, logements, bureaux, tables, boutiques, hôtels, garage, coiffeur, station de métro) et un secteur de maisons près de la mer ; trois axes y mènent depuis Northshore Road, sous l'autoroute
- Lantern Market (Neon Quarter) : huit étals où l'on commande et mange pour de vrai ; Pulse Arcade : 48 bornes « Neon Rider » jouables (2 $ la partie, record gardé, trois primes payées une seule fois en solo, argent du jeu uniquement)
- La nuit, la chaussée du quartier renvoie les couleurs des enseignes ; porte d'entrée, lanternes des ruelles, hologramme, drones et quatre voitures préparées sur la place
- Little Verona : quartier de briques à l'ouest, sept rues, cent commerces où l'on entre, relié par Verona Road ; Nonna Lucia, sa pizzeria, a la vraie salle du modèle (comptoir, cuisine, banquettes, rue visible par la vitrine)
- Big Gull Burgers : restauration rapide avec bornes de commande, dans un restaurant sur trois
- Cape Speedway : trois niveaux, grille de huit, coupe en trois manches, réparation aux stands, contresens signalé
- Voltige : looping manche tenu en arrière ; bouton EASY/STUNT (touche G, bouton Y de la manette) pour tonneaux, vol sur le dos et décrochage. Les hélicoptères restent stables
- South Cape Stadium : stade de football avec tribunes et public. Des matchs à six contre six s'y jouent tout seuls ; on peut entrer en jeu, courir, passer et tirer pendant trois minutes, contre paiement (hors ligne seulement)
- Lady of the Bay : grande statue sur la plage, d'après le modèle « Blonde-Bob Cyber Detective » de NiloJoe
- Loop Line : métro à neuf stations, une par quartier (Marlow Campus, Orchard Rows, Old Quay, Ledger Hill, The Foundry, Gull Harbor, Lantern Strip, Market Mile, Halo Heights). Billet à 3 $, rames toutes les quelques dizaines de secondes, choix de l'arrêt à bord
- Tide Beach : baigneurs en maillot de jour et par beau temps ; les clubs se remplissent d'une foule en tenue de soirée
- Raven Pass : route de touge en lacets de Rustwater à Ridge Road (1,8 km, de 6 à 95 m). Cinq rivaux à battre en descente ou en montée
  (on gagne en arrivant devant ou en prenant plus de 130 m d'avance), chrono avec fantôme, deux zones de drift.
- Nuits d'invasion, rares : une soucoupe dépose trois vagues de visiteurs, puis ouvre son réacteur. On les repousse, ou l'on s'éloigne (hors ligne seulement).
- Armée : on s'engage à l'entrée de Fort Petrel. Stand de tir, convoi à défendre, patrouille en hélicoptère ; les grades ouvrent le fort, ses tenues et ses véhicules (hors ligne seulement).
- Mer et lacs : pêche au bord de l'eau (12 espèces), plongée avec réserve d'air, dix coffres engloutis signalés par des bulles. Canne et cartes marines au comptoir de Seacliff Marina (hors ligne seulement).
- Saisons : été, automne, hiver, printemps, trois jours de jeu chacun. L'hiver, la neige couvre la montagne et ses routes glissent ; l'atelier vend des pneus d'hiver.
- Garage décoré : sol, murs, néons et affiches ; en ligne, on frappe à la porte d'un ami présent dans son garage et on le visite.
- Football : les deux stades, Marlow Arena et Orchard Field, sont ouverts. On entre par le tunnel ; marcher dans le ballon le conduit au pied, **KICK**
  le frappe (en courant, plus fort et plus haut). TEAL attaque la cage côté AMBER, et inversement ; le score s'affiche à l'écran et sur le tableau du stade.
  Pas encore d'adversaires. En ligne, chacun a son propre ballon et son propre score.
- Garages privés : six à vendre, de 2 à 8 places. On y entre en voiture ou à pied, les véhicules y sont vraiment garés ; on les sort, on les change de
  garage. Une voiture trouvée dans la rue se garde contre des papiers payants. Le téléphone dit où est chaque véhicule.
- Intérieurs : cafés, restaurants, épiceries, banque, vêtements, coiffeur, commissariat, salle de sport, garage, concession, armurerie, boîte de nuit,
  chambres et casino (monnaie du jeu seulement).
- Créateur de personnage : corps, visage, coiffure, tatouages, vêtements, espèces (dont aliens), masques, camouflages et 24 costumes complets (armée, aliens, héros).
- Braquages préparés : repérage, matériel, équipe, approche, puis le coup. Tout y est inventé, sous forme de petits jeux.
- La ville vit sans le joueur : accrochages avec secours et curieux, contrôles routiers, rassemblements de voitures le soir (la vôtre peut être notée),
  courses de rue que l'on peut rejoindre, habitués qui glissent à Minami.
- Pearl Cay, l'île riche à l'est (grandes villas, piscines, baigneurs de jour), et Rustwater, la ville pauvre derrière la montagne, à l'ouest.
- Immeubles à hall d'entrée : l'ascenseur mène au toit, où attend parfois un hélicoptère.
- Chocs : la voiture ou la moto percutée est poussée, son pilote peut tomber. On peut sauter d'un véhicule en marche, et emmener des passagers
  selon le nombre de places, moto comprise.
- Radios : bouton **RADIO** au volant (touche modifiable sur PC), six stations de musique originale. **Settings → Sound** règle séparément la musique, les moteurs,
  la pluie et le vent, les voix et les effets.
- **Settings → Touch controls** (téléphone) : déplacer et redimensionner chaque bouton, taille générale, visibilité, boutons à gauche ou à droite.
- **Settings → Performance** : images par seconde, creux, à-coups, mémoire et chargement, mesurés pendant le jeu ; affichage permanent possible.
- **Settings → People and traffic** : moins de piétons ou de voitures, ce qui allège aussi le jeu.
- Carte : pincer, molette ou boutons + et - pour zoomer ; familles de lieux (boutiques, banques, sorties, repas, voitures, armes, services) ; toucher un
  lieu ou un point donne l'itinéraire et le prix du taxi (**Cab here**).
- Boire ou manger : les boutons **DRINK** ou **EAT** et **PUT DOWN** apparaissent en bas à droite quand on a quelque chose en main.
- Maillots de bain au magasin de vêtements ; les baigneurs se changent en arrivant sur le sable.
- Téléphone (menu ou Tab) : carte, taxi, travaux, braquages, sorties, garage, banque, sac, gens, nouvelles, profil. Toucher la carte pose un repère.
- Missions, événements aléatoires, magasins, achats, garage, logements, revenus.
- Jour, nuit et météo ; sauvegarde locale automatique ; 6 niveaux de graphismes et résolution dynamique.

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
- `tools/depot.sh` : récupère les modèles lourds déposés dans la publication GitHub « depot ».
- `tools/` : tests des règles, test automatique, fabrication de l'APK, icône.

L'essentiel du décor et une partie des véhicules sont fabriqués par le code. Les matières, les corps, les gestes et 22 véhicules viennent de sources
libres, préparées par `tools/assets/` et rangées dans `assets/` :

| Quoi | Source | Licence |
|---|---|---|
| Matières (murs, sols, feuillages) | ambientCG | CC0 |
| Corps, visages, cheveux, vêtements | MakeHuman (éléments système) et données MPFB | CC0 |
| Treillis, combinaison de course, masque de médecin de la peste | Elvaerwyn, Punkduck (communauté MakeHuman), recolorés, logos retirés | CC BY 4.0 |
| Rangers, tenue d'ombre, casque d'acier, gilet tactique | Mindfront (communauté MakeHuman), modifiés | CC BY 4.0 |
| Bandana, chapeau colonial | culturalibre, DredNicolson (communauté MakeHuman), modifiés | CC BY |
| Armures et combinaison spatiales, tenue de cyborg, robe, tunique, smoking, casques, masque à gaz, cagoule, masque chirurgical, bonnet de fête | MatCreator, TheGreatEngineer, joachip, Donitz, RehmanPolanski, MRT, culturalibre, MrGreaterThan, gredal, Joel Palmius (communauté MakeHuman) | CC0 |
| Personnages invités « Neon detective » et « Red brawler » | [Free - Blonde-Bob Cyber Detective (Rigged)](https://sketchfab.com/3d-models/free-blonde-bob-cyber-detective-rigged-14b7052dad544a529b6a0f6487558fd8) et [Free - Red-Haired Street Brawler (Rigged)](https://sketchfab.com/3d-models/free-red-haired-street-brawler-rigged-2d4d44bdaedb4bc582f71ebf18cc94eb), par NiloJoe, allégés et remis en pose | CC BY 4.0 |
| Personnage invité « Violet runner » | [anime character](https://sketchfab.com/3d-models/anime-character-d5b84da2ed644e85afe59b19442e4bae), par Matrix Tent, modifié | CC BY 4.0 |
| Personnage invité « City girl » | [Lowpoly casual girl - Game character](https://sketchfab.com/3d-models/lowpoly-casual-girl-game-character-dca00a109a6a40bf86219c39d48a3a52), par maryssoul24, modifié | CC BY 4.0 |
| Quartier néon | [Cyberpunk City](https://sketchfab.com/3d-models/cyberpunk-city-3f24e5c5bf924f46b30d9a392afa9624), par mortalityrexotable, allégé ; publicités et enseignes remplacées par des inventées | CC BY 4.0 |
| Station de métro et rame | [Metro](https://sketchfab.com/3d-models/metro-b2017b6b23844e79a72b473b516a577e), par Elbolillo, affiches, plan et automates redessinés | CC BY 4.0 |
| Quartier Little Verona et pizzeria | [Pizzeria](https://sketchfab.com/3d-models/pizzeria-82bd5312fe3c45f1ae4a6e93fe9dc89c), par Elbolillo, enseignes et affiches redessinées, géométrie regroupée et allégée | CC BY 4.0 |
| Treize véhicules | [Tiara GT '83 Tuned](https://sketchfab.com/3d-models/tiara-gt-83-tuned-low-poly-model-59a0eaaa2af144b2956957e7032d0221) (Dorsey Sable) ; [JDM Sport '99](https://sketchfab.com/3d-models/jdm-sport-99-low-poly-model-6dd4ae19c454414d9eed2bc524515d78) (Dorsey Kestrel) ; [Saba V12 '95](https://sketchfab.com/3d-models/saba-v12-95-low-poly-model-3ab977050c334c13b6abb5de078b4957) (Orlan Vesper) ; [Illinois '90 Taxi](https://sketchfab.com/3d-models/illinois-90-taxi-1-low-poly-model-72d91f4bce814818b3cd1f2de60f8ef2) (taxi) ; [Illinois '90 Police Cruiser](https://sketchfab.com/3d-models/illinois-90-police-cruiser-low-poly-model-dc81625478a744649b210c7f248b0b6a) (voiture de police) ; [Shvan '92 Ambulance](https://sketchfab.com/3d-models/shvan-92-ambulance-low-poly-model-2856dd3c61f940909dced9a5c0379484) (ambulance) ; [LCT 3000 '07](https://sketchfab.com/3d-models/lct-3000-07-low-poly-model-3be03b6a43aa41898c9ca806b8787052) (camion Mule) ; [Trinity '03](https://sketchfab.com/3d-models/trinity-03-low-poly-model-32ac065960334899afc8ff6fbb2d79ee) (Consul) ; [Stinger '96](https://sketchfab.com/3d-models/stinger-96-low-poly-model-a9832fee5393460baf1675fade6f2f25) (Orlan Stinger) ; [Thunderbolt '96](https://sketchfab.com/3d-models/thunderbolt-96-low-poly-model-25a4ff2002834ec1b4441c57ecd7ca9f) (Tanaro Thunderbolt) ; [Kiri '94 Racemod](https://sketchfab.com/3d-models/kiri-94-racemod-low-poly-model-64d5d6f074a84717ac6d764f35c95285) (Tanaro Kiri RM) ; [Tozzo '98 Tuned](https://sketchfab.com/3d-models/tozzo-98-tuned-low-poly-model-766fd3dd48a949a4817a918bed05604d) (Dorsey Tozzo) ; [Cheetah '84](https://sketchfab.com/3d-models/cheetah-84-low-poly-model-c967ab4abbc54ae4b7933fd81a86c99c) (Orlan Caracal '84), par [Daniel Zhabotinsky](https://sketchfab.com/DanielZhabotinsky), mis à l'échelle et allégés, écussons et plaques d'auteur retirés | CC BY 4.0 |
| Orlan Goblin V12 | [Fictional supercar - V12 Goblin](https://sketchfab.com/3d-models/fictional-supercar-v12-goblin-0a20e49ad5774d778567cb5c3f345786), par [ollitei](https://sketchfab.com/ollitei), allégée, volant et assises ajoutés | CC BY 4.0 |
| Huit autres voitures (Minnow, Ridgeback, Drover, Sentry, Pip, Meadow, Haven, Badger) | [Generic passenger car pack](https://sketchfab.com/3d-models/generic-passenger-car-pack-20f9af9b8a404d5cb022ac6fe87f21f5), par Comrade1280, allégées, habitacle ajouté | CC BY 4.0 |
| Mobilier du restaurant Big Gull | [Vkusno i Tochka asset pack part 2](https://sketchfab.com/3d-models/vkusno-i-tochka-asset-pack-part-2-5fb7dca4f67f42bba94b148371c5326e), par PepeGames, marque retirée, écrans redessinés | CC BY 4.0 |
| Peaux non humaines, oreilles de félin | Bobby_03, SpreadCore, ReiziBarrientos, Sonntag78, Naim Abbassi, TitleKnown (communauté MakeHuman), modifiées | CC0 |
| Animations | Quaternius, Universal Animation Library 1 et 2 | CC0 |
| Bruits de véhicules (détail ci-dessous) | freesound.org, 13 enregistrements | CC0 |
| Ambiances, portières, chocs et pas (détail ci-dessous) | freesound.org, 19 enregistrements | CC0 |
| Musique des radios | composée par le programme du jeu (`game/Composer.cs`) | originale |
| Police de l'interface | Barlow Semi Condensed (Fontsource) | OFL 1.1, texte dans `assets/fonts/OFL.txt` |
| Police des panneaux japonais | Noto Sans JP (extrait) | OFL 1.1 |
| Tracé d'Ebisu Minami | © les contributeurs d'OpenStreetMap | ODbL |
| Relief autour du circuit | 国土地理院 (Autorité japonaise de l'information géospatiale) | conditions du site GSI |
| Gestes et démarches | Carnegie Mellon, base de capture de mouvement (mocap.cs.cmu.edu) | usage libre |

Enregistrements de vrais véhicules, tous placés dans le domaine public (CC0) par leurs auteurs. `tools/assets/motors.py` en tire `assets/sounds.bin` :
[WRX Exhaust](https://freesound.org/s/273334/) par ulose2piranha (quatre cylindres),
[auto3](https://freesound.org/s/141267/) par escortmarius (quatre cylindres, hauts régimes),
[BMW M6](https://freesound.org/s/478597/) par Kinoton (six cylindres),
[mustang 10](https://freesound.org/s/205503/) par VacekH (hauts régimes six et huit cylindres),
[Ford Mustang Engine 1985](https://freesound.org/s/119449/) par lmbubec (V8 au ralenti),
[v8 engine rev](https://freesound.org/s/651534/) par overmedium (V8 en charge),
[Harley Davidson Sportster](https://freesound.org/s/502690/) par demodave (motos),
[Diesel Truck Idling](https://freesound.org/s/128160/) par ibirdfilm (camions et bus),
[outboard motor boat](https://freesound.org/s/637744/) par kyles (bateaux),
[PLANE_CESSNA152_FLIGHT](https://freesound.org/s/444940/) par keng-wai-chane-chick-te (avion à hélice),
[Bell 407](https://freesound.org/s/348991/) par bzamecnik (hélicoptères),
[Nissan Maxima burnout](https://freesound.org/s/71740/) par audible-edge (crissement des pneus),
[Car Horn Honk](https://freesound.org/s/349922/) par DeVern (klaxon).

Bruit de la mer : [Waves crashing on shore](https://freesound.org/s/795445/) par jamgypsy (CC0), mis en boucle par `tools/assets/shore.py`.
Le moteur rotatif, l'avion de chasse et la sirène restent des sons fabriqués, faute d'enregistrement libre convenable.

Ambiances et bruits, CC0 eux aussi ; `tools/assets/ambience.py` en tire `assets/ambience/` :
[Ambience - European city park - morning - birds - light wind.wav](https://freesound.org/s/563547/) par ValentinPetiteau (oiseaux du parc),
[EXT Park urban with birds morning.WAV](https://freesound.org/s/330285/) par deleted_user_2104797 (aube),
[Night ambience with crickets](https://freesound.org/s/436528/) par KikeVilaplana (grillons la nuit),
[Cayenne City Ambience from Mont Cépérou - French Guiana](https://freesound.org/s/868876/) par felix.blume (rumeur de la ville),
[Street Ambience, Geneva, Switzerland](https://freesound.org/s/795464/) par watkinsonic (rue passante),
[Outdoor crowd noise](https://freesound.org/s/129344/) par Awesoman (foule),
[Calm ocean waves](https://freesound.org/s/578524/) par SamsterBirdies (vagues),
[Harbour_Seagulls_Day.WAV](https://freesound.org/s/328808/) par ivolipa (mouettes),
[mountain wind heavy strong gusts Swiss Alps.flac](https://freesound.org/s/454092/) par kyles (vent),
[Soft Rain Loop](https://freesound.org/s/595717/) par _lynks (pluie),
[Thunder Clap2](https://freesound.org/s/436794/) par roboroo (tonnerre proche),
[thunder 2](https://freesound.org/s/476736/) par elmoustachio (tonnerre lointain),
[Thuir Distant dog bark - 2025 03 14 00h01 - XY H2N](https://freesound.org/s/792440/) par Sadiquecat (chien),
[Car Crash (with Glass)](https://freesound.org/s/592388/) par magnuswaker (gros choc),
[Collision](https://freesound.org/s/332058/) par qubodup (petit choc),
[11_start engine.wav](https://freesound.org/s/498217/) par 16GPanskasSoun_David (démarreur),
[Car Door open and close 2.wav](https://freesound.org/s/556691/) par NachtmahrTV (portières),
[ConcreteFootsteps.wav](https://freesound.org/s/554380/) par JamGrif (pas sur sol dur),
[Hiking Boot Footsteps on Grass](https://freesound.org/s/521587/) par Fission9 (pas dans l'herbe).
Le jeu les dose selon le quartier, l'heure, la météo, la côte et l'altitude (`game/Soundscape.cs`).

## Niveaux de graphismes

- **Potato** : Low en plus léger encore (vue plus courte, moins de monde, image calculée à moitié, voitures voisines muettes), pour les vieux appareils.
- **Low** : modèles et couleurs d'origine, les plus légers.
- **Medium, High, Ultra** : matières photographiées, éclairage calculé, personnages détaillés ; la distance de vue, les ombres
  et le nombre d'habitants et de voitures augmentent avec le niveau.
- **Cinematic** : Ultra avec une vue, des ombres et une foule encore plus grandes, et un rendu de film. Pour un PC solide ou des photos.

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
PARTS="j t i b k o e w" tools/autotest.sh /tmp/essai # drift, atelier, intérieurs, personnage, braquages, salons, vie de la ville, PC
EXTRA=--blind FPS=30 PARTS=e tools/autotest.sh /tmp/essai render # captures rapides : ne dessine que les images gardées
tools/online.sh /tmp/essai wifi      # deux jeux complets jouent ensemble (net : par le serveur)
tools/apk.sh                         # APK signé dans build/
tools/pc.sh                          # version Windows dans build/MarlowBay-PC.zip
tools/launcher.sh                    # launcher Windows (installe, met à jour, lance le jeu) et ses essais
tools/release.sh 0.15.0              # fichiers à publier + version.json dans build/release, sans rien mettre en ligne
tools/server.sh                      # serveur Windows à double-cliquer, dans build/MarlowBay-Server.zip
tools/ipa.sh                         # IPA non signé dans build/ (sur un Mac avec Xcode)
```

`tools/apk.sh` attend une clé de signature dans `~/.android/` (jamais dans Git). Pour mettre à jour le jeu
sans le désinstaller, il faut toujours la même clé.
