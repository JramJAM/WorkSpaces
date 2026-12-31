# Build JAM WorkSpaces

Both builds use .NET 10 and the same source for layouts, monitor profiles, matching, placement calculations, the restore and Undo operations, visual editor geometry, theme import and preference storage. The Linux project compiles these files directly. WPF and Win32 stay in the Windows target. GTK 3, XCB and the GNOME Shell adapter are isolated under `src/Linux/`. Both test projects compile the same fixtures and tests in `tests/CoreTests.cs`, `MatchingTests.cs`, `MonitorProfileTests.cs` and `RestoreTests.cs`.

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

The test program requires an interactive Windows desktop with the Windows notification area available. It registers a temporary icon using the project artwork, opens its menu and submenu, and removes it when the test window closes. The tray commands run against synthetic workspaces. Monitor changes and drag distances are simulated. The editor tests also check WPF rendering and hit testing without generating mouse or keyboard input. It launches a disposable copy of itself, limits native placement to that process and uses synthetic data for all interface tests. To save window captures, supply an existing empty directory outside the repository after `-- --screens` on the test command to run the isolated UI checks alone. Review the PNGs and metadata before use. The capture harness uses the system solid background in place of the compositor backdrop.

The build script only accepts a new destination. Use `./scripts/build.ps1 -Output 'build/candidate'` to stage a replacement. Test the launcher from a separate folder, verify the manual and all six relative image links and the bundled collection, and preserve user files when updating the project distribution.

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

For a coordinated release use `JAM WorkSpaces-Linux-YYYYMMDD.tar.gz` with the same date as the Windows ZIP. Keep the executable shell launcher at mode 755 with LF line endings and its lowercase `app/` directory beside it. Both packages include the root manual as `app/README.md`, all six images under `app/docs/screenshots/` and the project license. Verify every image link in both extracted packages. The Linux build also contains the GNOME per-user helper and both companion versions.

### Native Wayland development builds

The portable launcher prefers native GTK 3 when a Wayland socket is advertised and respects an explicit `GDK_BACKEND`. The compositor sees `io.github.JramJAM.WorkSpaces` as the application ID. WorkSpaces checks the actual GTK display type and watches the private session bus for GNOME Shell. It can discover the companion even when session labels are missing. XCB, XRes and RandR calls are confined to the X11 adapter. A distribution's GTK package may itself link to X11 libraries.

On Wayland the app starts without probing an X server. You can edit the most recently saved arrangement for each layout using its recorded displays. Capture, Refresh, Quick Update, Apply, Focus mode and Undo need access to live windows. **Connect to GNOME** requires the companion and your approval for each new connection. If access ends, save any draft before reconnecting. Other compositors can run the interface but have no native placement adapter. If a local X display is advertised, **Use XWayland** opts into the separate X11 adapter for that session. Start apps yourself on Wayland. The companion never executes commands.

To run the native GTK regression suite after building `tests/Linux` in Release mode, install Weston, Xvfb, xauth, D-Bus and the indicator test dependencies below. Run `bash scripts/test-wayland.sh` from the project root. Weston uses a private Xvfb window for a virtual input seat. The clients have no `DISPLAY` and use only the private Wayland socket. This covers the visual editor, saved layouts without desktop access, simulated GNOME actions and revocation, keyboard navigation, dialogs, themes and the tray. Pass the absolute path to an extracted launcher as the sole argument for the package smoke test. CI also launches that same package separately on X11.

For the optional Wayland tray, install `libayatana-appindicator3-1` on Ubuntu and use a panel with a StatusNotifier watcher. The tray shares the GTK commands with X11. Without the library or an active connection, WorkSpaces stays visible. If the panel disappears, WorkSpaces brings back its window.

From an isolated Wayland desktop with Python 3, `python3-dbus`, `python3-gi`, `dbus-daemon` and the indicator library, run `./scripts/test-indicator.sh`. It starts a private bus and a test panel, checks the native GTK display, reads the exported menu and verifies that losing the panel restores the hidden window. It uses a temporary profile and a simulated desktop.

### GNOME Shell companion

