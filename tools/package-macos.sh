#!/usr/bin/env bash
# Builds V2pn's macOS packages. Run on a Mac (CI does): it needs codesign, ditto, diskutil, SetFile (Xcode's command
# line tools) and Python 3.11 or later.
#
#   tools/package-macos.sh <version> <arm64|x64> [output folder]
#
# Writes into the output folder (dist/release/<version> by default):
#   V2pn-macos-<arch>.zip   V2pn.app zipped; what an installed V2pn downloads to update itself
#   V2pn-macos-<arch>.dmg   the same app in a disk image, for people: its window, background and icon are in
#                           tools/installer/macos (dmgbuild, pinned there by hash, writes them without Finder)
#
# V2PN_NO_CORES=1 leaves the cores out (CI's smoke test: the app must start, not connect).
#
# For a Mac without the .NET SDK (testing a build made elsewhere):
#   V2PN_PUBLISH_DIR=<folder>  the output of "dotnet publish -r osx-<arch>" for AmazTool, v2pnctl and V2pn,
#                              published into one folder; nothing is built here
#   V2PN_CORES_ZIP=<file>      the core bundle, already downloaded; it is still checked against
#                              tools/cores.lock.json
#   V2PN_LEGACY_UPDATER=<file> the old updater (tools/installer/macos/legacy-updater.txt), already taken out of
#                              that release's zip; it is still checked against the hash there
#   V2PN_PLAIN_DMG=1           a disk image with nothing but the app and the shortcut, without Python or a network
#
# Signing: every program in the bundle carries an ad-hoc signature, which Apple silicon requires
# to run anything at all. The app is not signed with an Apple Developer ID and not notarized, so
# the first launch of a downloaded copy needs "Open Anyway" in System Settings > Privacy &
# Security (README explains). The bundle as a whole is deliberately not sealed: it holds data
# files next to the programs (cores, geo files), a sealed bundle keeps their signatures in
# extended attributes, and those are lost when a zip is unpacked by anything but Finder, turning
# "unidentified developer" into "damaged".
set -euo pipefail

VERSION="${1:?usage: package-macos.sh <version> <arm64|x64> [output folder]}"
ARCH="${2:?usage: package-macos.sh <version> <arm64|x64> [output folder]}"
REPO="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${3:-$REPO/dist/release/$VERSION}"
RID="osx-$ARCH"

if ! [[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-beta\.[0-9]+)?$ ]]; then
    echo "version must look like 1.2.3 or 1.2.3-beta.1" >&2
    exit 2
fi
BUNDLE_VERSION="${VERSION%%-*}"
case "$ARCH" in arm64|x64) ;; *) echo "architecture must be arm64 or x64" >&2; exit 2 ;; esac
[[ "$(uname)" == "Darwin" ]] || { echo "package-macos.sh runs on macOS only" >&2; exit 2; }

mkdir -p "$OUT"
OUT="$(cd "$OUT" && pwd)"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
APP="$WORK/V2pn.app"
# Everything is put together in a plain folder and becomes Contents/MacOS at the end: inside a
# bundle codesign takes the main program for the whole app and tries to seal the folder.
MACOS="$WORK/stage"
mkdir -p "$MACOS" "$APP/Contents/Resources"

PROPS=(-p:SelfContained=true "-p:V2pnVersion=$VERSION" -p:V2pnChannel=release)

if [[ -n "${V2PN_PUBLISH_DIR:-}" ]]; then
    echo "== $RID: using the build in $V2PN_PUBLISH_DIR"
    cp -R "$V2PN_PUBLISH_DIR"/. "$MACOS/"
