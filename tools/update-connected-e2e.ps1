<#
.SYNOPSIS
  V2pn updating itself while it is connected, and what it does when the server or the rule lists fail.

.DESCRIPTION
  tools/update-e2e.ps1 drives a V2pn that is switched off. A person's V2pn is usually on, and that is where an update
  hurts, so this one runs a real connection: xray from -CoresFrom serves a local VLESS server (tools/demo/demo_sub.py),
  the sandbox (tools/sandbox.ps1) is connected to it with v2pnctl, and the packages come from the folder update-e2e.ps1
  has built them in (-WorkDir). Nothing of the V2pn in use is touched: own folders, own ports, windows off the screen, no
  system proxy, nothing stopped by name.

    connected  a downloaded update installs at the next start: only after the connection is verified, and the new version
               must bring the same server back before the old one is given up.
    broken     the new version starts but cannot connect: the old version, its settings and its connection come back.
    lists      the rule lists beside the cores are replaced by ones without the list the route names: V2pn must say which
               kind of thing is missing, not only that the configuration was refused.
    dead       the server stops answering: the check must say so (NoResponse), which is what automatic switching and
               "Find a working server" wait for.

  Needs python and internet access (the check address of V2pn). Takes about 6 minutes.

.EXAMPLE
  tools/update-e2e.ps1 -Only manual
  tools/update-connected-e2e.ps1 -CoresFrom dist/V2pn-win-x64
#>
param(
    [Parameter(Mandatory = $true)][string]$CoresFrom,
    [string]$Old = '1.0.0',
    [string]$New = '1.0.1',
    [string]$WorkDir = (Join-Path ([IO.Path]::GetTempPath()) 'v2pn-update-e2e'),
    [int]$ReleasePort = 18765,
    [int]$Port = 27810,
    [int]$SubPort = 27850,
    [int]$ServerPort = 27851,
    [string]$Python = 'python',
    [ValidateSet('connected', 'broken', 'lists', 'dead')][string[]]$Only = @('connected', 'broken', 'lists', 'dead')
)

$ErrorActionPreference = 'Stop'
$env:V2PN_BACKGROUND = '1'
try { [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false) } catch { }
$CoresFrom = [IO.Path]::GetFullPath($CoresFrom)
$rel = Join-Path $WorkDir 'releases'
$xray = Join-Path $CoresFrom 'bin\xray\xray.exe'
if (-not (Test-Path $xray)) { throw "No xray in $CoresFrom\bin\xray" }
foreach ($version in $Old, $New) {
    if (-not (Test-Path (Join-Path $rel "$version/V2pn-windows-x64.zip"))) { throw "No package $version in $rel; run tools/update-e2e.ps1 first." }
}
$failed = 0

function Assert([bool]$Ok, [string]$Text) {
    Write-Host ("  [{0}] {1}" -f ($(if ($Ok) { 'ok' } else { 'FAIL' })), $Text)
    if (-not $Ok) { $script:failed++ }
}

function Wait-Until([scriptblock]$Test, [int]$Seconds) {
    $end = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $end) {
        $value = & $Test
        if ($value) { return $value }
        Start-Sleep -Milliseconds 700
    }
    return $null
}

function Stop-Tree([int]$Id) {
    foreach ($child in @(Get-CimInstance Win32_Process -Filter "ParentProcessId = $Id" -ErrorAction SilentlyContinue)) { Stop-Tree ([int]$child.ProcessId) }
    Stop-Process -Id $Id -Force -ErrorAction SilentlyContinue
}

function Start-Demo {
    $quote = { param($s) '"' + $s + '"' }
    $p = Start-Process -FilePath $Python -WindowStyle Hidden -PassThru -ArgumentList @(
        (& $quote (Join-Path $PSScriptRoot 'demo\demo_sub.py')), (& $quote $xray), $SubPort, $ServerPort) `
        -RedirectStandardOutput (Join-Path $WorkDir 'demo.txt') -RedirectStandardError (Join-Path $WorkDir 'demo-errors.txt')
    if (-not (Wait-Until { try { $c = [Net.Sockets.TcpClient]::new('127.0.0.1', $ServerPort); $c.Dispose(); $true } catch { $false } } 30)) { throw 'The demo server did not start.' }
    return $p
}

function Get-App { Get-Process V2pn -ErrorAction SilentlyContinue | Where-Object { try { $_.Path -like "$dir\*" } catch { $false } } | Select-Object -First 1 }

function Ctl {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $text = (& (Join-Path $dir 'v2pnctl.exe') --instance $dir --json @args 2>$null) -join "`n" } finally { $ErrorActionPreference = $previous }
    try { return $text | ConvertFrom-Json } catch { return $null }
}

