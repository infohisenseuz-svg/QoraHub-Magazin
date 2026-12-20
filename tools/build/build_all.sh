#!/usr/bin/env bash
# texts → restore → build → tests. Non-zero exit code on any failure.
set -euo pipefail
cd "$(dirname "$0")/../.."
python3 tools/i18n/gen_resx.py
dotnet restore QoraHub.Magazin.slnx
dotnet build QoraHub.Magazin.slnx --no-restore -c Release
dotnet test QoraHub.Magazin.slnx --no-build -c Release
echo "BUILD_ALL: OK"
