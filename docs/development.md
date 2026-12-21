# Build JAM WorkSpaces

Use Windows 11 x64, the .NET 10 x64 SDK with Windows Desktop support, and PowerShell 7. The tested SDK is 10.0.405. The application uses WPF and Windows APIs. There are no third-party application libraries. The SDK may need access to NuGet for the single-file publishing tools on first use.

Run these commands from the project root in PowerShell.

```powershell
dotnet build src/WorkSpaces.csproj -c Release
dotnet run --project tests/WorkSpacesTests.csproj -c Release
./scripts/build.ps1
& './dist/windows/JAM WorkSpaces.exe'
```

The Windows launcher is `JAM WorkSpaces.exe`. Keep the original single-instance mutex for compatibility with earlier builds. The profile resolver uses existing layouts in place. Test profile lookup with a disposable directory.

The test program requires an interactive Windows desktop with the Windows notification area available. It registers a temporary icon using the project artwork, opens its menu and submenu, and removes it when the test window closes. The tray commands run against synthetic workspaces. Monitor changes and drag distances are simulated. The editor tests also check WPF rendering and hit testing without generating mouse or keyboard input. It launches a disposable copy of itself, limits native placement to that process and uses synthetic data for all interface tests. To save window captures, supply an existing empty directory outside the repository after `--` on the test command. Review the PNGs and metadata before use. The capture harness uses the system solid background in place of the compositor backdrop.

The build script only accepts a new destination. Use `./scripts/build.ps1 -Output 'build/candidate'` to stage a replacement. Test the launcher from a separate folder, verify the manual and all three relative image links, and preserve user files when updating the project distribution.

Run the staged launcher with `--smoke-test` to render a disabled window with an empty temporary profile. It closes automatically and returns zero on success. This check can run alongside the normal instance. The palette works without a custom collection. To bundle a replacement, add `assets/modern-color-schemes.json` and rebuild. The optional resource uses a `themes` array with an ID, name, description, appearance, named swatches and role mappings per theme. See `tests/AppearanceTests.cs` for a synthetic example. The tests check each choice, persistence, reset, simulated appearance changes and the picker with synthetic workspaces.

For a portable ZIP, build into a fresh folder named JAM WorkSpaces and use PowerShell's `Compress-Archive -LiteralPath` on that folder with a new destination named `JAM WorkSpaces.zip`. Keep the executable and lowercase `app` together. Extract the whole ZIP in a new location to verify it. The runtime is installed separately. Never include a profile, local settings or build intermediates.

The Windows executable includes the .NET single-file host. The build copies its license and notices from `packaging/` to `app/`. The files come from `LICENSE.TXT` and `THIRD-PARTY-NOTICES.TXT` in Microsoft.NETCore.App.Host.win-x64 10.0.16. When changing the host, check both files against the matching NuGet package.
