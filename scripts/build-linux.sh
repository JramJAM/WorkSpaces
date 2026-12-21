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
install -m644 "$stage"/WorkSpaces.Linux.{dll,deps.json,runtimeconfig.json} assets/WorkSpaces.ico LICENSE "$out/app/"
install -m644 docs/linux.md "$out/app/README.md"
install -m755 'packaging/JAM WorkSpaces' "$out/"
printf 'Ready at %s\n' "$out/JAM WorkSpaces"
