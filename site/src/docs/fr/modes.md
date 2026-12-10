---
title: "Mode et route"
description: "En quoi Proxy diffère de VPN dans V2pn et ce que font les trois préréglages de « Ce qui passe par le VPN » : sites russes en direct, sites bloqués uniquement, tout via le VPN."
order: 3
---

Sous le bouton **Se connecter**, il y a deux choix. Vous pouvez les faire à l’avance, sans vous connecter : Se connecter applique les deux.

## Proxy ou VPN

| | Proxy | VPN |
| --- | --- | --- |
| Ce qui passe par le serveur | Les navigateurs et programmes qui utilisent le proxy système | Tout le trafic de l’ordinateur, jeux et programmes sans prise en charge du proxy compris |
| Droits d’administrateur | Pas nécessaires | Nécessaires sous Windows, un mot de passe sur un Mac |

Ce que Proxy active exactement se choisit dans Paramètres, « Mode proxy », « À la connexion » : le proxy système, un script PAC, ou « Ne pas modifier les paramètres du système ». Avec le dernier, l’état affiche « Local proxy on port … » : seuls les programmes que vous avez pointés vers `127.0.0.1` et ce port l’utilisent.

Si vous choisissez VPN sans droits d’administrateur, V2pn demande d’abord et ne redémarre en administrateur qu’ensuite. Le mode VPN s’active juste après le redémarrage et le serveur reste choisi.

En mode VPN, l’IPv6 reste dans le tunnel. Sur les réseaux avec IPv6 (beaucoup de réseaux mobiles et certains réseaux domestiques), il ne passe pas à côté du VPN.

## Ce qui passe par le VPN

Trois préréglages à la place d’un éditeur de règles. Changez-les quand vous voulez, connecté ou non : les changements agissent aussitôt.

- **Sites russes en direct** (recommandé). Les sites en .ru, .su et .рф, les banques, Gosuslugi et les adresses IP russes s’ouvrent en direct. Tout le reste passe par le serveur, les sites .ru bloqués aussi : leur liste est vérifiée en premier.
- **Sites bloqués uniquement.** Les sites bloqués, YouTube, Discord, Telegram, les services d’IA et la voix de Discord passent par le serveur. Tout le reste s’ouvre en direct, plus vite.
- **Tout via le VPN.** Seul le réseau local reste en direct. Certaines banques et Gosuslugi n’acceptent pas une adresse IP étrangère.

Les sites qui passent en direct voient votre vraie adresse IP.

L’interrupteur **Bloquer les publicités et les traqueurs** ajoute le blocage des publicités aux trois préréglages.

Les préréglages russes utilisent les listes de sites de runetfreedom. Si V2pn a d’autres listes, choisir un préréglage active le jeu régional « Russia », télécharge les fichiers et ne bascule la route qu’ensuite.

## Sites et programmes qui suivent leur propre chemin

Deux lignes du même menu définissent des exceptions qui s’appliquent quelle que soit la route.

- **Sites that always go one way…** envoie un site en direct ou par le serveur, comme vous le dites. Votre banque en direct pendant que tout le reste passe par le serveur, ou un seul site par le serveur dans « Sites bloqués uniquement ». Avec ou sans sous-domaines ; les noms en cyrillique fonctionnent. Un changement agit aussitôt, et un site retiré revient sous la route.
- **Programs that always go directly…** fait la même chose pour les programmes en mode VPN : l’application d’une banque, un jeu ou un programme de travail passe à côté du serveur, quoi que disent la route et les sites. Ajoutez un programme en cours d’exécution (une liste avec icônes, sans processus système) ou choisissez son fichier (un `.exe` sous Windows, une app sur un Mac). En mode Proxy, les programmes décident eux-mêmes d’utiliser le proxy, donc la liste n’y change rien, et la fenêtre le dit.

Les exceptions fonctionnent avec les trois routes de V2pn, pas avec vos propres jeux de règles. Sur un Mac où « Legacy TUN protection » est désactivée, Xray tient le tunnel et peut ne pas distinguer les programmes ; la fenêtre le dit aussi.

## Vos règles

Les jeux de règles de v2rayN se choisissent dans le même menu, sous « Vos règles ». L’éditeur complet s’ouvre avec « Paramètres de routage… ».
