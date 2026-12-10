---
title: "Questions"
description: "Questions fréquentes sur V2pn : le prix, où trouver des serveurs, les téléphones, l’avertissement de Windows, la langue, le pilotage depuis un terminal et ce qui distingue V2pn de v2rayN."
order: 9
---

## Combien coûte V2pn ?

Rien. Le code est ouvert sous licence GPL-3.0 sur [GitHub](https://github.com/Piwqust/V2pn). Vous ne payez que votre fournisseur, pour un abonnement.

## Où trouver des serveurs ?

Chez un fournisseur VPN : V2pn ne vend ni ne distribue de serveurs. Un lien d’abonnement ou un lien de serveur comme `vless://…` convient.

## Existe-t-il un V2pn pour téléphone ?

Non. V2pn fonctionne sous Windows 10 et 11 (x64 et ARM) et sous macOS 13.6 et plus récent (Apple silicon et Intel).

## Pourquoi Windows m’avertit-il au lancement ?

V2pn n’a pas de signature de développeur payante. Appuyez sur « Informations complémentaires », puis sur « Exécuter quand même ». [L’installation par une seule commande](/fr/docs/install/) évite cette fenêtre.

## Dans quelle langue est la fenêtre de V2pn ?

L’anglais ou le russe se choisit à la première étape ; sans choix, la fenêtre est en anglais. Sept autres langues (简体中文, 繁體中文, فارسی, Français, Magyar, Bahasa Indonesia, Azərbaycan dili) se choisissent dans Apparence : l’icône de palette dans la barre de titre de la fenêtre.

## En quoi V2pn diffère-t-il de v2rayN ?

À l’intérieur, c’est le même v2rayN avec les cœurs Xray, sing-box et mihomo : tous ses serveurs et abonnements fonctionnent donc. Ce que voit la personne est différent :

- une seule fenêtre : le serveur, Proxy ou VPN, ce qui passe par le VPN, et Se connecter ;
- « Connecté » seulement après une vraie vérification ;
- si le serveur cesse de répondre, V2pn passe tout seul sur un serveur qui fonctionne dans le même pays et vous le dit ;
- le proxy système est retiré à la fermeture et après un plantage ;
- un port occupé est nommé, pas repris en silence ;
- les mises à jour sont signées et reviennent en arrière en cas d’échec ;
- un [kill switch et un contournement des blocages](/fr/docs/protection/), tous deux désactivés par défaut ;
- le [pilotage depuis un terminal et des assistants IA](/fr/docs/cli/) ;
- l’onglet d’un fournisseur, si vous venez de chez lui.

Tout ce que sait faire v2rayN (règles, DNS, cœurs, vos propres configurations) est toujours là, sous « More settings ».

## Peut-on piloter V2pn depuis un terminal ?

Oui : `v2pnctl status`, `v2pnctl use Frankfurt`, `v2pnctl route all`, et `v2pnctl mcp` branche V2pn sur Claude Code, Claude Desktop et Cursor. C’est désactivé tant que vous ne l’activez pas dans les Paramètres. En détail : [Ligne de commande et IA](/fr/docs/cli/).

## V2pn voit-il mes sites ?

Non. V2pn tourne sur votre ordinateur et n’envoie nulle part les sites que vous ouvrez. Les statistiques des serveurs, si vous les activez, restent chez vous. Les rapports d’échec des mises à jour sont désactivés tant que vous ne les activez pas, et ils ne contiennent rien sur vous.

## J’ai trouvé un bug. Où écrire ?

[Dans les Issues de GitHub](https://github.com/Piwqust/V2pn/issues/new/choose). Joignez le rapport de Aide, « Copy diagnostics… » : il ne contient ni liens, ni adresses, ni clés. Pour une vulnérabilité, suivez [SECURITY.md](https://github.com/Piwqust/V2pn/blob/v2pn/SECURITY.md).
