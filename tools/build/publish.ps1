# Builds the shop installer folder (needs the .NET 10 SDK). Run in PowerShell from the repository:
#   powershell -ExecutionPolicy Bypass -File tools\build\publish.ps1
# Result: dist\QoraHubMagazin\ (double-click INSTALL.cmd on the shop PC) and dist\QoraHubMagazin-X.Y.Z.zip.
# Put postgresql-…-windows-x64.exe (from postgresql.org) into C:\QoraHubVendor once: it is added to the folder,
# and INSTALL.cmd then installs PostgreSQL silently on a PC without it.
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
[xml]$props = Get-Content (Join-Path $root "Directory.Build.props")
$version = ($props.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
$dist = Join-Path $root "dist"
$out = Join-Path $dist "QoraHubMagazin"
Write-Host "QoraHub Magazin $version" -ForegroundColor Cyan
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }

dotnet publish (Join-Path $root "src\QoraHub.Magazin") -c Release -r win-x64 --self-contained true -p:DebugType=None -o (Join-Path $out "app")
if ($LASTEXITCODE -ne 0) { throw "build failed" }
Copy-Item (Join-Path $root "tools\installer\install-magazin.ps1"), (Join-Path $root "tools\installer\uninstall-magazin.ps1") $out
Copy-Item (Join-Path $root "tools\installer\INSTALL.cmd") $out

$vendorDir = if ($env:QORA_VENDOR_DIR) { $env:QORA_VENDOR_DIR } else { "C:\QoraHubVendor" }
$pgSetup = Get-ChildItem $vendorDir -Filter "postgresql-*-windows-x64.exe" -ErrorAction SilentlyContinue | Sort-Object Name -Descending | Select-Object -First 1
if ($pgSetup) { Copy-Item $pgSetup.FullName $out; Write-Host "   + $($pgSetup.Name)" -ForegroundColor DarkGray }
else { Write-Host "   (нет установщика PostgreSQL в $vendorDir — на ПК магазина нужен уже установленный PostgreSQL)" -ForegroundColor Yellow }

Compress-Archive -Path $out -DestinationPath (Join-Path $dist "QoraHubMagazin-$version.zip")
Write-Host "OK: $out" -ForegroundColor Green
