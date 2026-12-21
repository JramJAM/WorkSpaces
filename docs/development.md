# Build JAM WorkSpaces

Both builds use .NET 10 and the same source for layouts, monitor profiles, matching, placement calculations, the restore and Undo operations, visual editor geometry, theme import and preference storage. The Linux project compiles these files directly. WPF and Win32 stay in the Windows target. GTK 3 and XCB are isolated under `src/Linux/`. Both test projects compile the same fixtures and tests in `tests/CoreTests.cs`, `MatchingTests.cs`, `MonitorProfileTests.cs` and `RestoreTests.cs`.

## Windows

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

Run the staged launcher with `--smoke-test` to render a disabled window with an empty temporary profile. It closes automatically and returns zero on success. This check can run alongside the normal instance.

## Linux

Use Linux x64 with the .NET 10 SDK. The build uses system libraries directly and needs no third-party NuGet packages. The following commands are for Ubuntu 26.04, tested with SDK 10.0.116. See the [Linux guide](linux.md) for runtime packages, desktop requirements and limitations.

```bash
sudo apt install dotnet-sdk-10.0 libgtk-3-0t64 libxcb1 libxcb-res0 libxcb-randr0
sudo apt install xvfb xauth openbox x11-utils dbus-daemon
dotnet run --project tests/Linux -c Release
./scripts/test-linux.sh
./scripts/build-linux.sh
./dist/linux/"JAM WorkSpaces" --smoke-test
./dist/linux/"JAM WorkSpaces"
```

The first test command runs the shared suite without a display. The script also creates a private Xvfb desktop, starts Openbox and verifies real capture, movement, window states, Focus and Undo on disposable X11 clients. It also checks the complete GTK capture, edit, save, apply and undo workflow with its own windows, exercises other GTK commands with synthetic data and optionally checks the notification icon if `trayer` is installed. To check GTK on a real display, use `dotnet run --project tests/Linux -c Release -- --gui`. It uses an isolated profile and a simulated desktop. To inspect renders, set `JAM_WS_TEST_OUTPUT` to an existing empty folder outside Git. The launcher smoke test opens an empty, disabled window and exits automatically without loading personal layouts.

The builder accepts an optional new output directory. To stage a portable Linux folder and check relocation, run the following commands from a clean checkout.

```bash
mkdir -p build/stage
./scripts/build-linux.sh "build/stage/JAM WorkSpaces"
tar -C build/stage -czf build/workspaces-linux.tar.gz "JAM WorkSpaces"
mkdir build/extracted
tar -C build/extracted -xzf build/workspaces-linux.tar.gz
"./build/extracted/JAM WorkSpaces/JAM WorkSpaces" --smoke-test
```

Keep the executable shell launcher at mode 755 with LF line endings and its lowercase `app/` directory beside it. Linux includes the runtime guide from `docs/linux.md` as `app/README.md` and the project license. The public root manual and screenshots describe the published Windows release. Reconcile the manuals and verify the appropriate screenshots in each package when preparing a requested cross-platform release.

## Custom themes

New profiles start with System Default. Open the palette, choose **Add/remove themes**, then **Add from JSON…**. Select one or more files, including JAM Theme Builder version 2 exports. Choose **Back to themes** to preview and apply a theme. To replace a theme with the same ID, check the installed theme and confirm **Remove selected** before importing the replacement. Removing the current theme restores System Default.

Imports copy themes to `themes.json` in the local WorkSpaces profile. Keep this file out of builds. An import accepts a single theme object or a collection with a `themes` array. Each theme needs an ID, name, description, light or dark appearance, named `#RRGGBB` swatches and role mappings. See `tests/CoreTests.cs` for a synthetic example. The limit is 256 installed themes and 16 MiB per batch or saved library. Matching IDs are skipped. An invalid file cancels the batch. Tests use disposable profiles and synthetic files to exercise import, removal, persistence and recovery.

## Windows release source and license

Build a public release from a clean checkout of the reviewed commit with Git installed. Run `./scripts/build.ps1 -ReleaseCommit (git rev-parse HEAD) -Output 'build/JAM WorkSpaces'`. This adds the exact source ZIP link in `app/SOURCE.txt`. Ordinary local builds and builds from extracted source can omit `-ReleaseCommit`.

Tag that same commit. Include the source link from `app/SOURCE.txt` beside the binary download in the release notes. Verify that the link downloads the matching source, including the icon, build script, project files, notices and build instructions. This source link is a project release practice. The source-available [MIT + Commons Clause](../LICENSE) terms do not require distributors to publish modified source. Keep the full license, including the Commons Clause, with redistributed copies.

For a portable ZIP, use PowerShell's `Compress-Archive -LiteralPath` on that folder with a new destination named `JAM WorkSpaces.zip`. Keep the executable and lowercase `app` together. Extract the whole ZIP in a new location to verify it. Check that app/LICENSE matches the root LICENSE and that app/SOURCE.txt names the reviewed commit. The runtime is installed separately. Never include a profile, local settings or build intermediates.

The Windows executable includes the .NET single-file host. The build copies its license and notices from `packaging/` to `app/`. The files come from `LICENSE.TXT` and `THIRD-PARTY-NOTICES.TXT` in Microsoft.NETCore.App.Host.win-x64 10.0.16. When changing the host, check both files against the matching NuGet package.
