#!/bin/bash
# Copyright (C) 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
set -euo pipefail
root=$(cd -- "$(dirname -- "$0")/.." && pwd)
out=${1:-"$root/dist/linux"}
if [[ $# -gt 1 || -e $out || -L $out ]]; then
    echo 'Specify one new output directory.' >&2
    exit 1
fi
out=$(realpath -m -- "$out")
cd -- "$root"
stage=$(mktemp -d)
trap 'rm -rf -- "$stage"' EXIT
dotnet publish src/Linux/WorkSpaces.Linux.csproj -c Release --no-self-contained -o "$stage"
# Copy only reviewed runtime files. The system supplies .NET and GTK.
mkdir -p -- "$(dirname -- "$out")"
mkdir -- "$out"
mkdir -- "$out/app"
install -m644 "$stage"/WorkSpaces.Linux.{dll,deps.json,runtimeconfig.json} "$stage"/WorkSpaces.png LICENSE "$out/app/"
install -m644 README.md "$out/app/README.md"
mkdir -p "$out/app/docs/screenshots" "$out/app/assets"
install -m644 "$stage/assets/JAM Themes.json" "$out/app/assets/"
install -m644 docs/screenshots/{workspaces,editor,themes,linux,details,manager}.png "$out/app/docs/screenshots/"
install -m755 packaging/wayland "$out/app/"
mkdir "$out/app/gnome"
install -m644 src/Linux/gnome/COPYING "$out/app/gnome/"
for version in 43 46; do
    dest="$out/app/gnome/$version"
    mkdir "$dest"
    # One shared ES module for the modern Shell versions.
    versions='"43"'
    if [[ $version == 46 ]]; then versions='"46", "47", "48", "49", "50"'; fi
    cat src/Linux/gnome/{shell"$version",windows,bridge}.js > "$dest/extension.js"
    cat > "$dest/metadata.json" <<EOF
{
  "name": "JAM WorkSpaces",
  "description": "Allow JAM WorkSpaces to arrange Wayland windows after you approve the connection.",
  "uuid": "jam-workspaces@jramjam.github.io",
  "shell-version": [$versions],
  "url": "https://github.com/JramJAM/WorkSpaces"
}
EOF
done
install -m755 'packaging/JAM WorkSpaces' "$out/"
printf 'Ready at %s\n' "$out/JAM WorkSpaces"
