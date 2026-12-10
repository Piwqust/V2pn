---
title: "Command line and AI"
description: "How to control V2pn from a terminal with v2pnctl and from AI assistants (Claude Code, Claude Desktop, Cursor) over MCP: what it can do, what keeps it safe and how to turn it on."
order: 6.5
---

`v2pnctl` comes with V2pn. With it you change the server, the mode and the route from a command line, a script or an AI assistant. If V2pn is not running, it starts V2pn in the tray first.

## Turning it on

It is off until you turn it on: Settings, General, "Control from the command line and AI". Choose "Read only" (the assistant sees the state) or "Control" (it also connects, disconnects and changes the server, mode and route).

It talks only to programs of your own Windows user, over a local channel, and never over the network. It never shows subscription links, server addresses or keys. V2pn shows every change it makes with a short note in the window.

## Commands

```powershell
v2pnctl status
v2pnctl servers
v2pnctl use Frankfurt
v2pnctl use --fastest --country DE
v2pnctl connect
v2pnctl route all
v2pnctl --help
```

`status`, `servers`, `subs`, `use`, `connect`, `disconnect`, `mode`, `route`, `check`, `diag`, `open`: each has `--json`. On a Russian system `v2pnctl` answers in Russian; `V2PN_LANG=en` forces English, and `--json` and the MCP server are always English.

## A change that undoes itself

`--confirm-within 60` puts the change back unless `v2pnctl confirm` arrives in a minute: V2pn restores the server, the mode, the route or the connection. An assistant that cut its own network off gets it back that way. For an assistant it is always on. The rollback also happens when the core cannot start with the new choice. While a change waits for confirmation, V2pn does not switch servers by itself.

A change after which the core does not start answers with the error `core_failed` (exit code 1) and the named reason in `failureReason`, not "Switched". VPN mode never restarts V2pn as administrator without asking on screen.

While the [kill switch](/en/docs/protection/) is on, you can disconnect only with `v2pnctl disconnect --confirm` (`confirm: true` over MCP); without it the command returns exit code 2 with an explanation.

## AI assistants: MCP

`v2pnctl mcp` is an MCP server for Claude Code, Claude Desktop, Cursor and the like. The assistant sees the status and the servers and can switch the server, the mode and the route:

```powershell
claude mcp add v2pn -- v2pnctl mcp
```

Core launch arguments, proxy credentials, tokens and ids are scrubbed from diagnostics and logs.

## Notes

- `v2pnctl` works in any new terminal: the Windows installer puts V2pn's folder on the PATH (see [Installation](/en/docs/install/)).
- On a Mac it exists, but it is tested less than on Windows.
