# Removes the QoraHub Magazin service. The DATABASE and the backups are NOT deleted. Run AS ADMINISTRATOR.
$ErrorActionPreference = "Continue"
$serviceName = "QoraHubMagazin"
if (Get-Service $serviceName -ErrorAction SilentlyContinue) { Stop-Service $serviceName -Force; sc.exe delete $serviceName | Out-Null }
Remove-Item "C:\Program Files\QoraHub\Magazin" -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath("CommonDesktopDirectory")) "QoraHub Магазин.url") -ErrorAction SilentlyContinue
Write-Host "Служба удалена. База данных и резервные копии остались на месте." -ForegroundColor Green