The [Linux guide](linux.md) covers opt-in setup and removal for GNOME Wayland. Check the installed Shell major before testing. Development builds support Shell 43 and 46 through 50. The [GNOME 45 module change](https://gjs.guide/extensions/upgrading/gnome-shell-45.html) requires separate entry points for 43 (legacy imports) and 46–50 (one ES module under `app/gnome/46/`). The builder combines each with the same window and permission code. The shared adapter checks both axes of maximization and handles the [Mutter 49 window API change](https://gjs.guide/extensions/upgrading/gnome-shell-49.html). The independently installed JavaScript companion is GPL-2.0-or-later with source and license under `app/gnome/`. WorkSpaces remains under its original license. Both Linux scripts in the runtime folder need mode 755. Building on Linux requires Bash and GNU coreutils. The GTK icon is the original 256-pixel PNG extracted from the Windows icon by `scripts/linux-icon.sh`.

The GTK application requests a grant over the session bus. The companion matches its unique bus sender, process and focused native GTK window, then asks for confirmation in GNOME Shell. The grant is local to that connection. The interface supports connecting, disconnecting, taking a snapshot and changing a previously observed window. It provides no command execution or app launching. The adapter checks the desktop, monitor layout, process start and window identity before changes, then observes the result. Negative window handles keep native GNOME identities separate from X11. Both use the same application matching, editor, restore, Focus mode, Undo and storage code.

With Node.js installed (tested on 22), `scripts/test-linux.sh` also checks the actual extension window code against fake Mutter objects without accessing a display. The Linux test project includes a simulated Shell for failure, permission, monitor, cancellation and restore paths. For compositor testing use a disposable Linux environment with its own home, Xvfb, D-Bus, GNOME Shell, Mutter and private XDG directories. Never install a test extension in a personal session. Run GNOME Shell nested on the isolated Xvfb display with `--wayland --nested --no-x11`. Install the matching build in that environment before starting Shell and enable it when the private session is ready. Use only disposable native Wayland clients. Verify denial before approval and from another bus connection, capture two windows, change their frame and states, apply with Focus mode, undo, refresh, disconnect and verify loss of access. Check that disabling revokes an active grant and removal preserves unexpected files. Repeat for both versions. Standard WSLg alone cannot perform this test.

For GNOME 50 use a private nested test session with a dedicated D-Bus, home and XDG directories. Start `gnome-shell --headless --wayland --no-x11 --wayland-display=wayland-private --virtual-monitor 1440x900 --virtual-monitor 1024x768` inside the isolated environment. Unset `DISPLAY` and set `WAYLAND_DISPLAY=wayland-private` and `GDK_BACKEND=wayland` for test clients. Verify movement between the two logical work areas and Undo. An ordinary WSLg smoke test only verifies GTK rendering.

## Color themes

Both platforms compile `src/Palettes/`. The reader, validation, normalization, linked previews and file protection follow JAM Theme Builder. The app ships its own copy of `assets/JAM Themes.json` at `app/assets/JAM Themes.json`. The build and tests need no other checkout.

The portable file is the only source of defaults. The picker reads it alongside the profile’s independent `User Themes.json` on startup and whenever the picker opens. The latter is created by the first successful import. Legacy combined libraries are inactive. The separate preference remains in `palettes-v1/appearance.dat`. Never include a profile in a build.

**Add themes…** validates a batch of standalone themes or collections up to 16 MiB in total. IDs match without regard to case. Imports skip unchanged defaults and existing personal IDs. A different personal record with a matching ID takes precedence. Removal edits only the owning file. Replacing the portable file changes the defaults immediately on the next read. Neither file is regenerated. A damaged file stays untouched while the other remains usable.

Pairs need reciprocal links and opposite modes, including across the two files. Separate exports retain each source’s metadata and both IDs. Combined exports put light first and use personal metadata where collection keys conflict. Each saved or exported document gets one top-level `Source` field.

Run both test programs to exercise the shared storage, import, export and file protection cases in `tests/PaletteTests.cs`. On Windows, `dotnet run --project tests -c Release -- --themes` runs these checks and the theme manager in isolation. The GUI tests use disposable profiles. Check that previewing leaves the active selection and any editor draft alone, and that changing the applied appearance fades for 200 ms when animations are enabled and high contrast is off. Capture after the fade finishes.

## Windows release source and license

Build a public release from a clean checkout of the reviewed commit with Git installed. Run `./scripts/build.ps1 -ReleaseCommit (git rev-parse HEAD) -Output 'build/JAM WorkSpaces'`. This adds the exact source ZIP link in `app/SOURCE.txt`. Ordinary local builds and builds from extracted source can omit `-ReleaseCommit`.

Tag that same commit. Include the source link from `app/SOURCE.txt` beside the binary download in the release notes. Verify that the link downloads the matching source, including the icon, build script, project files, notices and build instructions. This source link is a project release practice. The source-available [MIT + Commons Clause](../LICENSE) terms do not require distributors to publish modified source. Keep the full license, including the Commons Clause, with redistributed copies.

For a portable ZIP, use PowerShell's `Compress-Archive -LiteralPath` on that folder with a new destination named `JAM WorkSpaces-Windows-YYYYMMDD.zip`. Keep the executable and lowercase `app` together. Extract the whole ZIP in a new location to verify it. Check that app/LICENSE matches the root LICENSE and that app/SOURCE.txt names the reviewed commit. The runtime is installed separately. Never include a profile, local settings or build intermediates.

The Windows executable includes the .NET single-file host. The build copies its license and notices from `packaging/` to `app/`. The files come from `LICENSE.TXT` and `THIRD-PARTY-NOTICES.TXT` in Microsoft.NETCore.App.Host.win-x64 10.0.16. When changing the host, check both files against the matching NuGet package.
