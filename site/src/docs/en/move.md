---
title: "Moving from other programs"
description: "How to move your servers and subscriptions into V2pn from v2rayN, Clash Verge, Hiddify, NekoRay, v2RayTun and other clients."
order: 6
---

V2pn looks for other clients at start and in the ☰ menu, Tools, "Move from another app". If it finds some, the first card offers the move: the programs as a list, each with what it holds.

## v2rayN

V2pn keeps its data in the same files as v2rayN, so moving takes one button: servers, subscriptions, routes and settings. The one-command install moves them by itself.

- v2rayN is closed and no longer starts with the system. Its files are not changed, so you can go back to it.
- What V2pn had before the move is kept in `guiTemps\V2pnImportBackup-<date>`.
- Cores V2pn does not have are taken from v2rayN's folder.
- V2pn cannot close a v2rayN that runs as administrator: it asks you to quit v2rayN from its tray icon.

## Other programs

| Program | What moves |
| --- | --- |
| Clash Verge (Rev), Clash Nyanpasu, Clash Party, Clash for Windows | the profiles' subscriptions and servers |
| FlClash, FlClashX | subscriptions and servers |
| NekoRay, NekoBox, Throne | groups with a subscription, and servers |
| Hiddify | subscriptions and servers |
| v2RayTun | subscriptions and servers |
| Karing | subscriptions |
| GUI.for.Clash, GUI.for.SingBox | subscriptions |
| Happ | nothing: its data is encrypted, copy the link inside Happ |

V2pn only reads the other programs' files and does not touch a running program. A server or subscription V2pn already has is not added twice.
