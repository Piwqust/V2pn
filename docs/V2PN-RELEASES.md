# V2pn: releases, updates, the mirror and merging v2rayN

## How V2pn updates for its users

- V2pn has its own version (`1.0.0`, `1.0.1`…), kept in `v2rayN/Directory.Build.targets`. The v2rayN version stays as it is: subscription panels use it to pick the config format (`User-Agent: v2rayN/7.25.6`).
- 20 seconds after start and then every 6 hours, V2pn asks the update sources for the manifest of the latest release. If none answers, it tries again in 15 minutes, and the pause doubles up to 6 hours. The same reason goes to the log once.
- With "Update V2pn automatically" on (the default), the package downloads in the background to `guiTemps/V2pnUpdate`, and "Restart and update" appears in the header. It installs on that button or at the next start, so an update never cuts a working connection.
- On Windows the download is the package without cores (`V2pn-windows-x64-update.zip`, about 60 MB instead of 140): an update does not replace the cores already installed.
- The Xray, sing-box and mihomo cores and the site lists update as in v2rayN: the Updates window, "Cores and lists".
- A build from source (`dotnet build`) shows the version from `Directory.Build.targets` with a `-dev` suffix and does not update itself. Only packages built by `tools/release.ps1` and `tools/package-macos.sh` update.

### Sources

A source is an address that holds files in the layout of a GitHub releases page:

```text
<source>/latest/download/release.json        manifest of the latest release
<source>/latest/download/release.json.sig    its signature
<source>/download/v1.0.1/<file>              packages of version 1.0.1
```

The list of sources is set at build time by the `V2pnUpdateSources` property in `v2rayN/Directory.Build.targets`, separated by `|`. By default there are two: V2pn's server `https://v2pn.angleford.co/releases` (it redirects to GitHub, `hub/lib/downloads.mjs`) and `https://github.com/Piwqust/V2pn/releases`. V2pn asks every source and takes the highest version among the manifests with a valid signature. It tries each source directly and through its own proxy, if that is running; the "Download through the VPN" switch in the Updates window decides which goes first. A 404 means "no releases yet" and is not an error.

### Beta versions

A beta is a version like `1.5.0-beta.1`, published on GitHub as a **pre-release**. GitHub's `releases/latest` never names a pre-release, so a copy with the default settings never sees it. A copy whose person turned on Updates → "Get beta versions" (off by default; `UiItem.V2pnBeta`) also asks the beta channel:

```text
<source>/beta/download/release.json        manifest of the newest release, pre-releases included
<source>/beta/download/release.json.sig    its signature
```

