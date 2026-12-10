---
title: "Installation"
description: "How to install V2pn on Windows and macOS with one command or an installer, what to do about the SmartScreen and Gatekeeper warnings, and how to remove it."
order: 1
---

V2pn runs on Windows 10 and 11 (x64 and ARM64) and on macOS 13.6 and newer (Apple silicon and Intel). You do not need to install .NET: it is inside.

## Windows

### With one command

Open Terminal (<kbd>Win</kbd>+<kbd>X</kbd>, "Terminal") and run:

```powershell
irm https://github.com/Piwqust/V2pn/releases/latest/download/install.ps1 | iex
```

The script downloads the latest version, checks it against the release's file list, installs it into `%LOCALAPPDATA%\Programs\V2pn`, adds shortcuts to the Start menu and the desktop and starts V2pn. No administrator rights, no SmartScreen window. If the computer has v2rayN, V2pn takes over its servers and settings at once.

### From a file

1. Download the [installer for Windows](/r/windows-x64) ([for ARM64](/r/windows-arm64)).
2. Run it. Windows may say "Windows protected your PC": V2pn has no paid developer signature. Press **More info**, then **Run anyway**.
3. The installer puts V2pn into `%LOCALAPPDATA%\Programs\V2pn` for your Windows user, without administrator rights, adds it to the Start menu (and the desktop, unless you untick it) and offers to take over the servers from v2rayN.

**Portable copy:** the [ZIP for Windows](/r/windows-x64-zip) ([for ARM64](/r/windows-arm64-zip)) is the same app. Unpack it into a folder you can write to (not `Program Files`: the settings and servers live beside the program) and run `V2pn.exe`.

## macOS

### With one command

Open Terminal (Applications, Utilities, Terminal) and run:

```bash
curl -fsSL https://github.com/Piwqust/V2pn/releases/latest/download/install.sh | bash
```

The script picks the build for your Mac, checks it against the release's file list, puts V2pn into Applications and opens it, without the unidentified-developer warning.

### From a file

1. Download the build: [Apple silicon](/r/macos-arm64) (M1 and newer) or [Intel](/r/macos-x64). Not sure which? Apple menu, About This Mac: "Chip Apple M…" means Apple silicon, "Processor Intel" means Intel.
2. Open the `.dmg` and drag V2pn into Applications.
3. Run V2pn. macOS will say it cannot verify the developer. Open System Settings, Privacy & Security, scroll down and press **Open Anyway** next to V2pn. You do this once.

If there is no **Open Anyway** button, run `xattr -cr /Applications/V2pn.app` in Terminal and start V2pn again.

### On a Mac

- V2pn has an icon in the menu bar and can work there with its window closed: Settings, General, "Hide to the tray on close". <kbd>⌘</kbd>+<kbd>Q</kbd> quits.
- VPN mode asks for your Mac's password: it creates a network interface, and macOS lets only an administrator do that.
- Settings and servers live in `~/Library/Application Support/V2pn`.

## The `v2pnctl` command

`v2pnctl` comes with V2pn, so you can control it from a terminal and from AI assistants (see [Command line and AI](/en/docs/cli/)). The installer for Windows puts V2pn's folder on your user's PATH without administrator rights, and the uninstall takes it off. If V2pn arrived by an update, it adds its folder to the PATH once, at its next start; if you take it off, V2pn leaves it off. Portable copies are left alone.

## Removing

- **Windows, installed with the installer:** Settings, Apps, Installed apps, V2pn. It asks whether to keep your servers and settings for the next install.
- **Windows, installed with the command or unpacked from the ZIP:** quit V2pn from the tray icon and delete the V2pn folder (`%LOCALAPPDATA%\Programs\V2pn` or the one you unpacked into) and the shortcuts. The settings and servers are in that same folder.
- **macOS:** quit V2pn, move it from Applications to the Trash and delete `~/Library/Application Support/V2pn`.
