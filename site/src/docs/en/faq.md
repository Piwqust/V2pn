---
title: "Questions"
description: "Common questions about V2pn: the price, where to get servers, phones, the Windows warning, language, control from a terminal, and how V2pn differs from v2rayN."
order: 9
---

## How much does V2pn cost?

Nothing. The code is open under the GPL-3.0 licence on [GitHub](https://github.com/Piwqust/V2pn). You pay only your provider, for a subscription.

## Where do I get servers?

From a VPN provider: V2pn does not sell or give out servers. A subscription link or a server link like `vless://…` works.

## Is there a V2pn for phones?

No. V2pn runs on Windows 10 and 11 (x64 and ARM) and on macOS 13.6 and newer (Apple silicon and Intel).

## Why does Windows warn me at launch?

V2pn has no paid developer signature. Press "More info", then "Run anyway". The [one-command install](/en/docs/install/) avoids that window.

## What language is V2pn's window in?

English or Russian is chosen on the first step; without a choice the window is in English. Seven more languages (简体中文, 繁體中文, فارسی, Français, Magyar, Bahasa Indonesia, Azərbaycan dili) are chosen in Appearance: the palette icon in the window's title bar.

## How does V2pn differ from v2rayN?

Inside it is the same v2rayN with the Xray, sing-box and mihomo cores, so all its servers and subscriptions work. What a person sees is different:

- one window: the server, Proxy or VPN, what goes through the VPN, and Connect;
- "Connected" only after a real check;
- if the server stops answering, V2pn moves to a working one in the same country by itself and tells you;
- the system proxy is taken off on exit and after a crash;
- a busy port is named, not silently taken over;
- updates are signed and roll back on failure;
- a [kill switch and a blocking bypass](/en/docs/protection/), both off by default;
- [control from a terminal and from AI assistants](/en/docs/cli/);
- a provider's tab, if you came from one.

Everything v2rayN can do (rules, DNS, cores, your own configs) is still there under "More settings".

## Can I control V2pn from a terminal?

Yes: `v2pnctl status`, `v2pnctl use Frankfurt`, `v2pnctl route all`, and `v2pnctl mcp` plugs V2pn into Claude Code, Claude Desktop and Cursor. It is off until you turn it on in Settings. In detail: [Command line and AI](/en/docs/cli/).

## Does V2pn see my sites?

No. V2pn runs on your computer and sends nowhere which sites you open. The servers' statistics, if you turn them on, stay with you. Failure reports of updates are off until you turn them on, and they hold nothing about you.

## I found a bug. Where do I write?

[In GitHub Issues](https://github.com/Piwqust/V2pn/issues/new/choose). Attach the report from Help, "Copy diagnostics…": it holds no links, addresses or keys. A vulnerability: follow [SECURITY.md](https://github.com/Piwqust/V2pn/blob/v2pn/SECURITY.md).
