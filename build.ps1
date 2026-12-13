# Floe — сборка и установка (tomscorp)
# -Quiet: запуск из окна установки (installer.ps1) — шаги пишутся в build_status.txt
param([switch]$Quiet)
$ErrorActionPreference = 'Continue'
Set-Location $PSScriptRoot
try { $Host.UI.RawUI.WindowTitle = 'Floe - сборка' } catch {}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$log = Join-Path $PSScriptRoot 'build_log.txt'
"Floe build $(Get-Date)" | Out-File $log -Encoding utf8

function Say($text, $color = 'White') { Write-Host $text -ForegroundColor $color }
$statusFile = Join-Path $PSScriptRoot 'build_status.txt'
function Step($pct, $text) { Say $text Yellow; "STEP|$pct|$text" | Out-File $statusFile -Append -Encoding utf8 }
function Fail($text) { Say $text Red; "FAIL|0|$text" | Out-File $statusFile -Append -Encoding utf8; exit 1 }

Say ''
Say '==========================================' Cyan
Say '  Floe — сборка и установка' Cyan
Say '==========================================' Cyan
Say ''

# снимаем пометку «скачано из интернета» — в следующий раз Windows не будет спрашивать про издателя
try { Get-ChildItem -Path $PSScriptRoot -Recurse -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue } catch {}

# готовая сборка (из GitHub Actions): папка Prebuilt с Floe.exe — тогда .NET и сборка не нужны, установка за секунды
$prebuilt = Join-Path $PSScriptRoot 'Prebuilt'
$hasPrebuilt = Test-Path (Join-Path $prebuilt 'Floe.exe')

if (-not $hasPrebuilt -and -not (Test-Path (Join-Path $PSScriptRoot 'MyNotch.csproj'))) {
    Fail 'Не найден MyNotch.csproj. Распакуйте архив целиком и запустите build.bat из распакованной папки.'
}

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

if (-not $hasPrebuilt) {
# 1. .NET SDK
Step 4 'Проверяю .NET…'
$dotnet = Find-Dotnet
if (-not $dotnet) {
    Step 6 'Устанавливаю .NET 8 — один раз, около 200 МБ…'
    if (Get-Command winget -ErrorAction SilentlyContinue) {
        winget install --id Microsoft.DotNet.SDK.8 -e --accept-source-agreements --accept-package-agreements | Out-Host
        $dotnet = Find-Dotnet
    }
    if (-not $dotnet) {
        Say 'Пробую запасной способ установки .NET (без прав администратора)...' Yellow
        try {
            $s = Join-Path $env:TEMP 'dotnet-install.ps1'
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            Invoke-WebRequest 'https://dot.net/v1/dotnet-install.ps1' -OutFile $s -UseBasicParsing
            & $s -Channel 8.0 -InstallDir "$env:LOCALAPPDATA\Microsoft\dotnet" | Out-Host
            $dotnet = Find-Dotnet
        } catch { $_ | Out-String | Out-File $log -Append -Encoding utf8 }
    }
    if (-not $dotnet) {
        Fail 'Не получилось установить .NET 8. Установите «.NET 8 SDK (x64)» с dotnet.microsoft.com и запустите build.bat снова.'
    }
}
Say ".NET найден: $dotnet" Green
}


