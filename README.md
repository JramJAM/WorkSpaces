# JAM WorkSpaces

## Overview

Arrange windows across your displays in the **Visual Editor**. Drag and resize the previews, save your layout as a workspace, then choose **Apply** when you want your apps back in place. Other apps stay open.

![Visual editor showing selected windows, two displays and the Focus mode option](docs/screenshots/editor.png)

## System Requirements

- **Windows** requires Windows 11 x64 and the Microsoft .NET 10 Desktop Runtime for Windows x64.
- **Linux** requires a local x64 desktop, the .NET 10 Runtime, GTK 3, XCB and its RandR and Res libraries. For example, on Ubuntu 26.04 the packages are `dotnet-runtime-10.0`, `libgtk-3-0t64`, `libxcb1`, `libxcb-randr0` and `libxcb-res0`.
- **X11** needs a window manager that lists and arranges windows using EWMH, and XRes 1.2 to identify their owners. RandR 1.5 enables separate layouts per display.
- **Wayland** needs GNOME Shell 43 or 46 and the optional companion below to manage native windows. On other Wayland desktops, only XWayland windows may be available. WSLg cannot manage Windows apps and may restrict access to Linux windows.

## Installation

1. Open the [latest JAM WorkSpaces release](https://github.com/JramJAM/WorkSpaces/releases/latest). Under **Assets**, choose the **JAM WorkSpaces Windows ZIP** or **JAM WorkSpaces Linux tar.gz**. Skip the source code downloads.
2. Extract the entire archive into a new folder. On Windows, right-click the ZIP and select **Extract All**. On Linux, use the archive manager or run `tar -xzf` followed by the archive filename in quotes.
3. Open the extracted **JAM WorkSpaces** folder. Keep the launcher and lowercase **app** folder together. The offline manual is `app/README.md`.
4. On Windows, double-click **JAM WorkSpaces.exe**. On Linux, run `./"JAM WorkSpaces"` from that folder. Follow the extra steps below to use native GNOME Wayland windows.

**Upgrading Windows** — Exit the earlier copy first, including its tray icon if present. Keep your existing settings folder and update your shortcuts. Saved layouts carry over. **Apply** replaces **Restore**. The previous built-in color collection is no longer included. An unavailable theme falls back to **System Default**. You can import your own themes.

### Connect to GNOME Wayland

On desktops such as Zorin OS Core and Pro, open a terminal and check `echo "$XDG_SESSION_TYPE"` and `gnome-shell --version`. Continue if they show `wayland` and GNOME Shell 43 or 46. An extension runs inside your desktop, so install only a copy you trust.

1. From the extracted folder, run `./app/wayland install` as your regular desktop user, without sudo. This installs the matching companion for your account.
2. Save your work, sign out and sign back into Wayland. Return to the same folder and run `./app/wayland enable`. Check it with `./app/wayland status`.
3. Launch WorkSpaces and select **Connect to GNOME**. Note the six-digit code, confirm and keep the window focused. Choose **Allow this session** only if GNOME shows the same code. Deny unexpected requests.
4. Once **GNOME connected** appears, open the apps you want on the current desktop. Use **Disconnect** to switch back. Disconnecting, closing WorkSpaces, locking the screen or disabling the companion ends access. Connect again after unlocking. Switching connections clears Undo.

To turn it off, run `./app/wayland disable`. To uninstall it, follow with `./app/wayland remove` from the same build. This leaves layouts intact and refuses to remove modified files. Use the old build to disable and remove a previous companion before installing another.

## Getting Started

1. Open and arrange your apps. Minimize any windows you want to keep minimized.
2. Choose **New workspace** and enter a name.
3. Check the windows to remember. Use the display, position and diagram to tell them apart. Select **Refresh** if you moved them while choosing.
4. Choose **Save**. You can keep up to 250 workspaces with up to 64 selected windows per layout.

![Linux workspace list showing a saved two-display layout with Focus mode enabled](docs/screenshots/linux.png)

## How to Use

### Apply a layout and undo it

![Windows workspace list with Apply and Quick Update beside two saved layouts](docs/screenshots/workspaces.png)

Choose **Apply** beside a workspace. WorkSpaces looks for the original windows, including minimized ones. If there is only one matching app window and one saved entry, it may use that window even if the contents changed. It skips uncertain matches. Your apps decide which documents, tabs and accounts to open.

Windows can reopen many local programs and packaged apps. On X11, eligible system programs with a matching desktop entry and a native executable in `/usr/bin` can reopen. Start other apps yourself. On Wayland, open apps before applying. Keep native Wayland and X11 layouts separate.

**Cancel** or Esc stops further changes. Already moved windows stay in place. When **Apply** changes to **Undo**, use it to restore the previous positions and states of surviving windows. Newly opened apps stay open. Only the latest restore is available to undo during this session.

### Edit a layout

Choose **Open Visual Editor** and select the workspace. Linux also has **Edit** on each row.

- Check windows to include them. Uncheck any you want to leave out. **Refresh** copies current positions and states for matched windows into your draft. Unmatched saved positions remain until you replace or remove them.
- Drag a window in the diagram or resize it from the lower-right corner. With the diagram focused, use the arrow keys to move and Shift with the arrows to resize. Hold Ctrl for one pixel at a time. You can change the display and window state or reset that window.
- Turn on **Focus mode** to minimize other eligible windows when at least one saved window is placed. Undo also covers windows minimized this way.
- On Windows, select **Rename**, type the new name and press Enter. On Linux, edit the name field directly. Choose **Save** to keep your changes. **Delete** removes the workspace and all its display arrangements after confirmation. The apps stay open.

### Update positions quickly

Arrange your apps, then choose **Quick Update** to save the matching windows as they are now. Unmatched entries stay unchanged. Saving or updating with a different set of displays preserves the other arrangements. WorkSpaces chooses the matching setup or the closest available layout. A missing display falls back to the primary display.

### Use the tray

On Windows and Linux desktops with an XEmbed notification area, choose **Hide to tray** when available. Use the icon menu to open WorkSpaces, apply a layout, undo a restore or capture windows for review. If your desktop has no compatible tray, keep the window open.

### Choose colors

Open the palette on Windows or **Color themes** on Linux. Choose **System Default** to follow the desktop. Use the appearance switch to change between light and dark. Shift-click it to resume following the desktop. High contrast takes priority.

To add personal colors, choose **Add/remove themes** and **Add from JSON…**. Select one or more theme files or collections, including JAM Theme Builder version 2 exports. Choose **Back to themes** and select a theme to apply it. To replace an existing theme, check it and choose **Remove selected** before importing its replacement. Your original JSON files stay intact.

![Theme manager with Add from JSON and Remove selected controls](docs/screenshots/themes.png)

### Keep your data private

WorkSpaces works offline and sends no telemetry. Saved layouts contain program paths or package IDs, window and process identifiers, display details and positions. Window titles, contents, screenshots and command lines are excluded. Keep these files private and use only trusted layouts because they identify programs to launch.

- Windows uses `%LOCALAPPDATA%\JAM WorkSpaces`. Earlier installations may still use `%LOCALAPPDATA%\JAM Workspace`. Leave existing files in place.
- Linux uses `$XDG_CONFIG_HOME/jam-workspaces` or `~/.config/jam-workspaces`.
- Layouts are in `workspaces.json`. The previous save may be available as `workspaces.json.bak`. Appearance choices and imported themes are separate in `appearance.txt` and `themes.json`.

## Troubleshooting

- **A window is missing.** Open it on this desktop and choose **Refresh**. Dialogs, fullscreen windows, protected apps and some pinned windows may be unavailable. Reopening several windows of one app can require manual matching.
- **GNOME does not prompt.** Check the extension status and Shell version. Close WorkSpaces and try `GDK_BACKEND=wayland ./"JAM WorkSpaces"`. Keep GNOME's version checks enabled. If extensions are blocked, use a compatible X11 session.
- **A window moves unexpectedly.** Apps can limit size and placement. On GNOME, resizing can bring a window forward. Partially maximized windows and some sandboxed apps are unavailable. When GNOME shares secondary displays across workspaces, Apply and Focus mode can affect windows on those displays. Undo does not restore stacking order or keyboard focus.
- **An app did not open.** Check the tray or open it yourself. If the program moved, replace its entry in the editor.
- **A color does not stay saved.** Check disk space and write access. If a saved theme is unavailable, select another theme or System Default.
- **The layout file cannot be read.** Close WorkSpaces. Keep a private copy of the damaged file, move it aside and copy `workspaces.json.bak` to `workspaces.json` if available. Without a replacement file, the list starts empty.

## License and notices

JAM WorkSpaces is source-available under the [MIT License with Commons Clause v1.0](LICENSE). Windows includes the .NET host terms in `app/dotnet-host-LICENSE.txt` and `app/dotnet-host-NOTICES.txt`. The separate Linux GNOME companion is supplied as JavaScript source under GPL version 2 or later. See `app/gnome/COPYING`.