else
    commit="$(git -C "$REPO" rev-parse --short HEAD 2>/dev/null || true)"
    if [[ -n "$commit" ]]; then
        if [[ -n "$(git -C "$REPO" status --porcelain)" ]]; then commit+="+"; fi
        PROPS+=("-p:V2pnCommit=$commit")
    fi
    echo "== $RID: AmazTool"
    dotnet publish "$REPO/v2rayN/AmazTool/AmazTool.csproj" -c Release -r "$RID" -p:PublishTrimmed=true "${PROPS[@]}" -v q -nologo -o "$MACOS"
    # The command line and MCP server, in Contents/MacOS next to V2pn (v2rayN/V2pnCtl).
    echo "== $RID: v2pnctl"
    dotnet publish "$REPO/v2rayN/V2pnCtl/V2pnCtl.csproj" -c Release -r "$RID" -p:PublishTrimmed=true "${PROPS[@]}" -v q -nologo -o "$MACOS"
    # Precompiled, as on Windows (release.ps1): on an M5 Pro the window is there in 0.78 s instead of 1.12 and the
    # settings open in 0.15 s instead of 0.24 the first time, for 41 MB more memory and 38 MB more on disk.
    echo "== $RID: V2pn $VERSION"
    dotnet publish "$REPO/v2rayN/v2rayN.Desktop/v2rayN.Desktop.csproj" -c Release -r "$RID" -p:PublishReadyToRun=true "${PROPS[@]}" -v q -nologo -o "$MACOS"
fi
find "$MACOS" \( -name '*.pdb' -o -name '*.dbg' \) -delete

# The updater of this version is V2pnUpdater: V2pn copies it out of the bundle and runs the copy. Under its old name
# goes the updater of 1.8.0, unchanged, which the copies up to 1.8.0 run from inside and read from after the swap.
mv "$MACOS/AmazTool" "$MACOS/V2pnUpdater"
read -r LEGACY_RELEASE LEGACY_SHA < <(awk -v arch="$ARCH" '$1 == "release" { r = $2 } $1 == arch { print r, $2 }' \
    "$REPO/tools/installer/macos/legacy-updater.txt")
if [[ -n "${V2PN_LEGACY_UPDATER:-}" ]]; then
    cp "$V2PN_LEGACY_UPDATER" "$WORK/legacy-updater"
else
    echo "== $RID: the updater of $LEGACY_RELEASE, for the copies up to it"
    curl -fsSL --retry 3 -o "$WORK/legacy.zip" \
        "https://github.com/Piwqust/V2pn/releases/download/$LEGACY_RELEASE/V2pn-macos-$ARCH.zip"
    unzip -p "$WORK/legacy.zip" V2pn.app/Contents/MacOS/AmazTool > "$WORK/legacy-updater"
    rm -f "$WORK/legacy.zip"
fi
echo "$LEGACY_SHA  $WORK/legacy-updater" | shasum -a 256 -c - >/dev/null \
    || { echo "The updater of $LEGACY_RELEASE for $ARCH does not match tools/installer/macos/legacy-updater.txt. Nothing was packaged." >&2; exit 1; }
cp "$WORK/legacy-updater" "$MACOS/AmazTool"