Only the sources in `V2pnBetaSources` (`Directory.Build.targets`; by default V2pn's server only) have a beta channel. The updater asks the beta channel first and then every source's latest release, and takes the highest signed version of all of them (`V2pnUpdateSettings.Manifests`). The signature check and the package check are the same as for a release: a beta is signed with the same key. So:

- a beta goes only to the copies that take betas; the release after the betas (`1.5.0` is higher than `1.5.0-beta.3`) replaces the beta by itself, as a normal update, for them and goes to everyone else;
- a release of an older line (`1.4.3` after `1.5.0-beta.1`) goes to everyone who is not on the newer beta;
- turned off, the setting keeps the beta that is installed until a release with a higher version comes, and a beta that was downloaded but not installed yet is dropped and never installed.

V2pn's server finds the beta in GitHub's list of releases: it reads `api.github.com/repos/Piwqust/V2pn/releases` at start and every five minutes (an unchanged list costs nothing against GitHub's limit) and redirects `/releases/beta/download/<file>` to the files of the highest version that is not a draft and has `release.json`. Until it knows one, and while the hub is down (Caddy), the beta channel leads to the latest release. `https://v2pn.angleford.co/api/health` shows the tag it uses as `beta`. The hub's README has the details.

To release a beta, see [How to release a version](#how-to-release-a-version): `tools/release.ps1 -Version 1.5.0 -Beta -Tag`.

### What exactly is checked

`release.json` lists the packages of a release: name, size, SHA-256.

```json
{
  "version": "1.0.1",
  "published": "2026-11-13T18:23:49Z",
  "files": [
    { "name": "V2pn-windows-x64.zip", "size": 147082097, "sha256": "6926bb79…" }
  ]
}
```

`release.json.sig` is the signature of that file (ECDSA P-256, SHA-256, DER in base64). The public keys are built into the app (`V2pnUpdateKeys` in the same file). The private key is not in the repository.

1. A manifest is accepted only if its signature matches one of the built-in keys.
2. The version in the manifest must be higher than the installed one. A downgrade is not possible.
3. The downloaded package must match the manifest in size and SHA-256; otherwise it is deleted and the next source is tried.
4. The manifest and the signature are kept next to a package waiting to be installed, and everything is checked again before installing. An archive that another program put in that folder does not count as an update.

So a source does not need to be trusted. A mirror, a proxy on the way or a spoofed DNS can only withhold an update; they cannot slip in their own.

The `<package>.sha256` files in a release are for people (`sha256sum -c`). The app does not read them.

### Installing and rolling back

AmazTool checks the signed manifest and unpacks the verified package into `.v2pn-update/stage`. On Windows, the app and updater from 1.10.7 use the following sequence.

1. The serving client sends the expected connection state over a private pipe. The updater checks an isolated copy of the active Xray configuration with `xray run -test` and the executable and routing data that the installation will use. Existing files in `bin/` take precedence. The standard GeoSite file can lack `geosite:ru-blocked`. The check never launches a second VPN or writes its output to the update log.
2. Check that the real proxy serves the configured test URL, that the app owns the listener, and that the Windows proxy and LAN binding match. A failed check, a changed profile, a protection lease or a cancelled handoff leaves the serving client running. Only an Xray configuration without a tunnel can be tested beside the running one; the tunnel, a second core, sing-box and mihomo skip that test and rely on the connection check before, the trial after and the rollback. A trusted LAN port is deferred: its relay shares the port with the core. A disconnected client stays disconnected and skips the network check. An update that waits for the next start is installed once that start has a verified connection (up to 60 seconds, `AppUpdates.InstallPendingAtStartAsync`).
3. After normal exit, save `guiConfigs/`, `binConfigs/` and both routing databases under `.v2pn-update/settings`. This includes the closed SQLite database and any sidecars. Keep the profile and executable backups until the trial completes. Treat this folder as confidential.
4. For a previously connected client require the same selected server and two consecutive successful checks through the new child proxy. Allow 35 seconds for startup and recovery. What a provider asks V2pn to do at a start waits until the trial is over (`V2pnUpdateGuard.InTrial`). An open window, a foreign proxy, a redirect or a captive portal on a 204 endpoint cannot pass the check. For offline updates check startup for 12 seconds and verify the saved state.
5. On failure, stop only the trial instance, restore the previous files and settings, mark the failed version in `guiTemps/V2pnUpdate/failed.txt` and restart the old client. Check its connection again. The failed version is held until an explicit retry. If file recovery cannot finish safely, retain the recovery marker and backups. Read `guiTemps/V2pnUpdate/update.log` locally. External outages and power loss can still interrupt service.

#### First protected upgrade from 1.10.6 on Windows

The old embedded updater cannot perform this handshake. Use the separately built 1.10.7 or newer AmazTool from a trusted build, outside the installed directory, with the same Windows account and privilege level as the running client. Use an approved maintenance window. The signed pending package and its matching `.json` and `.json.sig` files must already be in the installed client's `guiTemps/V2pnUpdate` directory. Run `AmazTool.exe guard-running <V2pn-PID> <absolute-path-to-V2pn-X.Y.Z.zip>`. The bridge checks the signature, version, path, live Xray owner, copied profile and baseline before it invites a normal Quit. Exit V2pn only after that message, within 60 seconds. Otherwise the attempt expires. Wait for the updater to relaunch the client. Never overlay a full ZIP, run a second client on the same port or bypass verification for a locally built archive.

On macOS the whole bundle is replaced and the data lives in `~/Library/Application Support/V2pn`. The Mac updater retains its previous process-start check.

### The Mac's updater

AmazTool is a .NET single-file program. The parts it loads late (`System.IO.Pipes`, which starting V2pn needs) it reads from its own path, at the offsets of its own build. On a Mac it swaps the whole bundle, so after the swap that path is the new version's file: if the new build has its parts elsewhere, the new V2pn cannot be started, the rollback cannot start the old one either, and V2pn stays closed. This is why every Mac copy up to 1.7.0 failed to install 1.8.0 (found on 18 December 2026; a .NET update in CI had moved everything in AmazTool by 16 KB), while 1.7.1 got through because its build lined up with 1.8.0's by chance. Windows does not have this problem.

From 1.8.1 on the bundle has two updaters:

- `Contents/MacOS/V2pnUpdater`: this version's AmazTool. V2pn copies it to a temporary folder outside the bundle and starts the copy with `install <package> <pid> --root <bundle>` (`V2pnAppUpdater.PrepareUpdater`), so nothing it reads is swapped away. Its build may change freely.
- `Contents/MacOS/AmazTool`: V2pn 1.8.0's AmazTool, byte for byte. The copies up to 1.8.0 still start `AmazTool` from inside their bundle and read from this file after the swap. `tools/package-macos.sh` takes it from the 1.8.0 release, checks it against the hashes in `tools/installer/macos/legacy-updater.txt` and refuses to package without it (`V2PN_LEGACY_UPDATER=<file>` gives it from disk). It is never run by 1.8.1 or later; it can go once no copy up to 1.8.0 is left.

Copies of 1.7.0 and older cannot be helped by a package: their AmazTool has its parts at other offsets than 1.7.1 and 1.8.0, and one file cannot serve both. Each new version closes such a copy once (the failed install), so they need one install by hand from the release page.

Checked on the owner's Mac on 18 December 2026 with portable test copies: 1.8.0 → 1.8.90 and 1.7.1 → 1.8.90 (the new layout), then 1.8.90 → 1.8.91 with an untrimmed updater (another layout altogether) through the copy; and as the control, 1.8.90's updater started from inside its bundle against 1.8.91 failed exactly as 1.7.0 did.

## One-command install, winget and Homebrew

### The `install.ps1` script

```powershell
irm https://github.com/Piwqust/V2pn/releases/latest/download/install.ps1 | iex
```

`tools/install.ps1` is attached to every release: `tools/sign-release.ps1` or the signing step in `v2pn-release.yml` copies it. The `latest/download` link always opens the script of the latest published release. What it does:

1. Takes `release.json` and `release.json.sig` of the latest release and checks the signature with V2pn's release keys, which are built into the script as they are into the app. Without a valid signature it uses nothing from `release.json` and installs nothing, from GitHub and from a mirror (`V2PN_SOURCE`) alike. Windows PowerShell 5.1 runs on .NET Framework, which cannot read the key's usual form, so the script puts the key's point into a CNG key and turns the DER signature into the r|s pair itself.
2. Finds the package for its architecture (x64 or arm64), downloads it and checks the size and SHA-256 against the signed list. If they do not match, it installs nothing.
3. Unpacks to `%LOCALAPPDATA%\Programs\V2pn` and adds shortcuts to Start and the desktop.
4. Writes the word `auto` to `guiTemps\V2pnImport.txt`: at the first start V2pn moves over the data of the newest v2rayN that has servers (`V2pnImport.ApplyAtStart`).
5. Starts V2pn through Explorer rather than as a child of the console: Windows may close a program started from a terminal together with the terminal.

If V2pn is already in that folder, the script just starts it: from there V2pn updates itself. The script is ASCII only: Windows PowerShell reads downloaded text without an encoding as Latin-1.

Options are environment variables set before the command: `V2PN_DIR` (another folder), `V2PN_NO_IMPORT`, `V2PN_NO_SHORTCUTS`, `V2PN_NO_START`, `V2PN_SOURCE` (another releases page or a mirror). To test without publishing: put the package, `release.json`, `release.json.sig` and the script in `<folder>/<version>/`, serve it with `tools/fake_releases.py`, and run the command with `V2PN_SOURCE=http://127.0.0.1:<port>/releases`. The script trusts only the release keys, so the manifest has to be signed with the real key (`tools/manifest.cs`); there is deliberately no switch for another key.

The keys in both scripts must equal `V2pnUpdateKeys`. `tools/check-install-scripts.ps1` checks that and runs the scripts' signature check alone (taken out of the script, the installer itself never runs) on a published release in `tools/install-test/`: valid, one byte changed, a changed signature, no signature, another key. `tools/check-install-scripts.sh` does the same for `install.sh`. CI (`v2pn-ci.yml`) runs the first with Windows PowerShell 5.1 and PowerShell 7, the second on macOS with the system's own LibreSSL. When a key is replaced, add it to both scripts together with `V2pnUpdateKeys`.

### The `install.sh` script (macOS)

```bash
curl -fsSL https://github.com/Piwqust/V2pn/releases/latest/download/install.sh | bash
```

It is attached to the release together with `install.ps1` and does the same on a Mac:

1. Checks the signature of `release.json` (`release.json.sig`) with the same built-in release keys before it reads anything from it, with the Mac's own `openssl` (LibreSSL): the signature is DER already, which is what `openssl dgst -verify` takes. Without a valid signature it installs nothing, from a mirror too.
2. Picks the build by `sysctl hw.optional.arm64`, not by `uname -m`: Terminal under Rosetta on Apple silicon answers `x86_64`. It takes the size and SHA-256 from the signed `release.json`; a Mac has no jq, so JavaScript for Automation (`osascript -l JavaScript`) reads the JSON.
3. Unpacks with `ditto` (it keeps execute permissions and file signatures) into `/Applications`, or into `~/Applications` if `/Applications` is not writable, and removes the quarantine flag. curl does not set that flag anyway, so Gatekeeper asks nothing.
4. Writes `auto` to `~/Library/Application Support/V2pn/guiTemps/V2pnImport.txt` and opens V2pn. On a Mac the move closes `v2rayN.app` and removes its login item `~/Library/LaunchAgents/v2rayN-LaunchAgent.plist`.

The whole script is inside a `main` function: if the download breaks off halfway, bash runs nothing. Options: `V2PN_DIR`, `V2PN_NO_IMPORT`, `V2PN_NO_START`, `V2PN_SOURCE`. Tested on a Mac with release 1.0.0 (with a separate `HOME` and `V2PN_DIR`, without starting the app). The move from v2rayN on a Mac has not been tested live: the test Mac runs a v2rayN that is used every day.

### winget

`winget install Piwqust.V2pn` installs the same zip as the release (`InstallerType: zip`, a portable program inside). winget unpacks it into `%LOCALAPPDATA%\Microsoft\WinGet\Packages\Piwqust.V2pn_…` and remembers the hashes of its files. So that copy of V2pn behaves differently (`V2pnWinGet.cs`):

- it keeps its data in `%LOCALAPPDATA%\V2pn` (v2rayN's rule for the WinGet folder) and copies the cores from the package there at start;
- it does not download or install updates itself: the Updates window has "Update with winget", which closes V2pn, runs `winget upgrade --id Piwqust.V2pn --exact` and opens V2pn again;
- at the first start it creates a Start shortcut, because winget does not make one for a portable program. After `winget uninstall` the shortcut stays and has to be deleted by hand;
- developer mode is not available.

`ArchiveBinariesDependOnPath: true` in the manifest keeps winget from starting V2pn through a link in another folder: the exe needs its DLLs next to it. It puts that folder on the PATH instead, so the two commands the manifest declares, `v2pn` and `v2pnctl`, work as they are named there.

The Windows installer (`V2pn-windows-<arch>-setup.exe`) and `install.ps1` add the installation folder to the user's PATH (`HKCU\Environment`, no administrator rights) for `v2pnctl`. The Windows uninstaller removes that entry. For a portable zip, run `v2pnctl.exe` from the extracted folder.

The first submission is made by hand, once a release with all of this is published:

```powershell
tools/winget-manifest.ps1 -Version 1.0.1          # dist/winget/1.0.1/, hashes taken from the release's release.json
winget validate --manifest dist/winget/1.0.1
wingetcreate submit --token <GitHub token> dist/winget/1.0.1
```

`wingetcreate` (`winget install wingetcreate`) opens a pull request in `microsoft/winget-pkgs`. A bot (an install in a sandbox, an antivirus scan) and a moderator review it, usually in a few days to a week. Without an Authenticode signature Defender may flag the exe, and then the review takes longer. Later versions are submitted by `.github/workflows/v2pn-winget.yml` when a release is published, if the `WINGET_TOKEN` secret holds a GitHub token (classic, `public_repo`).

Installing from a local manifest (`winget install --manifest dist/winget/<version>`) needs `winget settings --enable LocalManifestFiles` run as administrator.

### Homebrew

```bash
brew install --cask piwqust/tap/v2pn
```

The cask lives in a separate repository, `Piwqust/homebrew-tap`, file `Casks/v2pn.rb`. `tools/homebrew-cask.ps1 -Version <version>` writes it (into `dist/homebrew/Casks/`) and takes the hashes from `release.json`. In the cask:

- `auto_updates true`: V2pn updates itself, and `brew upgrade` leaves it alone;
- `binary` links `V2pn.app/Contents/MacOS/v2pnctl` into Homebrew's `bin`, so `v2pnctl` is on the PATH;
- the quarantine flag is removed after install: V2pn has no Apple Developer ID signature, and macOS would not open a flagged copy;
- `zap` deletes `~/Library/Application Support/V2pn` on `brew uninstall --zap`.

To set up the tap: create the public repository `Piwqust/homebrew-tap` and put `Casks/v2pn.rb` in it. From then on `.github/workflows/v2pn-homebrew.yml` updates the cask, if the `HOMEBREW_TAP_TOKEN` secret holds a token with write access to that repository.

## Developer mode: your own changes in the installed V2pn

Installing changes that are not in a release yet needs neither a release nor a sandbox. The installed V2pn does it itself (Windows only).

1. Updates → "Developer mode" → "Choose…" → the repository folder that holds `tools/release.ps1`.
2. "Build and install". V2pn runs `tools/release.ps1 -Version <local-version> -Arch <arch> -NoCores -UpdateOnly -OutDir <folder>`. It builds the working tree as it is, uncommitted changes included. The connection keeps working during the build, and the window can be closed. It needs .NET SDK 10.0.400 or newer, as specified in `global.json`.
3. When the build is ready, V2pn installs it through AmazTool: a restart of a few seconds, and a rollback if the new version does not start. The build and install logs are in `guiTemps/V2pnDevBuild/` (`build.log`, `update.log`); the "Log" button opens the right one.

The version of such a build is the next patch with a timestamp: `1.0.1-local.202611141320`. So:

- the usual update check leaves it alone: the published 1.0.0 is older;
- every new build from source is newer than the previous one;
- when the real 1.0.1 comes out, it replaces the local build by itself, as a normal update;
- "Back to the release" downloads the latest published release, checks its signature and installs it, even though its number is lower. Only on that button: V2pn never moves to an older version on its own.

For a local build the Updates window shows the source commit and flags any uncommitted changes. The script signs the manifest on this computer with `~/.v2pn/release-signing-key.pem` or the key supplied by `V2PN_SIGNING_KEY`. AmazTool verifies the signature before installing the local package. For V2pn 1.5.0 the script also supports the older `-NoManifest` invocation and copies the signed manifest next to the package where that version expects it.

## The signing key

Created on 13 November 2026 and kept outside the repository: `~/.v2pn/release-signing-key.pem` (on Windows, `C:\Users\<you>\.v2pn\`). Its public part is in `V2pnUpdateKeys`.

- **Make a copy of the key** in a password manager or on a separate drive. Without it no update can be released that the installed copies will accept.
- Never send it to anyone or put it in the repository. `.gitignore` keeps `*.pem` out.
- By default GitHub builds the packages and `tools/sign-release.ps1` signs them and publishes the partner files to the draft using the keys on your computer. To sign in CI, configure `V2PN_SIGNING_KEY` and `V2PN_PARTNER_ROOT_KEY` in the `release` environment.

To replace the key:

```powershell
dotnet run tools/manifest.cs -- --new-key $HOME/.v2pn/release-signing-key-2.pem
```

The command prints the public key. Add it to `V2pnUpdateKeys` after a `|`, **without removing the old one**, and the same way to `$releaseKeys` in `tools/install.ps1` and `V2PN_RELEASE_KEYS` in `tools/install.sh` (`tools/check-install-scripts.ps1` fails while they differ), and release a version signed with the old key. Once everyone has updated to it, later versions can be signed with the new key, and the old one can go one release after that.

### The spare keys

Since 24 November 2026 a second release key and a second hub key are built in (the second entries of `V2pnUpdateKeys`, of `hub:` in `V2pnPartnerKeys`, and of the install scripts' keys). Their private halves are not on any computer that builds or serves V2pn: they are kept offline. Every copy released after that trusts them, so losing the main key no longer means a release nobody's V2pn accepts.

- **The release key is lost or stolen:** sign with the spare (`V2PN_SIGNING_KEY=<the spare .pem>`, or copy it to `~/.v2pn/release-signing-key.pem`). If the main key was stolen, take it out of `V2pnUpdateKeys` and the install scripts in that same release, and make a new spare.
- **The hub's key is lost or stolen:** put the spare in place of `HUB_DATA/keys/hub-partner-key.pem` on the server (owner `v2pn-hub`, mode 600) and restart the hub; it signs the next index with it. If the old key was stolen, take its `hub:` entry out of `V2pnPartnerKeys` in the next release.

## How to release a version

You need: the `Piwqust/V2pn` repository on GitHub with the main branch `v2pn`, and the signing key on this computer.

1. Fill in the `## Unreleased` section of `CHANGELOG.md` and rename its heading to the version number (`## 1.0.1`): it becomes the text of the release.
2. Run:

   ```powershell
   tools/release.ps1 -Version 1.0.1 -Tag
   ```

   The script checks that the tree is clean, the branch is `v2pn` and the version is higher than the last one; runs the tests; builds the Windows packages; writes the version, commits and tags. If anything fails, nothing changes in the repository and the script can be run again.

3. Push the commit and the tag together:

   ```powershell
   git push --atomic origin HEAD v1.0.1
   ```

4. GitHub Actions (`.github/workflows/v2pn-release.yml`) builds the Windows (x64, arm64) and macOS (arm64, x64) packages, which takes about 15 minutes. When the run is done, sign the packages and create a **draft** release:

   ```powershell
   tools/sign-release.ps1 -Version 1.0.1
   ```

   The script downloads the packages from the run, signs the manifest with the key on this computer and creates a draft with all the files.

5. Open the draft on GitHub, check the files and publish it (the Publish button or the command the script printed). Until the release is published, installed copies do not see it. A published release cannot be changed: it takes a new version.

When both `V2PN_SIGNING_KEY` and `V2PN_PARTNER_ROOT_KEY` are set in the `release` environment, the workflow signs the manifest, publishes the partner files and prepares the draft in step 4. Require a reviewer for that environment when storing the keys on GitHub.

### A beta first

To let the copies that take betas try a version for a few days before everyone else:

```powershell
tools/release.ps1 -Version 1.5.0 -Beta -Tag       # tags v1.5.0-beta.1 (then -beta.2, -beta.3 ...)
git push --atomic origin HEAD v1.5.0-beta.1
tools/sign-release.ps1 -Version 1.5.0-beta.1      # unless the workflow signs by itself
```

Everything else is as for a release, with these differences: the version must be newer than every release and beta before it; the notes are the `## 1.5.0-beta.1` section of `CHANGELOG.md` or, without one, the `## Unreleased` section, under a line that says it is a beta; the workflow and `tools/sign-release.ps1` open a draft **pre-release**. Publish it the same way. winget and Homebrew take only plain versions, and the mirror (`v2pn-mirror.yml`, `tools/publish-mirror.ps1`) puts a beta's files under `download/v<version>/` without switching `latest`.

Watch the beta's update checks and failed updates in the hub's moderator page («Сбои обновлений»), then release `1.5.0` as usual (rename `## Unreleased` to `## 1.5.0`). If the beta is broken, release `1.5.0-beta.2` with the fix: a beta is never taken back, only replaced by a higher version.

Push only your own branch and your own tags. `git push --tags` would also publish three hundred v2rayN tags.

To build the packages locally without committing anything:

```powershell
tools/release.ps1 -Version 1.0.1
```

`dist/release/1.0.1/` then holds `V2pn-windows-x64.zip`, `V2pn-windows-arm64.zip`, the installers made from the same files (`V2pn-windows-x64-setup.exe`, `V2pn-windows-arm64-setup.exe`: V2pn's own window from `v2rayN/V2pnSetup` with the Inno Setup engine `tools/installer/V2pn.iss` appended; needs Inno Setup 6, `winget install JRSoftware.InnoSetup`. To look at every screen without installing: `V2pnSetup.exe --shot <folder> --lang ru`), their `-update.zip` variants, the `.sha256` files, `release.json` and `release.json.sig`. macOS packages are built only on a Mac: `tools/package-macos.sh 1.0.1 arm64`.

### Cores

Full packages use two sets of pins. The base archive supplies Xray, Wintun, the lists and the platform layout. `tools/cores.lock.json` records the commit of `2dust/v2rayN-core-bin` and the SHA-256 of each archive. Refresh it with `tools/update-cores.ps1`.

The base bundle can lag behind official releases. `tools/stage_cores.py` replaces its sing-box and mihomo binaries in the staging directory using `tools/core-releases.lock.json`. It includes the matching libcronet on Windows. The script needs Python 3 (`python` on Windows, `python3` on macOS) and curl. Set `V2PN_CORE_CACHE` to a directory of the original upstream archives for an offline build. In this mode a missing file fails the build. Both hashes are checked before either binary is replaced. App-only updates leave installed cores alone.

When refreshing the base, compare both pins against the [sing-box](https://github.com/SagerNet/sing-box/releases) and [mihomo](https://github.com/MetaCubeX/mihomo/releases) releases. Use the official release asset URL and its published SHA-256 digest for every target. Keep the CPU-compatible amd64-v1 build of mihomo on x64. Check `python tools/test_stage_cores.py` and inspect the versions in a full package before committing both locks.

### Testing on a Mac without .NET

A package can be built on a Mac that has no .NET SDK, from a build made on another computer:

```bash
V2PN_PUBLISH_DIR=~/pub V2PN_CORES_ZIP=~/v2rayN-macos-arm64.zip tools/package-macos.sh 1.0.1 arm64 out
```

`V2PN_PUBLISH_DIR` is the folder where `dotnet publish -r osx-arm64` was run for AmazTool, v2pnctl and V2pn on any computer (the script renames AmazTool to `V2pnUpdater` and adds 1.8.0's updater, see "The Mac's updater"; it downloads that from the 1.8.0 release unless `V2PN_LEGACY_UPDATER` points at it). A test copy that must not touch the Mac's own V2pn needs its data inside the bundle: delete `Contents/MacOS/NotStoreConfigHere.txt` and put a `guiConfigs` with its own port there. A different `HOME` is not enough: .NET asks macOS for the Application Support folder and gets the real one. Signing the programs, the zip and the dmg happen on the Mac. This is how a real Mac (macOS 27.2, Apple silicon) was tested on 13 November 2026: start, connecting through a test server, restarting a crashed core, quitting, the 1.0.0 → 1.0.1 update from the user's folder and from `/Applications`, and rolling back a version that does not start. Not tested: Proxy mode with the system proxy, VPN mode, start at login, and the Gatekeeper warning (it was turned off on that Mac).

### The Mac's disk image

The window a person sees after opening the `.dmg` lives in `tools/installer/macos`:

- `layout.json`: the window's size and the places of the two icons; both scripts below read it;
- `art.py`: draws `background.png`, `background@2x.png` and `disk.icns` (the mounted disk's icon); `scene.py` is its part that runs in Blender, where the plate and its neon tubes are rendered. Run it on Windows after a change (`py -3.12 tools/installer/macos/art.py`; needs Blender 5, Edge, Pillow, NumPy and SciPy; no windows open) and commit the pictures;
- `settings.py`: tells `dmgbuild` how the window opens. `tools/package-macos.sh` runs it; `dmgbuild` and its two libraries are pinned by hash in `requirements.txt` and need Python 3.11 or later;
- `V2PN_PLAIN_DMG=1` makes an image without any of this, for a Mac without Python or a network.

The image is LZMA-compressed (macOS 10.15 and later): 114 MB instead of 163 MB in 1.7.1, and 120 MB from 1.8.1 on, which carries 1.8.0's updater too (see "The Mac's updater").

### macOS: Apple signing

The macOS packages carry only a local (ad-hoc) signature, without an Apple Developer ID certificate and without notarization. So on the first start of a downloaded copy macOS asks for "Open Anyway" (the README says how). Getting rid of the warning needs the paid Apple Developer Program (99 dollars a year); then `tools/package-macos.sh` gets the certificate (`CODESIGN_IDENTITY`) and a notarization step. That is not in place yet.

Windows has the same story with SmartScreen: the exe has no Authenticode signature.

## A mirror on your own server

A mirror lets updates arrive when GitHub is unreachable or slow. It is a folder of static files behind any web server.

To put a version on it:

```powershell
tools/publish-mirror.ps1 -Version 1.0.1 -Target deploy@example.com:/var/www/v2pn
```

The script checks the packages against the manifest, uploads them over SSH and only then switches `latest`. With `-FromGitHub` it takes the files from the published release instead of a local build. `.github/workflows/v2pn-mirror.yml` does the same automatically when a release is published, if the repository settings have the `MIRROR_TARGET` variable and the `MIRROR_SSH_KEY` secret. It also needs the `MIRROR_KNOWN_HOSTS` variable, the server's host key from `ssh-keyscan <host>` (compare its fingerprint with `ssh-keygen -lf` on the server): without it the job fails instead of trusting whatever answers at that address.

An example for nginx:

```nginx
server {
    listen 443 ssl;
    server_name updates.example.com;
    # ssl_certificate ...

    location /v2pn/ {
        alias /var/www/v2pn/;
        autoindex off;
        # release.json changes with every release; a version's packages never change.
        location ~ /latest/ { add_header Cache-Control "no-cache"; }
    }
}
```

For the app to know about the mirror, add it in `v2rayN/Directory.Build.targets`:

```xml
<V2pnUpdateSources Condition="'$(V2pnUpdateSources)' == ''">https://github.com/Piwqust/V2pn/releases|https://updates.example.com/v2pn</V2pnUpdateSources>
```

and release a version. Copies from that version on go to the mirror when GitHub does not answer. Older copies do not know about the mirror.

The upload and the `v2pn-mirror.yml` workflow are written but have not run against a real server yet.

## GitHub Actions

| Workflow | When | What it does |
| --- | --- | --- |
| `v2pn-ci.yml` | every push and pull request to `v2pn` | tests and builds on Windows and macOS; builds `V2pn.app`, starts it on a Mac, takes a screenshot and attaches it with the logs to the run; packages the Windows app and starts it in background mode for 30 seconds with a log free of exceptions (`tools/app-check.ps1`), screenshot and logs attached; the installers' signature check (`tools/check-install-scripts.*`); the hub's tests and a check that `hub/test/fixtures/csharp` is what the hub makes now; the website's build with its CSP check |
| `v2pn-e2e.yml` | nightly, and by hand (Run workflow) | the Windows package adds a subscription whose servers really work, connects and carries a request through them (`tools/app-check.ps1 -Connect`, below) |
| `v2pn-release.yml` | a `v1.2.3` tag (a `v1.2.3-beta.1` tag: a pre-release) | packages, signature, draft release |
| `v2pn-mirror.yml` | a release is published | a copy on your own server, if set up (a pre-release: its files only, `latest` stays) |
| `v2pn-winget.yml` | a release is published | a pull request to `microsoft/winget-pkgs`, if `WINGET_TOKEN` is set |
| `v2pn-homebrew.yml` | a release is published | updates the cask in `Piwqust/homebrew-tap`, if `HOMEBREW_TAP_TOKEN` is set |
| `v2pn-upstream.yml` | Mondays | a merge of the latest v2rayN on a separate branch and a pull request with a report |

v2rayN's workflows were removed from the repository: they built and published v2rayN packages, and one submitted them to winget.

## Testing updates without publishing

```powershell
tools/update-e2e.ps1
```

The script builds two versions that look for updates on a local server (`tools/fake_releases.py`) and trust a key made for this run, and drives real V2pn windows through UI Automation:

| Scenario | What it checks |
| --- | --- |
| `manual` | Auto-update off. Updates window → "Download and install". V2pn restarts as the new version; settings and cores are in place. |
| `auto` | Auto-update on. The package downloads by itself, "Restart and update" shows in the header. The new version installs at the next start, and the package is deleted. |
| `damaged` | The package was changed after signing. It is deleted, and V2pn keeps running the old version. |
| `unsigned` | The release is signed with someone else's key. Nothing downloads. |
| `crash` | The new version does not start. The installer puts the old files back and starts the old version; V2pn reports it and does not try again on its own. |
| `rollback` | The old version was unpacked over the new one by hand. It starts, and the settings are in place. |

The script publishes nothing, does not use the real key and does not touch the V2pn you use: each copy runs in a sandbox (`tools/sandbox.ps1`), the system proxy does not change, and the port is its own.

To run any build next to your working V2pn:

```powershell
tools/sandbox.ps1 -From v2rayN/v2rayN.Desktop/bin/Release/net10.0 -Dest $env:TEMP/v2pn-try -Launch
```

```powershell
tools/sandbox.ps1 -Dest $env:TEMP/v2pn-try -Stop
```

## Does the app start and connect

```powershell
tools/release.ps1 -Version 0.0.1 -Arch x64 -NoCores -NoInstaller -UpdateOnly -NoManifest -OutDir $env:TEMP/v2pn-pkg -UpdateSources http://127.0.0.1:9/releases
tools/app-check.ps1 -From $env:TEMP/v2pn-pkg/V2pn-windows-x64-update.zip            # starts, runs 30 s, no exception in the log
tools/app-check.ps1 -From $env:TEMP/v2pn-pkg/V2pn-windows-x64-update.zip -Connect   # and connects
```

The package runs in a sandbox in background mode: its own folder and ports, the system proxy untouched, no window on the screen. With `-Connect`, xray from `tools/cores.lock.json` runs a local VLESS server and `tools/demo/demo_sub.py` serves its subscription; the sandbox gets it as a preset (`v2pn-preset.txt`) with control from the command line on, and `v2pnctl` chooses a server, sets Proxy mode and the route "everything" and connects. Then curl asks for `http://demo.v2pn-e2e:<port>/sub` through V2pn's SOCKS port: only the demo server resolves that name, so the answer proves the request went through the server. The system proxy must be as before. The screenshot, V2pn's logs and the demo server's output go to `<Work>/evidence`. CI runs the first on every push (`v2pn-ci.yml`) and the second nightly (`v2pn-e2e.yml`).

Xray 26.10 and newer refuse private addresses for traffic from a VLESS inbound, so the demo server allows 127.0.0.1 with a `finalRules` entry.

## Pulling in a new v2rayN

```powershell
tools/sync-upstream.ps1          # try it and read the report
tools/sync-upstream.ps1 -Apply   # and accept it if everything is green
```

The script merges the latest v2rayN into a separate branch `sync/v2rayN-…`, builds V2pn and AmazTool, and runs the tests. The `v2pn` branch changes only when all of that passed and `-Apply` is given. The report goes to `docs/upstream-sync/`. It lists v2rayN's commits and has a "To port by hand" section: what v2rayN changed in the windows that V2pn rewrote its own way.

Why it works like this: the windows V2pn redrew are marked `merge=ours` in `v2rayN/v2rayN.Desktop/Views/.gitattributes`, and the READMEs, issue templates and `dependabot.yml` in the root `.gitattributes`. In a merge git keeps V2pn's version of them. New v2rayN settings in those windows have to be ported by hand; the report shows their diff. If v2rayN binds a new element in code, the build fails with a clear error ("no `cmbDnsMode`"), and that is the hint of what to port. GitHub workflows that v2rayN changed or added are removed again after the merge.

Exit codes: `0`: merged or nothing to merge; `2`: conflicts; `3`: does not build; `4`: tests failed. On any error `v2pn` stays as it was.

Once a week `.github/workflows/v2pn-upstream.yml` does the same and opens a pull request with the report. If something broke, the pull request is a draft. The build and the tests run v2rayN's code as it came, so that job has a read-only token that is not kept in the checkout; it hands the sync branch over as a git bundle to a second job, which runs nothing from the merged tree, checks the branch name, pushes the branch and opens the pull request.

### Rules that keep merges from breaking

- V2pn's new logic lives in its own files: `ServiceLib/V2pn/`, `v2rayN.Desktop/Common/`, `L.*.cs`, `AmazTool/Installer.cs`.
- If a v2rayN file has to change, keep the change to a couple of lines with a `// V2pn:` comment.
- If you rewrote a v2rayN window entirely, add it to `Views/.gitattributes`.
- The `merge.ours` driver is set only for the duration of a v2rayN merge (the script does that). Do not put it in the repository config: merges of V2pn's own branches would start silently losing changes in those files.
