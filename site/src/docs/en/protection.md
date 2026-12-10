---
title: "Kill switch and blocking bypass"
description: "How V2pn keeps the internet closed when the connection drops, how to let programs out only through V2pn, and how to get round network blocks. Both are off by default."
order: 5.5
---

Both features arrived in 1.4 and are off by default: while they are off, V2pn connects as it always did.

## Kill switch

Settings, "Kill switch". If the connection drops, the internet stays closed until V2pn reconnects or you press Disconnect. The status says "Internet blocked", and its hint says how to open the internet again.

- **VPN mode.** From the moment of connecting, Windows lets out only V2pn, its cores and the tunnel: nothing slips through while the tunnel comes up or a core restarts. DNS outside the tunnel is closed. You can leave the local network (printers, the router's page) open. VPN mode needs administrator rights, and the kill switch uses the same.
- **Proxy mode.** The system proxy stays on V2pn: programs that use it get no connection instead of a direct one. Programs that do not listen to the system proxy are closed only by VPN mode.

The block is lifted as soon as V2pn exits, even abnormally, so it will not leave the computer without internet.

While the kill switch is off, a connection that could not be brought back makes V2pn switch itself off, and the internet goes direct.

From the command line, with the kill switch on you can disconnect only with a confirmation: `v2pnctl disconnect --confirm` ([more](/en/docs/cli/)).

## Programs only through V2pn

Windows only. On the same page list programs, one per line (`claude.exe`), or press "Add Claude". They reach the internet only through V2pn's proxy or tunnel and are cut off the rest of the time: when V2pn is disconnected, closed or not started yet. They will not see your real address.

- A program is known by its file name, so any copy and version counts.
- Saving asks Windows for administrator rights once. Uninstalling V2pn lifts the block.
- Claude Code does not listen to the system proxy: in Proxy mode it needs the `HTTPS_PROXY` variable with V2pn's port. In VPN mode nothing needs setting up.

## Blocking bypass

For connections that Russian filtering cuts. Turn it on in Settings, "Blocking bypass".

- **Check the network** (☰, "Blocking bypass", or the button under "Server not responding") says in one sentence what your network blocks: the whole internet, a whitelist (only Russian sites open), the server's address, downloads that freeze after the first ~16 KB, or the connection itself. It also tells you when QUIC (UDP) is cut: then Hysteria2, TUIC and WireGuard servers will not work on this network. In VPN mode only the connection is checked.
- **Find a way.** V2pn tries, one after another and with pauses, to split the TLS handshake with the server and keeps the way that works. The way is remembered for the network where it was found: your home Wi-Fi and a phone's hotspot each have their own. With automatic search this happens by itself when a server stops answering or a big download stalls, but only if the network check points at the connection and not at a whitelist or a dead network.
- **Whitelists.** "Connect via a server in Russia" picks the fastest of your servers with an entrance in Russia. "Chain through my server in Russia" joins your Russian server with the chosen one into a chain and saves it as a server of its own.
- **This server's settings** name what makes the chosen server an easy target: REALITY over bare TCP, the name of a big foreign site, a port other than 443, no TLS, plain WireGuard or Shadowsocks, UDP, ECH.
- **Careful connections** (on together with the bypass): ping tests a dozen servers at a time with longer pauses, and the core adds a browser's TLS fingerprint if the link set none.
- **Split the handshake of direct sites** (off): for sites that open past the VPN but are slowed by a filter.
