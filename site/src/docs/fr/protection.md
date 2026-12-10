---
title: "Kill switch et contournement des blocages"
description: "Comment V2pn garde Internet fermé quand la connexion tombe, comment ne laisser sortir des programmes que par V2pn, et comment contourner les blocages du réseau. Les deux sont désactivés par défaut."
order: 5.5
---

Les deux fonctions sont arrivées avec la 1.4 et sont désactivées par défaut : tant qu’elles le sont, V2pn se connecte comme avant.

## Kill switch

Paramètres, « Kill switch ». Si la connexion tombe, Internet reste fermé jusqu’à ce que V2pn se reconnecte ou que vous appuyiez sur Se déconnecter. L’état affiche « Internet blocked », et son info-bulle dit comment rouvrir Internet.

- **Mode VPN.** Dès la connexion, Windows ne laisse sortir que V2pn, ses cœurs et le tunnel : rien ne passe pendant que le tunnel monte ou qu’un cœur redémarre. Le DNS hors du tunnel est fermé. Vous pouvez laisser le réseau local (imprimantes, page du routeur) ouvert. Le mode VPN demande des droits d’administrateur, et le kill switch utilise les mêmes.
- **Mode Proxy.** Le proxy système reste sur V2pn : les programmes qui l’utilisent n’obtiennent aucune connexion au lieu d’une connexion directe. Les programmes qui n’écoutent pas le proxy système ne sont fermés que par le mode VPN.

Le blocage est levé dès que V2pn se ferme, même de façon anormale : il ne laissera donc pas l’ordinateur sans Internet.

Tant que le kill switch est désactivé, une connexion qu’on n’a pas pu rétablir fait s’éteindre V2pn, et Internet passe en direct.

Depuis la ligne de commande, avec le kill switch activé, on ne peut se déconnecter qu’avec une confirmation : `v2pnctl disconnect --confirm` ([en savoir plus](/fr/docs/cli/)).

## Programmes seulement par V2pn

Windows uniquement. Sur la même page, listez des programmes, un par ligne (`claude.exe`), ou appuyez sur « Add Claude ». Ils n’accèdent à Internet que par le proxy ou le tunnel de V2pn et sont coupés le reste du temps : quand V2pn est déconnecté, fermé ou pas encore lancé. Ils ne verront pas votre vraie adresse.

- Un programme est reconnu à son nom de fichier : toute copie et toute version comptent.
- L’enregistrement demande une fois les droits d’administrateur à Windows. Désinstaller V2pn lève le blocage.
- Claude Code n’écoute pas le proxy système : en mode Proxy, il lui faut la variable `HTTPS_PROXY` avec le port de V2pn. En mode VPN, rien n’est à régler.

## Contournement des blocages

Pour les connexions que le filtrage russe coupe. Activez-le dans Paramètres, « Contournement des blocages ».

- **Vérifier le réseau** (☰, « Contournement des blocages », ou le bouton sous « Le serveur ne répond pas ») dit en une phrase ce que votre réseau bloque : tout Internet, une liste blanche (seuls les sites russes s’ouvrent), l’adresse du serveur, des téléchargements qui se figent après les ~16 premiers Ko, ou la connexion elle-même. Il dit aussi si QUIC (UDP) est coupé : les serveurs Hysteria2, TUIC et WireGuard ne fonctionneront alors pas sur ce réseau. En mode VPN, seule la connexion est vérifiée.
- **Chercher un contournement.** V2pn essaie, l’un après l’autre et avec des pauses, de fractionner la négociation TLS avec le serveur et garde la méthode qui marche. La méthode est mémorisée pour le réseau où elle a été trouvée : le Wi-Fi de la maison et le partage de connexion d’un téléphone ont chacun la leur. Avec la recherche automatique, cela se fait tout seul quand un serveur cesse de répondre ou qu’un gros téléchargement se fige, mais seulement si la vérification du réseau désigne la connexion et non une liste blanche ou un réseau mort.
- **Listes blanches.** « Se connecter via un serveur en Russie » choisit le plus rapide de vos serveurs avec une entrée en Russie. « Créer une chaîne via mon serveur en Russie » relie votre serveur russe au serveur choisi en une chaîne et l’enregistre comme un serveur à part.
- **Réglages de ce serveur** nomment ce qui fait du serveur choisi une cible facile : REALITY sur TCP nu, le nom d’un grand site étranger, un port autre que 443, pas de TLS, WireGuard ou Shadowsocks ordinaire, UDP, ECH.
- **Connexions prudentes** (activées avec le contournement) : la latence se teste sur une douzaine de serveurs à la fois avec des pauses plus longues, et le cœur ajoute une empreinte TLS de navigateur si le lien n’en fixe pas.
- **Fractionner la négociation des sites en accès direct** (désactivé) : pour les sites qui s’ouvrent hors du VPN mais que le filtre ralentit.
