---
title: "Updates"
description: "How V2pn updates itself: signed releases, a check every six hours, a rollback on failure, the Updates window, beta versions, and updating the cores and site lists."
order: 7
---

Every six hours V2pn checks whether a new version is out, downloads it in the background and installs it at the next start or with the **Restart and update** button. A working connection is not cut by an update. You can turn automatic installing off in the Updates window.

## The Updates window

It opens as a window of its own. On top is V2pn: its version, one button and the automatic-update switch. Below are the cores (Xray, sing-box, mihomo) and the site lists: each says how it stands and has its own Check and Update buttons. Under "More settings" is the rest: beta versions (one switch for V2pn and Xray), downloading through the VPN, failure reports and developer mode.

## Why you can trust it

- Every release is signed with a key whose public half is built into the app. There is a second, spare key kept offline: a lost or stolen key cannot cut installed copies off from updates. V2pn will not install an unsigned, changed or half-downloaded package, wherever it came from.
- An update comes from the newest signed release from any source, not from the first that answers, so a source stuck on an old release cannot hold V2pn back. An older version is never installed over a newer one, nor a package for another architecture.
- Right before installing, the updater checks the package against the signed manifest once more and holds the file so it cannot be swapped in between.
- If the new version does not start, the installer puts the previous one back.
- An update does not touch your settings, servers or cores.

## Cores and site lists

The cores and the site lists update separately, in the same window. A new core replaces the one in use only if it matches the SHA-256 that GitHub keeps for that file; a download cut short or changed on the way is thrown away. When GitHub's API does not answer, the core is taken as before and the log says so.

V2pn checks the site lists of the Russian routes (runetfreedom) against the SHA-256 their publisher gives. If the release does not come, or comes changed, and GitHub is blocked, the lists are taken from the release branch on raw.githubusercontent.com, from V2pn's own copy on its server or from jsDelivr, directly or through the connection, and only with a hash from the publisher.

## Beta versions and failure reports

Both switches are off until you turn them on.

- **Get beta versions.** V2pn also takes the beta of the next version a few days before everyone else, signed and checked like any release. The release that follows replaces the beta by itself. If you turn it off, V2pn keeps the beta it has and never installs one it had already downloaded.
- **Tell V2pn when an update fails.** Only which version failed to replace which, the system and the step go out, once per version and step. Nothing about you, your servers or your settings.

## What's new

Each version's list of changes is in the [CHANGELOG on GitHub](https://github.com/Piwqust/V2pn/blob/v2pn/CHANGELOG.md); the files of all versions are in the [releases](https://github.com/Piwqust/V2pn/releases).
