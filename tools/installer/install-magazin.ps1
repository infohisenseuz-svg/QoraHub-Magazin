# Installs QoraHub Magazin on the shop PC as a Windows service (starts with Windows, no window needed).
# Easiest: double-click INSTALL.cmd in this folder.
# No PostgreSQL on this PC and its installer (postgresql-*-windows-x64.exe) is in this folder: it is installed silently
# with a generated password, nothing is asked. PostgreSQL already installed: its password is asked once.
# Running it again = update (the database is migrated automatically, with a backup first).
# -Quiet: started by the program's own «Обновить» button (Settings) — nothing is asked, no browser is opened.
param(
    [string]$Database = "qorahub_magazin",
    [string]$DbUser = "postgres",
    [int]$Port = 5090,
    [switch]$Quiet
)
$ErrorActionPreference = "Stop"
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw "Run PowerShell as Administrator." }

$installDir = "C:\Program Files\QoraHub\Magazin"
$dataDir = "C:\ProgramData\QoraHubMagazin"
$serviceName = "QoraHubMagazin"
$envName = "ConnectionStrings__Magazin"

# 1. Connection to the database: machine environment variable (never in files or Git).
$existing = [Environment]::GetEnvironmentVariable($envName, "Machine")
$pgService = Get-Service postgresql* -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $pgService) {
    $pgSetup = Get-ChildItem $PSScriptRoot -Filter "postgresql-*-windows-x64.exe" -ErrorAction SilentlyContinue | Sort-Object Name -Descending | Select-Object -First 1
    if (-not $pgSetup) {
        throw "PostgreSQL не установлен, и его установщика нет в этой папке. Скачайте PostgreSQL для Windows (postgresql.org) и положите файл postgresql-…-windows-x64.exe рядом с INSTALL.cmd."
    }
    Write-Host "==> Ставлю PostgreSQL ($($pgSetup.Name)) — несколько минут, окна не будет…" -ForegroundColor Cyan
    $bytes = New-Object byte[] 24
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create(); $rng.GetBytes($bytes); $rng.Dispose()
    $pgPassword = [Convert]::ToBase64String($bytes) -replace '[+/=]', 'q'
    # The password goes through an option file (not the command line, which other programs can see); deleted right after.
    $optionFile = Join-Path $env:TEMP ("qorahub-pg-" + [Guid]::NewGuid().ToString("N") + ".ini")
    Set-Content $optionFile -Encoding Ascii -Value @(
        "mode=unattended", "unattendedmodeui=none", "superpassword=$pgPassword", "serverport=5432",
        "disable-components=pgAdmin,stackbuilder")
    try {
        $p = Start-Process $pgSetup.FullName -ArgumentList @("--optionfile", "`"$optionFile`"") -Wait -PassThru
        if ($p.ExitCode -ne 0) { throw "Установщик PostgreSQL завершился с кодом $($p.ExitCode). Журнал: $env:TEMP\install-postgresql.log" }
    } finally { Remove-Item $optionFile -Force -ErrorAction SilentlyContinue }
    $pgService = Get-Service postgresql* -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $pgService) { throw "PostgreSQL не появился в службах Windows после установки." }
    if ($pgService.Status -ne 'Running') { Start-Service $pgService.Name }
    [Environment]::SetEnvironmentVariable($envName, "Host=localhost;Port=5432;Database=$Database;Username=$DbUser;Password=$pgPassword", "Machine")
    $existing = $true
    Write-Host "==> PostgreSQL установлен, пароль придуман и сохранён (вводить его никуда не нужно)" -ForegroundColor Cyan
}
if (-not $existing -and $Quiet) { throw "Нет подключения к базе ($envName): запустите INSTALL.cmd вручную один раз." }
if (-not $existing) {
    $pw = Read-Host "Пароль пользователя $DbUser в PostgreSQL" -AsSecureString
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($pw))
    [Environment]::SetEnvironmentVariable($envName, "Host=localhost;Port=5432;Database=$Database;Username=$DbUser;Password=$plain", "Machine")
    Write-Host "==> Подключение к базе $Database сохранено" -ForegroundColor Cyan
}
[Environment]::SetEnvironmentVariable("Magazin__AdminPort", "$Port", "Machine")

# 2. Files
Write-Host "==> Файлы → $installDir" -ForegroundColor Cyan
if (Get-Service $serviceName -ErrorAction SilentlyContinue) { Stop-Service $serviceName -Force; Start-Sleep 2 }
Get-Process QoraHub.Magazin -ErrorAction SilentlyContinue | Stop-Process -Force
New-Item -ItemType Directory -Force -Path $installDir, $dataDir | Out-Null
Copy-Item (Join-Path $PSScriptRoot "app\*") $installDir -Recurse -Force

# 3. Service
Write-Host "==> Служба $serviceName" -ForegroundColor Cyan
$bin = "`"$installDir\QoraHub.Magazin.exe`""
if (-not (Get-Service $serviceName -ErrorAction SilentlyContinue)) {
    sc.exe create $serviceName binPath= $bin start= auto obj= LocalSystem DisplayName= "QoraHub Magazin" | Out-Null
} else {
    sc.exe config $serviceName binPath= $bin start= auto DisplayName= "QoraHub Magazin" | Out-Null
}
# sc.exe loses the quotes in Windows PowerShell 5.1: an unquoted «C:\Program Files\…» path is unsafe, so write it directly.
Set-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Services\$serviceName" -Name ImagePath -Value $bin
sc.exe description $serviceName "QoraHub Magazin: касса и склад магазина (http://localhost:$Port)" | Out-Null
sc.exe failure $serviceName reset= 3600 actions= restart/5000/restart/10000/restart/30000 | Out-Null
# Start only after PostgreSQL (after a power cut the database recovers first).
if ($pgService) { sc.exe config $serviceName depend= $pgService.Name | Out-Null }

# 4. Start and wait
Start-Service $serviceName
Write-Host "==> Запуск (первый запуск может занять до минуты)…" -ForegroundColor Cyan
$ok = $false
for ($i = 0; $i -lt 60; $i++) {
    Start-Sleep 2
    try { Invoke-WebRequest "http://localhost:$Port/api/v1/health" -UseBasicParsing -TimeoutSec 3 | Out-Null; $ok = $true; break } catch { }
}

# 5. Shortcut on the desktop
$desktop = [Environment]::GetFolderPath("CommonDesktopDirectory")
Set-Content (Join-Path $desktop "QoraHub Магазин.url") -Value "[InternetShortcut]`r`nURL=http://localhost:$Port/"

if ($ok) {
    Write-Host "OK: QoraHub Магазин работает. Ярлык «QoraHub Магазин» — на рабочем столе." -ForegroundColor Green
    if (-not $Quiet) { Start-Process "http://localhost:$Port/" }
} else {
    Write-Host "Программа не ответила. Журнал: $dataDir\logs" -ForegroundColor Red
    if ($Quiet) { exit 1 }
}
