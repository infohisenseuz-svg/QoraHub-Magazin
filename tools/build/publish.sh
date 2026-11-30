#!/usr/bin/env bash
# The same package as publish.ps1, built on Linux (the cloud): dist/QoraHubMagazin-X.Y.Z.zip for Windows.
set -euo pipefail
cd "$(dirname "$0")/../.."
version=$(grep -oP '(?<=<Version>)[^<]+' Directory.Build.props)
rm -rf dist && out=dist/QoraHubMagazin
dotnet publish src/QoraHub.Magazin -c Release -r win-x64 --self-contained true -p:DebugType=None -o "$out/app"
cp tools/installer/install-magazin.ps1 tools/installer/uninstall-magazin.ps1 tools/installer/INSTALL.cmd "$out/"
(cd dist && zip -qr "QoraHubMagazin-$version.zip" QoraHubMagazin)
echo "OK: dist/QoraHubMagazin-$version.zip"
