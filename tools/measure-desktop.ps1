#requires -Version 7.0
# Windows developer builds only. No presets, installed profiles, remote probes or service control.
param(
    [string]$From = (Join-Path $PSScriptRoot '../v2rayN/v2rayN.Desktop/bin/Release/net10.0'),
    [Parameter(Mandatory)][string]$Output,
    [ValidateRange(1,86400)][int]$Seconds = 600,
    [ValidateRange(23000,48000)][int]$Port = 29420,
    [ValidateSet('ru','en')][string]$Language = 'ru',
    [ValidateRange(0,60000)][int]$IntervalMs = 2500,
    [ValidateSet('Light','Dark')][string]$Theme = 'Dark',
    [ValidateSet(100,125,150,200)][int]$Scale = 100,
    [switch]$Capture,
    [int[]]$Panels = @(21,22,23,24,25,26,27,28,29,30,31,32,38,39,40,41,42,1,0,3,4,5,10,13,2,20,12,11,14,33,35,36,37,34)
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Windows only' }
$Output = [IO.Path]::GetFullPath($Output)
if (Test-Path -LiteralPath $Output) { throw 'Choose an unused output folder.' }
$From = (Resolve-Path -LiteralPath $From).ProviderPath
foreach ($marker in 'guiConfigs','NotStoreConfigHere.txt','v2pn-preset.txt','guiTemps','binConfigs') {
    if (Test-Path -LiteralPath (Join-Path $From $marker)) { throw "Use a clean developer build without $marker" }
}
$stage = Join-Path $Output 'stage'
$events = Join-Path $Output 'events'
$log = Join-Path $events 'perf.log'
$rows = Join-Path $Output 'samples.csv'
$clock = [Diagnostics.Stopwatch]::new()
function Read-MeasurementLines {
    for ($retry=0; $retry -lt 40; $retry++) {
        try {
            $inputStream = [IO.File]::Open($log,'Open','Read','ReadWrite')
            try {
                $reader = [IO.StreamReader]::new($inputStream)
                try { return ,($reader.ReadToEnd().TrimEnd() -split "\r?\n") }
                finally { $reader.Dispose() }
            } finally { $inputStream.Dispose() }
        } catch [IO.IOException] { Start-Sleep -Milliseconds 25 }
    }
    throw 'Performance log unavailable'
}

function Wait-Render([string]$Pattern, [int]$Skip, [int]$Deadline) {
    do {
        if ($app.HasExited) { throw "Sandbox exited with $($app.ExitCode)" }
        if ([IO.File]::Exists($log)) {
            $lines = Read-MeasurementLines
            for ($n=$Skip; $n -lt $lines.Length; $n++) {
                if ($lines[$n] -match $Pattern) { return }
            }
        }
        Start-Sleep -Milliseconds 40
    } while ($clock.Elapsed.TotalMilliseconds -lt $Deadline)
    throw "Timeout waiting for $Pattern"
}
function Invoke-PanelCommand([string]$Action, [string]$Pattern) {
    $offset = (Read-MeasurementLines).Length
    $then = $clock.ElapsedMilliseconds
    [IO.File]::WriteAllText((Join-Path $events ($Action + '.' + [Guid]::NewGuid().ToString('N'))), '')
    Wait-Render $Pattern $offset ($then+14000)
    return ($clock.ElapsedMilliseconds - $then)
}
$settings = @{ V2PN_BACKGROUND='1'; V2PN_KEEP_SYSTEM_PROXY='1'; V2PN_DEBUG='1'
    V2PN_NO_IMPORT_SCAN='1'; V2PN_PERF=$events; V2PN_PERF_TRACE='1'; V2PN_SHOTS=$events }
if ($Capture) { $settings.V2PN_TEST_SCALE = "$Scale" }
function Save-WindowPreview([string]$Name, [string]$Type) {
    $request = Join-Path $events 'shoot'
    Get-ChildItem -LiteralPath $events -Filter 'window-*.png' | Remove-Item
    [IO.File]::WriteAllText($request, '')
    $end = $clock.ElapsedMilliseconds + 12000
    while ([IO.File]::Exists($request)) {
        if ($app.HasExited -or $clock.ElapsedMilliseconds -gt $end) { throw "Shot failed for $Name" }
        Start-Sleep -Milliseconds 40
    }
    $file = @(Get-ChildItem -LiteralPath $events -Filter "window-*-$Type.png" | Where-Object {
        $Type -eq 'MainWindow' -or $_.Name -notlike '*-MainWindow.png'
    })
    if ($file.Count -ne 1) { throw "Expected one window for $Name, got $($file.Count)" }
    $file = $file[0]
    $kind = $file.BaseName.Split('-')[-1]
    $target = Join-Path $Output "$Name-$kind.png"
    Copy-Item -LiteralPath $file.FullName -Destination $target
    $bytes = [IO.File]::ReadAllBytes($target)
    $width = [Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($bytes,16))
    $height = [Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($bytes,20))
    [pscustomobject]@{language=$Language; theme=$Theme; scale=$Scale; panel=$Name; window=$kind
        widthDip=$width; heightDip=$height; fits=($width*$Scale -le 192000 -and $height*$Scale -le 104000); startupMs=$startup
    } | Export-Csv -LiteralPath "$Output/windows.csv" -Append
    Write-Host "$Name $kind $width x $height"
}
$previous = @{}
$app = $null
try {
    [void][IO.Directory]::CreateDirectory($events)
    foreach ($key in $settings.Keys) {
        $previous[$key] = [Environment]::GetEnvironmentVariable($key)
        [Environment]::SetEnvironmentVariable($key, $settings[$key])
    }
    & (Join-Path $PSScriptRoot 'sandbox.ps1') -From $From -Dest $stage -Port $Port
    $cfg = Join-Path $stage 'guiConfigs/guiNConfig.json'
    $config = Get-Content -Raw -LiteralPath $cfg | ConvertFrom-Json -AsHashtable
    $config.UiItem.CurrentLanguage = $Language
    $config.UiItem.CurrentTheme = $Theme
    if ($Capture) { $config.UiItem.V2pnOnboarded = $true }
    $config.UiItem.V2pnAutoUpdate = $false
    $config.UiItem.V2pnControl = 0
    if ($config.Inbound[0].LocalPort -ne $Port -or $config.Inbound[0].AllowLANConn -or
        $config.SystemProxyItem.SysProxyType -ne 2 -or $config.TunModeItem.EnableTun) { throw 'Unsafe sandbox configuration' }
    $config | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $cfg -Encoding utf8
    $clock.Start()
    $app = Start-Process -FilePath "$stage/V2pn.exe" -WorkingDirectory $stage -WindowStyle Hidden -PassThru
    Wait-Render 'painted MainWindow' 0 45000
    $startup = $clock.ElapsedMilliseconds
    Wait-Render 'painted DebugWindow' 0 50000
    $null = Invoke-PanelCommand 'back' 'closed DebugWindow'
    Write-Host "READY $($app.Id) first paint $startup ms"
    if ($Capture) {
        Start-Sleep -Milliseconds 450
        Save-WindowPreview 'main' 'MainWindow'
        foreach ($panel in $Panels) {
            $inline = $panel -in 34,35,36,37
            $pattern = if ($panel -eq 33 -or $inline) { "panel-$panel action" } else { 'painted (?!MainWindow)\w+(Window|Dialog)' }
            $null = Invoke-PanelCommand "panel-$panel" $pattern
            Start-Sleep -Milliseconds 380
            Save-WindowPreview "$panel" $(if ($inline) { 'MainWindow' } else { '*' })
            if ($panel -eq 33) { $null = Invoke-PanelCommand 'panel-33' 'panel-33 action' }
            elseif (!$inline) { $null = Invoke-PanelCommand 'back' 'closed \w+(Window|Dialog)' }
            Start-Sleep -Milliseconds 100
        }
        if (Import-Csv -LiteralPath "$Output/windows.csv" | Where-Object fits -eq 'False') {
            throw 'One or more windows exceed the simulated working area.'
        }
        return
    }
    $panes = @(1,0,3,4,5,10,13,2,20,12,11,14)
    $start = $clock.Elapsed.TotalSeconds
    $i=0
    do {
        Start-Sleep -Milliseconds 180
        $panel = $panes[$i % $panes.Length]
        $paint = Invoke-PanelCommand "panel-$panel" 'painted PopupWindow'
        Start-Sleep -Milliseconds 340
        $close = Invoke-PanelCommand 'back' 'closed PopupWindow'
        Start-Sleep -Milliseconds $IntervalMs
        $app.Refresh()
        [pscustomobject]@{
            cycle=++$i; panel=$panel; seconds=[int]$clock.Elapsed.TotalSeconds
            startupMs=$startup; openMs=$paint; closeMs=$close
            cpuMs=[long]$app.TotalProcessorTime.TotalMilliseconds
            privateBytes=$app.PrivateMemorySize64; workingSet=$app.WorkingSet64
            handles=$app.HandleCount; threads=$app.Threads.Count
        } | Export-Csv -LiteralPath $rows -Append
    } while ($clock.Elapsed.TotalSeconds-$start -lt $Seconds -and !(Test-Path -LiteralPath "$Output/finish"))
    Write-Host "Completed $i window cycles"
} finally {
    if ($app -and !$app.HasExited) { $app.Kill(); $app.WaitForExit(5000) | Out-Null }
    foreach ($key in $previous.Keys) { [Environment]::SetEnvironmentVariable($key,$previous[$key]) }
}