function Get-State { (Ctl status).data }
function Wait-Connected([int]$Seconds = 60) { Wait-Until { $s = Get-State; if ($s.connected -and $s.settled -and $s.check.state -eq 'Available') { $s } } $Seconds }
function Get-VersionOf { (Get-Item (Join-Path $dir 'V2pn.exe')).VersionInfo.FileVersion }
function Get-UpdateLog { $f = Join-Path $dir 'guiTemps/V2pnUpdate/update.log'; if (Test-Path $f) { Get-Content $f -Raw } else { '' } }

# A sandbox of the old version, connected to the demo server.
function New-Connected([string]$Name, [bool]$Auto) {
    $script:dir = Join-Path $WorkDir $Name
    & (Join-Path $PSScriptRoot 'sandbox.ps1') -From (Join-Path $rel "$Old/V2pn-windows-x64.zip") -Dest $dir -Port $Port -CoresFrom $CoresFrom -Control | Out-Null
    $file = Join-Path $dir 'guiConfigs/guiNConfig.json'
    $config = Get-Content $file -Raw | ConvertFrom-Json
    $config.UiItem | Add-Member -NotePropertyName V2pnAutoUpdate -NotePropertyValue $Auto -Force
    $config | Add-Member -NotePropertyName CheckUpdateItem -NotePropertyValue @{ SelectedCoreTypes = @(); UpdateViaProxy = $false } -Force
    $config | ConvertTo-Json -Depth 8 | Set-Content -Encoding utf8 $file
    [IO.File]::WriteAllText((Join-Path $dir 'v2pn-preset.txt'), "http://127.0.0.1:$SubPort/sub`n")
    Start-App
    if (-not (Wait-Until { (Ctl status).ok } 60)) { throw 'No control channel.' }
    $servers = Wait-Until { $s = @((Ctl servers).data); if ($s.Count -gt 0 -and $s[0].id) { , $s } } 90
    if (-not $servers) { throw 'No servers of the demo subscription.' }
    [void](Ctl route all); [void](Ctl mode proxy); [void](Ctl use $servers[0].id); [void](Ctl connect)
    $state = Wait-Connected
    if (-not $state) { throw 'The sandbox did not connect to the demo server.' }
    return $state
}

function Start-App { & (Join-Path $PSScriptRoot 'sandbox.ps1') -Dest $dir -Launch | Out-Null }

# As a person quits it: settings saved, the connection left on for the next start.
function Close-App {
    $app = Get-App
    & (Join-Path $PSScriptRoot 'sandbox.ps1') -Dest $dir -Stop | Out-Null
    if ($app) { [void]$app.WaitForExit(10000) }
}

