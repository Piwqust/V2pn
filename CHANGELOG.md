# What's new in V2pn

What changes for the people who use the app. Each version's section becomes the text of its release page on GitHub; the section of the coming version is called "Unreleased" until `tools/release.ps1` is run with its number (rename the heading to that number first).

## 1.11.0

Leave for a week, and V2pn keeps the computer connected. When a server, a subscription or a whole country goes silent, it moves on by itself and does not stop trying.

<p align="center"><img src="docs/images/changelog/1.11.0-hero.png" width="800" alt="V2pn 1.11.0: the main window connected through Germany and the tray panel with Always connected on"></p>

The mode is called "Always connected". It is in the tray panel, in Settings → General and in the Help menu. It is off by default, and while it is off V2pn works as before.

### Another server, another country

<p align="center"><img src="docs/images/changelog/1.11.0-move.png" width="800" alt="V2pn looks for a working server while all of Poland is silent, and 28 seconds later it is connected through Frankfurt"></p>

- V2pn asks the server every 20 seconds instead of every five minutes. When it goes silent, V2pn takes another one of the same country, then of another subscription, then of another country.
- Programs and sites pinned to a server of their own are watched too. When their server goes silent, they get another one in the same way, and everything else is interrupted for about a second.
- If the computer itself has no internet, V2pn waits for it and leaves the server alone.
- After a move to another country V2pn goes back to yours once its servers have answered twice, some minutes apart. This can be turned off.

### Whatever breaks

<p align="center"><img src="docs/images/changelog/1.11.0-breaks.png" width="800" alt="How long requests failed: a dead server 24 s, a dead country 14 s, a dead subscription 13 s, the dead server of a pinned program 19 s, a killed core 2 s, a killed V2pn under a minute"></p>

- If no server answers, V2pn updates the subscriptions and goes on looking. It no longer switches itself off after a failed start, a busy port or a core that keeps stopping.
- When rule lists are missing and the core refuses every configuration, V2pn downloads them again by itself.
- If V2pn crashes, is killed or hangs, Windows starts it again within a minute. A V2pn that you closed stays closed. Windows only.
- If another program takes over the system proxy, V2pn sets it back.

### Before you leave

<p align="center"><img src="docs/images/changelog/1.11.0-leave.png" width="800" alt="The page of the mode: servers to choose from, a subscription that ends soon, what happens after a power cut, and two switches"></p>

- The mode's page lists what to look at: how many servers and countries there are to choose from, subscriptions that end soon or run out of traffic, programs and sites pinned to a server that is gone or is the only one in its country.
- The computer does not fall asleep while V2pn is connected. The screen turns off as usual.
- V2pn does not install its own updates by itself while the mode is on.
- What it cannot do: after a power cut V2pn starts only once somebody signs in to Windows. In VPN mode subscriptions cannot be updated while no server answers.
- `v2pnctl status` shows the mode, the number of server changes and the time without a connection.

### Also since 1.10.0

Versions 1.10.1 to 1.10.8 had no release page of their own. What they brought comes with this one:

- When a core refuses its configuration, V2pn says why: a bad key, unknown server settings or a missing rule list, with a button that downloads the lists.
- On Windows an update is checked against your connection. If the new version cannot connect, the old one comes back with its settings.
- Ctrl+K finds a command or a server. The connection history shows checks, failures and traffic for up to seven days.
- Settings can be put back from a restore point. Work protection holds back what would break your connections.
- Trusted LAN shares the proxy with one home network only.
- Large subscriptions, favorites and ping results are processed faster.

