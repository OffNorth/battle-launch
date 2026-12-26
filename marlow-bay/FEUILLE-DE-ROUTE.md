# Feuille de route de Marlow Bay

Programme demandé en décembre 2026 (parties 15 à 32), après la version 0.12.0. Livré avec 0.13.0 : lot A, costumes et espèces, touge de Raven Pass, garages privés.
Règles : chaque bloc fonctionne vraiment, seul et en ligne, et passe ses essais avant le suivant ; aucun bouton décoratif ; l'existant continue de marcher ; les activités criminelles restent des mécaniques de jeu fictives ; monnaie fictive seulement ; hors ligne et en ligne gardent des sauvegardes séparées.
Une seule livraison (APK, IPA, PC, serveur) à la fin de chaque lot.

## Déjà là, à prolonger
- Port, plaisance, circuit de course, Ebisu Minami, terrain de cross, stade.
- Boutiques, banque, casino, cafés, armureries, halls d'immeubles et toits visitables.
- Tuning complet avec banc de puissance, rassemblements auto, salons en ligne.
- Téléphone, taxi, biens à acheter, véhicules personnels, concession.
- Niveaux de qualité avec réglage automatique, niveaux de détail, chargement par zones autour du joueur, population réduite au loin.
- Serveur qui valide les missions en ligne, sauvegardes séparées.

## Lot A : optimisation et confort (parties 29 et 31), en premier car tout le reste en dépend
- [x] Six niveaux de qualité, dont « Potato » : mêmes contenus, rendu et simulation allégés.
- [x] Choix automatique selon la mémoire et les cœurs, puis selon la fluidité mesurée ; 30, 45, 60 ou 90 images par seconde.
- [x] Quand l'appareil peine : résolution, puis nombre de passants et de voitures, puis niveau en mode automatique. La température elle-même n'est pas lue : seul le ralentissement compte.
- [x] Mesure intégrée : images par seconde, régularité, mémoire, temps de chargement.
- [x] Commandes tactiles déplaçables et redimensionnables, taille générale, visibilité, disposition pour gaucher.
- À vérifier sur de vrais téléphones Android : impossible depuis l'atelier, les mesures de l'utilisateur sont nécessaires.

## Lot J : idées choisies par le joueur, à faire juste après la 0.13.0
- [x] Touge entre joueurs : duel à deux en ligne sur Raven Pass, montée puis descente, de nuit.
- [x] Garage décoré : sol, murs, néons, affiches (DECORATE, au fond du garage) ; un ami présent dans son garage peut être visité en ligne (VISIT, à la porte).
- [x] Neige en montagne et saisons : trois jours de jeu par saison, neige l'hiver au-dessus de 28 m, routes glissantes, pneus d'hiver à l'atelier, feuillages d'automne ; même saison pour tous en ligne. En qualité basse, la route glisse et les flocons tombent, mais la couche de neige n'est pas dessinée.
- [x] Nuit d'invasion alien (rare : la troisième nuit, puis environ une sur six) : soucoupe, trois vagues de visiteurs armés, réacteur à abattre, primes, armures à gagner ; s'éloigner suffit pour l'éviter. Hors ligne seulement.
- [x] Missions de l'armée au fort : recruteur à l'entrée, stand de tir chronométré, camion de ravitaillement attaqué par des pillards, patrouille en hélicoptère ; six grades (laissez-passer, tenues, véhicules du fort). Hors ligne seulement.
- [x] Pêche, plongée et trésors dans la baie : comptoir d'appâts à la marina, canne, 12 espèces, carnet de prises, réserve d'air, 10 coffres engloutis et cartes marines. Hors ligne seulement. (Le joueur a écrit « 20 », compris comme 10 : à confirmer.)
- [x] Stade de football jouable et grande statue de la plage.
- [x] Voitures remplacées par des modèles 3D libres (CC BY 4.0, sans marque) : 13 de Daniel Zhabotinsky, la Goblin d'ollitei, 8 du pack de Comrade1280 ; auteurs crédités dans le jeu et le README.

## Lot B : combat à mains nues et animations (22 et 30)
- [ ] Coups de poing et de pied, garde, esquive, endurance, recul, chute, relevé, plusieurs styles.
- [ ] Passants qui se défendent, fuient ou appellent la police.
- [ ] En ligne : défis acceptés, zones prévues, zones sûres, délai entre combats, coups validés par le serveur, signalement.
- [ ] Portes, poignée de main, comptoirs, escaliers, expressions du visage, volant et levier de vitesse ; détail réduit au loin.

## Lot C : football (18)
- [x] Terrain dans les deux stades, ballon physique, conduite, tir, cages, score et tableau d'affichage.
- [ ] Passe, tacle, gardien, chronomètre, contre l'ordinateur.
- [ ] En ligne : 1 contre 1 à 5 contre 5, puis 11 contre 11 si le serveur tient ; statistiques, classement, tournois.

## Lot D : entreprises et immobilier (16, 24, 28)
- [ ] Créer une société : nom, logo, couleurs, catégorie, locaux, employés, salaires, prix, améliorations.
- [ ] Interface de direction : recettes, dépenses, stock, clients, réputation, historique.
- [ ] Logements du studio au manoir : décoration, garage, location, invités.
- [ ] Prix selon l'offre et la demande, dépenses quotidiennes, entretien, taxes, contrats, six réputations.

## Lot E : gangs et territoires (15, 17)
- [ ] Nom, emblème, couleurs, tenue, quartier général, membres, grades, salaires, patrouilles, alliances et rivalités.
- [ ] Cinq paliers, territoires disputés par des bandes gérées par l'ordinateur.
- [ ] Port agrandi : quais, grues, camions, gardiens, missions de logistique fictives.

## Lot F : circuits et clubs de tuning (19, 20)
- [ ] Circuit principal refait : relief, épingles, chicanes, stands, grille, tribunes, éclairage, plusieurs tracés.
- [ ] Contre-la-montre, accélération, championnats, essais libres.
- [ ] Clubs : nom, logo, tenue, membres, siège avec banc, peinture et salle d'exposition, événements.

## Lot G : intérieurs (21)
- [ ] Refonte des intérieurs existants, puis hôtel, commissariat, hôpital, entrepôt, bureaux, villas.

## Lot H : métiers, loisirs et marché (25, 26, 27)
- [ ] Policier, mécanicien, pompier, ambulancier, agent de sécurité ; amendes, prison, caution, fourrière.
- [ ] Billard, bowling, basket, pêche, photo, concerts, yacht.
- [ ] Marché des véhicules, enchères, plaques, historique, échanges validés par le serveur.
- [ ] Applications du téléphone : banque, messages, annonces, emplois, société.

## Lot I : persistance en ligne (23)
- [ ] Gangs, sociétés et biens partagés, gardés par le serveur ; ils demandent un serveur allumé en permanence et des comptes.
