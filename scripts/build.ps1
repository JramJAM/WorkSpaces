# Copyright (C) 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

#Requires -Version 7.0
param(
    [string]$Output = (Join-Path $PSScriptRoot '../dist/windows'),
    [ValidatePattern('^[0-9a-f]{40}$')][string]$ReleaseCommit
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if ($ReleaseCommit) {
    $revision = git -C $root rev-parse HEAD
    if ($LASTEXITCODE -ne 0 -or $revision -cne $ReleaseCommit) { throw 'Check out the release commit first.' }
    $changes = git -C $root status --porcelain --untracked-files=all
    if ($LASTEXITCODE -ne 0 -or $changes) { throw 'Release builds require a clean checkout.' }
}
$Output = [IO.Path]::GetFullPath($Output, $PWD.Path)
if (Test-Path -LiteralPath $Output) {
    throw 'Choose a new output folder. Existing distributions are left untouched.'
}
dotnet publish (Join-Path $root 'src/WorkSpaces.csproj') -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o $Output
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
$files = @(Get-ChildItem -LiteralPath $Output -Force)
if ($files.Count -ne 1 -or $files[0].Name -cne 'JAM WorkSpaces.exe') { throw 'Unexpected publish contents.' }
$support = Join-Path $Output 'app'
$assets = New-Item -ItemType Directory -Path (Join-Path $support 'assets')
Copy-Item -LiteralPath (Join-Path $root 'assets/JAM Themes.json') -Destination $assets.FullName
$images = Join-Path $support 'docs/screenshots'
New-Item -ItemType Directory -Path $images | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $support
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $support
if ($ReleaseCommit) {
    @(
        "JAM WorkSpaces source code for commit $ReleaseCommit"
        "https://github.com/JramJAM/WorkSpaces/archive/$ReleaseCommit.zip"
        'Extract the ZIP and follow docs/development.md to build the application.'
    ) | Set-Content -LiteralPath (Join-Path $support 'SOURCE.txt') -Encoding utf8
}
foreach ($notice in 'dotnet-host-LICENSE.txt', 'dotnet-host-NOTICES.txt') {
    Copy-Item -LiteralPath (Join-Path $root "packaging/$notice") -Destination $support
}
foreach ($image in 'workspaces.png', 'editor.png', 'themes.png', 'linux.png', 'details.png', 'manager.png') {
    Copy-Item -LiteralPath (Join-Path $root "docs/screenshots/$image") -Destination $images
}
Write-Output "Ready at $Output"
