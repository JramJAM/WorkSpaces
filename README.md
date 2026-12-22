# JAM WorkSpaces

## Overview

JAM WorkSpaces remembers where you like your app windows. Save a **workspace** for each task, such as writing with your notes on the left and a document on the right. When you’re ready to write again, choose **Apply** to put those windows back in place.

You can arrange windows on one screen or across several displays. The **Visual Editor** lets you try a different layout without moving your open windows. Your apps decide which files, tabs and accounts to open.

New here? [Check the requirements](#system-requirements) and [install WorkSpaces](#installation) first. The screenshots use sample apps and layouts.

## Getting Started

1. Double-click **JAM WorkSpaces.exe** on Windows or run `./"JAM WorkSpaces"` in the extracted folder on Linux. For native GNOME Wayland windows, [connect to GNOME](#connect-to-gnome-wayland) first.
2. Open two apps and arrange them side by side. In WorkSpaces, choose **New workspace** and name it **Writing**.
3. Check the two windows you want to remember. Use the diagram to tell them apart. If you moved or opened a window after entering the editor, choose **Refresh**.
4. Leave **Focus mode** off for now. Choose **Save**. Look for your new workspace in the list.
5. Move one of the two windows, then choose **Apply** beside **Writing**. The window should return to its saved position. Choose **Undo** to put it back where it was just before you applied the layout.

![Windows workspace list with Apply and Quick Update beside Art studio and Planning](docs/screenshots/workspaces.png)

Each row shows the apps, window count and display arrangement. In this example, **Art studio** uses two displays and **Planning** uses one. You can save up to 250 workspaces with up to 64 windows per layout.

## How to Use

### Arrange windows in the Visual Editor

Choose **Open Visual Editor** and select a saved workspace. On Linux, you can also choose **Edit** on its row. Check the windows to include and clear any you want to leave out.

![Art studio in the Windows editor with Color Lab selected on Display 1 and Field Notes maximized on Display 2](docs/screenshots/editor.png)

In **Art studio**, Color Lab is set to **Minimized**. To make it visible beside Sketchpad when you apply the layout, select **Color Lab** and change **Window state** to **Normal**.

- Drag a preview to move it. Drag its lower-right corner to resize it. Use **Display** to choose another screen.
- With the diagram focused, press the **arrow keys** to move or **Shift + arrows** to resize. Hold **Ctrl** as well for one pixel at a time.
- Choose **Reset window** to discard your changes to the selected window.
- **Refresh** copies the current positions and states of matching windows into your draft, replacing edits to those windows.

Choose **Save** to keep the layout, then **Apply** to move the actual windows. To leave the editor without saving, choose **Cancel**.

### Decide what happens to other windows

With **Focus mode** off, other windows stay where they are. Turn it on in the editor and choose **Save** if you want fewer distractions. When WorkSpaces places at least one saved window, it minimizes other eligible windows. Your apps stay open.

On Linux, look under the app names. In this example, **Planning** has **Focus mode** on. Choose **Edit** on that row to change it.

![Linux workspace list showing Focus mode enabled for Planning, with Edit, Quick Update and Apply on the right](docs/screenshots/linux.png)

If GNOME shares secondary displays across virtual desktops, applying a layout can also move or minimize windows on those displays.

### Apply a workspace and undo changes

Choose **Apply** beside the workspace you want. WorkSpaces looks for the original windows, including minimized ones. If there’s only one saved window for an app and one matching window open, it may use that window even if you’ve opened a different document. It skips uncertain matches.

| System | What to open before choosing Apply |
| --- | --- |
| Windows | WorkSpaces can reopen many local programs and packaged apps. Open any specific documents or extra windows you need. |
| Linux on X11 | WorkSpaces can reopen some system apps with a matching desktop entry and a native program in `/usr/bin`. Open other apps yourself. |
| Linux on Wayland | Open your apps on the current desktop first. Keep separate workspaces for native GNOME windows and X11 windows. |

**Cancel** or **Esc** stops further changes. Windows already moved stay in place. When **Apply** changes to **Undo**, choose it to restore the previous positions and states of windows that are still open, including windows minimized by Focus mode.

You can undo only the most recent **Apply** in this session. Newly opened apps stay open. Undo can’t restore which window was on top or had keyboard focus.

### Save a better arrangement

If you’ve already moved your windows where you want them, choose **Quick Update** beside the workspace. It saves the current positions and states of matching windows. Unmatched entries keep their saved positions. Use the editor to add or remove windows.

For example, you can keep a **Writing** layout for your laptop and another for the same laptop with a monitor attached. Connect the monitor, arrange the windows and choose **Quick Update** on **Writing**. WorkSpaces remembers both setups and chooses the matching one when you apply it. For a new setup, it uses the closest saved layout and puts windows from missing displays on the primary display.

### Rename or delete a workspace

Open the workspace in the editor. On Windows, choose **Rename**, type a unique name and press **Enter**. On Linux, edit the name field directly. Choose **Save** to keep the new name.

To remove the workspace, choose **Delete** and confirm. This removes **all its display arrangements** and leaves your apps open.

### Use the tray menu

On Windows, look for the WorkSpaces icon near the clock or under the hidden icons arrow. On Linux, the icon needs a panel with an XEmbed notification area. If **Hide to tray** is available, use it to keep WorkSpaces running in the background. Otherwise, keep the window open.

Right-click the icon and choose **Apply workspace**, **Undo** or **Capture new workspace**. Capture opens the editor so you can review the windows before saving. Choose **Open JAM WorkSpaces** to show the window or **Exit** to quit.

### Change the colors

Use the **sun or moon** on Windows or the **Light mode** or **Dark mode** button on Linux. Shift-click the same control to follow your desktop again. High contrast takes priority.

To use your own colors, open the **palette** on Windows or **Color themes** on Linux.

1. Choose **Add/remove themes**, then **Add from JSON…**.
2. Select one or more theme files or collections. WorkSpaces accepts JAM Theme Builder version 2 exports.
3. Choose **Back to themes** and select a theme to apply it. Choose **System Default** to follow the desktop.

![Your themes with Add from JSON, Remove selected and Back to themes](docs/screenshots/themes.png)

To replace a theme, check it and choose **Remove selected** before importing its replacement. Your original files stay intact.

### Find your saved layouts

WorkSpaces works offline and sends no telemetry. Keep your settings folder private. Layouts include program paths or package IDs, window and process identifiers, display details and positions. WorkSpaces leaves out window titles, contents, screenshots and command lines. Use only trusted layouts because they can identify programs to launch.

| System | Settings folder |
| --- | --- |
| Windows | `%LOCALAPPDATA%\JAM WorkSpaces` or, for some older installations, `%LOCALAPPDATA%\JAM Workspace` |
| Linux | `~/.config/jam-workspaces` or `$XDG_CONFIG_HOME/jam-workspaces` if set |

Close WorkSpaces before copying this folder for safekeeping. Layouts are in `workspaces.json`. Appearance preferences and imported themes use `appearance.txt` and `themes.json`.

## System Requirements

- **Windows** — Windows 11 x64 with the Microsoft .NET 10 Desktop Runtime for Windows x64.
- **Linux** — A local x64 desktop with the .NET 10 Runtime, GTK 3, XCB, XCB RandR and XCB Res. Check your session type with `echo "$XDG_SESSION_TYPE"` in a terminal.
  - **X11** requires an EWMH window manager that lists and arranges windows, plus XRes 1.2 to identify their owners. RandR 1.5 lets WorkSpaces see displays separately.
  - **Wayland** requires GNOME Shell 43 or 46 and the included companion for native windows. On other Wayland desktops, only XWayland windows may be available. WSLg can’t arrange Windows apps and may limit access to Linux windows.

## Installation

Open the [latest JAM WorkSpaces release](https://github.com/JramJAM/WorkSpaces/releases/latest). Under **Assets**, choose the download for your system. Skip the source code archives.

### Windows

1. If the runtime is missing, open [Microsoft’s .NET 10 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Under **.NET Desktop Runtime**, choose the Windows **x64** installer and run it.
2. Download the **JAM WorkSpaces Windows ZIP**. Right-click it, choose **Extract All** and select a new folder.
3. Open the extracted **JAM WorkSpaces** folder and double-click **JAM WorkSpaces.exe**.

### Linux

1. Download the **JAM WorkSpaces Linux TAR.GZ**.
2. Install any missing packages. On Ubuntu 26.04, run the following command in a terminal.

   ```sh
   sudo apt install dotnet-runtime-10.0 libgtk-3-0t64 libxcb1 libxcb-randr0 libxcb-res0
   ```

3. Extract the entire archive into your home folder. Open a terminal in the extracted **JAM WorkSpaces** folder and run the launcher as your regular user.

   ```sh
   ./"JAM WorkSpaces"
   ```

On either system, keep the launcher beside the **app** folder. You can read the included guide offline at `app/README.md`. For Windows or X11, continue with [Getting Started](#getting-started).

### Connect to GNOME Wayland

Run `echo "$XDG_SESSION_TYPE"` and `gnome-shell --version`. Continue only if you see `wayland` and GNOME Shell **43** or **46**. The companion runs inside GNOME Shell. Install only a copy you trust.

1. In the extracted **JAM WorkSpaces** folder, run `./app/wayland install` as your regular user, without `sudo`.
2. Save your work, sign out and sign back into Wayland. From the same folder, run `./app/wayland enable`, then `./app/wayland status`.
3. Start WorkSpaces and choose **Connect to GNOME**. Note the six-digit code, confirm and keep the window focused. Choose **Allow this session** only if GNOME shows the same code. Deny unexpected requests.
4. Look for **GNOME connected**. Open the apps you want on the current desktop and [save your first workspace](#getting-started).

Choose **Disconnect** to switch back. Disconnecting, quitting, locking the screen or disabling the companion ends access. Reconnect after unlocking. Switching connections clears Undo.

To turn off the companion, run `./app/wayland disable`. To uninstall it, follow with `./app/wayland remove` from the same copy. This leaves your layouts intact and refuses to remove modified files.

### Upgrade WorkSpaces

Exit the old copy, including its tray icon. If replacing the GNOME companion, disable and remove it with the old copy first. Extract the new download into a fresh folder, leave your settings folder in place and update your shortcuts. Repeat the GNOME setup if needed.

If you’re upgrading from the earlier Windows version, **Apply** replaces **Restore**. Older layouts start with Focus mode off. The previous built-in themes are no longer included. An unavailable theme falls back to **System Default**.

## Troubleshooting

### WorkSpaces won’t start

Extract the entire download again and check that the **app** folder is beside the launcher. On Windows, check that you installed the x64 **Desktop Runtime**. On Linux, run `./"JAM WorkSpaces"` in a terminal to see any error. If the launcher lost its execute permission, run `chmod +x "JAM WorkSpaces"` and try again.

### A window is missing or the wrong one moves

Open the app on the current desktop and choose **Refresh** in the editor. If the program moved or several windows look alike, clear the old entry, check the right window using its display and position, then choose **Save**.

Dialogs, fullscreen windows, protected apps and some pinned windows may be unavailable. GNOME also excludes partially maximized windows and some sandboxed apps. Apps can limit sizing and placement. On GNOME, resizing can bring a window forward.

### GNOME doesn’t ask for permission

Check `./app/wayland status` and your GNOME Shell version. Close WorkSpaces and try `GDK_BACKEND=wayland ./"JAM WorkSpaces"`. Keep GNOME’s version checks enabled. If extensions are blocked, use a compatible X11 session.

### A setting won’t save or the layout file won’t open

Check free space and write access to your [settings folder](#find-your-saved-layouts). If a saved theme is unavailable, choose another theme or **System Default**.

If WorkSpaces can’t read your layouts, quit the app and make a private copy of the settings folder. Rename the damaged `workspaces.json` to an unused name. If `workspaces.json.bak` exists, copy it to `workspaces.json` and reopen WorkSpaces. Without a replacement file, the list starts empty. Keep your backup until you’ve checked the recovered layouts.

---

JAM WorkSpaces is source-available under the [MIT License with Commons Clause v1.0](LICENSE). The Windows package includes `app/dotnet-host-LICENSE.txt` and `app/dotnet-host-NOTICES.txt`. The separate GNOME companion includes JavaScript source under GPL version 2 or later. See `app/gnome/COPYING` in the Linux package.
