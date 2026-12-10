---
title: "Passer d’autres programmes à V2pn"
description: "Comment reprendre vos serveurs et abonnements dans V2pn depuis v2rayN, Clash Verge, Hiddify, NekoRay, v2RayTun et d’autres clients."
order: 6
---

V2pn cherche d’autres clients au démarrage et dans le menu ☰, Outils, « Move from another app ». S’il en trouve, la première carte propose le transfert : les programmes en liste, chacun avec ce qu’il contient.

## v2rayN

V2pn garde ses données dans les mêmes fichiers que v2rayN : le passage tient donc en un bouton, serveurs, abonnements, routes et réglages. L’installation par une seule commande les reprend toute seule.

- v2rayN est fermé et ne démarre plus avec le système. Ses fichiers ne sont pas modifiés : vous pouvez y revenir.
- Ce que V2pn avait avant le transfert est conservé dans `guiTemps\V2pnImportBackup-<date>`.
- Les cœurs que V2pn n’a pas sont pris dans le dossier de v2rayN.
- V2pn ne peut pas fermer un v2rayN lancé en administrateur : il vous demande de quitter v2rayN par son icône de la zone de notification.

## Autres programmes

| Programme | Ce qui est repris |
| --- | --- |
| Clash Verge (Rev), Clash Nyanpasu, Clash Party, Clash for Windows | les abonnements et serveurs des profils |
| FlClash, FlClashX | abonnements et serveurs |
| NekoRay, NekoBox, Throne | les groupes avec abonnement, et les serveurs |
| Hiddify | abonnements et serveurs |
| v2RayTun | abonnements et serveurs |
| Karing | abonnements |
| GUI.for.Clash, GUI.for.SingBox | abonnements |
| Happ | rien : ses données sont chiffrées, copiez le lien dans Happ |

V2pn ne fait que lire les fichiers des autres programmes et ne touche pas à un programme en marche. Un serveur ou un abonnement que V2pn a déjà n’est pas ajouté deux fois.
