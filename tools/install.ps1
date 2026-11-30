# Installs V2pn for the current user with one command and no administrator rights:
#
#   irm https://github.com/Piwqust/V2pn/releases/latest/download/install.ps1 | iex
#
# Downloads the newest release, checks the signature of its list of files (release.json.sig, made
# with V2pn's release key, whose public half is built into this script) and then the package against
# that list (size and SHA-256), unpacks it to %LOCALAPPDATA%\Programs\V2pn, adds Start menu and
# desktop shortcuts, puts v2pnctl on the user's PATH and starts V2pn. At that first start V2pn moves over a v2rayN with servers found on this computer:
# servers, subscriptions, routing and settings. v2rayN is closed and stops starting with Windows;
# its own files are left as they are.
#
# A provider's people install this same V2pn; its tab comes from the provider's own button
# (a v2pn://add link with the provider's id) or a sign-in by code, not from the installer.
#
# Options, as environment variables set before the command:
#   $env:V2PN_DIR = 'D:\Apps\V2pn'    install somewhere else
#   $env:V2PN_NO_IMPORT = 1           do not move anything from v2rayN
#   $env:V2PN_NO_SHORTCUTS = 1        no shortcuts
#   $env:V2PN_NO_START = 1            do not start V2pn
#   $env:V2PN_SOURCE = <url>          another releases page or mirror (same layout as GitHub's; its
#                                     release.json must carry V2pn's signature all the same)
#   $env:NO_COLOR = 1                 no colours
#
# ASCII only: Windows PowerShell reads a downloaded script that has no charset as Latin-1, so every
# character drawn on screen beyond ASCII is made from its code.
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    }
    catch { }

    $repo = 'https://github.com/Piwqust/V2pn'
    $source = if ($env:V2PN_SOURCE) { $env:V2PN_SOURCE.TrimEnd('/') } else { "$repo/releases" }
    $dir = if ($env:V2PN_DIR) { $env:V2PN_DIR } else { Join-Path $env:LOCALAPPDATA 'Programs\V2pn' }
    $exe = Join-Path $dir 'V2pn.exe'
    $inv = [Globalization.CultureInfo]::InvariantCulture

    # ---- The screen ---------------------------------------------------------------------------
    # live: a console the installer can redraw, so progress stays on one line; anywhere else (a log,
    # a pipe, the ISE) it writes finished lines only. vt: the console takes ANSI colours. rich: its
    # font has the finer glyphs (Windows Terminal, VS Code); the classic console gets plainer ones.
    $live = $Host.Name -eq 'ConsoleHost' -and -not [Console]::IsOutputRedirected
    $vt = $live -and $Host.UI.SupportsVirtualTerminal -eq $true
    $rich = $vt -and ($env:WT_SESSION -or $env:TERM_PROGRAM -eq 'vscode')
    $colour = $live -and -not $env:NO_COLOR
    $width = 80
    if ($live) { try { $width = [Math]::Max(40, [Console]::WindowWidth) } catch { } }
    $esc = [char]27

    function Chr([int[]]$codes) { -join ($codes | ForEach-Object { [char]$_ }) }
    $g = @{
        ok   = if ($rich) { Chr 0x2713 } else { Chr 0x221A }
        bad  = if ($rich) { Chr 0x2717 } else { 'x' }
        dot  = Chr 0xB7
        ell  = Chr 0x2026
        fill = if ($rich) { Chr 0x2501 } else { Chr 0x2588 }
        rest = if ($rich) { Chr 0x2501 } else { Chr 0x2591 }
    }
    $spin = @($(if ($rich) { 0x280B, 0x2819, 0x2839, 0x2838, 0x283C, 0x2834, 0x2826, 0x2827, 0x2807, 0x280F } else { 0xB7, 0x2022, 0x25CF, 0x2022 }) | ForEach-Object { [string][char]$_ })
    # The app's Signal red and its neighbours; the last value is the nearest classic console colour.
    $palette = @{
        brand = 255, 61, 31, 'Red'
        ok    = 34, 181, 115, 'Green'
        bad   = 255, 90, 78, 'Red'
        dim   = 128, 134, 145, 'DarkGray'
        track = 72, 76, 84, 'DarkGray'
        link  = 90, 160, 255, 'Cyan'
        bold  = 255, 255, 255, 'White'
        face  = 255, 61, 31, 'Red'
        shade = 107, 25, 13, 'DarkRed'
    }
    $ui = @{ frame = 0; step = ''; installed = $false; open = $false }

    # Writes one line from (text, style) pairs. -Temp: a line the next one overwrites (progress); it
    # is not written at all where the screen cannot be redrawn.
    function Say([object[]]$parts = @(), [switch]$Temp) {
        if ($Temp -and -not $live) { return }
        $line = New-Object Text.StringBuilder
        if ($live) {
            if ($vt) { [void]$line.Append("`r$esc[2K") } else { [void]$line.Append("`r" + (' ' * ($width - 1)) + "`r") }
        }
        if ($colour -and -not $vt) {
            Write-Host $line.ToString() -NoNewline
            for ($i = 0; $i -lt $parts.Count; $i += 2) {
                $p = $palette[[string]$parts[$i + 1]]
                if ($p) { Write-Host $parts[$i] -NoNewline -ForegroundColor $p[3] } else { Write-Host $parts[$i] -NoNewline }
            }
        }
        else {
            for ($i = 0; $i -lt $parts.Count; $i += 2) {
                $text = [string]$parts[$i]
                $style = [string]$parts[$i + 1]
                if ($colour -and $style -eq 'bold') { [void]$line.Append("$esc[1m$text$esc[22m") }
                elseif ($colour -and $palette[$style]) {
                    $p = $palette[$style]
                    [void]$line.Append(("$esc[38;2;{0};{1};{2}m" -f $p[0], $p[1], $p[2]) + $text + "$esc[39m")
                }
                else { [void]$line.Append($text) }
            }
            Write-Host $line.ToString() -NoNewline
        }
        if (-not $Temp) { Write-Host '' }
        $ui.open = [bool]$Temp
    }

    function Step([string]$label, [object[]]$value) { Say (@('   ', '', $g.ok, 'ok', " $($label.PadRight(11))", '') + $value) }
    function Skip([string]$label, [string]$why) { Say @('   ', '', '-', 'dim', " $($label.PadRight(11))", '', $why, 'dim') }
    function Fact([string]$label, [object[]]$value) { Say (@('     ', '', $label.PadRight(11), 'dim') + $value) }
    function MB([double]$bytes) { [string]::Format($inv, '{0:0.0} MB', $bytes / 1MB) }
    function Words([string[]]$list) {
        if ($list.Count -le 1) { return [string]($list -join '') }
        ($list[0..($list.Count - 2)] -join ', ') + ' and ' + $list[-1]
    }

    # A progress line: spinner, bar and a tail of numbers that is cut short in a narrow console.
    function Show-Progress([string]$label, [double]$part, [string]$tail, [string]$short) {
        if (-not $live) { return }
        $ui.frame++
        $room = $width - 1 - 16 - 2 - $tail.Length
        if ($room -lt 10) { $tail = $short; $room = $width - 1 - 16 - 2 - $tail.Length }
        $bar = [Math]::Max(6, [Math]::Min(30, $room))
        # Double literals: with an int first argument PowerShell picks Math.Max(int, int) and rounds $part away.
        $filled = [int][Math]::Floor($bar * [Math]::Min(1.0, [Math]::Max(0.0, $part)))
        Say -Temp @('   ', '', $spin[$ui.frame % $spin.Count], 'brand', " $($label.PadRight(11))", '',
            ($g.fill * $filled), 'brand', ($g.rest * ($bar - $filled)), 'track', "  $tail", 'dim')
    }

    function Show-Header {
        Say
        if ($live -and $width -ge 44) {
            $rows = '##7   ##7######7 ######7 ###7   ##7',
                    '##!   ##!L====##7##F==##7####7  ##!',
                    '##!   ##! #####FJ######FJ##F##7 ##!',
                    'L##7 ##FJ##F===J ##F===J ##!L##7##!',
                    ' L####FJ #######7##!     ##! L####!',
                    '  L===J  L======JL=J     L=J  L===J'
            $glyph = @{ '#' = Chr 0x2588; '=' = Chr 0x2550; '!' = Chr 0x2551; 'F' = Chr 0x2554; '7' = Chr 0x2557; 'L' = Chr 0x255A; 'J' = Chr 0x255D; ' ' = ' ' }
            for ($r = 0; $r -lt $rows.Count; $r++) {
                # Signal red at the top to orange at the bottom; the outlines are a dark shade of the row.
                $t = $r / ($rows.Count - 1)
                $rgb = [int](255 - 13 * $t), [int](61 + 79 * $t), [int](31 + 9 * $t)
                $palette['face'] = $rgb[0], $rgb[1], $rgb[2], 'Red'
                $palette['shade'] = [int]($rgb[0] * 0.42), [int]($rgb[1] * 0.42), [int]($rgb[2] * 0.42), 'DarkRed'
                $parts = @('   ', '')
                $run = ''
                $kind = ''
                foreach ($ch in $rows[$r].ToCharArray()) {
                    $k = switch ([string]$ch) { '#' { 'face' } ' ' { '' } default { 'shade' } }
                    if ($k -ne $kind -and $run) { $parts += $run, $kind; $run = '' }
                    $kind = $k
                    $run += $glyph[[string]$ch]
                }
                if ($run) { $parts += $run, $kind }
                Say $parts
            }
            Say
            Say @('   A simple VPN client for Windows and macOS, by ', '', 'Piwqust', 'bold')
        }
        else {
            Say @('   ', '', 'V2pn', 'bold', ': a simple VPN client for Windows and macOS, by Piwqust', '')
        }
        Say @('   Built on v2rayN by 2dust ', 'dim', $g.dot, 'dim', ' GPL-3.0 ', 'dim', $g.dot, 'dim', ' ', '', ($repo -replace '^https://', ''), 'link')
        Say
    }

    function Start-V2pn {
        if ($env:V2PN_NO_START) { return }
        # Through Explorer: a program started from this console could be closed together with it.
        Start-Process -FilePath (Join-Path $env:WINDIR 'explorer.exe') -ArgumentList "`"$exe`""
    }

    # The body as it was served. The signature covers these exact bytes, so they are never decoded and
    # encoded again on the way, whatever type and charset the server gives them.
    function Get-Bytes([string]$url) {
        return , (Invoke-WebRequest -UseBasicParsing -Uri $url).RawContentStream.ToArray()
    }

    # The public halves of V2pn's release keys, separated by | (V2pnUpdateKeys in
    # v2rayN/Directory.Build.targets; tools/check-install-scripts.ps1 fails CI when they differ).
    # release.json is used only when release.json.sig is valid for one of them, wherever both came
    # from: a mirror set with V2PN_SOURCE is held to the same check.
    $releaseKeys = 'MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEF1jwl9+NW069mc9OSG/didQuIcb0MowrLCF8Qv7B2VH27Z0ujKDj6M8txvra7q4jxomLfQmIwMaBCthrxim4Ig==|MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEHBaFnsqLLFh36v+skklrJmKGzJ4OG5Lsqx1LrsIP4zifl88jz4CUYqntZo9rVy8P3daqVOj3Kpc1vkrgAnA3Dw=='

    # True when $signature (the text of release.json.sig: ECDSA P-256 over SHA-256, DER, base64) is
    # valid for $data with one of $keys (SubjectPublicKeyInfo, base64, separated by |), as V2pn checks
    # it (V2pnManifest.VerifySignature). Windows PowerShell 5.1 runs on .NET Framework, which cannot
    # import a SubjectPublicKeyInfo: the key's point goes into a CNG public key blob instead, and the
    # DER signature becomes the r|s pair that VerifyHash takes. Anything malformed is not valid.
    function Test-ReleaseSignature([byte[]]$data, [string]$signature, [string]$keys) {
        if (-not $data -or -not $signature -or -not $keys) { return $false }
        try { $der = [Convert]::FromBase64String($signature.Trim()) }
        catch { return $false }
        # SEQUENCE { INTEGER r, INTEGER s }; a P-256 signature is at most 72 bytes, so every length is one byte.
        if ($der.Length -lt 8 -or $der.Length -gt 72 -or $der[0] -ne 0x30 -or $der[1] -ne $der.Length - 2) { return $false }
        $rs = New-Object byte[] 64
        $at = 2
        foreach ($half in 0, 32) {
            if ($at + 2 -gt $der.Length -or $der[$at] -ne 0x02) { return $false }
            $length = [int]$der[$at + 1]
            $at += 2
            if ($length -lt 1 -or $length -gt 33 -or $at + $length -gt $der.Length) { return $false }
            # Big-endian with a leading zero when the top bit is set; r|s wants each in exactly 32 bytes.
            $skip = 0
            while ($skip -lt $length - 1 -and $der[$at + $skip] -eq 0) { $skip++ }
            $count = $length - $skip
            if ($count -gt 32) { return $false }
            [Array]::Copy($der, $at + $skip, $rs, $half + 32 - $count, $count)
            $at += $length
        }
        if ($at -ne $der.Length) { return $false }
        $sha = [Security.Cryptography.SHA256]::Create()
        try { $hash = $sha.ComputeHash($data) }
        finally { $sha.Dispose() }
        # A P-256 SubjectPublicKeyInfo is this header (id-ecPublicKey, prime256v1, an uncompressed point), then X and Y.
        $header = '3059301306072A8648CE3D020106082A8648CE3D03010703420004'
        foreach ($key in $keys.Split('|')) {
            try {
                $spki = [Convert]::FromBase64String($key.Trim())
                if ($spki.Length -ne 91 -or ([BitConverter]::ToString($spki, 0, 27) -replace '-', '') -ne $header) { continue }
                # BCRYPT_ECCKEY_BLOB: 'ECS1' (an ECDSA P-256 public key), 32 bytes per coordinate, then X and Y.
                $blob = New-Object byte[] 72
                [Array]::Copy([byte[]](0x45, 0x43, 0x53, 0x31, 0x20, 0, 0, 0), $blob, 8)
                [Array]::Copy($spki, 27, $blob, 8, 64)
                $cng = [Security.Cryptography.CngKey]::Import($blob, [Security.Cryptography.CngKeyBlobFormat]::EccPublicBlob)
                $ecdsa = New-Object Security.Cryptography.ECDsaCng -ArgumentList $cng
                try { if ($ecdsa.VerifyHash($hash, $rs)) { return $true } }
                finally { $ecdsa.Dispose(); $cng.Dispose() }
            }
            catch { }
        }
        return $false
    }

    # Downloads with a live bar and hashes on the way, so the check needs no second read of the file.
    function Receive-Package([string]$url, [string]$path, [long]$total) {
        $request = [Net.WebRequest]::Create($url)
        $request.UserAgent = 'V2pn-installer'
        $request.Timeout = 30000
        $request.ReadWriteTimeout = 60000
        $response = $request.GetResponse()
        $in = $null
        $out = $null
        $sha = [Security.Cryptography.SHA256]::Create()
        try {
            $in = $response.GetResponseStream()
            $out = [IO.File]::Create($path)
            $buffer = New-Object byte[] 262144
            $done = 0L
            $clock = [Diagnostics.Stopwatch]::StartNew()
            $shown = -1000L
            $mark = 0L
            $markBytes = 0L
            $speed = 0.0
            while (($n = $in.Read($buffer, 0, $buffer.Length)) -gt 0) {
                $out.Write($buffer, 0, $n)
                [void]$sha.TransformBlock($buffer, 0, $n, $null, 0)
                $done += $n
                $now = $clock.ElapsedMilliseconds
                if ($now - $shown -lt 100) { continue }
                $shown = $now
                if ($now - $mark -ge 500) {
                    $current = ($done - $markBytes) * 1000.0 / ($now - $mark)
                    $speed = if ($speed -gt 0) { 0.6 * $speed + 0.4 * $current } else { $current }
                    $mark = $now
                    $markBytes = $done
                }
                $left = if ($speed -gt 0) { [Math]::Ceiling(($total - $done) / $speed) } else { -1 }
                $eta = if ($left -ge 0) { '{0}:{1:00}' -f [int][Math]::Floor($left / 60), [int]($left % 60) } else { '-:--' }
                $part = $done / [Math]::Max(1, $total)
                $tail = [string]::Format($inv, '{0,3}%  {1:0.0}/{2:0.0} MB  {3:0.0} MB/s  {4}', [int][Math]::Floor($part * 100), ($done / 1MB), ($total / 1MB), ($speed / 1MB), $eta)
                Show-Progress 'Download' $part $tail ('{0,3}%' -f [int][Math]::Floor($part * 100))
            }
            [void]$sha.TransformFinalBlock((New-Object byte[] 0), 0, 0)
            @{
                size    = $done
                seconds = $clock.Elapsed.TotalSeconds
                sha256  = ([BitConverter]::ToString($sha.Hash) -replace '-', '').ToLowerInvariant()
            }
        }
        finally {
            if ($out) { $out.Dispose() }
            if ($in) { $in.Dispose() }
            $response.Dispose()
            $sha.Dispose()
        }
    }

    function Save-Package([string]$url, [string]$path, [long]$total) {
        for ($attempt = 1; ; $attempt++) {
            try { return Receive-Package $url $path $total }
            catch [Net.WebException], [IO.IOException] {
                if ($attempt -ge 3) { throw }
                Say -Temp @('   ', '', $spin[0], 'brand', ' Download   ', '', "the connection broke; trying again ($($attempt + 1) of 3)$($g.ell)", 'dim')
                Start-Sleep -Seconds (2 * $attempt)
            }
        }
    }

    function Add-InstallPath {
        $folder = (Resolve-Path -LiteralPath $dir).ProviderPath.TrimEnd('\', '/')
        $registry = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Environment')
        try {
            $path = [string]$registry.GetValue('Path', '', 'DoNotExpandEnvironmentNames')
            $present = $path.Split(';') | Where-Object {
                [Environment]::ExpandEnvironmentVariables($_.Trim().Trim('"')).TrimEnd('\', '/') -eq $folder
            } | Select-Object -First 1
            if (-not $present) {
                if ($path -and -not $path.EndsWith(';')) { $path += ';' }
                $registry.SetValue('Path', ($path + $folder), 'ExpandString')
                if (-not ('V2pnInstallerEnvironment' -as [type])) {
                    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class V2pnInstallerEnvironment {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam,
        string lParam, uint flags, uint timeout, out IntPtr result);
}
'@
                }
                $result = [IntPtr]::Zero
                [void][V2pnInstallerEnvironment]::SendMessageTimeout([IntPtr]0xffff, 0x001a,
                    [IntPtr]::Zero, 'Environment', 2, 1000, [ref]$result)
            }
        }
        finally { $registry.Dispose() }

        $present = $env:Path -split ';' | Where-Object { $_.Trim().Trim('"').TrimEnd('\', '/') -eq $folder } | Select-Object -First 1
        if (-not $present) { $env:Path = ($env:Path, $folder | Where-Object { $_ }) -join ';' }
    }

    # Unpacks straight into the install folder, V2pn.exe last: until it is there, an install cut
    # short is not taken for a finished one by the next run.
    function Install-Package([string]$zip, [string]$into) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $archive = [IO.Compression.ZipFile]::OpenRead($zip)
        try {
            # The package holds one folder, V2pn\, with the app in it.
            $files = @($archive.Entries | Where-Object { $_.FullName.StartsWith('V2pn/') -and $_.Name })
            $main = @($files | Where-Object { $_.FullName -eq 'V2pn/V2pn.exe' })
            if (-not $main) { throw 'The package has no V2pn.exe.' }
            $files = @($files | Where-Object { $_.FullName -ne 'V2pn/V2pn.exe' }) + $main
            $total = 0L
            foreach ($f in $files) { $total += $f.Length }
            $root = [IO.Path]::GetFullPath($into).TrimEnd('\') + '\'
            $done = 0L
            $count = 0
            foreach ($f in $files) {
                $target = [IO.Path]::GetFullPath((Join-Path $into ($f.FullName.Substring(5) -replace '/', '\')))
                if (-not $target.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)) { throw "The package has a file outside its folder: $($f.FullName)" }
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
                Show-Progress 'Install' ($done / [Math]::Max(1, $total)) ('{0}/{1} files  {2}' -f $count, $files.Count, $f.Name) ('{0}/{1}' -f $count, $files.Count)
                $ui.installed = $true
                [IO.Compression.ZipFileExtensions]::ExtractToFile($f, $target, $true)
                $done += $f.Length
                $count++
            }
            $cores = @()
            foreach ($core in @(@('xray', 'Xray'), @('sing_box', 'sing-box'), @('mihomo', 'mihomo'))) {
                if ($files | Where-Object { $_.FullName.StartsWith("V2pn/bin/$($core[0])/") }) { $cores += $core[1] }
            }
            @{ count = $files.Count; size = $total; cores = $cores }
        }
        finally { $archive.Dispose() }
    }

    $work = $null
    try {
        if ($live) { try { [Console]::CursorVisible = $false } catch { } }
        Show-Header

        if (Test-Path $exe) {
            $ui.installed = $true
            $ui.step = 'PATH'
            Add-InstallPath
            $have = ''
            try { $have = ' ' + ([string]((Get-Item $exe).VersionInfo.ProductVersion) -split '\+')[0] } catch { }
            Step 'Installed' @("V2pn$have is already in ", '', $dir, 'bold')
            Say @("     It keeps itself up to date$(if ($env:V2PN_NO_START) { '.' } else { '; opening it.' })", 'dim')
            Say
            Start-V2pn
            return
        }

        $cpu = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }
        $arch = if ($cpu -eq 'ARM64') { 'arm64' } else { 'x64' }
        $name = "V2pn-windows-$arch.zip"

        $ui.step = 'Release'
        Say -Temp @('   ', '', $spin[2], 'brand', " Looking for the newest V2pn$($g.ell)", 'dim')
        $listed = Get-Bytes "$source/latest/download/release.json"
        # Nothing in release.json is used, not even the version, until its signature is checked.
        $ui.step = 'Signature'
        $signature = ''
        try { $signature = [Text.Encoding]::ASCII.GetString((Get-Bytes "$source/latest/download/release.json.sig")) }
        catch { throw "Could not download release.json.sig, the signature of the newest release, so it cannot be checked. $($_.Exception.Message)" }
        if (-not (Test-ReleaseSignature $listed $signature $releaseKeys)) {
            throw "The newest release's list of files (release.json) is not signed with V2pn's release key, so it is not used."
        }
        $ui.step = 'Release'
        $manifest = [Text.Encoding]::UTF8.GetString($listed) | ConvertFrom-Json
        $file = $manifest.files | Where-Object { $_.name -eq $name } | Select-Object -First 1
        if (-not $file) { throw "V2pn $($manifest.version) has no package for this computer ($name)." }
        $version = [string]$manifest.version
        $published = ''
        try { $published = ([datetime]$manifest.published).ToUniversalTime().ToString('d MMM yyyy', $inv) } catch { }

        Fact 'Version' @($version, 'bold', $(if ($published) { "   published $published" } else { '' }), 'dim')
        Fact 'Package' @($name, '', "   $(MB $file.size), Windows $(if ($arch -eq 'arm64') { 'on ARM' } else { 'x64' })", 'dim')
        Fact 'From' @(($source -replace '^https?://', ''), '')
        Fact 'Signature' @("checked, V2pn's release key", '')
        Fact 'Into' @($dir, '')
        Fact 'Rights' @('this Windows user only, no administrator needed', '')
        Say

        $work = Join-Path ([IO.Path]::GetTempPath()) ('v2pn-install-' + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Force $work | Out-Null
        $zip = Join-Path $work $name

        $ui.step = 'Download'
        $got = Save-Package "$source/download/v$version/$name" $zip ([long]$file.size)
        $secs = [Math]::Max(0.1, $got.seconds)
        Step 'Download' @((MB $got.size), '', [string]::Format($inv, '   in {0:0.#} s, {1:0.0} MB/s', $secs, ($got.size / 1MB / $secs)), 'dim')

        $ui.step = 'Check'
        if ($got.size -ne [long]$file.size -or $got.sha256 -ne $file.sha256) {
            throw 'The download does not match the signed release (size or SHA-256).'
        }
        Step 'Check' @('size and SHA-256 match the signed release', '', "   $($got.sha256.Substring(0, 8))$($g.ell)$($got.sha256.Substring(56))", 'dim')

        $ui.step = 'Install'
        $put = Install-Package $zip $dir
        $what = if ($put.cores.Count) { 'V2pn with ' + (Words $put.cores) } else { 'V2pn' }
        Step 'Install' @($what, '', "   $($put.count) files, $(MB $put.size)", 'dim')

        $ui.step = 'PATH'
        Add-InstallPath

        if ($env:V2PN_NO_SHORTCUTS) { Skip 'Shortcuts' 'none (V2PN_NO_SHORTCUTS)' }
        else {
            $ui.step = 'Shortcuts'
            $shell = New-Object -ComObject WScript.Shell
            foreach ($folder in [Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop')) {
                $link = $shell.CreateShortcut((Join-Path $folder 'V2pn.lnk'))
                $link.TargetPath = $exe
                $link.WorkingDirectory = $dir
                $link.Save()
            }
            Step 'Shortcuts' @('Start menu and desktop', '')
        }

        if ($env:V2PN_NO_IMPORT) { Skip 'v2rayN' 'left alone (V2PN_NO_IMPORT)' }
        else {
            $ui.step = 'v2rayN'
            # Read by V2pn at its first start (V2pnImport.AutoMarker); Explorer passes it no arguments.
            $temps = Join-Path $dir 'guiTemps'
            New-Item -ItemType Directory -Force $temps | Out-Null
            Set-Content -Path (Join-Path $temps 'V2pnImport.txt') -Value 'auto' -Encoding Ascii
            Step 'v2rayN' @('if it is here with servers, V2pn takes them over at its first start', '')
        }

        Say
        Say @('   ', '', "V2pn $version", 'bold', " is ready.$(if ($env:V2PN_NO_START) { '' } else { ' Opening it now.' })", '')
        Say @('   It keeps itself up to date. Questions and problems: ', 'dim', "$repo/issues", 'link')
        Say
        Start-V2pn
    }
    catch {
        $global:LASTEXITCODE = 1
        $problem = $_.Exception
        while ($problem.InnerException) { $problem = $problem.InnerException }
        if (-not $live -and $Host.Name -eq 'ConsoleHost') {
            [Console]::Error.WriteLine(('{0}: {1}' -f $ui.step, $problem.Message))
        }
        else {
            Say @('   ', '', $g.bad, 'bad', " $($ui.step.PadRight(11))", '', $problem.Message, 'bad')
            Say
            if (-not $ui.installed) {
                Say @('   Nothing was installed. Run the command again, or download V2pn from ', 'dim', "$source/latest", 'link')
                Say
            }
        }
        if ($PSCommandPath) { exit 1 }
        return
    }
    finally {
        if ($live) {
            # Stopped with Ctrl+C on a progress line: the prompt goes on a line of its own. Write-Host
            # may refuse to write in a pipeline that is being stopped; the console does not.
            if ($ui.open) { [Console]::WriteLine() }
            try { [Console]::CursorVisible = $true } catch { }
        }
        if ($work) { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
    }
}
