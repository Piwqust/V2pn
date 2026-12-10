---
title: "Servers and subscriptions"
description: "How V2pn shows servers: Home, countries, subscriptions, favorites, the fastest server, ping, traffic and plan term, subscriptions with whole configs and device limits, the tray panel."
order: 4
---

On the left of the window there are three tabs: **Home**, **Countries** and **Subscriptions**. <kbd>Ctrl</kbd>+<kbd>1</kbd>…<kbd>3</kbd> switch them, <kbd>Ctrl</kbd>+<kbd>F</kbd> searches all servers.

## Home

- **Quick connect:** the fastest server by the last ping test. If the test is older than 30 minutes, V2pn tests the fastest, favorite and recent servers again before connecting.
- **Favorites:** the first five; the rest under "Show all favorites". The star next to a server, or <kbd>Ctrl</kbd>+<kbd>B</kbd>, adds one. Favorites survive a subscription update.
- **Recent:** the last three servers you connected through.
- **Fastest now:** the five servers with the best ping. This list and the statistics are off by default: turn them on in Appearance or with a right click on the list.

Every section is shown only when it has something in it, and a server appears once.

## Countries

Servers are grouped by country, each with its best ping. Series like "AUTO 1/34" collapse into one row. The map zooms to the chosen server's country and pins its city. The list's header sorts countries by name, ping or use.

## Subscriptions

A subscription shows how much traffic is left and until when it is paid, if the provider reports it. The subscription's menu (⋮ or a right click): update, test ping, delete the servers that do not answer, edit, delete.

The subscription's row says how the last update ended: "site unreachable", "no servers sent" or "not a subscription". The saved servers keep working meanwhile. If the provider's site is blocked, there is "Update through the VPN". A failed automatic update is tried again after 15 minutes, then after an hour, then at the usual interval.

### Subscriptions with whole configs

Some panels (Remnawave, for example) send whole Xray configs instead of server links. V2pn takes them apart: a config with one server becomes that server (VLESS, Hysteria2 and so on) with a ping, a flag on the map and V2pn's routing, and it connects with the provider's own settings for it, so nothing the link would leave out is lost. An "AUTO" config becomes a group of the same servers; if none answers, traffic is blocked instead of slipping past the VPN. Configs that cannot be taken apart (chains, your own) are pinged on a test core of their own.

If the provider's configs brought rules of their own, the subscription gets a **Provider's rules** switch: on, its servers go the way the provider set (Russian sites and banks directly, for example), while the sites and programs you pinned stay as they are. The lines panels send as fake servers ("Check the ping", "Update for fresh servers") are not added as servers: their text shows under the subscription's announcement.

### Device limit

Panels such as Remnawave count devices, and V2pn sends them the headers they need (`x-hwid`, the system and the model), as Happ and INCY do. The id is made from the computer's own id under a salt only V2pn uses, so a reinstall does not take another slot. When the plan's limit is reached, the subscription says so and where to free a slot.

## Statistics

Off by default. If you turn it on, V2pn remembers which servers you use and which answer. Everything stays on this computer; you can clear it and turn it off in the same place.

## The tray and the menu bar

A right click on V2pn's icon in the Windows tray opens a panel: on top the server with its flag, the state and the ping, and a round button that connects and disconnects; below it the fastest server, your favorites and recent servers as one-click cards, two switches (Proxy or VPN, what goes through the VPN) and a row of icons: paste a link, update the subscriptions (through the VPN too), copy the proxy command for a terminal, open the window, Settings, Quit. The panel stays open while you change the server, the mode and the route. On a Mac the same things live in the menu-bar menu: servers with flags and ping, the mode and the route.
