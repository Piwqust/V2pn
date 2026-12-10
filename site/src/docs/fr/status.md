---
title: "État et vérification"
description: "Quand V2pn affiche « Proxy connected » ou « VPN connected », comment fonctionne la vérification de la connexion, comment il passe tout seul sur un serveur qui fonctionne, et ce qu’il fait après la veille, un changement de réseau et un port occupé."
order: 5
---

## « Connecté » seulement après une vérification

Appuyer sur Se connecter ne suffit pas. V2pn teste le serveur choisi par le cœur en marche et ne change l’état qu’après sa réponse. Tant qu’aucun serveur n’est choisi, l’état est « Non protégé », quel que soit le mode enregistré.

L’état dit exactement ce qui fonctionne : « Proxy connected » pour les programmes qui utilisent le proxy système, « VPN connected » pour tout le trafic, « Local proxy on port … » pour les programmes pointés vers `127.0.0.1`. La route est montrée à part. La fenêtre principale, la mini-fenêtre et la zone de notification montrent le même résultat.

V2pn revérifie une connexion qui fonctionne toutes les 5 minutes, discrètement : rien ne change à l’écran tant que la vérification n’échoue pas. Un serveur qui meurt au milieu d’une session ne reste pas « connecté ».

## Le serveur ne répond plus

Si le serveur échoue à deux vérifications de suite, V2pn passe tout seul sur le serveur le plus rapide qui fonctionne **dans le même pays** et le dit : « Frankfurt stopped answering. V2pn switched to Berlin in the same country. » Il ne passe jamais dans un autre pays sans demander. Deux changements de ce genre sont séparés d’au moins 10 minutes, et avant chacun V2pn regarde la connexion une fois de plus : seule une panne constatée à l’instant fait lâcher un serveur, pas un résultat vieux de quelques minutes.

On le désactive dans Paramètres, Général, « Switch to a working server by itself ». V2pn propose alors seulement de chercher un autre serveur : d’abord dans le même pays, puis dans les autres pays de l’abonnement. Il demande avant de changer et vérifie la nouvelle connexion ensuite.

Quand il change tout seul, V2pn reste dans l’abonnement du serveur. Les serveurs que votre fournisseur cache ne sont jamais proposés.

## Quand quelque chose ne va pas

- **Le cœur n’a pas démarré.** V2pn nomme la raison avec les mots du cœur : une clé REALITY cassée, des réglages de serveur que le cœur ne sait pas lire, une liste de règles manquante, un port pris, des droits refusés. Si ce sont les réglages du serveur lui-même, la carte propose de mettre à jour l’abonnement, d’essayer un autre serveur ou de copier le diagnostic.
- **Le port est occupé.** Si c’est l’ancien cœur de V2pn qui le tient, V2pn attend qu’il parte et l’arrête au besoin. Si c’est un autre programme, V2pn le nomme sans y toucher et propose « Change port ». Il essaie de redémarrer deux fois, puis seulement se coupe. Le proxy de Windows ne reste jamais pointé vers un port fermé.
- **Les droits du VPN ont été refusés.** Vous pouvez « Ask for rights again » ou « Connect as proxy ».
- **La cause est inconnue.** V2pn montre les mots du cœur et le journal et ne devine pas.

Si le cœur plante, V2pn le redémarre. Si un seul des deux cœurs tourne (le second, celui du tunnel, n’a pas démarré ou s’est arrêté ensuite), la connexion ne compte pas comme fonctionnelle et le cœur est redémarré. Après cinq échecs de suite, V2pn se déconnecte et dit pourquoi. Si le [kill switch](/fr/docs/protection/) est activé, Internet reste fermé.

## Après la veille et un changement de réseau

Quand l’ordinateur se réveille ou que le réseau change, V2pn attend d’abord que le réseau revienne (une carte avec une adresse et une passerelle, jusqu’à 45 secondes) et ne juge la connexion qu’ensuite. Un serveur qui fonctionnait n’est pas remplacé parce que le Wi-Fi se connectait encore. Les événements réseau qui arrivent pendant une vérification partagent une seule vérification de suivi. Le serveur, le mode et la route restent. Une connexion coupée avant la veille reste coupée.

## Internet après la fermeture

Le proxy système n’est activé que pendant que le cœur tourne, et il est retiré à la fermeture, à l’extinction et après un plantage. V2pn ne touche pas au proxy d’un autre.

## Diagnostic pour l’assistance

Aide, « Copy diagnostics… » montre tout le rapport avant la copie : versions, système, mode, route, état du cœur et dernière vérification. Les liens d’abonnement, adresses de serveurs, clés et noms n’y figurent pas.

V2pn écrit dans son journal comment un démarrage s’est passé, étape par étape, et quelles cartes réseau sont apparues ou ont disparu quand le réseau a changé (les noms seulement, pas d’adresses). Les serveurs sont nommés dans le journal, pas seulement numérotés.
