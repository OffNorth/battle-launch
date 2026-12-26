# Serveur de Marlow Bay

Un petit relais pour jouer **par Internet**. Sur le même Wi-Fi (ou le partage de connexion d'un téléphone), il est inutile : l'appareil de l'hôte fait le même travail.

Il met en relation les joueurs qui ont le même code, huit au plus par partie. Il arbitre aussi les travaux, les courses et les récompenses, propose les salons publics et tient les classements. Il ne garde ni compte, ni nom libre, ni adresse. Quand le dernier joueur sort, la partie n'existe plus. Les classements (surnom tiré du jeu et score) ne survivent à un redémarrage que si `DATA_DIR` désigne un dossier durable.

## L'héberger sur son propre PC Windows

`tools/server.sh` fabrique `build/MarlowBay-Server.zip` : un seul programme, rien à installer. On double-clique, et l'adresse s'affiche quand tout le
monde peut entrer. Le mode d'emploi est dans [`LISEZ-MOI.txt`](LISEZ-MOI.txt).

- Le serveur n'écoute que le PC lui-même et passe par un tunnel : la box n'est pas ouverte et l'adresse de la maison n'est pas montrée.
- Avec [Tailscale Funnel](https://tailscale.com/kb/1223/funnel) (compte gratuit), l'adresse est fixe. Sans lui, un
  [tunnel rapide Cloudflare](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/trycloudflare/)
  s'ouvre sans compte, mais l'adresse change à chaque démarrage et la disponibilité n'est pas garantie.
- Le PC doit rester allumé et la fenêtre ouverte (`server/Home.cs`).

## Donner l'adresse à tous les joueurs

Écrire l'adresse dans [`address.txt`](address.txt) sur la branche `main`. Le jeu lit ce fichier sur GitHub quand on ouvre **Play online** (jamais avant), et
**Public games** apparaît sans rien taper ni réinstaller. Une adresse tapée dans **Server** passe avant.

## Le mettre en ligne chez Render

1. Créer un compte sur render.com, puis **New → Blueprint** et choisir ce dépôt. Le fichier `render.yaml` à la racine décrit tout.
2. Quand le service est en marche, ouvrir son adresse : la page répond « Marlow Bay relay: running. »
3. Dans le jeu, sur **chaque** appareil : **Play online → Server**, taper cette adresse, puis **Save**. « Host over the Internet » apparaît.

Pour que les joueurs n'aient rien à taper, voir plus haut.

Ce qu'il faut savoir de l'offre gratuite (relevé en décembre 2026 sur [render.com/docs/free](https://render.com/docs/free)) :

- Le service s'endort après 15 minutes sans joueur ; le premier qui revient attend environ une minute.
- 750 heures par mois sont offertes, assez pour un seul service allumé en continu.
- La quantité de données envoyées est limitée. **Sans moyen de paiement enregistré, Render suspend le service au lieu de facturer.** Une partie pleine (8 joueurs en mouvement) envoie de l'ordre de 200 Mo par heure.

## Le lancer soi-même

```sh
dotnet run --project server -c Release            # ws://localhost:8080
docker build -f server/Dockerfile -t marlow-relay . && docker run -p 8080:8080 marlow-relay
```

Une adresse sans préfixe est jointe en connexion chiffrée (`wss://`). Pour un essai local, écrire `ws://` devant.

| Variable | Défaut | Rôle |
| --- | --- | --- |
| `PORT` | 8080 | Port d'écoute |
| `MAX_ROOMS` | 100 | Parties en même temps |
| `MAX_PER_ADDRESS` | 24 | Joueurs reliés depuis une même adresse |
| `DATA_DIR` | aucun | Dossier où garder les classements |
| `MAX_TRIES` | 30 | Entrées par minute depuis une même adresse |

## Vérifier

```sh
tools/online.sh /tmp/essai net                                     # deux jeux complets par ce serveur
cd tools/CoreTests && dotnet run -c Release -- load ws://localhost:8080/play 8   # 64 joueurs (MAX_PER_ADDRESS=200 MAX_TRIES=500)
```
