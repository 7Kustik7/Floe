# Floe — автообновление (запускается самой программой, окно не показывается)
param([string]$Stage = 'build', [int]$WaitPid = 0)
$ErrorActionPreference = 'Continue'
Set-Location $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$dataDir = Join-Path $env:LOCALAPPDATA 'Floe'
New-Item -ItemType Directory -Force -Path $dataDir | Out-Null
$log = Join-Path $dataDir 'update_log.txt'
function L($t) { "$(Get-Date -Format s)  $t" | Out-File $log -Append -Encoding utf8 }

function Find-Dotnet {
    $cands = @('dotnet', "$env:ProgramFiles\dotnet\dotnet.exe", "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe")
    foreach ($d in $cands) {
        try {
            $sdks = & $d --list-sdks 2>$null
            if ($LASTEXITCODE -eq 0 -and ($sdks | Where-Object { $_ -match '^(8|9|1\d)\.' })) { return $d }
        } catch {}
    }
    return $null
}

$app = Join-Path $PSScriptRoot 'App'
$new = Join-Path $PSScriptRoot 'App_new'
$old = Join-Path $PSScriptRoot 'App_old'

if ($Stage -eq 'build') {
    "Floe: сборка обновления $(Get-Date)" | Out-File $log -Encoding utf8
    $dotnet = Find-Dotnet
    if (-not $dotnet) { L '.NET SDK не найден'; exit 2 }
    if (Test-Path $new) { Remove-Item $new -Recurse -Force -ErrorAction SilentlyContinue }
    & $dotnet publish MyNotch.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o $new 2>&1 |
        ForEach-Object { "$_" | Out-File $log -Append -Encoding utf8 }
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path (Join-Path $new 'Floe.exe'))) { L 'СБОРКА НЕ УДАЛАСЬ'; exit 1 }
    & $dotnet publish (Join-Path $PSScriptRoot 'Notchpic\Notchpic.csproj') -c Release -p:Platform=x64 -r win-x64 --self-contained true -o $new 2>&1 |
        ForEach-Object { "$_" | Out-File $log -Append -Encoding utf8 }
    if ($LASTEXITCODE -ne 0) { L 'Floe Studio не собрался (Floe обновится без него)' }
    & (Join-Path $PSScriptRoot 'sign.ps1') -Files @((Join-Path $new 'Floe.exe'), (Join-Path $new 'FloeStudio.exe')) | ForEach-Object { L "$_" }
    L 'Сборка готова'
    exit 0
}

if ($Stage -eq 'swap') {
    L 'Замена версии: жду закрытия Floe'
    if ($WaitPid -gt 0) { try { Wait-Process -Id $WaitPid -Timeout 30 -ErrorAction SilentlyContinue } catch {} }
    for ($i = 0; $i -lt 30; $i++) {
        if (-not (Get-Process Floe, MyNotch -ErrorAction SilentlyContinue)) { break }
        Start-Sleep -Milliseconds 500
    }
    Get-Process Floe, MyNotch -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Get-Process FloeStudio, Notchpic -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue  # открытые настройки держат файлы программы
    Start-Sleep -Milliseconds 600
    if (Test-Path $old) { Remove-Item $old -Recurse -Force -ErrorAction SilentlyContinue }
    $ok = $false
    for ($i = 0; $i -lt 10; $i++) {
        try {
            if (Test-Path $app) { Rename-Item $app 'App_old' -ErrorAction Stop }
            Rename-Item $new 'App' -ErrorAction Stop
            $ok = $true
            break
        } catch {
            L "Не получилось заменить папку: $_"
            if (-not (Test-Path $app) -and (Test-Path $old)) { Rename-Item $old 'App' -ErrorAction SilentlyContinue }
            Start-Sleep -Seconds 1
        }
    }
    if ($ok) { L 'Новая версия установлена' } else { L 'Замена не удалась — запускаю прежнюю версию' }
    Start-Process (Join-Path $app 'Floe.exe')
    exit 0
}
