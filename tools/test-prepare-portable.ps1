#requires -Version 5.1
# Inert ZIP entries and synthetic configuration only. No application or Windows process is started or stopped.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
$parent = [IO.Path]::GetFullPath([IO.Path]::Combine($env:LOCALAPPDATA,'Temp'))
$leaf = 'v2pn-copy-test-' + [guid]::NewGuid().ToString('N')
$root = [IO.Path]::Combine($parent,$leaf)
if ([IO.Directory]::Exists($root)) { throw 'Test folder already exists.' }
[void][IO.Directory]::CreateDirectory($root)
$previous = $env:V2PN_FIXTURE_RUNNING
try {
    $fixture = Join-Path $root 'prepare-portable.ps1'
    $source = Join-Path $root 'Мой VPN'
    $output = Join-Path $root 'Результаты'
    $text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'prepare-portable.ps1'))
    # Replace just the process query in the temporary copy. The published script has no test bypass.
    $selector = "[Diagnostics.Process]::GetProcessesByName('V2pn').Length -ne 0"
    if (!$text.Contains($selector)) { throw 'Process fixture requires review.' }
    $text = $text.Replace($selector, '$env:V2PN_FIXTURE_RUNNING -eq "yes"')
    [IO.File]::WriteAllText($fixture,$text,[Text.UTF8Encoding]::new($true))
    $env:V2PN_FIXTURE_RUNNING = 'no'
    $manifest = Join-Path $root 'SHA256SUMS.txt'
    function New-FixtureArchive([string]$Version, [string]$Extra = '') {
        $rel = if ($Version -eq '1.10.0') { 'rollback/V2pn-1.10.0-x64.zip' } else { $Version + '/V2pn-windows-x64.zip' }
        $path = Join-Path $root $rel
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
        $fs = [IO.File]::Create($path)
        try {
            $zip = [IO.Compression.ZipArchive]::new($fs,'Create',$true)
            try {
                $files = @('V2pn.exe','bin/xray/xray.exe','bin/sing_box/sing-box.exe','bin/mihomo/mihomo.exe','bin/xray/wintun.dll','bin/geosite.dat','bin/geoip.dat')
                if ($Extra) { $files += $Extra }
                foreach ($name in $files) {
                    $stream = $zip.CreateEntry('V2pn/' + $name).Open()
                    try { $stream.WriteByte(42) } finally { $stream.Dispose() }
                }
            } finally { $zip.Dispose() }
        } finally { $fs.Dispose() }
        $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
        [IO.File]::WriteAllText($manifest, "$hash  $rel")
    }
    function Assert-Rejected([scriptblock]$Action, [string]$Reason) {
        try { & $Action | Out-Null }
        catch {
            if ($_.Exception.Message -notmatch $Reason) { throw }
            return
        }
        throw "Expected rejection matching $Reason"
    }
    $profile = Join-Path $source 'guiConfigs'
    [void][IO.Directory]::CreateDirectory($profile)
    [IO.File]::WriteAllText((Join-Path $source 'V2pn.exe'), 'inert')
    $settings = Join-Path $profile 'guiNConfig.json'
    $db = Join-Path $profile 'guiNDB.db'
    [IO.File]::WriteAllText($db, "SQLite format 3" + [char]0 + "fixture")
    $basic = '{"UiItem":{},"Inbound":[{"AllowLANConn":true,"LocalPort":10808}]}'
    [IO.File]::WriteAllText($settings,$basic)
    $arguments = @{ SourceFolder=$source; DestinationRoot=$output }
    [void][IO.Directory]::CreateDirectory((Join-Path $source 'bin'))
    foreach ($asset in 'geosite.dat','geoip.dat') {
        [IO.File]::WriteAllText((Join-Path $source "bin/$asset"), "custom $asset")
    }
    $expectedCopies = 0
    foreach ($v in '1.10.0','1.10.1','1.10.2','1.10.3','1.10.4','1.10.5','1.10.6','1.10.7','1.10.8') {
        New-FixtureArchive $v
        $separate = & $fixture -Version $v -Clean -DestinationRoot $output
        if (![IO.File]::Exists((Join-Path $separate 'V2pn.exe')) -or [IO.Directory]::Exists((Join-Path $separate 'guiConfigs'))) {
            throw 'Unexpected clean extraction.'
        }
        $copy = & $fixture -Version $v @arguments
        if ($copy -eq $source -or $copy -eq $separate -or [IO.File]::ReadAllText((Join-Path $copy 'guiConfigs/guiNConfig.json')) -cne $basic) {
            throw 'Settings mismatch.'
        }
        $expectedCopies += 2
        foreach ($asset in 'geosite.dat','geoip.dat') {
            if ([IO.File]::ReadAllText((Join-Path $copy "bin/$asset")) -ne "custom $asset" -or
                [IO.File]::ReadAllText((Join-Path $separate "bin/$asset")) -eq "custom $asset") {
                throw 'Routing data mismatch.'
            }
        }
        if ([IO.File]::ReadAllText($settings) -cne $basic) { throw 'Source changed.' }
    }
    $env:V2PN_FIXTURE_RUNNING = 'yes'
    Assert-Rejected { & $fixture -Version 1.10.8 @arguments } 'V2pn работает'
    $env:V2PN_FIXTURE_RUNNING = 'no'
    $busy = [IO.File]::Open($db,'Open','Read','None')
    try { Assert-Rejected { & $fixture -Version 1.10.8 @arguments } 'файлы свободны' }
    finally { $busy.Dispose() }
    foreach ($v in '1.10.2','1.10.3','1.10.4','1.10.5','1.10.6','1.10.7','1.10.8') {
        New-FixtureArchive $v
        $limited = $basic.Replace('{}','{"V2pnTrustedLan":"demo-network"}')
        [IO.File]::WriteAllText($settings,$limited)
        $trusted = & $fixture -Version $v @arguments
        $expectedCopies++
        if ([IO.File]::ReadAllText((Join-Path $trusted 'guiConfigs/guiNConfig.json')) -cne $limited) {
            throw 'Lost trusted LAN configuration.'
        }
    }
    # Lists of the person's own (ext:my-lists.dat:tag, sing-box .srs) go along too; the core, its cache and other folders do not.
    [IO.File]::WriteAllText($settings,$basic)
    $bin = Join-Path $source 'bin'
    foreach ($dir in 'srss','xray','naive') { [void][IO.Directory]::CreateDirectory((Join-Path $bin $dir)) }
    foreach ($name in 'my-lists.dat','srss/geosite-ru-blocked.srs','cache.db','xray/xray.exe','naive/naive.exe') {
        [IO.File]::WriteAllText((Join-Path $bin $name), 'mine')
    }
    New-FixtureArchive '1.10.8'
    $rules = & $fixture -Version 1.10.8 @arguments
    $expectedCopies++
    foreach ($name in 'my-lists.dat','srss/geosite-ru-blocked.srs') {
        if ([IO.File]::ReadAllText((Join-Path $rules "bin/$name")) -cne 'mine') { throw "Rule list lost: $name" }
    }
    if ([IO.File]::ReadAllText((Join-Path $rules 'bin/xray/xray.exe')) -cne '*') { throw 'The core must come from the package.' }
    foreach ($name in 'cache.db','naive') { if (Test-Path -LiteralPath (Join-Path $rules "bin/$name")) { throw "Unexpected copy: $name" } }
    New-FixtureArchive '1.10.1'
    foreach ($field in '"V2pnTrustedLan":"home"','"V2pnTemporaryRoutes":[{}]','"V2pnProxyApps":[{}]') {
        [IO.File]::WriteAllText($settings,$basic.Replace('{}','{' + $field + '}'))
        Assert-Rejected { & $fixture -Version 1.10.1 @arguments } 'Старая версия'
    }
    New-FixtureArchive '1.10.0'
    [IO.File]::WriteAllText($settings,$basic.Replace('"LocalPort"', '"NewPort4LAN":true,"LocalPort"'))
    Assert-Rejected { & $fixture -Version 1.10.0 @arguments } 'отдельный порт'
    [IO.File]::WriteAllText($settings,'{broken')
    Assert-Rejected { & $fixture -Version 1.10.0 @arguments } 'Не удалось прочитать'
    [IO.File]::WriteAllText($settings,$basic)
    [IO.File]::WriteAllText($manifest, ('0' * 64) + '  rollback/V2pn-1.10.0-x64.zip')
    Assert-Rejected { & $fixture -Version 1.10.0 @arguments } 'SHA-256'
    foreach ($extra in 'bin/../../escape','bin/XRAY/xray.exe','guiConfigs/guiNConfig.json','bin/AUX.txt','bin/bad:stream') {
        New-FixtureArchive '1.10.2' $extra
        Assert-Rejected { & $fixture -Version 1.10.2 @arguments } 'Недопустимый'
    }
    Assert-Rejected { & $fixture -Version 1.10.2 -Clean -DestinationRoot $source } 'внутри существующего'
    if (([IO.Directory]::GetDirectories($output)).Length -ne $expectedCopies) { throw 'Partial output left behind.' }
    Write-Output "PASS: $expectedCopies isolated extractions, 14 rejected cases. No application was run."
} finally {
    $env:V2PN_FIXTURE_RUNNING = $previous
    $resolved = (Resolve-Path -LiteralPath $root).ProviderPath
    if ($resolved -eq $root -and [IO.Path]::GetDirectoryName($resolved) -eq $parent -and
        [IO.Path]::GetFileName($resolved) -eq $leaf -and $leaf -match '^v2pn-copy-test-[a-f0-9]{32}$' -and
        !([IO.File]::GetAttributes($resolved) -band [IO.FileAttributes]::ReparsePoint)) {
        [IO.Directory]::Delete($resolved,$true)
    }
}
