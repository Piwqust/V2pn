---
title: "Ligne de commande et IA"
description: "Comment piloter V2pn depuis un terminal avec v2pnctl et depuis des assistants IA (Claude Code, Claude Desktop, Cursor) via MCP : ce que cela permet, ce qui le protège et comment l’activer."
order: 6.5
---

`v2pnctl` est fourni avec V2pn. Avec lui, vous changez le serveur, le mode et la route depuis une ligne de commande, un script ou un assistant IA. Si V2pn ne tourne pas, il le lance d’abord dans la zone de notification.

## L’activer

C’est désactivé tant que vous ne l’activez pas : Paramètres, Général, « Contrôle depuis la ligne de commande et via l’IA ». Choisissez « Lecture seule » (l’assistant voit l’état) ou « Contrôle » (il connecte, déconnecte et change aussi le serveur, le mode et la route).

Il ne parle qu’aux programmes de votre propre utilisateur Windows, par un canal local, jamais par le réseau. Il ne montre jamais les liens d’abonnement, les adresses de serveurs ni les clés. V2pn montre chaque changement par une courte note dans la fenêtre.

## Commandes

```powershell
v2pnctl status
v2pnctl servers
v2pnctl use Frankfurt
v2pnctl use --fastest --country DE
v2pnctl connect
v2pnctl route all
v2pnctl --help
```

`status`, `servers`, `subs`, `use`, `connect`, `disconnect`, `mode`, `route`, `check`, `diag`, `open` : chacune a `--json`. Sur un système russe, `v2pnctl` répond en russe ; `V2PN_LANG=en` force l’anglais, et `--json` et le serveur MCP restent toujours en anglais.

## Un changement qui s’annule tout seul

`--confirm-within 60` annule le changement si `v2pnctl confirm` n’arrive pas en une minute : V2pn remet le serveur, le mode, la route ou la connexion d’avant. Un assistant qui s’est coupé son propre réseau le retrouve ainsi. Pour un assistant, c’est toujours activé. L’annulation a aussi lieu quand le cœur ne peut pas démarrer avec le nouveau choix. Tant qu’un changement attend sa confirmation, V2pn ne change pas de serveur tout seul.

Un changement après lequel le cœur ne démarre pas répond par l’erreur `core_failed` (code de sortie 1) avec la raison nommée dans `failureReason`, et non « Switched ». Le mode VPN ne redémarre jamais V2pn en administrateur sans le demander à l’écran.

Tant que le [kill switch](/fr/docs/protection/) est activé, on ne peut se déconnecter qu’avec `v2pnctl disconnect --confirm` (`confirm: true` via MCP) ; sans cela, la commande renvoie le code de sortie 2 avec une explication.

## Assistants IA : MCP

`v2pnctl mcp` est un serveur MCP pour Claude Code, Claude Desktop, Cursor et autres. L’assistant voit l’état et les serveurs et peut changer le serveur, le mode et la route :

```powershell
claude mcp add v2pn -- v2pnctl mcp
```

Les arguments de lancement des cœurs, les identifiants du proxy, les jetons et les identifiants sont effacés des diagnostics et des journaux.

## Remarques

- `v2pnctl` fonctionne dans tout nouveau terminal : l’installateur pour Windows met le dossier de V2pn dans le PATH (voir [Installation](/fr/docs/install/)).
- Sur un Mac, il existe, mais il est moins testé que sous Windows.
