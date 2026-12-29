#requires -Version 5.1
# Local, offline extraction only. Neither executable nor installer is run.
[CmdletBinding()]
param(
    [ValidateSet('1.10.0','1.10.1','1.10.2','1.10.3','1.10.4','1.10.5','1.10.6','1.10.7','1.10.8')][string]$Version,
    [string]$SourceFolder,
    [switch]$Clean,
    [string]$DestinationRoot = (Join-Path $env:LOCALAPPDATA 'V2pn-Portable')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression

function Assert-V2pnStopped {
    if ([Diagnostics.Process]::GetProcessesByName('V2pn').Length -ne 0) {
        throw 'V2pn работает. Для переноса настроек сначала завершите его через трей, когда это будет удобно. Для распаковки без настроек укажите -Clean.'
    }
}

function Get-SafeLocalPath([string]$Value) {
    $Value = $Value.Trim().Trim('"')
    if ($Value -notmatch '^[A-Za-z]:[\\/]' -or $Value.Substring(2).Contains(':')) {
        throw 'Укажите абсолютный путь на локальном диске Windows.'
    }
    $full = [IO.Path]::GetFullPath($Value)
    $drive = [IO.Path]::GetPathRoot($full)
    if ([IO.DriveInfo]::new($drive).DriveType -notin @('Fixed','Removable')) {
        throw 'Поддерживается только локальный диск.'
    }
    if ($full.Length -le $drive.Length) { throw 'Выберите папку, а не корень диска.' }
    $full = $full.TrimEnd('\','/')
    $part = $drive
    foreach ($segment in $full.Substring($drive.Length).Split('\')) {
        $part = [IO.Path]::Combine($part, $segment)
        if (Test-Path -LiteralPath $part) {
            if (([IO.File]::GetAttributes($part) -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw 'Ссылки, точки подключения и перенаправленные папки запрещены.'
            }
        }
    }
    return $full
}

function Assert-CompatibleSettings([string]$Folder) {
    $json = [IO.Path]::Combine($Folder,'guiNConfig.json')
    $db = [IO.Path]::Combine($Folder,'guiNDB.db')
    if (![IO.File]::Exists($json) -or ![IO.File]::Exists($db)) {
        throw 'Не найдена пара guiNConfig.json и guiNDB.db.'
    }
    $stream = [IO.File]::OpenRead($db)
    try {
        $head = [byte[]]::new(16)
        if ($stream.Read($head, 0, 16) -ne 16 -or [Text.Encoding]::ASCII.GetString($head) -cne ("SQLite format 3" + [char]0)) {
            throw 'Не удалось распознать базу данных V2pn.'
        }
    } finally { $stream.Dispose() }
    try { $cfg = [IO.File]::ReadAllText($json) | ConvertFrom-Json -ErrorAction Stop }
    catch { throw 'Не удалось прочитать настройки V2pn. Содержимое файла скрыто.' }
    if ($null -eq $cfg.UiItem -or !$cfg.Inbound) { throw 'Формат настроек V2pn не распознан.' }
    if ($Version -in '1.10.0','1.10.1' -and ($null -ne $cfg.UiItem.V2pnTrustedLan -or
        $cfg.UiItem.V2pnTemporaryRoutes -or $cfg.UiItem.V2pnProxyApps)) {
        throw 'Старая версия игнорирует ограничения LAN, временные маршруты или правила приложений через VPN. Для переноса выберите 1.10.2 или новее.'
    }
    if ($Version -eq '1.10.0') {
        foreach ($listener in $cfg.Inbound) {
            if ($listener.AllowLANConn -and ($listener.NewPort4LAN -or $listener.User -or $listener.Pass)) {
                throw 'Версия 1.10.0 может проигнорировать отдельный порт LAN или пароль. Для переноса выберите более новую версию.'
            }
        }
    }
}

function Copy-V2pnProfile([string]$From, [string]$To) {
    Assert-V2pnStopped
    $pending = [Collections.Generic.Stack[string]]::new()
    $pending.Push($From)
    $held = [Collections.Generic.List[IO.FileStream]]::new()
    $count = 0
    $total = 0L
    try {
        while ($pending.Count -gt 0) {
            $dir = $pending.Pop()
            foreach ($path in [IO.Directory]::EnumerateFileSystemEntries($dir)) {
                $attr = [IO.File]::GetAttributes($path)
                if ($attr -band [IO.FileAttributes]::ReparsePoint) { throw 'В профиле обнаружена ссылка. Перенос отменён.' }
                $name = $path.Substring($From.Length + 1)
                if ($name -match '(^|\\)\.{1,2}(\\|$)|[. ](\\|$)|:') { throw 'Недопустимый путь в профиле.' }
                if (++$count -gt 8192) { throw 'В профиле слишком много файлов.' }
                $newPath = [IO.Path]::Combine($To, $name)
                if ($attr -band [IO.FileAttributes]::Directory) {
                    [void][IO.Directory]::CreateDirectory($newPath)
                    $pending.Push($path)
                    continue
                }
                if ($name -match '\.db-(wal|shm|journal)$|^restore-points\\next\.txt$|^guiNConfig\.json_temp$') {
                    throw 'Есть незавершённая запись или ожидающий откат. Завершите восстановление в исходной копии и закройте её.'
                }
                try { $inputFile = [IO.File]::Open($path, 'Open', 'Read', 'None') }
                catch { throw 'Не удалось открыть файлы профиля для копирования. Проверьте, что V2pn закрыт и файлы свободны.' }
                $held.Add($inputFile)
                $total += $inputFile.Length
                if ($total -gt 1GB) { throw 'Профиль превышает 1 ГБ.' }
                $outputFile = [IO.File]::Open($newPath, 'CreateNew', 'Write', 'None')
                try { $inputFile.CopyTo($outputFile) } finally { $outputFile.Dispose() }
            }
        }
        Assert-CompatibleSettings $To
        Assert-V2pnStopped
    } finally {
        foreach ($file in $held) { $file.Dispose() }
    }
}

# The rules of a profile name lists that live beside the cores (geosite:ru-blocked, geosite-ru-blocked.srs, ext:my.dat:tag).
# The package brings the default files, which lack them, and no core starts with a route like that. The person's own files
# therefore win over those of the package. Cores stay the package's: that is what the version is chosen for.
function Copy-V2pnRuleFiles([string]$From, [string]$To) {
    if (![IO.Directory]::Exists($From)) { return }
    $total = 0L
    foreach ($part in @(@('', '\.(dat|metadb|mmdb|crt|cer|pem|key)$'), @('srss', '\.srs$'))) {
        $dir = if ($part[0]) { [IO.Path]::Combine($From, $part[0]) } else { $From }
        if (![IO.Directory]::Exists($dir)) { continue }
        $dir = Get-SafeLocalPath $dir
        foreach ($path in [IO.Directory]::GetFiles($dir)) {
            $name = [IO.Path]::GetFileName($path)
            if ($name -notmatch $part[1]) { continue }
            if ([IO.File]::GetAttributes($path) -band [IO.FileAttributes]::ReparsePoint) { throw 'В папке bin обнаружена ссылка. Перенос отменён.' }
            $target = if ($part[0]) { [IO.Path]::Combine($To, $part[0]) } else { $To }
            [void][IO.Directory]::CreateDirectory($target)
            try { $inputFile = [IO.File]::Open($path, 'Open', 'Read', 'Read') }
            catch { throw 'Не удалось открыть базы маршрутов для копирования. Проверьте, что V2pn закрыт и файлы свободны.' }
            try {
                $total += $inputFile.Length
                if ($total -gt 1GB) { throw 'Базы маршрутов превышают 1 ГБ.' }
                $outputFile = [IO.File]::Open([IO.Path]::Combine($target, $name), 'Create', 'Write', 'None')
                try { $inputFile.CopyTo($outputFile) } finally { $outputFile.Dispose() }
            } finally { $inputFile.Dispose() }
        }
    }
    # A server can be set to a core the package does not have. Said, not copied: it may be a backup or an old version.
    $missing = @([IO.Directory]::GetDirectories($From) | ForEach-Object { [IO.Path]::GetFileName($_) } |
        Where-Object { ![IO.Directory]::Exists([IO.Path]::Combine($To, $_)) })
    if ($missing.Count) { Write-Host ('Папки ядер, которых нет в архиве, не перенесены: ' + ($missing -join ', ')) }
}

function Expand-V2pnPackage([string]$Relative, [string]$To) {
    $manifest = Get-SafeLocalPath ([IO.Path]::Combine($PSScriptRoot,'SHA256SUMS.txt'))
    $zipPath = Get-SafeLocalPath ([IO.Path]::Combine($PSScriptRoot,$Relative))
    $pattern = '^([a-f0-9]{64})  ' + [regex]::Escape($Relative) + '$'
    $lines = @([IO.File]::ReadAllLines($manifest) | Where-Object { $_ -cmatch $pattern })
    if ($lines.Count -ne 1) { throw 'Нужна одна контрольная сумма архива в SHA256SUMS.txt.' }
    $zipFile = [IO.File]::Open($zipPath, 'Open', 'Read', 'Read')
    try {
        $digest = (Get-FileHash -InputStream $zipFile -Algorithm SHA256).Hash
        if ($digest -ne $lines[0].Substring(0,64)) { throw 'Контрольная сумма SHA-256 не совпадает. Распаковка отменена.' }
        $zipFile.Position = 0
        $zip = [IO.Compression.ZipArchive]::new($zipFile, [IO.Compression.ZipArchiveMode]::Read, $true)
        try {
            $names = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
            $total = 0L
            if ($zip.Entries.Count -gt 1024) { throw 'Слишком много записей в архиве.' }
            foreach ($entry in $zip.Entries) {
                if (!$entry.FullName.StartsWith('V2pn/', [StringComparison]::Ordinal)) { throw 'Неизвестный формат архива.' }
                $name = $entry.FullName.Substring(5)
                if ($name -notmatch '^(bin/)?[a-zA-Z0-9_.-]+(/[a-zA-Z0-9_.-]+)*$' -or
                    ($name.Contains('/') -and !$name.StartsWith('bin/')) -or
                    $name -match '(^|/)(\.{1,2}|con|prn|aux|nul|com\d|lpt\d)(\.|/|$)|\.(?:/|$)' -or
                    !$names.Add($name)) { throw 'Недопустимый или повторяющийся путь в архиве.' }
                $total += $entry.Length
                if ($entry.Length -gt 512MB -or $total -gt 1GB) { throw 'Превышен допустимый размер архива.' }
                $target = [IO.Path]::Combine($To,$name)
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
                $file = [IO.File]::Open($target, 'CreateNew', 'Write', 'None')
                try {
                    $reader = $entry.Open()
                    try {
                        $buffer = [byte[]]::new(65536)
                        while (($n = $reader.Read($buffer,0,$buffer.Length)) -gt 0) {
                            if ($file.Length + $n -gt $entry.Length) { throw 'Повреждённая запись в архиве.' }
                            $file.Write($buffer,0,$n)
                        }
                        if ($file.Length -ne $entry.Length) { throw 'Неполная запись в архиве.' }
                    } finally { $reader.Dispose() }
                } finally { $file.Dispose() }
            }
            foreach ($required in 'V2pn.exe','bin/xray/xray.exe','bin/sing_box/sing-box.exe','bin/mihomo/mihomo.exe','bin/xray/wintun.dll') {
                if (!$names.Contains($required)) { throw 'В архиве отсутствуют обязательные компоненты V2pn.' }
            }
        } finally { $zip.Dispose() }
    } finally { $zipFile.Dispose() }
}

if (!$Version) {
    Write-Host 'Подготовка отдельной копии V2pn. Работающий клиент останется на месте.'
    $Version = Read-Host 'Укажите версию 1.10.8, 1.10.7, 1.10.6, 1.10.5, 1.10.4, 1.10.3, 1.10.2, 1.10.1 или 1.10.0'
}
if ($Version -notin '1.10.0','1.10.1','1.10.2','1.10.3','1.10.4','1.10.5','1.10.6','1.10.7','1.10.8') { throw 'Неизвестная версия.' }
if ($Clean -and $SourceFolder) { throw 'Выберите чистую копию или перенос настроек.' }
if (!$Clean -and !$SourceFolder) {
    $SourceFolder = Read-Host 'Введите 1 для переноса из установленного V2pn после выхода, путь к другой копии или Enter для чистой сборки'
    if ($SourceFolder -eq '1') { $SourceFolder = Join-Path $env:LOCALAPPDATA 'Programs\V2pn' }
    if ([string]::IsNullOrWhiteSpace($SourceFolder)) { $Clean = $true }
}

$parent = Get-SafeLocalPath $DestinationRoot
$directory = [IO.DirectoryInfo]::new($parent)
while ($directory) {
    if ([IO.File]::Exists([IO.Path]::Combine($directory.FullName, 'V2pn.exe'))) {
        throw 'Новая папка не должна находиться внутри существующего V2pn.'
    }
    $directory = $directory.Parent
}
if (!$Clean) {
    Assert-V2pnStopped
    $src = Get-SafeLocalPath ([Environment]::ExpandEnvironmentVariables($SourceFolder.Trim().Trim('"')))
    $profile = Get-SafeLocalPath ([IO.Path]::Combine($src,'guiConfigs'))
    if (![IO.File]::Exists((Get-SafeLocalPath ([IO.Path]::Combine($src,'V2pn.exe')))) -or ![IO.Directory]::Exists($profile)) {
        throw 'Выберите папку V2pn, содержащую V2pn.exe и guiConfigs.'
    }
    if (!$parent.StartsWith(([IO.Path]::GetFullPath($env:LOCALAPPDATA).TrimEnd('\') + '\'), [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Для копии с личными данными выберите папку внутри LocalAppData текущего пользователя.'
    }
}
$relative = if ($Version -eq '1.10.0') { 'rollback/V2pn-1.10.0-x64.zip' } else { $Version + '/V2pn-windows-x64.zip' }
[void][IO.Directory]::CreateDirectory($parent)
$leaf = 'V2pn-' + $Version + '-' + [Guid]::NewGuid().ToString('N').Substring(0,12)
$stage = [IO.Path]::Combine($parent,'.preparing-' + $leaf)
$dest = [IO.Path]::Combine($parent,$leaf)
if ([IO.Directory]::Exists($stage) -or [IO.Directory]::Exists($dest)) { throw 'Папка уже существует.' }
[void][IO.Directory]::CreateDirectory($stage)
try {
    Expand-V2pnPackage $relative $stage
    if (!$Clean) {
        $newProfile = [IO.Path]::Combine($stage,'guiConfigs')
        [void][IO.Directory]::CreateDirectory($newProfile)
        Copy-V2pnProfile $profile $newProfile
        Copy-V2pnRuleFiles ([IO.Path]::Combine($src,'bin')) ([IO.Path]::Combine($stage,'bin'))
        Assert-V2pnStopped
    }
    if ((Get-SafeLocalPath $stage) -ne $stage -or [IO.Path]::GetDirectoryName($stage) -ne $parent -or
        (Get-SafeLocalPath $dest) -ne $dest -or [IO.Path]::GetDirectoryName($dest) -ne $parent) { throw 'Небезопасный путь.' }
    # A virus scanner or the indexer may hold a file that was unpacked a moment ago.
    for ($try = 1; ; $try++) {
        try { [IO.Directory]::Move($stage,$dest); break }
        catch {
            if ($try -ge 20 -or ![IO.Directory]::Exists($stage) -or [IO.Directory]::Exists($dest)) { throw }
            Start-Sleep -Milliseconds 500
        }
    }
} finally {
    if ([IO.Directory]::Exists($stage) -and (Get-SafeLocalPath $stage) -eq $stage -and
        [IO.Path]::GetDirectoryName($stage) -eq $parent -and [IO.Path]::GetFileName($stage) -eq ('.preparing-' + $leaf)) {
        [IO.Directory]::Delete($stage,$true)
    }
}
Write-Host "Подготовлена отдельная копия V2pn $Version."
if ($Clean) { Write-Host 'Профиль не скопирован. Перед подключением настройте LAN и правила заново.' }
else { Write-Host 'Скопированы настройки, локальная база и базы маршрутов. Папка содержит конфиденциальные данные.' }
Write-Host 'Программа не запускалась. Перед запуском другой версии завершите текущую через трей.'
Write-Host 'Чтобы вернуться, закройте новую копию и откройте исходную. Изменения между копиями не синхронизируются.'
Write-Output $dest