The [full list](https://github.com/Piwqust/V2pn/blob/v2pn/CHANGELOG.md#1108) is in the changelog.

## 1.10.8

A review of everything between 1.10.1 and 1.10.7. Most of these faults appeared in those versions.

- A server that stops answering is recognized again. Since 1.10.4 V2pn took it for a TLS error of the check site, so it did not switch to another server, did not offer to find one and did not restart the connection after a network change.
- When a core refuses its configuration, V2pn says why: a bad key, unknown server settings or a missing rule list. For a missing list there is a button that downloads the lists and connects. A slow check of the configuration no longer counts as a refusal.
- Automatic updates on Windows wait for the connection. In 1.10.7 a downloaded update was put off whenever the core came up later than the window, which is usual on a slow computer or right after signing in. VPN mode, sing-box and mihomo servers and a separate LAN port can be updated while connected too, with the same check afterwards and the same way back. An update while disconnected is no longer rolled back when the provider asks V2pn to connect at start, and the core's log no longer blocks updates.
- Disconnect always works at once, work protection or not, from the tray and by a hotkey too. The question about interrupting connections comes up in the main window, where it can be answered, and is also asked in the server table and for a provider's route. Settings can be saved after confirming; rules and DNS wait for the next connection.
- Restoring settings keeps installed provider tabs and the source of the rule lists. If the settings file is damaged and there is no copy, V2pn offers to start with default settings and keeps the file, on macOS and Linux too. A full restore that failed says so after the restart and leaves no copies of keys behind.
- Going back to "All" in the log no longer clears it, and a long log loses its oldest lines instead of all of them. Three commands of Ctrl+K that did nothing open their pages again. Server names there keep their underscores.
- A program that was not added to the rules is no longer shown as added. A declined route is no longer highlighted. A typo in a server's port no longer empties the field.
- The trusted network mode works with custom servers that have a port of their own, survives one missed answer from the router and no longer cuts a download after 30 seconds. A LAN port with only a user name or only a password is named as the reason a mihomo server does not start.
- A provider's site that does not answer is no longer reported as "invalid subscription content".
- The portable copy tool also carries over your own rule lists and sing-box lists, and starts on Windows without PowerShell 7.

## 1.10.7

- Windows checks a separate copy of the active Xray configuration and local routing data before closing V2pn for an update. If the check fails, the current client stays open.
- A running window alone cannot confirm a successful update. If the new proxy fails its connection checks, V2pn restores the previous app, profile and routing data and checks the connection again.
- The portable copy tool now preserves custom GeoIP and GeoSite databases when copying settings. A clean extraction still uses the packaged files.

## 1.10.6

- Speed up large subscriptions, refreshing favorites, processing ping results and matching servers after updates. Ctrl+K builds its results on demand. Searching for an apostrophe, percent sign or underscore now finds the literal character.
- Keep local servers on the local network when applying a full Xray configuration template. Support flat addresses and older formats, preserve explicit detours and avoid sending a proxy through itself.
- Fit the import buttons in the mini window. Stop the history timer when recording is disabled, clear expired entries during idle periods and save history without building a second copy of the JSON text.
- Update 13 indirect desktop dependencies and two additional WPF packages. Keep .NET 10 for these portable builds. The picker supports 1.10.0 through 1.10.6.

## 1.10.5

- Paste a subscription or server on the first screen, change language there and review routing and mode after import. Block double submissions while a request is running.
- See the same connection mode, route and current check in the main window, mini window and tray. Stale server-list latency no longer appears as a live connection check.
- Fit dialogs to the monitor at high scaling. Keep navigation, errors and confirmation buttons accessible on short screens. Long server names have full-text hints and the tray preserves whole characters when shortening its tooltip.
- The portable picker supports 1.10.0 through 1.10.5.

## 1.10.4

- Save subscription and provider options together. Errors leave the form open and keep the previous values. Late background responses no longer overwrite newer edits.
- Remember early core exits, ignore stale restart requests and distinguish a timeout, DNS failure and TLS error without exposing server details. Avoid retrying a failed fallback request twice.
- If Windows cannot load damaged settings, review the date and LAN access of the last usable copy before restoring it. Keep the damaged file for inspection and leave remote control disabled after emergency recovery. The portable picker also supports 1.10.4.

## 1.10.3

- Select a day in connection history to review its checks, traffic and automatic server changes. Jump to the latest failed check. The median now uses both middle samples. Ctrl+K accepts arrow keys and can carry a query into Settings.
- Work protection also covers F5, the proxy hotkey, installer launches and full profile restores. Trusted LAN checks the exact local listener and closes sessions when verification expires. Inactive temporary exceptions no longer trigger a redundant reconnection.
- Compare settings before scheduling a restore. V2pn checks the saved copy, makes a verified undo point and reports what happened at startup. Corrupt copies are skipped. The portable version picker supports 1.10.0 through 1.10.3.
- Full backups use a consistent SQLite snapshot. Local history and WebDAV credentials stay on the device. Validate a profile before exiting, confirm the restart and roll back failed file replacements. WebDAV uses the settings visible in the form for each operation.
- Keep TLS and Reality fields in sync and import a custom configuration only after saving the form. Fix validation in subscription editors.
- Verify downloaded core archives again before stopping the core. Windows keeps verified archives read-only during installation. Identical executables and companion libraries can skip installation.

## 1.10.2

- Check the main core and tunnel helper before replacing a connection. Recover a previously verified configuration only while its network policy still matches. Identify a previous V2pn process holding the local port separately from another application. Recheck a failed connection even when the search found no alternative.
- Keep background delay measurements current. The connection history shows local checks, failures, recovery intervals and traffic for up to seven days. The server list in that window can rank the current tab by stability, latency, work or download speed on this network. CPU and memory are sampled only on the resources page.
- Work protection defers subscription changes, guards update installation and warns before switching. An assistant with Control permission can request a temporary hold with v2pn_protect_work. Explicitly timed route exceptions still expire.
- Press Ctrl+K to find a command or server. Diagnostics now includes My IP on demand. The log can show just errors, connections or updates. Ctrl+F focuses the existing settings search.
- Routes, applications and sites share a window. Preview the matching rule, set a temporary exception or save a profile. The LAN page shows connection details and a QR code. On Windows, optional trusted LAN mode limits sharing to TCP on a selected home network. Existing LAN settings are unchanged by default.
- Validate downloaded core binaries before stopping the running core. Create local settings restore points and schedule a restore for the next launch. Restore preserves LAN, current server, connection mode and control permissions. The Windows portable preparation tool verifies local versioned packages and creates separate folders for testing or rollback.

## 1.10.1

- A late background check can no longer replace a newer connection result. After a network change V2pn waits for the selected adapter and checks that its address and gateway belong to the same IP family.
- Checking for updates leaves the connection alone when nothing changed. Core updates stage the executable and its companion library together, restore the previous files on a failed replacement and preserve other files in the folder.
- On first start you can paste a link, enter a subscription or scan a QR code above the list of other apps. Only visible apps start selected. A new search in the server picker clears the old selection until the latest results arrive.
- Subscription dialogs show the source without private link details. Long messages scroll above the buttons. Saving a subscription now completes the original switch or close action. A rejected edit leaves provider choices alone.
- Local proxy settings show the separate LAN port and mask the password. Mihomo now respects the separate listener and its credentials. An invalid settings form no longer switches the live proxy method or changes control permissions.
- Updated the interface, database, QR and YAML libraries, including the fix for [GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h). Full packages include Xray 26.12.22, sing-box 1.14.12 and mihomo 1.19.36.

## 1.10.0

A provider's tab in V2pn may now live. The VPN comes on with a switch you pull, the light spreads over the whole tab, the servers race for who is the fastest. And all of it is drawn with ordinary characters.

<p align="center"><img src="docs/images/changelog/1.10.0-hero.png" width="800" alt="V2pn 1.10.0: a provider's tab, dark with the VPN off and light with the VPN on"></p>

V2pn's own tab stays as it was. What is new is for the providers that have a tab of their own, and for the people who installed it. The provider in the pictures is made up.

### A switch, a globe and the light

<p align="center"><img src="docs/images/changelog/1.10.0-light.png" width="800" alt="The same tab twice: the switch is down and everything is dark; the switch is up, its lamps are lit, the tab is light and the globe shows the way to Finland"></p>

- Connecting can be a switch on a wall. Pull its handle with the mouse, or press it. Its three lamps come on as the connection does, and when the VPN falls the handle falls too.
- A provider may give its tab other colours for when the VPN is off. The light then spreads from the switch over the whole tab, and goes out the same way.
- The map can be a globe. Turn it with the mouse, or press a country to connect there.
- What moves for beauty alone stops a minute after you last touched the window, and does not start when Windows is set to show no animations.

### The fastest server, as a race

<p align="center"><img src="docs/images/changelog/1.10.0-race.png" width="800" alt="Ten countries run side by side; Poland has answered first, in 28 ms"></p>

- "Find the fastest" asks the provider's servers all at once. You see them run, and V2pn connects to the first that answers.
- If you choose a server yourself or turn the VPN off meanwhile, your choice stays.

### A code for the phone

<p align="center"><img src="docs/images/changelog/1.10.0-devices.png" width="800" alt="The subscription as a QR code, and a lighthouse drawn with characters"></p>

- A tab may show your subscription as a QR code, to connect a phone. The code is hidden until you ask for it and hides again in a minute. If the provider has closed the link of its subscription, there is no code.
- Drawings made of characters are as sharp in a small window as in a large one. Their coloured places light up when the VPN comes on.

### Where it breaks

<p align="center"><img src="docs/images/changelog/1.10.0-chain.png" width="800" alt="The check as a chain of five things: all is well, and the same chain torn at the server"></p>

- The check in a tab can be a chain from your computer to a site. It is torn at the place where the trouble is, and the button beside it does what helps.

### For providers

<p align="center"><img src="docs/images/changelog/1.10.0-editor.png" width="800" alt="The editor on the site: the screens and blocks on the left, the tab in the middle, a drawing and its settings on the right"></p>

- Everything above is in the editor on [v2pn.angleford.co/providers](https://v2pn.angleford.co/providers/), without code. It makes a drawing of characters from your picture, with up to 160 of them in a line, and the window beside it moves as V2pn will.
- A long list of numbered servers ("AUTO · 1/54", "AUTO · 2/54" and so on) is one row, with how many of them answer. V2pn picks the one that answers fastest.
- V2pn 1.9.0 opens a tab with the new blocks too: it shows the rest of the tab and offers to update. The [guide](https://github.com/Piwqust/V2pn/blob/v2pn/docs/partners/README.md) has the details.

### Also

- In a small window the menu of a tab's screens no longer pushes its last screen out.
- A tab of a provider that says nothing about your plan's end or traffic no longer says there is some left.
- A provider's button to its bot opens the bot and leaves your clipboard alone.
- Russia is called "Россия" in Russian, as the other countries are named.
- Australia is on the map again: there was a single point in its place.

## 1.9.0

Your VPN provider can have a tab of its own in V2pn: its screens, its servers and your plan with it, installed by one button on its site. V2pn's own tab stays exactly as it was.

<p align="center"><img src="docs/images/changelog/1.9.0-hero.png" width="800" alt="V2pn 1.9.0: three providers' tabs, each with screens and colours of its own"></p>

### A provider's own tab

<p align="center"><img src="docs/images/changelog/1.9.0-tabs.png" width="800" alt="Three made-up providers: one with a map and graphs, one with a list of cities in cards, one dark, for games"></p>

- A provider that works with V2pn can have a tab in the title bar with everything inside made by it: the screens and the menu, the colours and the words, its servers, what is left of the plan, answers and a way to write to it.
- V2pn still does the connecting, and its title bar says the true state over every tab, whatever the tab calls it.
- A provider's subscription lives in its tab. The tab **V2pn** keeps your other subscriptions, the countries and the map, and nothing in it has changed. If you have no such provider, you will not notice this version.

### Installed by one button

<p align="center"><img src="docs/images/changelog/1.9.0-install.png" width="800" alt="The question before installing: 180 KB, five screens, what the tab can and cannot do"></p>

- The button is on the provider's site, in its bot or on its page on v2pn.angleford.co. V2pn asks first: how much there is to download, how many screens, what the tab can do and what it cannot. Nothing is downloaded before you agree.
- A tab is a description of screens, at most 5 MB with its pictures. It has no code in it, and its links lead only to the provider's own site or to Telegram.
- V2pn's signed list says whose button it is. A button that names one provider and carries a subscription from another site is refused. A subscription address without encryption (http) is pointed out before you agree.
- Right-click the tab for its version, a newer one or deleting it. The subscription can stay: it moves to V2pn's own list. A newer version that comes while the tab is open waits for the next start, so nothing moves under your hands.

### Your plan

<p align="center"><img src="docs/images/changelog/1.9.0-plan.png" width="800" alt="Usage by day and what is left; a plan that ended, with the prices and a button to the payment"></p>

- The tab shows the days and the traffic left, and the usage by day, counted on this computer.
- When the plan has ended or the traffic is out, the tab says so and leads to the provider's payment page in your browser. Back from it, V2pn asks the provider whether the payment came and goes on by itself. V2pn never sees your card.

### For providers

<p align="center"><img src="docs/images/changelog/1.9.0-editor.png" width="800" alt="The editor: screens and blocks on the left, V2pn's window in the middle, the settings of a block on the right"></p>

- The tab is made in an editor on [v2pn.angleford.co/providers](https://v2pn.angleford.co/providers/), without code: four starting points, blocks moved and stretched by hand, colours, words, plans, pictures and links, and V2pn's window beside them in every state a person may see. The editor is in Russian for now.
- It is published at once, and the people who have the tab get the new version by themselves. The button for your own site is one plain link. The [guide](https://github.com/Piwqust/V2pn/blob/v2pn/docs/partners/README.md) has the details.
- V2pn 1.8.1 and older go on showing your colours and logo, and cannot install the tab.

## 1.8.1

Updates on a Mac work again. A Mac that could not install a new version used to close V2pn and leave it closed; now the update goes through, and from this version on it no longer depends on how the next version is built.

<p align="center"><img src="docs/images/changelog/1.8.1-hero.png" width="800" alt="V2pn 1.8.1: on a Mac the updater is copied out of the app, the app is replaced whole and the new version starts"></p>

### Updates on a Mac

<p align="center"><img src="docs/images/changelog/1.8.1-mac.png" width="800" alt="Before: the updater ran from inside V2pn.app and could not read the rest of itself after the swap. Now: it runs from a copy outside the app"></p>

- On a Mac the updater replaces the whole app, and it used to run from inside it. As it worked it read parts of itself from there, and after the swap those parts were the new version's: when they lay elsewhere in the new file, neither the new version nor the old one could be started, and V2pn stayed closed until it was opened by hand. Every Mac with 1.7.0 or older failed on 1.8.0 this way.
- V2pn now copies the updater out of the app into a temporary folder and runs the copy, so the app can be replaced under it whatever the next version is built like.
- The app also keeps the updater of 1.8.0, unchanged, for the Macs with 1.7.1 and 1.8.0: they still run theirs from inside the app, and it finds what it looks for. Checked on a Mac: 1.8.0 and 1.7.1 update to this version by themselves.

### If your Mac has 1.7.0 or older

<p align="center"><img src="docs/images/changelog/1.8.1-who.png" width="800" alt="1.7.1 and 1.8.0 update by themselves, 1.8.1 and later always do, 1.7.0 and older need one install by hand"></p>

- Its updater cannot install any newer version. Download the disk image below once, `V2pn-macos-arm64.dmg` for Apple silicon or `V2pn-macos-x64.dmg` for Intel, and drag V2pn to Applications. Settings and servers stay: they are in `~/Library/Application Support/V2pn`. From then on V2pn updates itself.
- Nothing changes on Windows: its updates were not affected.

## 1.8.0

V2pn at home on the Mac: a window laid out the way Macs lay theirs out, half the memory, a quicker start and a new disk image. And connecting takes about a second less.

<p align="center"><img src="docs/images/changelog/1.8.0-hero.png" width="800" alt="V2pn 1.8.0: the new Mac window and the new disk image"></p>

### The Mac window

<p align="center"><img src="docs/images/changelog/1.8.0-mac.png" width="800" alt="The main window on a Mac: the list at full height, the toolbar over the map"></p>

- The list takes the window's full height with the window buttons on it, the map runs to the edges, and a toolbar floats over both with the state of the connection in its middle.
- The list can be put away: its button, View → Hide Sidebar or ⌃⌘S.
- A View menu holds the tabs (⌘1, ⌘2, ⌘3), the map's zoom, the log and the appearance.
- The map follows your hand: two fingers or a drag move it, ⌘ with scrolling or ⌘+ and ⌘− zoom it, a double click brings it back to the server.
- Settings and the other windows are one surface with the system's own window buttons, and the main button stands last, where Macs have it. Controls have the sizes Macs use. The first window fits a 14-inch screen with room around it.

### The disk image

<p align="center"><img src="docs/images/changelog/1.8.0-dmg.png" width="800" alt="The new disk image: V2pn, lit arrows, and Applications in a neon frame"></p>

- The `.dmg` opens as a scene: V2pn on one side, Applications lit on the other, and between them the way there. Under it, in English and Russian, where to allow the first launch.
- It is smaller to download: 115 MB instead of 163 for Apple silicon.

### Faster and lighter on a Mac

<p align="center"><img src="docs/images/changelog/1.8.0-speed.png" width="800" alt="Memory 1051 to 505 MB with emoji in names, start 1.12 to 0.78 s, Settings 0.24 to 0.15 s, download 163 to 115 MB"></p>

- A server or subscription with an emoji in its name cost about half a gigabyte of memory: V2pn kept copies of the whole emoji font. It no longer does.
- The window is there after 0.78 s instead of 1.12, and Settings opens for the first time in 0.15 s instead of 0.24.

### Connecting

<p align="center"><img src="docs/images/changelog/1.8.0-connect.png" width="800" alt="From the start to a verified connection 2.9 to 1.8 s, switching servers 2.0 to 1.0 s"></p>

- Connecting and switching to another server take about a second less. V2pn used to wait a fixed second after starting its core; it now starts the moment the core is ready, and the system proxy is pointed at the core only once it takes connections. On Windows it also no longer loses a fifth of a second on every check of its local port. Measured there from the start of the app to a verified connection: 2.9 s before, 1.8 s now; a change of server through `v2pnctl`: 2.0 s before, 1.0 s now. VPN mode keeps its pause, since the tunnel's adapter comes up during it.
- `v2pnctl` and the MCP server answer a change of server, mode or route about a tenth of a second sooner.

### At sign-in and under load, on Windows

- V2pn and its cores no longer run with the low disk priority and the low memory priority. A sign-in entry made before 1.7.1 named no priority, and Windows then lowers all three, not only the processor's: every read from the disk waited behind other programs, most of all right after sign-in, when V2pn reads its program file while everything else starts too, and Windows took V2pn's memory back first. V2pn now raises both at start, and rewrites such an old sign-in entry once, so that the start itself runs at normal priority too.
- Less processor time in the first minutes after a start and on the first opening of each window: about a fifth less in our measurements, with the same window times.

## 1.7.1

A steadier connection: when the computer is busy, after it wakes from sleep, and when V2pn has to restart its core.

<p align="center"><img src="docs/images/changelog/1.7.1-hero.png" width="800" alt="V2pn 1.7.1: waits for the network after sleep, keeps the same server, stops its own old core"></p>

### Under pressure

<p align="center"><img src="docs/images/changelog/1.7.1-priority.png" width="800" alt="V2pn and its cores run at normal priority instead of the background class"></p>

- V2pn and the cores it starts at sign-in no longer run at "below normal" priority. The sign-in task did not name one, so Windows gave it the class for background jobs, and a core starved by a build or a game answered late and was taken for a dead server. It now runs at normal priority, including on a PC where the old sign-in entry is still in place.

### After the computer wakes

<p align="center"><img src="docs/images/changelog/1.7.1-wake.png" width="800" alt="Before and now: what V2pn does after the computer wakes from sleep"></p>

- V2pn waits for the network to come up (an adapter with an address and a gateway, up to 45 seconds) before it judges the connection. A server that worked is no longer swapped away because the Wi-Fi was still connecting, and the one restart after a wake no longer gets lost when a check is already running.
- Network events that arrive while a check runs share one follow-up check instead of queuing one each.
- Switching to another server by itself looks at the connection once more first. Only a failure seen at that moment lets a server go; a result from minutes earlier, or the empty state after a reload, does not.

### A busy port

<p align="center"><img src="docs/images/changelog/1.7.1-port.png" width="800" alt="What V2pn does when its local port is held: its own old core, another program, a program that stopped accepting"></p>

- When the local port is still held after V2pn stopped its core, V2pn waits until that core is really gone, stops it if it is V2pn's own, names the program if it is not (and never touches it), and tries to start again twice before it switches itself off. The Windows proxy is no longer left pointing at a closed port.
- A program that listens on V2pn's port but has stopped accepting connections is now recognised as holding it; before, V2pn started its core onto a taken port and the core exited with a bind error.

### When something does not start

- A connection whose second core (the tunnel's) did not start, or exited later, is no longer shown as running: V2pn restarts it. A server whose settings could not be built no longer leaves the previous server connected under the new name.
- A server record that no core can be made for ends as a failed start with the reason shown, instead of leaving V2pn "starting" with nothing running.
- Reloads of the connection never run beside each other, and a request that arrives during one costs one more pass, not two.

### Easier to diagnose

- The log notes how the start went, step by step, and which network adapters came up or went when the network changes (names only, no addresses). Servers are named in it, not only numbered.

## 1.7.0

Every window now looks like V2pn, content fades out instead of being cut off, Settings opens about twice as fast, and testing servers is quicker and more honest.

<p align="center"><img src="docs/images/changelog/1.7.0-hero.png" width="800" alt="V2pn 1.7.0: the new Settings, Appearance and My IP windows and a deletion question"></p>

### Every popup is a window of its own

<p align="center"><img src="docs/images/changelog/1.7.0-windows.png" width="800" alt="My IP, backup, blocking bypass and diagnostics as separate windows in V2pn's frame"></p>

- My IP, backup, appearance, site and program rules, the blocking check, diagnostics, QR codes, partner messages and partner sign-in open in windows of their own instead of cards over the main window. You can move them, and they are as tall as the screen allows rather than the main window. On a small screen they scroll.

### Nothing is cut off

<p align="center"><img src="docs/images/changelog/1.7.0-fade.png" width="800" alt="Before: a row sliced in half above the buttons. Now: the row fades out"></p>

- Where a page, list, table or long text holds more than it shows, it fades out into that edge instead of ending in a hard line.
- The busy spinner turns in place; in some windows it wobbled round a point beside it.

### One frame for all windows

<p align="center"><img src="docs/images/changelog/1.7.0-frame.png" width="800" alt="Settings, Updates and a deletion question in V2pn's frame"></p>

- Settings, Updates, DNS, rule sets, subscriptions, hotkeys and the server editors are built like the main window: V2pn's mark and the window's name in the title bar, the content on raised panels with the same rounded corners. On Windows the windows have rounder corners and their own shadow; drag the space just outside the edge to resize. A window whose title bar names it no longer repeats the name as a large heading.
- V2pn's questions ("Delete?", "Minimize to the tray or quit?", "Add this subscription?") are compact cards whose header says what kind of question it is: red for a deletion, blue for information.
- Updates open in a window of their own. V2pn is at the top with one button and the automatic-update switch; below it, the cores and site lists say how each one stands and have their own Check and Update buttons. Beta versions (one switch now, for V2pn and Xray), downloading through the VPN, failure reports and developer mode are under "More settings".
- Windows open over the main window, on its screen. A window left maximized opens at its normal size next time, and none opens larger than the screen.

### Faster

<p align="center"><img src="docs/images/changelog/1.7.0-speed.png" width="800" alt="Settings first opening 509 to 243 ms, later 244 to 84 ms; server editor 433 to 237 ms, later 173 to 88 ms"></p>

- Settings and the server editor open about twice as fast: they build only the page and the fields you see.
- Saving Settings no longer freezes the window for about a second when V2pn starts with the system.

### Ping and servers

- With "Careful connections" on (blocking bypass), testing a long list is faster: V2pn no longer starts a core for every dozen servers and waits for the slowest of them. Servers on one address are still tested one at a time, 3 seconds apart.
- NaiveProxy servers work again with the blocking bypass on. Before, the core refused their settings, so they neither answered a ping nor connected.
- A stopped test no longer counts as a finished one, so Quick connect tests again instead of choosing from half a list. Testing one server while the whole list is being tested no longer turns the stop button back into "Test ping".
- The divider lines some subscriptions put in their lists are no longer shown as servers that never answer.

## 1.6.2

Fixes for the moments when V2pn acts on its own — when a server cannot start or stops answering, and when a script or an AI assistant drives V2pn — along with security and reliability hardening across updates, Kill Switch, config filters, and the desktop app.

<p align="center"><img src="docs/images/changelog/1.6.2-hero.png" width="800" alt="V2pn 1.6.2 highlights"></p>

### When a server fails

<p align="center"><img src="docs/images/changelog/1.6.2-recovery.png" width="800" alt="When a server fails: named core failure reasons, subscription-scoped recovery and hidden servers excluded"></p>

- When the core cannot start, V2pn drains its output completely even if it exits within 100 ms and says why: a broken REALITY key, server settings the core cannot read, a missing rule list, a taken port or refused rights. For a server's own settings the card offers to update the subscription, try another server, or copy diagnostics. Before, it said the reason was unknown.
- Switching by itself stays within the server's own subscription. "Find a working server" looks there first, and when nothing there answers, it names the other subscription and asks before using its server. Servers your provider hides are never offered.

### Command line and AI assistants

<p align="center"><img src="docs/images/changelog/1.6.2-cli.png" width="800" alt="v2pnctl and MCP: rollback on failed start, core_failed exit code, and Kill Switch disconnect guard"></p>

- A change made with `--confirm-within` is now put back also when the core cannot start with it. Before, V2pn switched itself off, took that for your own change and stayed offline.
- While such a change waits for its confirmation, V2pn does not switch servers by itself, and once confirmation clears, it rechecks a failed server it had skipped.
- A change whose core does not start now answers as a failure (`core_failed`, exit code 1) with the named `failureReason`, not "Switched".
- Disconnecting while Kill Switch is active now requires `v2pnctl disconnect --confirm` (or `confirm: true` via MCP), returning exit code `2` with instructions otherwise.
- Core launch arguments, proxy credentials, tokens, and IDs are scrubbed from diagnostics and logs.

### Subscriptions

- A failed automatic update is tried again after 15 minutes, then after an hour, then at the usual interval. Before, it waited the whole interval and the list said "updated" as if it had worked.
- In Russian, a subscription's line in the sidebar is no longer cut off.

### Security and reliability

<p align="center"><img src="docs/images/changelog/1.6.2-safety.png" width="800" alt="Security and reliability hardening: config filters, atomic Kill Switch, fail-closed updates and translations"></p>

- Core config filters match JSON keys case-insensitively, reject duplicate or non-ASCII keys, and lock Clash/mihomo proxy and rule providers down to public HTTPS URLs under `./providers/`.
- Kill Switch keeps port-in-use errors ahead of generic fallback, replaces Windows Filtering Platform app rules atomically in one transaction, narrows DHCP allowances to UDP ports 67/547, and serializes core and network watcher races.
- Core, installer, and app updates fail closed on missing or invalid SHA-256 digests; shared manifest verification rejects downgrades, wrong architectures, and symlinks; Unix control sockets and signed partner catalog cache enforce `0600` permissions.
- Exiting the app runs a unified shutdown coordinator with SQLite `VACUUM`, validates external links before opening them, and fixes onboarding, QR, and UAC race conditions.
- V2pn's own UI strings are translated across 7 additional locales: `zh-Hans`, `zh-Hant`, `fa`, `fr`, `hu`, `id`, and `az`.

## 1.6.1

The tray icon opens a small panel instead of a long list: the server with its flag and ping, a power button, the servers you go back to, the mode and the route, all in one place. On a Mac the menu-bar menu shows your servers and says which mode and route are chosen.

<p align="center"><img src="docs/images/changelog/1.6.1-hero.png" width="800" alt="V2pn 1.6.1: the tray panel in front of the main window, connected through Frankfurt, with the fastest, favorite and recent servers as cards, the Proxy and VPN switch and the route switch"></p>

### The tray panel

<p align="center"><img src="docs/images/changelog/1.6.1-panel.png" width="800" alt="Before: the old tray menu, nineteen lines of text. Now: the panel, with callouts on the server, state and ping, the power button, your servers, Proxy or VPN, what goes through the VPN and the bar of everyday actions"></p>

- A right click on the tray icon on Windows opens a panel instead of the old list. At the top are the server with its flag, the state and the ping, and a round button that connects and disconnects. A click on the server opens the list of all servers.
- The fastest server, your favorites and the servers you used last are cards: one click switches to one.
- Proxy or VPN, and what goes through the VPN (everything except Russian sites, only blocked sites, or everything), are two switches. The full names of the routes are in their tooltips; a rule set of your own shows as a fourth choice while it is in use.
- A bar of icons pastes a link, updates the subscriptions (also through the VPN), copies the proxy command for a terminal, and opens the window, Settings or Quit.
- The panel stays open while you change the server, the mode or the route, so you see the result where you asked for it. It follows the light or dark theme and opens as fast as the old menu did.
- How Proxy mode sets the system proxy (system proxy, local port only, PAC) is no longer in the tray; it stays in Settings → General.
- On Linux the tray keeps its menu.

### On a Mac

<p align="center"><img src="docs/images/changelog/1.6.1-mac.png" width="800" alt="The menu-bar menu on a Mac: the state with a green dot, Disconnect, the fastest server, Stockholm, Frankfurt and Amsterdam with flags and ping, All Servers, Mode: Proxy, Route: Everything through VPN with its submenu open, Subscriptions, Open V2pn, Settings and Quit"></p>

- The servers you use are in the menu itself, with their flags and ping, instead of one submenu down. The one in use is ticked; All Servers lists the rest by country.
- The first line tells the state with a coloured dot, as the window's pill does, together with the country and the ping.
- "Mode: Proxy" and "Route: Everything through VPN" say what is chosen; the choices are one level down. How the proxy is set and the terminal command are under Mode, Add from Clipboard under Subscriptions.

## 1.6.0

Subscriptions that send whole Xray configs, as Remnawave panels do, now show real servers: each one gets a ping, a flag on the map and V2pn's routing, and the provider's own rules are one switch away. The first click on the tray icon opens the window at once, and the interface is easier to read, with a screen reader too.

### Subscriptions with whole configs

- Some providers' panels answer V2pn with complete Xray configs instead of server links. Before, each one stayed a "Custom" entry that could not be pinged, sorted by ping or shown on the map, and V2pn's routing did not apply to it. Now a config with one server becomes that server (VLESS, Hysteria2 and so on), and V2pn connects with the provider's own settings for it, so nothing the link would leave out is lost.
- A provider's "AUTO" config becomes a V2pn group of the same servers. When all of them fail, traffic is blocked; before, such a config quietly sent it directly, past the VPN.
- Lines a panel sends as fake servers ("Check the ping", "Update for fresh servers", "App not supported") are no longer added as servers from Somalia: their text shows under the subscription's announcement. An answer with nothing but such lines leaves your server list as it was.
- Whatever cannot be taken apart (chains, configs of your own) gets a ping too: V2pn runs the config on a test core of its own, the way your traffic would go.
- The servers go by your routing in V2pn. If the provider's configs brought rules of their own, the subscription's settings get a **Provider's rules** switch: on, its servers go the way the provider set (Russian sites and banks directly, for example), while the sites and programs you pinned stay as they are.
- The list says "Group" and "Config file" instead of PolicyGroup and Custom.

### Interface

- The dot on the selected server's flag is green only while the connection is protected; before, it stayed green after Disconnect, under "Unprotected". It is amber for a local proxy and grey while unprotected.
- "Unprotected", a server that does not answer and the Delete buttons are crimson now, set apart from the red-orange of Connect: the button you press to get protected no longer has the colour of "unprotected" or of deleting.
- Easier to read: the hint under Advanced settings, the "More settings" heading and the shortcuts in menus were too faint. In the light theme a switch that is off and the edges of text fields now stand out from the card.
- A subscription's traffic fits its row: "44 / 200 GB" instead of "44 GB of 200 …".
- "Change mode and route" in the first-run walkthrough looks like a button, not like a line of the summary.
- Errors say what to do: a route that did not switch, a bypass chain that was not saved and a move from another app that failed each name the next step.
- Menus (☰ and a row's right-click menu) open at once instead of growing in.
- Screen readers:
  - A server row says its ping, whether it is selected and whether it is in favorites. Its buttons name the action and the server: "Add to favorites" or "Remove from favorites", "More actions for Frankfurt".
  - The apps to move from in the walkthrough say whether they are ticked; the chosen palette in Appearance says it is chosen.
  - The field for your own accent colour has a name.
  - "My IP" and "Update subscriptions" are called what they say on screen.
  - The first-run card stays readable while V2pn looks for other VPN apps. Before, one of its buttons was moved during the search, and screen readers could no longer read the card.

### Speed

- When V2pn starts in the tray (at sign-in), the first click on its icon opens the window at once. Before, that first opening took about half a second, while every later one was instant: the window had never been drawn. Now V2pn draws it once a few seconds after the start, out of sight, without a taskbar button and without taking the focus.

### Fixes

- `v2pnctl` works in a new terminal after V2pn updated itself to 1.5.0. Only the installer put V2pn's folder on the PATH, so a copy that came by an update had `v2pnctl` in its folder and no terminal found it. The installed V2pn now adds its folder to your user's PATH once, at its next start, the way the installer does; if you take it off again, V2pn leaves it off. Portable copies are left alone.

## 1.5.0

V2pn moves to a working server by itself when the one you use stops answering, sends chosen sites and programs one way whatever the route says, and can be run from a terminal or by an AI assistant. It is safer by default: VPN mode keeps IPv6 inside the tunnel, the cores' control API needs a secret, updates and installs check signatures everywhere, and a provider's tab on the hub can no longer pose as another provider. Subscriptions from panels with a device limit work, and several quiet failures now either recover or say what happened.

<p align="center"><img src="docs/images/changelog/1.5.0-hero.png" width="800" alt="V2pn 1.5.0: the main window connected through Berlin, with the route menu open on its two new rows, Sites that always go one way and Programs that always go directly"></p>

### A working server by itself

<p align="center"><img src="docs/images/changelog/1.5.0-switch.png" width="800" alt="Frankfurt stops answering two checks in a row; the message says V2pn switched to Berlin in the same country, and the map shows Berlin connected. Below, the setting Switch to a working server by itself in Settings, General"></p>

- When the server stops answering two checks in a row, V2pn moves to the quickest working server of the same country and says so: "Frankfurt stopped answering. V2pn switched to Berlin in the same country." Another country is never chosen without asking, and two such switches are at least 10 minutes apart. Settings → General → "Switch to a working server by itself" turns it off.
- A connection that works is checked again every 5 minutes, quietly: nothing changes on screen unless the check fails, so a server that dies in the middle of a session no longer stays "connected".

### V2pn from the command line and from AI assistants

<p align="center"><img src="docs/images/changelog/1.5.0-terminal.png" width="800" alt="A terminal: v2pnctl use --fastest --country DE switches to Berlin and prints the status, v2pnctl servers lists the German servers with their delay, and claude mcp add v2pn -- v2pnctl mcp adds V2pn to Claude Code. Beside it what keeps it safe, below the setting Control from the command line and AI"></p>

- **`v2pnctl`** comes with V2pn: `status`, `servers`, `subs`, `use`, `connect`, `disconnect`, `mode`, `route`, `check`, `diag`, `open`, all with `--json`. If V2pn is not running, it starts in the tray first.
- **`v2pnctl mcp`** is an MCP server for Claude Code, Claude Desktop, Cursor and the like (`claude mcp add v2pn -- v2pnctl mcp`): the assistant can see the status and the servers and switch the server, the mode or the route.
- `v2pnctl` works in any new terminal: the Windows installer puts V2pn's folder on your user's PATH (no administrator rights; the uninstall takes it off), winget declares the command, and Homebrew links it from the app.
- It is off until you turn it on in Settings → General → "Control from the command line and AI", as read only or with control. It talks only to programs of your own Windows user, over a local channel, never over the network; it never shows subscription links, server addresses or keys.
- A change can be made to undo itself: with `--confirm-within 60` (always, for an assistant) V2pn puts the server, the mode, the route or the connection back unless `v2pnctl confirm` comes in time, so an assistant that cut its own network off gets it back. VPN mode never restarts V2pn as administrator without asking on screen, and every command shows a short note in the window.
- **v2pnctl speaks Russian** on a Russian system: help, mistakes in the command line, the status, the server and subscription tables, and V2pn's answers to it. `V2PN_LANG=en` forces English; the MCP server and `--json` stay English.
- On a Mac it is built but not yet tried.

### Sites that always go one way

<p align="center"><img src="docs/images/changelog/1.5.0-rules.png" width="800" alt="The route menu with Sites that always go one way (3 sites) and Programs that always go directly (2 programs); the sites window with gosuslugi.ru and mybank.ru directly and youtube.com through the server, and the programs window with steam.exe and Telegram.exe"></p>

- In the menu under Connect, **Sites that always go one way…** sends a site directly or through the server whatever the chosen way says: your bank directly while everything else goes through the server, or one site through the server in "Only blocked". With or without its subdomains; Cyrillic names work too. A change applies at once, and removing a site puts it back under the route.
- **Programs that always go directly…**, the row under it, does the same for programs in VPN mode: a bank's app, a game or a work program goes past the server whatever the route and the sites say. Add one that is running now (from a list with icons, without system processes) or choose its file (an .exe on Windows, an app on a Mac). In Proxy mode programs decide for themselves whether to use the proxy, so the list changes nothing there, and the window says so. Like the sites, it works with V2pn's three ways, not with your own rule sets. On a Mac with "Legacy TUN protection" turned off, Xray runs the tunnel and may not tell programs apart; the window says so too.

### Safety

<p align="center"><img src="docs/images/changelog/1.5.0-safety.png" width="800" alt="What is safer in 1.5.0: IPv6 in the tunnel, a secret for the cores' API, signatures checked everywhere, cores and rule lists checked against their SHA-256, a spare signing key, device limits, no links in the log. Beside it the Updates window with Get beta versions and Tell V2pn when an update fails"></p>

- **IPv6 stays in the tunnel in VPN mode.** On a network with IPv6 (many mobile and some home providers) the sing-box tunnel, the default one, now takes IPv6 too, as Xray's already did. Before, IPv6 went past the VPN on a Mac and was cut off on Windows.
- **The cores' control API has a secret.** Any program on the computer could switch the core to "direct" with one request (all traffic then went past the server, and the kill switch let it out) or read which sites every program visits. Now the API answers only V2pn, with a new secret on every start.
- **Updates come from the newest signed release of any source**, not from the first that answers, so a source stuck on an old release cannot hold V2pn back. The updater also checks the package against the signed manifest itself, right before it installs, holding it so that nothing can swap it in between.
- **A spare signing key.** V2pn now also trusts a second release key, kept offline, so a lost or stolen key can no longer cut installed copies off from updates.
- **The install commands check the signature** of the release before using it (`install.ps1` on Windows PowerShell 5.1 and 7, `install.sh` with the Mac's own openssl), also from a mirror. The commands on the site and on providers' pages lead straight to GitHub.
- **Cores from the Updates window are checked.** A new Xray, sing-box or mihomo must match the SHA-256 GitHub keeps for that release file before it replaces the one in use. A download cut short or changed on the way is thrown away; before, it became the program that carries all traffic. When GitHub's API does not answer, the core is taken as before and the log says so.
- **The rule lists of the Russian ways get through a blocked GitHub.** runetfreedom's geoip.dat and geosite.dat are checked against the SHA-256 their publisher gives. When the release does not come, or comes changed, they are taken from the release branch on raw.githubusercontent.com, from V2pn's own copy on its server or from jsDelivr, directly or through the connection, and only with a hash the publisher gave. Before, a blocked GitHub left these ways on old lists or none.
- **A provider's tab can no longer be taken over on the hub.** A domain belongs to the provider V2pn signed itself; a tab made on the hub on that domain is left out. A tab's cabinet and support links stay on the provider's own domains or Telegram, and a tab from the hub lasts 60 days after the hub last signed it (the hub signs every day).
- **The log no longer keeps subscription links or tokens**: a subscription that did not parse is logged as its length and a short hash, an address as its host. A subscription larger than 32 MB, or a Clash config that would grow without end, is not read.
- **VPN mode on a Mac writes no scripts for sudo**: the administrator password no longer goes through a file in V2pn's folder.
- The PAC script is served on 127.0.0.1 only. Signing in with a provider no longer sends a computer name someone chose (a Mac is usually named after its owner). A `v2pn://` link to a plain http subscription says the address is not encrypted.
- Kill switch: "Programs only through V2pn" says what it does not close (Windows' own DNS lookups; Claude Code from npm runs as node.exe).
- A whole core config that came with a subscription stays filtered after you move it to another group or to "no group"; before, moving it let it run with its own listeners and API.

### Subscriptions with a device limit

- V2pn sends the device headers panels such as Remnawave count devices by (`x-hwid` and the system and model), as Happ and INCY do. Before, a panel with the device limit on gave V2pn nothing.
- When the plan's device limit is reached, the subscription says so and where to free a slot. The device id is derived from the computer under a V2pn-only salt, so a reinstall takes no new slot.

### Fixes

- A core reload asked for while another runs is no longer lost (a subscription updated in the background could leave the core on old keys).
- The header no longer goes back to the previous server when two refreshes cross.
- Global hotkeys go through Connect and Disconnect: no system proxy over the tunnel in VPN mode, and "clear" disconnects there too.
- Settings are saved even when the window changes them at that moment.
- Two `v2pn://` links clicked quickly both reach V2pn; a link that comes while V2pn asks about another waits its turn.
- "Fastest server" no longer picks from a ping run that was stopped half way, and compares only results from the same half hour: a server whose quick answer came hours ago, maybe on another network, no longer wins over the ones just tested. A server that answered fewer than half of its last checks is passed over with statistics off too.
- An update on a Mac no longer fails for good when a core file is gone right after unpacking: the installed core is kept instead.
- An error nothing else caught is said on screen instead of only in the log.
- Diagnostics: "Report on GitHub…" opens a bug report with the diagnostics already in it; nothing is sent until you submit it.
- Updates → "Tell V2pn when an update fails" (off unless you turn it on): only which version failed to replace which, the system and the step, once per version and step. Nothing about you, your servers or your settings.

### Also

- Updates → **"Get beta versions"** (off unless you turn it on): V2pn also takes the beta of the next version, a few days before everyone else, signed and checked like any release. The release that follows replaces the beta by itself; turned off, V2pn keeps the beta it has until then and never installs one it had downloaded.
- V2pn takes in v2rayN 8.0.1: raw transport with an HTTP header works with Xray again, and the server form says when the chosen core cannot carry a transport (sing-box with XDRIVE, kcp or xhttp) instead of saving a server that will not connect.

## 1.4.2

V2pn feels at home on a Mac: menus of its own in the menu bar, an icon there that tells the state by its shape, Mac keys, a Dock menu and notifications. On every system it is quieter when nothing happens and opens sooner, and buttons are drawn whole again.

<p align="center"><img src="docs/images/changelog/1.4.2-hero.png" width="800" alt="V2pn 1.4.2: the main window on a Mac connected through Frankfurt, in front of the same window on Windows in the light theme"></p>

### V2pn on a Mac

<p align="center"><img src="docs/images/changelog/1.4.2-mac.png" width="800" alt="V2pn on a Mac: the main window with V2pn's own menu bar and its Connection menu open; below, the menu bar icon off, connected and needing attention, the new app icon and the Mac keys"></p>

V2pn now behaves like a Mac app, not like a Windows app that also runs on a Mac.

- **Menu bar.** V2pn has menus of its own: the app menu with About V2pn, Settings… (⌘,) and Check for Updates…, then File, Edit, Connection, Window and Help. Connection holds what the window does: connect or disconnect, the servers by country with your favourites and the ones used last, the mode, the route and the subscriptions. Before, the menu bar had "About Avalonia" and Quit, in English whatever the language.
- **The icon in the menu bar** is a one-colour picture that macOS paints to suit a light or a dark bar. The state is told by its shape: an outline when V2pn is off, solid when connected, solid with a dot when the connection needs attention. Its menu has the same submenus: servers, mode, route, subscriptions.
- **About V2pn** is the system's About panel: the version, the versions of the installed cores (Xray, sing-box), and links to the website, the guides, the source and the licence.
- **Keys.** ⌘ wherever Windows has Ctrl, and the menus show ⌘. ⌘W closes the window and V2pn stays in the menu bar, ⌘Q quits, ⌘N adds a subscription, ⌘M minimizes, and ⌘0 goes from the settings or an editor back to the main window. The Edit menu copies, pastes and undoes in every field.
- **The app icon** is V2pn's own: the white fork on a red tile, in the shape and size of a Mac icon. Until now the Mac build carried an older picture.
- **Dock menu**: connect or disconnect, and the servers used last.
- **Notifications** when the connection is lost, or comes back after a loss, while V2pn is not the app in front.
- **Start with the system**: System Settings → Login Items lists the entry as V2pn, not as "sh". An entry made by an earlier version is rewritten the next time V2pn starts. Only the installed app writes it.
- **Settings**: "Hide to the tray on close" is gone on a Mac, where closing the window always leaves V2pn in the menu bar; the other rows say "menu bar", not "tray". The Kill switch page says what it covers on a Mac: proxy mode. Holding the internet closed in VPN mode is still Windows only.

### Lighter and quicker

<p align="center"><img src="docs/images/changelog/1.4.2-speed.png" width="800" alt="1.4.0 against 1.4.2 on one Windows computer with a thousand servers: the processor with the window open and nothing happening falls from 1.8 to 0.55 percent of a core, the window is ready after 1.43 s instead of 1.65 s, and the world map is drawn by 3 shapes instead of about 600"></p>

- **Quieter when nothing happens.** With the window open and V2pn idle, it used to redraw the whole window every second and a half to give the ping bar the colour it already had. It now uses less than a third of the processor time it did: 0.55 % of a core instead of 1.8 % on our test computer.
- **Animations run only while you can see them.** A busy spinner hidden in the walkthrough kept V2pn waking 60 times a second, minimized too, and the map's waves would have done the same after a connection change while V2pn sat in the tray.
- **Opens about 0.2 s sooner** with a thousand servers: the world map is three drawings instead of 600 separate shapes, and finding the city in a server's name no longer builds a large search table at start. The map looks exactly as before.
- While the window is minimized and V2pn is connected, the speed graph no longer redraws every second; it catches up when you open the window.

### Looks

<p align="center"><img src="docs/images/changelog/1.4.2-buttons.png" width="800" alt="The search field, the add button and the tabs in the light theme: in 1.4.0 the add button's outline and shadow are cut along its straight edges, in 1.4.2 they are whole"></p>

- **Buttons no longer look like two buttons.** The outline and the shadow of buttons, list rows and tabs were cut off along their straight edges and showed only in the corners, as if a squarer button sat under each one; the focus ring of a button or a field was cut the same way. They are whole now, in the light theme, where it showed most, and in the dark one.
- **On a Mac the close, minimize and zoom buttons sit in the middle of V2pn's title bar**, on one line with the menu button and the name, and stay there when the window is resized or its title changes. In full screen the menu button moves to the edge.
- The "Countries" header keeps its whole title and the count: the sort button beside the ping button is its icon alone, with the order in its tooltip. Before, the title was cut in the middle of a letter.
- In the rule sets window "Add a program" moves to a second line instead of being cut off.
- On a Mac, shortcuts in the window's menus are written the Mac way (⇧⌘R, not ⇧+⌘+R); the Appearance page says "System" and "System font" instead of naming Windows and Segoe UI, and shows which theme mode is chosen before one has been saved; "Motion: as in the system" follows Accessibility → Reduce motion.

## 1.4.0

V2pn can now hold the internet closed when the connection drops, and keep the programs you choose, such as Claude, from ever going out past it. It tells you what Russian filtering blocks on your network and tries ways around it. Windows gets an installer of its own, the map zooms to the country and pins the city, and the windows V2pn took over from v2rayN (rule sets, subscriptions, connections, proxies, the log and the settings) now look and read like the rest of V2pn.

<p align="center"><img src="docs/images/changelog/1.4.0-hero.png" width="800" alt="V2pn 1.4.0: the main window connected through Frankfurt, the Blocking bypass window and a partner tab drawn as a sticker book"></p>

### Kill switch

<p align="center"><img src="docs/images/changelog/1.4.0-kill-switch.png" width="800" alt="Settings, Kill switch: the switch that keeps the internet closed when the connection drops, and the list of programs that only ever go out through V2pn, with claude.exe in it. Beside them the status goes from VPN connected to Internet blocked and back"></p>

Settings → Kill switch. Off by default; while it is off, a connection that cannot be brought back switches V2pn off and the internet goes on directly, as before.

- With it on, a dropped connection keeps the internet closed until V2pn reconnects or you press Disconnect, so nothing goes out past the VPN. The status reads "Internet blocked", and its tooltip says how to open the internet again.
- In VPN mode Windows itself lets out only V2pn, its cores and the tunnel, from the moment you connect, so nothing slips out while the tunnel comes up or the core restarts either. DNS outside the tunnel is blocked; the local network (printers, the router's page) can stay open. The block is lifted the moment V2pn exits, even if it crashes, so it never leaves a computer without internet behind it.
- In proxy mode the system proxy stays on V2pn with no connection behind it: programs that use the system proxy get nothing instead of a direct connection. Programs that ignore the system proxy are covered only by VPN mode.
- **Programs only through V2pn.** On the same page, list programs (or press "Add Claude") that must never go out past V2pn. They reach the internet only through V2pn's proxy or its tunnel and are cut off at all other times: with V2pn disconnected, closed or not started, so Claude never sees your real address. Programs are matched by file name, so every copy and every version counts. Saving asks Windows for administrator rights once; removing V2pn takes the block away again. Claude Code ignores the system proxy, so in proxy mode it needs HTTPS_PROXY set to V2pn's port; VPN mode needs nothing.

### Blocking bypass

<p align="center"><img src="docs/images/changelog/1.4.0-blocking-bypass.png" width="800" alt="The Blocking bypass window with the network check, and what the check tells apart: the whole internet down, a whitelist, a blocked server address, downloads that freeze after 16 KB, cut QUIC. Below, the TLS handshake split into pieces"></p>

For connections that Russian filtering blocks. It is off until you turn it on in Settings → Blocking bypass; while it is off, V2pn connects exactly as before.

- **Check the network** (☰ → Blocking bypass, or the button under "Server not responding") says in one sentence what is blocked: the whole internet, a whitelist (only Russian sites open), the server's address, downloads that freeze after the first ~16 KB, or the connection itself. It also says when QUIC (UDP) is cut, so Hysteria2, TUIC and WireGuard servers will not work on that network. In VPN mode only the connection is checked: direct checks would go through the tunnel.
- **Find a way**: V2pn tries splitting the server's TLS handshake in a few ways, one at a time with pauses, and keeps the one that works. A way is kept for the network it was found on, so home Wi-Fi and a phone's hotspot each get their own. With automatic search on, this happens by itself when a server stops answering or a large download stops, but only when the network check points at the connection, not at a whitelist or a dead network.
- **Whitelists**: "Connect via a server in Russia" picks the fastest of your servers entered in Russia (by country, or by names like "🇷🇺 →", "белые списки", "LTE"). "Chain through my server in Russia" joins your own Russian server and the selected one into a chain, saved as a server of its own.
- **This server's settings** names what makes the selected server easy to block: REALITY over plain TCP, the name of a big foreign site, a port other than 443, no TLS, plain WireGuard or Shadowsocks, UDP, ECH.
- **Careful connections** (on by default under the bypass): ping tests go a dozen servers at a time, never two entries of one address together, with longer pauses; the core uses a browser's TLS fingerprint where the link left none, and XHTTP's connection reuse is written out.
- **Split the handshake of direct sites** (off by default): for sites that open past the VPN but are slowed down by the filter.
- Rule lists that fail to download try once more the other way, directly or through the connection.

### An installer for Windows

<p align="center"><img src="docs/images/changelog/1.4.0-installer.png" width="800" alt="V2pn's setup window: the map of Europe on the left, Install on the right, and behind it the same window copying files with lines spreading from the pin"></p>

- Windows gets `V2pn-windows-x64-setup.exe` (and `-arm64-setup.exe`) instead of a zip to unpack: a window of V2pn's own, with the map of Europe on the left and one button on the right. It installs V2pn for your Windows user without administrator rights, adds it to the Start menu and, if you leave the box ticked, to the desktop, offers to take your servers from v2rayN, and shows the files going in with lines spreading from the pin on the map.
- If V2pn is running, the window asks you to quit it from the tray, so that the system proxy is put back, and goes on by itself once you have. An update keeps the cores V2pn already has; an older version is installed only if you say so.
- V2pn appears in "Installed apps", with the version it last updated itself to. Removing it opens the same window, which asks whether to keep your servers and settings for the next install.
- Inside is Inno Setup doing the work, hidden. The zip stays for a portable copy.

### V2pn's look in every window

<p align="center"><img src="docs/images/changelog/1.4.0-windows.png" width="800" alt="Four redrawn windows: rule sets as a list beside the chosen set, subscriptions as a list beside the chosen subscription, live connections as rows, and proxy groups beside their proxies"></p>

The windows that still came from v2rayN now look and read like the rest of V2pn: a list on the left, the chosen item beside it, and no window opening on top of another.

- **Rule sets**: the sets on the left, with the one in use marked, then the programs on their own server and how sites are matched. The chosen set shows its name to edit in place, "Use this set" or "In use", a menu to duplicate it, copy its rules, import or delete, and its rules as rows: what each does and what it catches, with a menu to move, turn off, copy or delete it. A rule opens below the list with Save and Cancel; everything else is saved at once. The windows for one set and one rule are gone.
- **Subscriptions**: the list on the left (the name, the link or "servers added by hand", a dot when it is included in updates) and the chosen subscription's form beside it. "New subscription" opens an empty form in the same place; Share and Delete sit at the top, and leaving unsaved changes asks first.
- **Connections**: each live connection is a row: the address, the rule and the chain under it, the app, the type and the time, with sorting and a close button on the row. The count, auto refresh and "Close all" sit above the list.
- **Proxies**: the groups in a list beside the chosen group's proxies, a ping pill that tests one, "Use" for groups you pick by hand, the order as chips, and the mode in plain words: by rules, all via proxy, direct.
- **Log**: a field that filters the lines, Copy all and Clear as labelled buttons, and an empty log that says who writes there.
- About eighty rows of Settings, the dialogs, the editors, the tray and the main menu speak V2pn's words instead of v2rayN's, with a short hint where a name says little. Pickers call their empty choice "Not set" instead of showing a blank box, check-box cards became toggle chips, and questions read as a headline with a badge.

### The map

<p align="center"><img src="docs/images/changelog/1.4.0-map.png" width="800" alt="The map connected through Amsterdam, Frankfurt and Almaty: it zooms close in on the Netherlands, a step back for Germany and far out for Kazakhstan, with the pin in the city and its ping beside it"></p>

- The zoom follows the size of the country instead of one slice for all: a small country fills the view, a large one fits in it.
- The pin stands in the server's city, taken from its name or the last My IP lookup, with the flag, the city and the ping beside it. "EU" servers get a pin over Europe.
- Server dots take the colour of their best ping; dots that would overlap merge into one with a count.
- The map has no edge: it repeats left and right, and a flight to another server takes the short way round and zooms out in the middle.
- While V2pn is off, the pin no longer sits red on the chosen server: it stands over your own city when a lookup found it, otherwise a quiet ring.

### A calmer Home tab

<p align="center"><img src="docs/images/changelog/1.4.0-home.png" width="800" alt="The Home tab: Quick connect with the fastest server, one favorite and two recent servers"></p>

- Home shows "Quick connect" with the fastest server, then your favorites and recent servers, each only when it has something. A server is listed once.
- The list of the quickest servers and the statistics are off by default; turn them on in Appearance or by right-clicking the list. The empty-favorites hint and "Browse countries" are gone: the star next to every server and the Countries tab do the same.

### Partner layouts

<p align="center"><img src="docs/images/changelog/1.4.0-sticker-book.png" width="800" alt="A demo partner's tab as a sticker book: the partner's logo and caption, Connect as a die-cut sticker, buttons as stickers and servers as hero cards with their ping"></p>

- A partner's theme can ask for a layout of V2pn's own instead of the sidebar and the map. The first is the sticker book: the partner's picture full height, a meme caption over V2pn's usual state, Connect as a die-cut sticker, the partner's buttons as stickers and the servers as hero cards with a brass plate, two rows at most with the rest behind a "+N" card. It is drawn at night whatever the app's theme, and "V2pn's usual look" at its bottom brings the sidebar and the map back for that tab.

### Partners made on the site

<p align="center"><img src="docs/images/changelog/1.4.0-partners.png" width="800" alt="Four steps: a provider signs up with a login and a password, fills in one form beside V2pn's live window, the tab goes live on save with one link for the bot, and V2pn adds the subscription and the look in one go"></p>

- A provider makes its partner tab on v2pn.angleford.co with a login and a password, and it goes live as soon as it is saved. People get it with one link from the provider's bot: V2pn adds the subscription and the partner's look in one go.
- A partner's own routing rules work once a moderator on the site approves them; V2pn takes them only in the exact form approved. Transport and core settings still need V2pn's own review.

### Also in 1.4.0

<p align="center"><img src="docs/images/changelog/1.4.0-more.png" width="800" alt="The server form with the XDRIVE transport and its cloud preset, and the question a v2pn:// link asks, with the subscription shown as a card"></p>

- V2pn takes in v2rayN's latest changes after 7.25.6. The server form gets the XDRIVE transport (traffic through Google Drive or S3 storage) with plain hints and a preset for the usual clouds.
- Fingerprint and ALPN take values outside the list: a link with an ALPN such as "h3,h2" or an unusual fingerprint no longer shows an empty box that saving would write back.
- A v2pn:// link shows the subscription it adds as a card in its question: the name and the address it comes from.
- The line under the country is one short line: the server's name without the country repeated, and the protocol once, only when the name does not already say it. The line "For apps that use the system proxy" under the status is gone; the status's tooltip still says it.

## 1.3.0

V2pn now says "connected" only when it has checked that your connection works, and when something breaks it tells you what and offers the way out: another server, another country, a port, a retry. You can connect right after adding a subscription, a subscription tells you why it didn't update, and a provider you came from gets its own tab in the title bar instead of changing V2pn's look.

<p align="center"><img src="docs/images/changelog/1.3.0-import.png" width="480" alt="The walkthrough after a subscription is added: three servers ready, the selected server, the mode and the route, and Connect"></p>

<p align="center"><img src="docs/images/changelog/1.3.0-recovery.png" width="800" alt="The main window when the selected server does not answer: the pill says Server not responding, with Check again, Find a working server and Copy diagnostics under it"></p>

### Tabs in the title bar

V2pn no longer changes its look by the server you pick. If you came to V2pn from a provider that works with it, that provider gets a tab in the title bar. Everyone else sees V2pn as before.

- The title bar has two tabs, as in a browser: **V2pn** and the provider's, with its mark and name. Without a provider there are no tabs.
- The provider's tab shows its colour and background, your plan with the days left, devices and traffic, its buttons, and only its servers. Its sign-in, hidden servers, locked settings, routes and connection settings work only there and only for its subscriptions.
- The V2pn tab is plain V2pn: all your servers, the provider's too, and nothing else from it.
- A click switches tabs at once, and V2pn opens on the tab you left. Ctrl+Tab and Ctrl+Shift+Tab go through them (on a Mac also ⌘⇧] and ⌘⇧[). In the mini window the provider's tab shows only its mark.
- Switching tabs does not touch the connection. A provider's connection settings apply from the next connect. Leaving its tab takes its routing mode out of the menu; if that mode was on, "Everything through VPN" takes its place.

### How you get a provider's tab

- Press the provider's V2pn button in its bot or on its site. It opens the provider's page on v2pn.angleford.co, and "Open in V2pn" there adds the subscription and opens the tab. If you already have that subscription, the tab just opens. Pasting the page's address into V2pn works too.
- Or sign in with the provider by code: "Sign in with a provider" in the + menu, or "I have a subscription from a provider" at first start.
- Pasting a provider's subscription link by hand adds an ordinary subscription, with no tab.
- The tab goes when you delete your last subscription from that provider. If the provider leaves V2pn or its term ends, the tab closes with a note and the V2pn tab opens. Your servers keep working.
- V2pn downloads anything about providers only if you came from one, or while "Sign in with a provider" is open. It deletes the provider files 1.2.1 kept.
- V2pn 1.2.1 and older drop a provider's look at their next check.

### One V2pn for everyone

- There are no separate builds of V2pn for providers any more, and no provider option in the install command. Everyone installs the same V2pn.
- If you installed a provider's build earlier, you keep its tab.
- Providers now apply and design their tab on V2pn's site, v2pn.angleford.co. If the site does not open, V2pn keeps what it already has.

### Updates

- V2pn asks v2pn.angleford.co for updates first, which sends it on to GitHub. If the site does not answer within a few seconds, V2pn goes to GitHub directly. Every update is still checked against V2pn's signature, wherever it comes from.

### "Connected" means checked

- The window, the mini window and the tray say the same thing, and say "connected" only after V2pn has checked the connection you have now: "Proxy connected", "VPN connected" or "Local proxy on port N". In system-proxy mode a line under it says it is for apps that use the system proxy.
- The check goes through the selected server even when your rules would send the check site direct, so a dead server can no longer look alive.
- When the check site doesn't answer, V2pn tries a second site. If that one answers, the connection works; if neither does, it says "Server not responding". HTTP errors, redirects and timeouts each have their own words and "Check again".
- A result for the server you just left no longer lands on the one you picked.

### First connection

- After you add a link or a subscription, the same screen shows how many servers came, the server, the mode and the route, with Connect. "Change mode and route" is there if you want it.
- An empty subscription or a link that isn't one says so right there.

### When a server stops working

- "Find a working server" checks the other servers of the same country first. If none answers, it offers the subscription's other countries, and before switching it tells you the country changes.
- After the computer wakes or the network changes (Wi-Fi to a hotspot, a cable back), V2pn checks the connection again. Your server, mode and route stay, and a connection you switched off stays off.

### Problems with a way out

- When another program holds V2pn's local port, "Change port" opens Settings right at it.
- When VPN mode didn't get administrator rights, you can ask again or connect as a proxy.
- When the reason isn't known, V2pn shows the core's own words and the log instead of guessing.
- "Copy diagnostics" (Help menu, and next to any problem) shows a report for support in full before copying it: versions, system, mode, states and error codes, with no links, keys, server addresses or names.

### Subscriptions

- Each subscription says how its last update ended: the provider's site didn't answer, sent no servers, or sent something that isn't a subscription, and when your saved servers came. They keep working after a failed update. This now also holds for scheduled updates, which looked fresh even when they failed.
- When the provider reports your subscription expired or out of traffic, a note next to Connect says so, with "Update subscription" and the provider's page.
- A provider's site that stops answering ends an update in about a minute and a half instead of four.

### Your own server list

- Update subscriptions, DNS and Settings moved from the map to the foot of the server list.
- Appearance has a section for the list: tabs with icons, names or both, on top or at the bottom; the tab the window opens on; flags and the second line under each server on or off.
- The buttons can sit at the bottom, on top or nowhere, side by side, one under another or as icons, and each of them can be turned off.
- The Home tab is yours to arrange: turn its sections on and off, put them in any order, and pick how many favorites, recent and fastest servers it shows.
- All of it is also right in the list. Right-click the tabs, the buttons, a section's title or an empty spot for its settings. Drag the buttons or the tabs to change their order, or to the other end of the list to move them there; drag a section's title to move the section. "Reset the list" in the same menu puts it all back.

## 1.2.1

A provider's look is now one look that follows the server you pick, a partner provider can sign you in with a code from its Telegram bot, and the server list gets a Home tab with the fastest server on top and statistics you can turn on.

### A provider's look, simpler

A provider's look is now one look, Accent, and it follows the server you pick: while one of the provider's servers is selected, V2pn wears its brand; pick another server and plain V2pn is back. Neon, the Pass, the look switcher (the title bar, the tray, Ctrl+1…9, the Appearance page), the circle reveal and the intro are gone.

- Accent keeps V2pn's own window: the provider's logo beside V2pn's in the title bar, Connect in its colour, its subscription card in the sidebar with your plan, the days left, devices, traffic, its offer and "Renew" and "Support" links, and its buttons under the connect panel.
- When the provider has a background, the look becomes Scene: the background takes the world map's place, and your plan stands on it. Text on it always reads, in light and dark.
- What says whether you are protected keeps V2pn's own colours, whatever the provider's.

### Partners come from V2pn

V2pn's owner now keeps every partner's look in V2pn's repository and publishes it with V2pn's releases, signed with V2pn's partner key. A provider no longer needs keys, certificates or its own hosting; it sends its logos and colours to the owner.

- A subscription belongs to a partner when its address is on the partner's domains. The provider's site no longer has to send anything for it.
- V2pn checks the list of partners when it starts and every few hours, and downloads a partner's look only when you have its subscription. Everything is checked before use; anything that does not check out is not used, and the last good look stays.
- A partner taken off the list, or whose term ends, loses its look at your next check, with a note. Your servers work as before either way.
- The theme builder is gone. A provider now puts its look together on a web page beside the provider guide ("Build your look"): it sees V2pn's window wear it, in Accent and Scene, light and dark, at every window size, with the same notes the owner's check gives, and downloads the files to send.
- A partner can send its people to a download page of its own: its logo and colours, V2pn for Windows and macOS (the visitor's system first), and the three steps to get its subscription into V2pn. Configra's is the first.

### Sign in with your provider

- A partner provider can let you sign in by code instead of copying a link: "I have a subscription from a provider" in the first-start walkthrough, or "Sign in with a provider" in the + menu. V2pn shows a QR code and six digits; you confirm in the provider's Telegram bot, and V2pn adds your subscription, updates it and selects its first server. Configra is the first.

### The server list: a home tab, list order and statistics

- The first tab is now **Home**. On top, **Fastest server**: if the last ping test is older than half an hour, a click first retests the servers that were quickest, your favorites and recent ones (seconds, not the minute a big subscription takes), and then connects to the winner. The row says when it will retest.
- **Favorites** show the first five; "Show all favorites" opens the rest. Below them: **Recent**, the five **fastest** servers right now, and **Statistics**.
- **Statistics** are off until you turn them on, and stay on this computer. They count the time spent on each server, the connections and how often each server answers ping tests and connection checks. "All statistics" shows connected time per day for two weeks, the servers you use most, the servers that answer most often, and your countries. They can be cleared or turned off there.
- With statistics on, "Fastest server" passes over a server that failed most of its tests, even when its last answer was quick.
- **List order.** The Countries header has a button to sort countries by name, by ping or by use; server lists (a subscription, search results) have the same choice, by ping by default; until you pick one, a subscription keeps its own order (the one you set for it, else the provider's, else fastest first). Servers that didn't answer now sit below the untested ones instead of mixed with them.

## 1.1.1

A release about speed. On Windows V2pn opens twice as fast and stays quiet after it starts; everywhere it updates big subscriptions in a fraction of the time. Nothing in the window changes, and your servers, settings and look stay as they are.

<p align="center"><img src="docs/images/changelog/1.1.1-speed.svg" width="800" alt="V2pn 1.1.1 against 1.1.0: the window appears after 1.6 s instead of 3.0 s; processor time in the first 90 s falls from 9.1 s to 2.2 s; updating a subscription of 1000 servers takes 1.3 s of processor time instead of 6.2 s"></p>

### Opens twice as fast on Windows

With a thousand servers the window now appears after about 1.6 s instead of 3. The Windows app comes precompiled, so the interface no longer has to be compiled every time it starts, and the log, the server table and the Clash pages are built the first time you open them instead of at every start.

### Quiet after it starts

On Windows, V2pn used to look through your Downloads, Desktop, Documents, Program Files and home folder for other VPN apps every time it started, even when you had moved your servers long ago. On a computer with many folders that took up to ten seconds of processor time in the background. Now it looks only when it can offer you something: on the first-run card, in the walkthrough and in "Move from another app". The search itself is about five times faster and finds the same apps.

In the first minute and a half after start, V2pn now keeps the processor busy for 2.2 s instead of 9.1 s.

### Big subscriptions update faster

Updating a subscription wrote every server that stayed in it to disk on its own: two thousand writes for a thousand servers. It is one write now, and an update takes about a fifth of the processor time it did. Every server keeps its ping, star and place in "Recent", as before.

### Smaller things

- Testing the ping of all servers no longer makes the window stop responding for a moment while the test starts.
- With V2pn switched off, update checks no longer wait five seconds for a proxy that isn't running before they go direct.
- V2pn uses 15–30 MB less memory. On Windows, Chinese, Japanese and Korean server names are drawn with Windows' own fonts instead of a 10 MB font V2pn loaded at every start.

### The price

On Windows the app is about 12 MB larger: precompiled code takes more room. The update V2pn downloads by itself is 76 MB instead of 64, the full x64 download 157 MB instead of 144.

## 1.1.0

### Provider looks

A provider can now dress V2pn in its own look. The first is Configra.

- A provider's site or bot can open V2pn with a `v2pn://add` link, on Windows and on macOS. V2pn always asks before adding the subscription, and says when the provider is a confirmed V2pn partner. A link to a subscription you already have only says so. Happ, v2RayTun and Hiddify add links work the same way.
- When the provider is a V2pn partner, V2pn checks its signature and offers its look once: open it or stay in plain V2pn. Switch any time from the name in the title bar, the tray menu, Ctrl+1…9 or the Appearance page; the new look opens as a circle from where you clicked. The connection, settings and servers stay as they are.
- V2pn draws two looks in the provider's colours. Neon is one column like a VPN app on a phone: the provider at the top with Proxy or VPN, one big round Connect button in a glowing ring of its colours (or a row with the server and a switch), the server, the state and what goes through the VPN under it, and at the bottom one sheet: your plan and the days left, the traffic, the provider's offer, then one list with its buttons first and its servers after. It is made for the mini window and opens there the first time when the provider asks; a wider window puts the card beside the column. The Pass is plain V2pn with the provider's card over the status card, like a bank card in Wallet: its logo, your plan and devices, the days left in big type, the traffic, and links to renew and to its cabinet. Configra gets the same two looks.
- Both looks fit every window size, down to the mini window, in light and dark, and have every control: the server list, Proxy or VPN, what goes through the VPN, ping, update and "+". Text in a look always reads well, whatever colours or picture the provider picks.
- On the Appearance page you pick the look, and for Neon light or dark and the provider's colour or one of V2pn's. Neon starts dark; dialogs, menus and settings follow it, and every text in it is checked to read well. The Pass keeps your appearance of plain V2pn; what you set for Neon stays with Neon.
- The look starts with the provider's servers and shows its subscription: traffic, the term, its note, its cabinet and support, and, when the provider shares them, your plan, devices and how many of its servers work by its own checks. When you are connected through another provider's server, the look says so and offers the provider's fastest one.
- A partner's subscription shows its mark in the list, and the subscription window says whether its look is confirmed and until when.
- A provider's look goes away with its last subscription, when the provider stops offering it, when its confirmation runs out or when V2pn withdraws it; V2pn says why and opens plain V2pn.
- The provider does not see your traffic, gets nothing about your device, and cannot change what the connection state says.

### What your provider sets for its subscription

Many providers already set up their subscriptions for Happ, INCY and v2RayTun. V2pn now understands the same settings, so they work in V2pn without any change on the provider's side.

- A provider's banner shows under its subscription in the list, above its servers and in the subscription window: a short note in green, blue or red (V2pn's own colours) with a button such as "Buy" or "More".
- When a subscription ends within three days, or has ended, the banner reminds you instead, with a "Renew" button that leads to the provider's renewal page or its site. The provider can word the reminder itself or turn it off.
- An announcement with a link gets a "More" button.
- A provider can ask V2pn to connect when it starts: to the last server you used, the fastest one or a random one. This happens only when V2pn starts switched off; if you left it connected, it connects as before. A message says where it connected and why. In the subscription window, "Connect at start" → "I'll choose myself" turns it off for that subscription.
- A provider can set the order of its servers (fastest first, by name, or as it sends them), and ask V2pn to update the subscription and test its servers when it starts. The subscription window shows what the provider asked for, and "Server order" lets you pick your own.
- A provider whose V2pn partner certificate covers a new address can move its subscription there; the log says so. Other subscriptions can't move themselves: otherwise anyone answering on the old address could take the subscription away.
- Links from these settings open only if they are https or Telegram.
- When downloading a subscription, V2pn now adds its own name after v2rayN's in the User-Agent, so a provider can answer V2pn with its own settings.

### Your provider's buttons and servers

A V2pn partner can now describe its servers and add a few buttons of its own. What each button does is V2pn's: the provider only names it.

- Up to four buttons such as "Fastest", "Most stable", "For YouTube" or "Renew" sit under Connect while you use one of the provider's servers, and in every look of the provider, at every window size. A connect button tests the servers first and then says where it connected and why: "Germany 2: the fastest", "Netherlands: by Kestrel's check".
- "Most stable" remembers V2pn's last ten checks of each server and takes the one that answered most often and most evenly. "For YouTube" asks the provider which server suits YouTube now and falls back to the fastest suitable one when the provider does not answer.
- Other buttons open the provider's cabinet, renewal page, support or a page on its site, update the subscription, show a short note from the provider, or check whether YouTube, Telegram and ChatGPT open through the connection.
- The provider's servers come in its groups, with their city, what they are for (YouTube, games, mobile internet, whitelists and so on) and a short note. A server the provider hides is not listed.
- The subscription window says what the provider may do: its look, plan details, its own buttons, closed settings.

### Closed settings

A provider that V2pn has checked by hand can close the settings of its subscription, as in Happ and INCY, to keep its servers from being copied.

- The servers' addresses are hidden, and they cannot be edited, shared, copied as links, shown as QR codes, exported or put into a backup. The subscription's link cannot be changed, and the provider can hide it too.
- You can always connect, pick any of its servers, delete the subscription, go back to plain V2pn and use your own servers and routing.
- The subscription says "Settings closed by <provider>", so it never looks like V2pn broke. From any other subscription these settings do nothing.

### Your provider's routes and connection settings

A provider can now offer its own routes and tune how V2pn connects to its servers. V2pn uses each of these only after reading the exact file by hand; if the provider changes it later, V2pn stops using it until it is checked again.

- "What goes through the VPN" gets one more mode, "<provider> routes", while you use one of its servers: for example YouTube, Telegram and AI through the VPN, banks direct. V2pn tells you once that the mode is there; it never switches to it by itself. Your local network always stays direct.
- The provider's fragmentation (and noise on mKCP and Hysteria servers) is used for its servers only, in place of your own fragment setting for them. Your other connections don't change.
- A provider can add its own relay or extra servers, balance between them and send some sites to them, for its servers only. All of it passes the same filter as configs from subscriptions: nothing listens on your network, writes files or reaches your computer from outside.
- The subscription window lists what V2pn checked and whether each part is used, turned off by you, or changed after the check and not used. "<provider> connection settings" turns the fragmentation and the extra servers off for that subscription.
- When the provider's subscription is deleted or its confirmation ends, its routes go too, and V2pn switches to "Everything through VPN" if they were on.

### For providers: the theme builder

With developer mode on (About → updates), the ☰ menu has "Theme builder". A provider puts its theme together there without writing JSON, before it has a certificate.

- A short form: name and id, one to three colours, the two looks as small pictures (a click picks the one the pack opens in), Neon's Connect button and window, the Pass card's background (the brand colour, a gradient or a picture), the pictures and the buttons. A picture that does not fit its place is refused at once, and the place says why.
- On the right, the real look draws it on made-up data: Neon, or the Pass card when the pack opens in the Pass, mini, medium or wide, light or dark, with what V2pn changed so text reads and what it leaves out.
- It opens and saves a pack folder, signs it with the provider's key the same way `tools/partner.cs pack` does, and writes the certificate request. The key can be made there too.
- An older pack opens too: the builder lists the fields V2pn no longer uses and leaves them out when it saves.
- "Show in V2pn" dresses the running app in the unsigned theme. The title bar marks it "Preview" and takes it away; nothing of it is kept, and it is gone after a restart.
- A long state in a look's pill now ends in "…" instead of being cut off.

### First start

A new install now walks you through the setup in five steps: the language (English or Russian), your servers, what goes through the VPN, Proxy or VPN mode, and a summary with a Connect button. Each step can be changed later in the same place on the main screen, and "Skip" is always there.

- The language can be picked right away. A new install no longer has to start in English and be switched in Appearance.
- The servers step shows the download as it goes: how many servers have arrived, and when they are ready.
- The summary shows which server Connect will use, and every choice has a "Change" link.

### Moving from other apps

On the first start V2pn looks for other VPN apps on the computer and offers to bring their subscriptions and servers over: Clash Verge, Clash Party (Mihomo Party), Clash Nyanpasu, Clash for Windows, FlClash, NekoRay and NekoBox, Throne, Hiddify, v2RayTun, Karing, GUI.for.Clash and GUI.for.SingBox, and v2rayN as before. With several apps found, the card lists them with ticks; one button moves all that are ticked.

- Subscriptions come over with the names you gave them and download right away. Servers you added by hand come over as they are.
- The other apps are only read: they keep working as they did.
- A server V2pn already has, or a subscription it already has, is not added twice.
- Kinds of servers V2pn cannot run (plain HTTP proxies, shadow-tls, h2) stay behind, and the message says how many.
- Routing rules of other apps don't come over; V2pn's own modes cover what they are usually for.
- The same is in the menu any time: Tools → "Move from another app". A portable copy the search missed (NekoRay or Throne unpacked somewhere unusual) is found with "Choose the app's folder…".
- Happ keeps its servers encrypted, so V2pn can't read them. The menu shows Happ with a hint: copy the subscription link in Happ and paste it into V2pn.
- A subscription that answers only in Clash format now becomes a list of servers, each on the map, instead of one opaque Clash profile.

### Interface

- The "What goes through the VPN" menu is redone. It has the same dark surface as the bar it opens from instead of a light grey one. Each mode has its own icon, and a radio button shows which one is on. The ad blocker and your own rules line up under the modes, and "Routing settings" became a link at the bottom. The modes on the first-run card look the same.
- Other pop-up panels (pickers in the server window, the theme and backup menus) use the same dark surface too.

### Safety

- Some subscriptions send a whole Xray, sing-box or Clash config instead of server links. Such a config could open your computer to the local network as a proxy, write files to your disk, read your files or let the server connect back to you. V2pn now runs it only after taking all of that out: the servers and the routing to them stay, and its local ports listen on this computer only. The log says what was taken out. Configs you import from your own files run as before.
- A whole config for a core other than Xray, sing-box and Clash is no longer run from a subscription; V2pn says so and suggests asking the provider for server links.

## 1.0.3

### Fixes

- The ⋮ button of a subscription opens its menu again. A click in its middle used to land on the hidden arrow under it and open the subscription instead. The lower edge of the update and + buttons above the subscriptions answers clicks again too.
- A subscription whose site doesn't open directly is fetched through the running VPN. Until now a new subscription, ↻ and "Update all" went direct only, so a blocked or slow provider site sometimes ended in "update failed", while the scheduled updates went through the VPN and worked.
- A new subscription is no longer fetched twice at once (on adding, and by the twice-a-day schedule in the same minute), so the two downloads can't mix up its server list.

## 1.0.2

### A window of any size

The main window can now be made as small as 360 px wide, and its layout follows the width by itself:

- **Wide** (from about 1000 px): as before, the server list beside the map, the tiles on the right and the statistics at the bottom.
- **Medium:** the tiles step aside (Update subscriptions and Settings stay in the ☰ menu), and the statistics card drops the speed graph so its numbers keep their whole text.
- **Narrow, a mini window** (below about 800 px): one column. On top are the protection state, the server, Connect, the mode and the route, with the route on its own line; under them is the server list. Make the window short and the list goes away too, leaving only the state and Connect.

The button next to the window controls (arrows in, arrows out) switches between the mini window and the last full size in one click; it is also in the ☰ menu. V2pn reopens at the size it was left at. Updates, backup and the QR code are wider than the mini window, so the full window opens for them and the mini one comes back when they close.

### Server groups and chains, redone

- The group and chain window is one page instead of three tabs of tables. The servers you add are rows with their flag, name and ping, and each row has its own **up**, **down** and **remove** buttons; the order used to hide behind a right click. A chain numbers its servers and says which way traffic goes: your computer connects to the top one, sites see the bottom one.
- A group can still take every server of a subscription; the window now says how many that is. A new group starts with "Don't take" chosen, so a group with no servers at all can't be saved.
- **Choosing servers** looks like the main list: flags, readable names, the ping, the subscription. Tick boxes instead of Ctrl-clicks, the ticks survive a search or a switch to another subscription, the search works as you type, and servers already in the group (and the group itself) aren't offered. Picking one server for a routing rule or for programs on their own server works the same way, without the boxes; a double click chooses at once.

### Also in this version

- The install commands show what they do: which version comes from where and goes into which folder, a download bar with the speed and the time left, the SHA-256 check against the release, and what was installed. If something goes wrong, they say what and that nothing was installed.

## 1.0.1

### Programs on their own server

<p><img src="docs/images/features/rulesets.png" width="760" alt="Your rule sets: programs on their own server, with Add Claude"></p>

In the **Your rule sets** window you can name programs and sites that always go through one server or one group of servers, whatever server is turned on and whatever rule set is in use. **Add Claude** fills in the Claude app, Claude Code and Claude's sites; you only pick a group or create one right there. If the server or the group is gone, V2pn warns you and the programs follow the usual rules.

### Settings in one place

<p><img src="docs/images/features/settings.png" width="760" alt="The Settings window with More settings in its navigation"></p>

- The **Settings** tile on the map opens the Settings window, the same as Settings in the ☰ menu. Routing rules, DNS and hotkeys open from **More settings** at the bottom of that window.
- Backup, moving from v2rayN, the data folder and the system tools moved to the ☰ menu → **Tools**.
- <kbd>Ctrl</kbd>+<kbd>,</kbd> (<kbd>⌘</kbd>+<kbd>,</kbd> on a Mac) opens Settings.
- The Settings page called "Updates" is now **Rule lists**: it only ever held the site lists for routing. V2pn itself updates from the ☰ menu.

<p><img src="docs/images/features/menu.png" width="760" alt="The ☰ menu with the Tools submenu"></p>

### Install in one command, move from v2rayN in one click

- **Windows:** `irm https://github.com/Piwqust/V2pn/releases/latest/download/install.ps1 | iex`. Installs V2pn without administrator rights, adds shortcuts and moves your data from v2rayN.
- **Mac:** `curl -fsSL https://github.com/Piwqust/V2pn/releases/latest/download/install.sh | bash`. Puts V2pn into Applications without the "unverified developer" warning and moves your data from v2rayN too.
- **Moving from v2rayN:** if v2rayN with servers is on the computer, V2pn offers at its first start to take over the servers, subscriptions, routing and settings. Later it is in the ☰ menu → **Tools** → **Move from v2rayN…**. v2rayN is closed and no longer starts with Windows; its files are left as they are.
- A V2pn installed with winget updates through winget: **Update with winget** in the Updates window.

### The real speed

<p><img src="docs/images/features/status.png" width="760" alt="The status card with the live speed chart"></p>

The speed and the session traffic under the map were about a thousand times too small: the cores report kilobytes, and V2pn showed them as bytes, so 3 MB/s read as 3 KB/s. Now the numbers are right.

### Also in this version

- English is the language of a new install on every system; the others are one click away in Appearance.
- The tray menu opens next to its icon. Before, it could hang in the middle of the screen, high above the taskbar.
- **Your rule sets:** the set in use is marked "In use", and there are **Edit** and **Use this set** buttons. Before, a set could only be changed by double-clicking it.
- When the server does not answer, the card under the map keeps the **Find a working server** button without repeating "No response" next to it: the pill at the top already says so.
- The tile **Update** is now **Update subscriptions**, so it is not mistaken for updating the app.
- In a short window the server's pin on the map no longer hides under the mode switch.
- In the dark theme, windows over the main one (Appearance, backup, QR code) clearly dim what is behind them.
- **Subscriptions:** the "Update with all" column says Yes or No instead of showing a check box that could not be clicked.
- A new server's **Port** field is empty with 443 as a hint, instead of a "0" that had to be deleted first.
- Labels in the sidebar and in Settings are no longer cut off, and the hints are shorter.
- The log starts with V2pn's version, not the number of the v2rayN it is built on.
- If V2pn closed without a word, the log at the next start says when that happened and what Windows recorded around it: a crash, a shutdown, an update of the program it was started from. It helps when you report a problem.
- Screen readers name the DNS fields, the log buttons, the Settings search and the Advanced settings switch.
- Developer mode in the Updates window: V2pn builds itself from source on this computer and installs the build over itself, with a rollback if it does not start. **Back to the release** puts the published version back.
- Long messages in the Updates window wrap instead of going under the buttons.

## 1.0.0

The first public version. Built on v2rayN 7.25.6.

### Connecting

- "Connected" appears after a successful connection check. While starting, it says "Connecting…" and "Checking connection…".
- If the core stops on its own, V2pn restarts it with growing pauses. After five failures in a row it disconnects and leaves the reason on the screen.
- The system proxy is turned on only while the core runs. On exit, shutdown and a crash V2pn removes its own proxy and leaves anybody else's alone.
- If another program holds the port, V2pn does not start on top of it and says so.
- Proxy and VPN modes switch with one button. For VPN on Windows the app asks first, then restarts with administrator rights.

### Servers and subscriptions

- The list on the left: favorites, recent servers, "Fastest server", countries and subscriptions. Servers are on the map too.
- Series like "AUTO 1/34" take one row with the number of servers that answer. The lightning button tests the series again and connects to the fastest.
- Updating a subscription keeps favorites, recent servers and ping results.
- A subscription's row shows the traffic used and the end date when the provider reports them.
- A new subscription updates itself every 12 hours.

### Routing

- Three sets made for Russia: "Russian sites direct", "Only blocked sites", "Everything through VPN". V2pn downloads the site lists they need by itself.
- A "Block ads and trackers" switch.

### Updates

- V2pn checks for new versions itself, downloads them in the background and installs them at the next start.
- Releases are signed. A changed or incomplete package is not installed.
- If the new version does not start, the previous one comes back.

### Appearance

- Light and dark themes, palettes, accent colour, corner shape.
- A simple mode by default. The routing editor, DNS, the server table and the Clash pages are behind the "Advanced settings" switch.
- The interface in English and Russian.

### Systems

- Windows 10 and 11: x64 and ARM64.
- macOS 13.6 or later: Apple silicon and Intel. The macOS build is new.
