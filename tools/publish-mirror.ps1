<#
.SYNOPSIS
  Copies a V2pn release to your own server, so installed copies can update from it when GitHub
  does not answer.

.DESCRIPTION
  A mirror is a folder of static files behind any web server (nginx, Caddy, object storage with
  a public URL). It has the layout of a GitHub releases page, which is what V2pn asks for:

    <root>/download/v<version>/<every file of the release>
    <root>/latest/download/release.json
    <root>/latest/download/release.json.sig
    <root>/latest/download/partner-index.json(.sig), partner-<id>.zip (what V2pn reads for a partner's tab)
    <root>/latest/download/partners.json(.sig) (empty, for V2pn 1.2.1 and older)

  The mirror does not have to be trusted: V2pn installs a package only when it matches
  release.json and release.json carries the release key's signature. A mirror that serves
  something else is skipped.

  The script uploads the packages first and switches "latest" last, so a V2pn that asks in the
  middle never sees a manifest whose packages are not there yet.

  To make V2pn use the mirror, add its address to V2pnUpdateSources in
  v2rayN/Directory.Build.targets (after the GitHub one, separated by "|") and release a version:
  copies from that version on know the mirror. docs/V2PN-RELEASES.md has the nginx example.

.EXAMPLE
  # From dist/release/1.0.1, over SSH (needs ssh and scp, which Windows 10+ has):
  tools/publish-mirror.ps1 -Version 1.0.1 -Target deploy@example.com:/var/www/v2pn

  # Take the files from the published GitHub release instead of a local build:
  tools/publish-mirror.ps1 -Version 1.0.1 -Target deploy@example.com:/var/www/v2pn -FromGitHub

  # Only lay the files out in a local folder (to upload some other way):
  tools/publish-mirror.ps1 -Version 1.0.1 -LocalRoot D:\mirror
#>
param(
    # A beta (1.5.0-beta.1) goes to download/v<version>/ only: "latest" stays the release everyone gets.
    [Parameter(Mandatory = $true)][ValidatePattern('\A[0-9]+\.[0-9]+\.[0-9]+(-beta\.[0-9]+)?\z', Options = 'None')][string]$Version,
    # user@host:/path/of/the/mirror/root
    [string]$Target,
    # Lay the mirror out here instead of (or before) uploading.
    [string]$LocalRoot,
    # Folder with the release files; dist/release/<version> by default.
    [string]$From,
    # Download the files of the published GitHub release with gh instead of using -From.
    [switch]$FromGitHub
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot '_common.ps1')

if (-not $Target -and -not $LocalRoot) { throw 'Say where to: -Target user@host:/path or -LocalRoot <folder>.' }
if ($Target) {
    if ($Target -cnotmatch '\A(?<login>(?:[A-Za-z0-9_][A-Za-z0-9._-]*@)?[A-Za-z0-9][A-Za-z0-9.-]*):(?<root>/[A-Za-z0-9._/-]+)\z') {
        throw '-Target must look like user@host:/absolute/path'
    }
    $login = $Matches.login
    $root = $Matches.root
}
if (-not $From) { $From = Join-Path $repo "dist/release/$Version" }

if ($FromGitHub) {
    $From = Join-Path ([IO.Path]::GetTempPath()) "v2pn-mirror-$Version"
    if (Test-Path $From) { Remove-Item -Recurse -Force $From }
    New-Item -ItemType Directory -Force $From | Out-Null
    Invoke-Checked 'gh' @('release', 'download', "v$Version", '--repo', 'Piwqust/V2pn', '--dir', $From)
}

$files = @(Get-ChildItem $From -File -ErrorAction SilentlyContinue)
foreach ($required in 'release.json', 'release.json.sig') {
    if ($files.Name -notcontains $required) { throw "$From has no $required. Build the release first (tools/release.ps1) or pass -FromGitHub." }
}
if ($Target) {
    Read-VerifiedReleaseManifest -From $From -Version $Version -VerifyPackages | Out-Null
}
else {
    $manifest = Get-Content (Join-Path $From 'release.json') -Raw | ConvertFrom-Json
    if ($manifest.version -ne $Version) { throw "release.json in $From is for $($manifest.version), not $Version." }
    foreach ($package in $manifest.files) {
        $file = Join-Path $From $package.name
        if (-not (Test-Path $file)) { throw "$($package.name) is listed in release.json but missing in $From." }
        if ((Get-FileHash -Algorithm SHA256 $file).Hash.ToLowerInvariant() -ne $package.sha256) { throw "$($package.name) does not match release.json." }
    }
}
Write-Host "V2pn ${Version}: $($files.Count) files, all packages match the manifest."
$beta = $Version.Contains('-')

if ($LocalRoot) {
    $versionDir = Join-Path $LocalRoot "download/v$Version"
    $latestDir = Join-Path $LocalRoot 'latest/download'
    New-Item -ItemType Directory -Force $versionDir, $latestDir | Out-Null
    Copy-Item -Force $files.FullName $versionDir
    if (-not $beta) { Copy-Item -Force (Join-Path $From 'release.json'), (Join-Path $From 'release.json.sig') $latestDir }
    # The partners are read from "latest" too.
    $partnerFiles = @($files | Where-Object { $_.Name -match '^(partners\.json(\.sig)?|partner-index\.json(\.sig)?|partner-[a-z0-9-]+\.zip)$' })
    if ($partnerFiles -and -not $beta) { Copy-Item -Force $partnerFiles.FullName $latestDir }
    Write-Host "Laid out in $LocalRoot"
}

if ($Target) {
    function Invoke-MirrorRemote([string]$action) {
        $start = New-Object Diagnostics.ProcessStartInfo
        $start.FileName = (Get-Command ssh -CommandType Application | Select-Object -First 1).Source
        $start.Arguments = '-- {0} "sh -c ''exec sh -s -- \"$@\"'' _ {1} v{2} {3}"' -f $login, $root, $Version, $action
        $start.UseShellExecute = $false
        $start.RedirectStandardInput = $true
        $script = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'mirror-remote.sh'))
        $process = [Diagnostics.Process]::Start($start)
        try {
            # Send the file unchanged. Windows PowerShell's native pipeline adds CRLF.
            $inputStream = $process.StandardInput
            try { $inputStream.BaseStream.Write($script, 0, $script.Length) }
            finally { $inputStream.Close() }
            $process.WaitForExit()
            if ($process.ExitCode -ne 0) { throw "ssh $action failed with exit code $($process.ExitCode)." }
        }
        finally { $process.Dispose() }
    }

    Invoke-MirrorRemote prepare
    # A beta goes to its own folder only, so a copy that updates from the mirror can still download it.
    Write-Host "Uploading to ${login}:$root/download/v$Version ..."
    Invoke-Checked 'scp' (@('-q', '--') + $files.FullName + @("${login}:$root/download/v$Version/"))
    if ($beta) {
        Write-Host "Done. The mirror has the packages of beta $Version; ""latest"" is unchanged."
        return
    }
    Invoke-MirrorRemote publish
    Write-Host "Done. The mirror now serves V2pn $Version."
}
