# restore -> build -> tests. Exits with a non-zero code on any failure.
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..\..")

function Step($name, [scriptblock]$cmd) {
    Write-Host "==> $name" -ForegroundColor Cyan
    & $cmd
    if ($LASTEXITCODE -ne 0) { Write-Host "FAILED: $name" -ForegroundColor Red; exit $LASTEXITCODE }
}

Step "restore" { dotnet restore QoraHub.Magazin.slnx }
Step "build"   { dotnet build QoraHub.Magazin.slnx --no-restore -c Release }
Step "tests"   { dotnet test QoraHub.Magazin.slnx --no-build -c Release }
Write-Host "BUILD_ALL: OK" -ForegroundColor Green
