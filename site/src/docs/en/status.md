---
title: "Status and the check"
description: "When V2pn says \"Proxy connected\" or \"VPN connected\", how the connection check works, how it moves to a working server by itself, and what it does after sleep, a network change and a busy port."
order: 5
---

## "Connected" only after a check

Pressing Connect is not enough. V2pn tests the chosen server through the running core and changes the status only after it answers. Until a server is chosen the status is "Unprotected", whichever mode is saved.

The status says exactly what works: "Proxy connected" for programs that listen to the system proxy, "VPN connected" for all traffic, "Local proxy on port …" for programs pointed at `127.0.0.1`. The route is shown separately. The main window, the mini window and the tray show the same result.

V2pn checks a working connection again every 5 minutes, quietly: nothing changes on screen unless the check fails. A server that dies in the middle of a session does not stay "connected".

## The server stops answering

If the server fails two checks in a row, V2pn moves to the fastest working server **of the same country** by itself and says so: "Frankfurt stopped answering. V2pn switched to Berlin in the same country." It never moves to another country without asking. Two such moves are at least 10 minutes apart, and before each V2pn looks at the connection once more: only a failure seen right now lets a server go, not a result from minutes ago.

Turn it off in Settings, General, "Switch to a working server by itself". Then V2pn only offers to look for another server: first in the same country, then in the subscription's other countries. It asks before switching and checks the new connection afterwards.

When it switches by itself, V2pn stays inside the server's own subscription. Servers your provider hides are never offered.

## When something is wrong

- **The core did not start.** V2pn names the reason in the core's own words: a broken REALITY key, server settings the core cannot read, a missing rule list, a taken port, refused rights. If it is the server's own settings, the card offers to update the subscription, try another server or copy diagnostics.
- **The port is busy.** If V2pn's own old core holds it, V2pn waits until that core is gone and stops it if needed. If another program holds it, V2pn names the program and does not touch it, and offers "Change port". It tries to start twice more and only then switches itself off. The Windows proxy is never left pointing at a closed port.
- **VPN rights were refused.** You can "Ask for rights again" or "Connect as proxy".
- **The cause is unknown.** V2pn shows the core's own words and the log and does not guess.

If the core crashes, V2pn restarts it. If only one of two cores is running (the second, the tunnel's, did not start or exited later), the connection does not count as working and the core is restarted. After five failures in a row V2pn disconnects and says why. If the [kill switch](/en/docs/protection/) is on, the internet stays closed.

## After sleep and a network change

When the computer wakes or the network changes, V2pn first waits for the network to come up (an adapter with an address and a gateway, up to 45 seconds) and only then judges the connection. A server that worked is not swapped because the Wi-Fi was still connecting. Network events that arrive during a check share one follow-up check. The server, mode and route stay. A connection that was off before sleep stays off.

## The internet after you quit

The system proxy is on only while the core runs, and it is taken off on quit, on shutdown and after a crash. V2pn does not touch someone else's proxy.

## Diagnostics for support

Help, "Copy diagnostics…" shows the whole report before copying: versions, system, mode, route, the core's state and the last check. Subscription links, server addresses, keys and names are not in it.

V2pn writes to its log how a start went, step by step, and which network adapters came up or went when the network changed (names only, no addresses). Servers are named in the log, not only numbered.