if [[ "${V2PN_NO_CORES:-}" != "1" ]]; then
    echo "== $RID: cores"
    read -r CORE_URL CORE_SHA < <(python3 -c '
import json, sys
target = json.load(open(sys.argv[1], encoding="utf-8-sig"))["targets"][sys.argv[2]]
print(target["url"], target["sha256"])' "$REPO/tools/cores.lock.json" "$RID")
    if [[ -n "${V2PN_CORES_ZIP:-}" ]]; then
        cp "$V2PN_CORES_ZIP" "$WORK/cores.zip"
    else
        curl -fsSL --retry 3 -o "$WORK/cores.zip" "$CORE_URL"
    fi
    echo "$CORE_SHA  $WORK/cores.zip" | shasum -a 256 -c - >/dev/null \
        || { echo "The core bundle for $RID does not match tools/cores.lock.json. Nothing was packaged." >&2; exit 1; }
    unzip -q "$WORK/cores.zip" -d "$WORK/cores"
    # The bundle has a single top folder (v2rayN-macos-arm64/bin/...); its content goes next to V2pn.
    cp -R "$WORK"/cores/*/. "$MACOS/"
    python3 "$REPO/tools/stage_cores.py" "$RID" "$MACOS"
fi

cp "$MACOS/v2rayN.icns" "$APP/Contents/Resources/AppIcon.icns"
# With this file next to the program, V2pn keeps settings, logs and cores in
# ~/Library/Application Support/V2pn, so replacing the bundle (an update) never touches them.
echo "When this file exists, the app does not store its data in this folder." > "$MACOS/NotStoreConfigHere.txt"
chmod +x "$MACOS/V2pn" "$MACOS/V2pnUpdater" "$MACOS/AmazTool" "$MACOS/v2pnctl"

cat > "$APP/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key>
  <string>en</string>
  <key>CFBundleLocalizations</key>
  <array>
    <string>en</string>
    <string>ru</string>
    <string>zh-Hans</string>
    <string>zh-Hant</string>
    <string>fa</string>
    <string>fr</string>
    <string>hu</string>
  </array>
  <key>CFBundleDisplayName</key>
  <string>V2pn</string>
  <key>CFBundleName</key>
  <string>V2pn</string>
  <key>CFBundleExecutable</key>
  <string>V2pn</string>
  <key>CFBundleIdentifier</key>
  <string>io.github.piwqust.v2pn</string>
  <key>CFBundleIconFile</key>
  <string>AppIcon</string>
  <key>CFBundlePackageType</key>
  <string>APPL</string>
  <key>CFBundleShortVersionString</key>
  <string>${BUNDLE_VERSION}</string>
  <key>CFBundleVersion</key>
  <string>${BUNDLE_VERSION}</string>
  <key>CFBundleURLTypes</key>
  <array>
    <dict>
      <key>CFBundleURLName</key>
      <string>io.github.piwqust.v2pn.add</string>
      <key>CFBundleURLSchemes</key>
      <array>
        <string>v2pn</string>
      </array>
    </dict>
  </array>
  <key>LSApplicationCategoryType</key>
  <string>public.app-category.utilities</string>
  <key>LSMinimumSystemVersion</key>
  <string>13.6</string>
  <key>NSHighResolutionCapable</key>
  <true/>
  <key>NSHumanReadableCopyright</key>
  <string>V2pn contributors. Based on v2rayN by 2dust. GPL-3.0.</string>
</dict>
</plist>
EOF

# Ad-hoc sign every program that is not validly signed yet (the .NET SDK and the Go linker
# usually have signed theirs already).
IDENTITY="${CODESIGN_IDENTITY:--}"
while IFS= read -r -d '' file; do
    if file -b "$file" | grep -q 'Mach-O'; then
        codesign --verify "$file" 2>/dev/null || codesign --force --sign "$IDENTITY" "$file"
    fi
done < <(find "$MACOS" -type f -print0)

mv "$MACOS" "$APP/Contents/MacOS"

ZIP="$OUT/V2pn-macos-$ARCH.zip"
rm -f "$ZIP"
# ditto keeps the execute bits; --norsrc keeps Finder metadata folders (__MACOSX) out of the zip.
ditto -c -k --norsrc --keepParent "$APP" "$ZIP"

DMG="$OUT/V2pn-macos-$ARCH.dmg"
rm -f "$DMG"
if [[ "${V2PN_PLAIN_DMG:-}" == "1" ]]; then
    mkdir "$WORK/dmg"
    cp -R "$APP" "$WORK/dmg/"
    ln -s /Applications "$WORK/dmg/Applications"
    hdiutil create -quiet -volname "V2pn" -srcfolder "$WORK/dmg" -ov -format UDZO "$DMG"
else
    PYTHON=""
    for p in python3 python3.14 python3.13 python3.12 python3.11; do
        if command -v "$p" >/dev/null && "$p" -c 'import sys; sys.exit(sys.version_info < (3, 11))' 2>/dev/null; then
            PYTHON="$p"
            break
        fi
    done
    if [[ -z "$PYTHON" ]]; then
        echo "The disk image needs Python 3.11 or later (brew install python), or V2PN_PLAIN_DMG=1 for a plain one." >&2
        exit 1
    fi
    "$PYTHON" -m venv "$WORK/venv"
    "$WORK/venv/bin/pip" install --quiet --disable-pip-version-check --retries 5 --require-hashes \
        -r "$REPO/tools/installer/macos/requirements.txt"
    "$WORK/venv/bin/dmgbuild" -s "$REPO/tools/installer/macos/settings.py" \
        -D here="$REPO/tools/installer/macos" -D app="$APP" "V2pn" "$DMG" >"$WORK/dmg.log" 2>&1 \
        || { cat "$WORK/dmg.log" >&2; exit 1; }
fi

echo "== $(basename "$ZIP")  $(du -h "$ZIP" | cut -f1)"
echo "== $(basename "$DMG")  $(du -h "$DMG" | cut -f1)"
