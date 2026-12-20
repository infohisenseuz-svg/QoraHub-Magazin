#!/usr/bin/env bash
# restore → build (tests come with the first test project). Non-zero exit code on any failure.
set -euo pipefail
cd "$(dirname "$0")/../.."
python3 tools/i18n/gen_resx.py
dotnet restore QoraHub.Magazin.slnx
dotnet build QoraHub.Magazin.slnx --no-restore -c Release
echo "BUILD_ALL: OK"
