---
title: "Mode and route"
description: "How Proxy differs from VPN in V2pn and what the three presets of “What goes through the VPN” do: Russian sites direct, only blocked sites, everything through the VPN."
order: 3
---

Under the **Connect** button there are two choices. You can make them in advance, without connecting: Connect applies both.

## Proxy or VPN

| | Proxy | VPN |
| --- | --- | --- |
| What goes through the server | Browsers and programs that use the system proxy | All the computer's traffic, games and programs without proxy support included |
| Administrator rights | Not needed | Needed on Windows, a password on a Mac |

What exactly Proxy turns on is chosen in Settings, "Proxy mode", "On connect": the system proxy, a PAC script, or "Don't change system settings". With the last one the status says "Local proxy on port …": only programs you pointed at `127.0.0.1` and that port use it.

If you choose VPN without administrator rights, V2pn asks first and only then restarts as administrator. VPN mode turns on right after the restart and the server stays chosen.

In VPN mode IPv6 stays inside the tunnel. On networks with IPv6 (many mobile and some home ones) it does not slip past the VPN.

## What goes through the VPN

Three presets instead of a rule editor. Change them any time, connected or not: changes apply at once.

- **Russian sites direct** (recommended). Sites in .ru, .su and .рф, banks, Gosuslugi and Russian IP addresses open directly. Everything else goes through the server, blocked .ru sites too: their list is checked first.
- **Only blocked sites.** Blocked sites, YouTube, Discord, Telegram, AI services and Discord voice go through the server. Everything else opens directly and faster.
- **Everything through VPN.** Only the local network goes direct. Some banks and Gosuslugi do not let a foreign IP in.

Sites that go direct see your real IP.

The **Block ads and trackers** switch adds ad blocking to all three presets.

The Russian presets use the runetfreedom site lists. If V2pn has other lists, choosing a preset turns on the regional set "Russia", downloads the files and only then switches the route.

## Sites and programs that go their own way

Two rows in the same menu set exceptions that work whatever the route says.

- **Sites that always go one way…** sends a site directly or through the server, as you say. Your bank directly while everything else goes through the server, or one site through the server in "Only blocked sites". With subdomains or without; Cyrillic names work. A change applies at once, and a site you remove goes back under the route.
- **Programs that always go directly…** does the same for programs in VPN mode: a bank's app, a game or a work program goes past the server whatever the route and the sites say. Add a program that is running now (a list with icons, no system processes) or choose its file (an `.exe` on Windows, an app on a Mac). In Proxy mode programs decide for themselves whether to use the proxy, so the list changes nothing there, and the window says so.

The exceptions work with V2pn's three routes, not with your own rule sets. On a Mac with "Legacy TUN protection" turned off, Xray runs the tunnel and may not tell programs apart; the window says so too.

## Your rules

Rule sets from v2rayN are chosen in the same menu, under "Your rules". The full editor opens with "Routing settings…".
