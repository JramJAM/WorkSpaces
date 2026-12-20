#Requires -Version 7.0
param([string]$Output = (Join-Path $PSScriptRoot '../dist/windows'))

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$Output = [IO.Path]::GetFullPath($Output, $PWD.Path)
if (Test-Path -LiteralPath $Output) {
    throw 'Choose a new output folder. Existing distributions are left untouched.'
}
dotnet publish (Join-Path $root 'src/WorkSpaces.csproj') -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o $Output
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
$files = @(Get-ChildItem -LiteralPath $Output -Force)
if ($files.Count -ne 1 -or $files[0].Name -cne 'JAM WorkSpaces.exe') { throw 'Unexpected publish contents.' }
$support = Join-Path $Output 'app'
$images = Join-Path $support 'docs/screenshots'
New-Item -ItemType Directory -Path $images | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $support
foreach ($notice in 'dotnet-host-LICENSE.txt', 'dotnet-host-NOTICES.txt') {
    Copy-Item -LiteralPath (Join-Path $root "packaging/$notice") -Destination $support
}
foreach ($image in 'workspaces.png', 'editor.png', 'themes.png') {
    Copy-Item -LiteralPath (Join-Path $root "docs/screenshots/$image") -Destination $images
}
Write-Output "Ready at $Output"