# 2. Закрыть запущенные версии
Step 12 'Закрываю старую версию…'
# сначала помечаем «обычный выход», чтобы сторож не перезапустил программу во время сборки
$flagDir = Join-Path $env:LOCALAPPDATA 'Floe'
$oldDir = Join-Path $env:LOCALAPPDATA 'MyNotch'
# переезд со старого имени MyNotch: настройки, буфер и журнал копируются в папку Floe
if (-not (Test-Path $flagDir) -and (Test-Path $oldDir)) { Copy-Item $oldDir $flagDir -Recurse -Force -ErrorAction SilentlyContinue }
if (Test-Path $oldDir) { Set-Content -Path (Join-Path $oldDir 'clean_exit.flag') -Value (Get-Date) -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force -Path $flagDir | Out-Null
Set-Content -Path (Join-Path $flagDir 'clean_exit.flag') -Value (Get-Date) -ErrorAction SilentlyContinue
foreach ($pn in 'Floe', 'FloeStudio', 'MyNotch', 'Notchpic') { Get-Process $pn -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue }  # открытые настройки держат файлы программы
Start-Sleep -Seconds 1
# если старая версия спрятала панель задач Windows — вернуть её на время сборки
try {
    Add-Type -Namespace MN -Name W -MemberDefinition '[DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);' -ErrorAction SilentlyContinue
    $tb = [MN.W]::FindWindow('Shell_TrayWnd', $null)
    if ($tb -ne [IntPtr]::Zero) { [MN.W]::ShowWindow($tb, 5) | Out-Null }
} catch {}

# 3. Сборка
Say ''
Step 18 $(if ($hasPrebuilt) { 'Устанавливаю Floe…' } else { 'Собираю Floe… в первый раз это займёт несколько минут' })
$out = Join-Path $PSScriptRoot 'App'
if (Test-Path $out) { Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue }
foreach ($d in 'App_new', 'App_old') { $p = Join-Path $PSScriptRoot $d; if (Test-Path $p) { Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue } }
if ($hasPrebuilt) {
    Step 40 'Копирую готовую сборку…'
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    Copy-Item (Join-Path $prebuilt '*') $out -Recurse -Force
    $code = if (Test-Path (Join-Path $out 'Floe.exe')) { 0 } else { 1 }
} else {
& $dotnet publish MyNotch.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o $out 2>&1 |
    ForEach-Object { $line = "$_"; $line | Out-File $log -Append -Encoding utf8; if ($line -match 'error|warning NU|->') { Write-Host $line } }
$code = $LASTEXITCODE
if ($code -eq 0) {
    Step 72 'Собираю Floe Studio…'
    & $dotnet publish (Join-Path $PSScriptRoot 'Notchpic\Notchpic.csproj') -c Release -p:Platform=x64 -r win-x64 --self-contained true -o $out 2>&1 |
        ForEach-Object { $line = "$_"; $line | Out-File $log -Append -Encoding utf8; if ($line -match 'error|->') { Write-Host $line } }
    $code = $LASTEXITCODE
}
}
$exe = Join-Path $out 'Floe.exe'
$np = Join-Path $out 'FloeStudio.exe'
if ($code -eq 0 -and (Test-Path $exe) -and -not $hasPrebuilt) {   # готовую сборку не переподписываем — у неё своя подпись
    Step 88 'Подписываю tomscorp…'
    $launch = @(Get-ChildItem $PSScriptRoot -Filter 'Floe Setup.exe' -File -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
    & (Join-Path $PSScriptRoot 'sign.ps1') -Files (@($exe, $np) + $launch) | ForEach-Object { "$_" | Out-File $log -Append -Encoding utf8; Write-Host $_ }
}
if ($code -ne 0 -or -not (Test-Path $exe)) {
    Fail 'Сборка не удалась. Пришлите файл build_log.txt разработчику (tomscorp) — кнопка ниже.'
}

Step 95 'Создаю ярлыки…'
# 4. Автозапуск (если был включён у старой версии) и ярлык на рабочем столе
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if ((Get-ItemProperty -Path $run -Name Floe -ErrorAction SilentlyContinue) -or (Get-ItemProperty -Path $run -Name MyNotch -ErrorAction SilentlyContinue)) {
    Set-ItemProperty -Path $run -Name Floe -Value "`"$exe`""
}
Remove-ItemProperty -Path $run -Name MyNotch -ErrorAction SilentlyContinue
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MyNotch' -Recurse -Force -ErrorAction SilentlyContinue
try {
    $sh = New-Object -ComObject WScript.Shell
    $desk = [Environment]::GetFolderPath('Desktop')
    Remove-Item (Join-Path $desk 'MyNotch.lnk') -Force -ErrorAction SilentlyContinue
    $lnk = $sh.CreateShortcut((Join-Path $desk 'Floe.lnk'))
    $lnk.TargetPath = $exe
    $lnk.WorkingDirectory = $out
    $lnk.Save()
    # меню «Пуск»: папка tomscorp с Floe и Floe Studio
    $menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'tomscorp'
    New-Item -ItemType Directory -Force -Path $menu | Out-Null
    foreach ($oldLnk in 'MyNotch.lnk', 'Notchpic.lnk') { Remove-Item (Join-Path $menu $oldLnk) -Force -ErrorAction SilentlyContinue }
    foreach ($pair in @(@('Floe', $exe, 'Островок и панель-остров для Windows'), @('Floe Studio', $np, 'Настройки Floe'))) {
        if (Test-Path $pair[1]) {
            $l = $sh.CreateShortcut((Join-Path $menu ($pair[0] + '.lnk')))
            $l.TargetPath = $pair[1]; $l.WorkingDirectory = $out; $l.Description = $pair[2]; $l.Save()
        }
    }
} catch {}

Say ''
Say 'Готово! Программа в папке App, ярлык Floe — на рабочем столе. Запускаю...' Green
Start-Process $exe
"DONE|100|Готово" | Out-File $statusFile -Append -Encoding utf8