$server = $null
$releases = Start-Process $Python -ArgumentList @(('"' + (Join-Path $PSScriptRoot 'fake_releases.py') + '"'), "`"$rel`"", $ReleasePort) -PassThru -WindowStyle Hidden
try {
    $server = Start-Demo
    if ($Only -contains 'connected' -or $Only -contains 'broken') {
        foreach ($name in @('connected', 'broken') | Where-Object { $Only -contains $_ }) {
            Write-Host "${name}: $Old is connected, $New waits for the next start"
            $before = New-Connected $name $true
            Assert ($null -ne $before.server.id) "connected to $($before.server.name), check $($before.check.state)"
            $package = Wait-Until { Get-ChildItem (Join-Path $dir 'guiTemps/V2pnUpdate') -Filter "V2pn-$New.zip" -ErrorAction SilentlyContinue } 90
            Assert ($null -ne $package) 'the update downloaded by itself'
            Assert ((Get-VersionOf) -eq $Old) 'nothing is installed while it runs'
            Close-App
            if ($name -eq 'broken') {
                # The new version will find the server gone: the check of the old one passes, the new one cannot connect.
                $killer = Start-Job -ArgumentList (Join-Path $dir 'guiTemps/V2pnUpdate/update.log'), (Join-Path $dir 'V2pn.exe'), $New, $server.Id -ScriptBlock {
                    param($log, $exe, $version, $id)
                    $end = (Get-Date).AddSeconds(120)
                    while ((Get-Date) -lt $end) {
                        if ((Test-Path $exe) -and (Get-Item $exe).VersionInfo.FileVersion -eq $version) {
                            Get-CimInstance Win32_Process -Filter "ParentProcessId = $id" | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
                            return 'server stopped'
                        }
                        Start-Sleep -Milliseconds 100
                    }
                }
            }
            Start-App
            $first = (Get-App).Id
            if ($name -eq 'connected') {
                [void](Wait-Until { (Get-UpdateLog) -match 'confirmed|cancelled|Could not|postponed' } 150)
                Assert ((Get-UpdateLog) -match 'Update confirmed') 'the updater confirmed the new version by its connection'
                $app = Get-App
                Assert ($app -and $app.Id -ne $first) 'V2pn restarted'
                Assert ((Get-VersionOf) -eq $New) "V2pn.exe is $(Get-VersionOf)"
                $after = Wait-Connected
                Assert ($after -and $after.server.id -eq $before.server.id) "connected to the same server, check $($after.check.state)"
                Assert (-not (Test-Path (Join-Path $dir 'guiTemps/V2pnUpdate/failed.txt'))) 'the version is not marked as failed'
            }
            else {
                [void](Wait-Until { Test-Path (Join-Path $dir 'guiTemps/V2pnUpdate/failed.txt') } 200)
                Assert ("$(Receive-Job $killer -Wait)" -eq 'server stopped') 'the server went away during the trial'
                Assert (Test-Path (Join-Path $dir 'guiTemps/V2pnUpdate/failed.txt')) 'the version is marked as failed'
                Stop-Tree $server.Id
                $server = Start-Demo
                Assert ((Wait-Until { (Get-VersionOf) -eq $Old -and (Get-App) } 40) -eq $true) "the old version is back and runs ($(Get-VersionOf))"
                [void](Ctl connect)
                $after = Wait-Connected 90
                Assert ($after -and $after.server.id -eq $before.server.id) "connected again to the same server, check $($after.check.state)"
            }
            Close-App
        }
    }

    if ($Only -contains 'lists' -or $Only -contains 'dead') {
        [void](New-Connected 'faults' $false)
    }
    if ($Only -contains 'lists') {
        Write-Host 'lists: the route names a list the files beside the cores do not have'
        Close-App
        $sql = "import sqlite3,json,sys; c=sqlite3.connect(sys.argv[1]); r=json.loads(c.execute('select RuleSet from RoutingItem where IsActive=1').fetchone()[0]); r.insert(0,{'Id':'1','OutboundTag':'proxy','Domain':['geosite:ru-blocked'],'Enabled':True}); c.execute('update RoutingItem set RuleSet=?, Id=?, Remarks=? where IsActive=1',(json.dumps(r),'own-route','own')); c.commit()"
        & $Python -c $sql (Join-Path $dir 'guiConfigs/guiNDB.db')
        Start-App
        [void](Wait-Until { (Ctl status).ok } 60)
        $said = Wait-Until { $s = Get-State; if ($s.failure -and $s.failure -ne 'None') { $s } } 60
        Assert ($null -ne $said) 'V2pn says that it did not start'
        Write-Host "      $($said.failure | ConvertTo-Json -Compress -Depth 4)"
        Assert ("$($said | ConvertTo-Json -Compress -Depth 6)" -match 'rule-list') 'and that a rule list is missing'
        $log = Get-ChildItem (Join-Path $dir 'guiLogs') -Filter '20*.txt' | Sort-Object LastWriteTime | Select-Object -Last 1
        Assert ((Get-Content $log.FullName -Raw) -match 'switched off after a failure.*ru-blocked') 'the log names the list'
        Close-App
        & $Python -c "import sqlite3,json,sys; c=sqlite3.connect(sys.argv[1]); r=json.loads(c.execute('select RuleSet from RoutingItem where IsActive=1').fetchone()[0]); c.execute('update RoutingItem set RuleSet=? where IsActive=1',(json.dumps(r[1:]),)); c.commit()" (Join-Path $dir 'guiConfigs/guiNDB.db')
        Start-App
        [void](Wait-Until { (Ctl status).ok } 60)
        [void](Ctl connect)
        Assert ($null -ne (Wait-Connected)) 'without that rule it connects again'
    }
    if ($Only -contains 'dead') {
        Write-Host 'dead: the server stops answering'
        Stop-Tree $server.Id
        $server = $null
        [void](Ctl check)
        $state = Get-State
        Assert ($state.check.state -eq 'NoResponse') "the check says $($state.check.state)"
    }
}
finally {
    foreach ($name in 'connected', 'broken', 'faults') {
        $path = Join-Path $WorkDir $name
        if (Test-Path $path) { & (Join-Path $PSScriptRoot 'sandbox.ps1') -Dest $path -Stop | Out-Null }
    }
    if ($server) { Stop-Tree $server.Id }
    Stop-Process -Id $releases.Id -Force -ErrorAction SilentlyContinue
}
if ($failed) { throw "$failed check(s) failed." }
Write-Host 'Passed.'
