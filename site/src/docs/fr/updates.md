---
title: "Mises à jour"
description: "Comment V2pn se met à jour tout seul : versions signées, vérification toutes les six heures, retour en arrière en cas d’échec, la fenêtre Mises à jour, les versions bêta, et la mise à jour des cœurs et des listes de sites."
order: 7
---

Toutes les six heures, V2pn vérifie si une nouvelle version est sortie, la télécharge en arrière-plan et l’installe au démarrage suivant ou avec le bouton **Restart and update**. Une connexion qui fonctionne n’est pas coupée par une mise à jour. Vous pouvez désactiver l’installation automatique dans la fenêtre Mises à jour.

## La fenêtre Mises à jour

Elle s’ouvre dans une fenêtre à part. En haut, V2pn : sa version, un bouton et l’interrupteur de mise à jour automatique. Au-dessous, les cœurs (Xray, sing-box, mihomo) et les listes de sites : chacun dit où il en est et a ses propres boutons Vérifier et Mettre à jour. Sous « More settings », le reste : les versions bêta (un seul interrupteur pour V2pn et Xray), le téléchargement par le VPN, les rapports d’échec et le mode développeur.

## Pourquoi on peut s’y fier

- Chaque version est signée avec une clé dont la moitié publique est intégrée à l’application. Il existe une seconde clé de secours, gardée hors ligne : une clé perdue ou volée ne peut pas couper les copies installées des mises à jour. V2pn n’installera pas un paquet non signé, modifié ou à moitié téléchargé, d’où qu’il vienne.
- Une mise à jour vient de la version signée la plus récente, de n’importe quelle source, et non de la première qui répond : une source bloquée sur une vieille version ne peut pas retenir V2pn. Une version plus ancienne n’est jamais installée par-dessus une plus récente, ni un paquet d’une autre architecture.
- Juste avant l’installation, le programme de mise à jour vérifie encore le paquet d’après le manifeste signé et retient le fichier pour qu’on ne puisse pas l’échanger entre-temps.
- Si la nouvelle version ne démarre pas, l’installateur remet la précédente.
- Une mise à jour ne touche ni vos réglages, ni vos serveurs, ni vos cœurs.

## Cœurs et listes de sites

Les cœurs et les listes de sites se mettent à jour séparément, dans la même fenêtre. Un nouveau cœur ne remplace celui qui est utilisé que s’il correspond au SHA-256 que GitHub garde pour ce fichier ; un téléchargement interrompu ou modifié en route est jeté. Quand l’API de GitHub ne répond pas, le cœur est pris comme avant et le journal le dit.

V2pn vérifie les listes de sites des routes russes (runetfreedom) d’après le SHA-256 que leur éditeur donne. Si la version n’arrive pas, ou arrive modifiée, et que GitHub est bloqué, les listes sont prises dans la branche de la version sur raw.githubusercontent.com, dans la copie de V2pn sur son serveur ou chez jsDelivr, directement ou par la connexion, et seulement avec un hachage de l’éditeur.

## Versions bêta et rapports d’échec

Les deux interrupteurs sont désactivés tant que vous ne les activez pas.

- **Get beta versions.** V2pn prend aussi la bêta de la version suivante quelques jours avant tout le monde, signée et vérifiée comme n’importe quelle version. La version suivante remplace la bêta toute seule. Si vous le désactivez, V2pn garde la bêta qu’il a et n’en installe jamais une déjà téléchargée.
- **Tell V2pn when an update fails.** Seuls partent la version qui n’a pas pu en remplacer une autre, le système et l’étape, une fois par version et par étape. Rien sur vous, vos serveurs ou vos réglages.

## Nouveautés

La liste des changements de chaque version est dans le [CHANGELOG sur GitHub](https://github.com/Piwqust/V2pn/blob/v2pn/CHANGELOG.md) ; les fichiers de toutes les versions sont dans les [versions publiées](https://github.com/Piwqust/V2pn/releases).
