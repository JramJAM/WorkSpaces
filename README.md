# JAM WorkSpaces

## Overview

JAM WorkSpaces remembers where you like your app windows. Save a **workspace** for each task, such as writing with your notes on the left and a document on the right. When you’re ready to write again, choose **Apply** to put those windows back in place.

You can arrange windows on one screen or across several displays. The **Visual Editor** lets you try a different layout without moving your open windows. Your apps decide which files, tabs and accounts to open.

New here? [Check the requirements](#system-requirements) and [install WorkSpaces](#installation) first. The screenshots use sample apps and layouts.

## Getting Started

1. Double-click **JAM WorkSpaces.exe** on Windows or run `./"JAM WorkSpaces"` in the extracted folder on Linux. For native GNOME Wayland windows, [connect to GNOME](#connect-to-gnome-wayland) first.
2. Open two apps and arrange them side by side. In WorkSpaces, choose **New workspace** and name it **First layout**.
3. Check the two windows you want to remember. Use the diagram to tell them apart. If you moved or opened a window after entering the editor, choose **Refresh**.
4. Leave **Focus mode** off for now. Choose **Save**. Look for the **First layout** card in the gallery.
5. Move one of the two windows, then choose **Apply** on the **First layout** card. The window should return to its saved position. Choose **Undo** to put it back where it was just before you applied the layout.

![Windows gallery showing Research with three windows on one display and Design studio with three windows across two displays](docs/screenshots/workspaces.png)

Each card previews a saved arrangement, even when the apps are closed. In **Research**, one window takes up most of the display and two smaller windows share the right side. **Design studio** spreads three windows across two displays. You can save up to 250 workspaces with up to 64 windows per layout.

## How to Use

### Find a workspace and check its layout

Type a workspace or app name in **Find workspace or app**. Use **All workspaces** to narrow the results to Focus mode or a display count. The sort button changes the order of the results.

Choose **Gallery** for large previews or **List** for a compact view. Select a name and choose **Details** or press **F4** to see where each window will go. Select a window in the details panel to edit its position. The layout buttons under **Arrange in editor** open a preview you can adjust before saving.

![List and Details showing the window positions and layout choices for Research](docs/screenshots/details.png)

### Arrange windows in the Visual Editor

Click a preview or choose the pencil button (**Edit**) on its card. You can also choose **Visual Editor** and select a saved workspace. Check the windows to include and clear any you want to leave out. Use the arrow beside **Windows** to move the list to the other side of the diagram. In a narrow window, the arrow moves the list above or below it.

![Windows Visual Editor showing the three-window Research layout on Display 2, with Daybook selected and Snap to edges on](docs/screenshots/editor.png)

To try the **Research** arrangement, check three windows on the same display. Select the one you want on the left. Open the layout menu beside **Arrange** and choose **3 · Large left, two right**. Choosing a layout shows a preview. Press **Arrange** to change your draft.

You can also place two windows side by side, stack two windows or put four in a grid. The selected window gets the first spot. WorkSpaces fills the other spots in the order shown in the window list. Extra windows and other displays stay as they are.

- Drag a preview to move it. Drag its lower-right corner to resize it. Use **Display** to choose another screen.
- **Snap to edges** helps you line up windows with each other and the display. Watch for guide lines as you drag. Hold **Ctrl** to move freely, or press **Esc** during a drag to undo that move.
- With the diagram focused, press the **arrow keys** to move or **Shift + arrows** to resize. Hold **Ctrl** as well for one pixel at a time.
- Use **Window state** to choose whether a window appears normally, fills the display or starts minimized. **Minimized (opens maximized)** makes it fill the display when you bring it back.
- Choose **Reset window** to discard your changes to the selected window.
- **Refresh** copies the current positions and states of matching windows into your draft, replacing edits to those windows.

Choose **Save** to keep the layout, then **Apply** to move the actual windows. To leave the editor without saving, choose **Cancel**.

### Decide what happens to other windows

With **Focus mode** off, other windows stay where they are. Turn it on in the editor and choose **Save** if you want fewer distractions. When WorkSpaces places at least one saved window, it minimizes other eligible windows. Your apps stay open.

Look for the **Focus** badge beside the workspace name. In the Linux example below, **Research** and **Writing** have Focus mode on. Choose the pencil button to change it.

![Linux gallery showing Focus badges on Research and Writing, with Quick Update, Edit and Apply on each card](docs/screenshots/linux.png)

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

If you’ve already moved your windows where you want them, choose **Quick Update** on the card. Look for the circular arrow next to the pencil. Quick Update saves the current positions and states of matching windows. Unmatched entries keep their saved positions. Use the editor to add or remove windows.

For example, you can keep a **Research** layout for your laptop and another for the same laptop with a monitor attached. Connect the monitor, arrange the windows and choose **Quick Update** on **Research**. WorkSpaces remembers both setups as separate profiles and chooses the matching one when you apply it. For a new setup, it uses the closest saved layout and puts windows from missing displays on the primary display.

### Rename or delete a workspace

Open the workspace in the editor. Choose **Rename** or press **F2**, type a unique name and press **Enter**. Choose **Save** to keep the new name.

To remove the workspace, choose **Delete** and confirm. This removes **all its display arrangements** and leaves your apps open.

### Use the tray menu

On Windows, look for the WorkSpaces icon near the clock or under the hidden icons arrow. On Linux, the icon needs an XEmbed notification area on X11 or a panel that supports AppIndicator icons on Wayland. If **Hide to tray** is available, use it to keep WorkSpaces running in the background. Otherwise, keep the window open.

Open the icon menu and choose **Apply workspace**, **Undo** or **Capture new workspace**. Capture opens the editor so you can review the windows before saving. Choose **Open JAM WorkSpaces** to show the window or **Exit** to quit.

### Change the colors

WorkSpaces starts with **System Default** and follows your desktop. The toolbar shows a sun in light mode and a moon in dark mode. Click it to switch modes. Right-click or Shift-click it to follow your desktop again. High contrast takes priority over your choice.

Choose the **Color themes** palette icon in the gallery or the Visual Editor. You can try colors without losing a layout you’re editing.

1. Look below **System Default** for the alphabetical list. Each card shows a miniature of WorkSpaces with side-by-side and stacked windows. The included themes have light and dark versions. Use the sun or moon **on the card** to preview the other version. Only that card changes.
2. Select the card to apply the version you see. The name at the bottom shows your choice. A check mark appears when the card shows the version you applied. Select **Done** to close the picker.
3. Click the sun or moon **on the toolbar** to switch between the two versions of your chosen theme. For a theme with only one version, this switches from light to standard dark mode or from dark to standard light mode.

![Color themes showing miniature workspace layouts with Apple Dark selected](docs/screenshots/themes.png)

With the keyboard, use **Tab** to reach a preview button and **Space** to switch its preview. With a card focused, use **Enter** or **Space** to apply it. The **arrow keys**, **Home** and **End** select and apply other cards. Press **Esc** to close the picker.

### Add, share or remove themes

In **Color themes**, choose **Add/remove themes**. You’ll see light and dark versions listed separately.

![Your themes showing Add themes, Export all and separate actions for each version](docs/screenshots/manager.png)

- **Add themes…** opens one or more JSON themes or collections from JAM Theme Builder. WorkSpaces saves your first new import in `User Themes.json` in your [settings folder](#find-your-saved-layouts). Close the manager to see the new cards.
- **Export…** beside a version lets you save that version, both linked versions in one file, or both in separate files. Choose unused filenames or a folder where neither file exists. Adding both files restores the link.
- **Export all…** saves all the themes in the list together in one JSON file.
- **Remove…** tells you which file will change. Confirm to remove that version from the file. Removing the active version restores **System Default**.

**Where the colors come from**

The file `app/assets/JAM Themes.json` in your extracted download supplies the installed themes. Your personal themes live separately in `User Themes.json`. WorkSpaces reads both files when it starts and whenever you reopen **Color themes**.

Two themes can share a name. WorkSpaces uses the ID shown under the name to tell them apart and ignores capital letters in IDs. It skips unchanged installed themes and IDs already in your personal file. A different personal version with the same ID takes the place of the installed version in the list. Removing that personal version reveals the installed one again.

To restore the original installed themes, copy `app/assets/JAM Themes.json` from a fresh download over the installed file. This replaces **all** installed colors and brings back removed defaults. Back up any edits to that file first. Your personal themes stay in place.

### Find your saved layouts

WorkSpaces works offline and sends no telemetry. Keep your settings folder private. Layouts include program paths or package IDs, window and process identifiers, display details and positions. WorkSpaces leaves out window titles, contents, screenshots and command lines. Use only trusted layouts because they can identify programs to launch.

| System | Settings folder |
| --- | --- |
| Windows | `%LOCALAPPDATA%\JAM WorkSpaces` or, for some older installations, `%LOCALAPPDATA%\JAM Workspace` |
| Linux | `~/.config/jam-workspaces` or `$XDG_CONFIG_HOME/jam-workspaces` if set |

Close WorkSpaces before copying this folder for safekeeping. Layouts are in `workspaces.json`. Your choice of colors is in `palettes-v1/appearance.dat`. Include `User Themes.json` in your backup if you have imported themes.

## System Requirements

- **Windows** — Windows 11 x64 with the Microsoft .NET 10 Desktop Runtime for Windows x64.
- **Linux** — A local x64 desktop with the .NET 10 Runtime, GTK 3 and XCB. Check your session type with `echo "$XDG_SESSION_TYPE"` in a terminal.
  - **X11** requires an EWMH window manager that lists and arranges windows, plus XRes 1.2 to identify their owners. RandR 1.5 lets WorkSpaces see displays separately.
  - **Wayland** requires GNOME Shell 43 or 46 through 50 and the included companion to arrange native windows. On other Wayland desktops, only XWayland windows may be available. WSLg can’t arrange Windows apps and may limit access to Linux windows.

## Installation

Open the [latest JAM WorkSpaces release](https://github.com/JramJAM/WorkSpaces/releases/latest). Under **Assets**, choose the download for your system. Skip the source code archives.

### Windows

1. If the runtime is missing, open [Microsoft’s .NET 10 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Under **.NET Desktop Runtime**, choose the Windows **x64** installer and run it.
2. Download the **JAM WorkSpaces Windows ZIP**. Right-click it, choose **Extract All** and select a new folder.
3. Open the extracted **JAM WorkSpaces** folder and double-click **JAM WorkSpaces.exe**.

### Linux

1. Download the **JAM WorkSpaces Linux TAR.GZ**.
2. Install any missing packages. On Ubuntu 26.04, this command includes the extra libraries for X11 window identification and separate displays.

   ```sh
   sudo apt install dotnet-runtime-10.0 libgtk-3-0t64 libxcb1 libxcb-randr0 libxcb-res0
   ```

   For the optional Wayland tray icon on Ubuntu 26.04, install `libayatana-appindicator3-1` as well. Your desktop panel must support these icons.

3. Extract the entire archive into your home folder. Open a terminal in the extracted **JAM WorkSpaces** folder and run the launcher as your regular user.

   ```sh
   ./"JAM WorkSpaces"
   ```

On either system, keep the launcher beside the **app** folder. You can read the included guide offline at `app/README.md`. For Windows or X11, continue with [Getting Started](#getting-started).

### Connect to GNOME Wayland

Run `echo "$XDG_SESSION_TYPE"` and `gnome-shell --version`. Continue only if you see `wayland` and GNOME Shell **43** or **46 through 50**. The companion runs inside GNOME Shell. Install only a copy you trust.

1. In the extracted **JAM WorkSpaces** folder, run `./app/wayland install` as your regular user, without `sudo`.
2. Save your work, sign out and sign back into Wayland. From the same folder, run `./app/wayland enable`, then `./app/wayland status`.
3. Start WorkSpaces and choose **Connect to GNOME**. Note the six-digit code, confirm and keep the window focused. Choose **Allow this session** only if GNOME shows the same code. Deny unexpected requests.
4. Look for **GNOME connected**. Open the apps you want on the current desktop and [save your first workspace](#getting-started).

Choose **Disconnect** to switch back. Disconnecting, quitting, locking the screen or disabling the companion ends access. Reconnect after unlocking. Switching connections clears Undo.

To turn off the companion, run `./app/wayland disable`. To uninstall it, follow with `./app/wayland remove` from the same copy. This leaves your layouts intact and refuses to remove modified files.

### Upgrade WorkSpaces

Exit the old copy, including its tray icon. If replacing the GNOME companion, disable and remove it with the old copy first. Extract the new download into a fresh folder, leave your settings folder in place and update your shortcuts. Repeat the GNOME setup if needed.

If you’re upgrading from the earlier Windows version, **Apply** replaces **Restore**. Older layouts start with Focus mode off.

Each new download supplies its own installed themes. If you edited the old installation’s `app/assets/JAM Themes.json`, keep a copy before replacing it. Your personal `User Themes.json` stays in your settings folder. WorkSpaces ignores older combined libraries such as `themes.json` and `palettes-v1/color-themes.json` and leaves them untouched. Import any themes you want to keep from those files. If your selected theme is missing, WorkSpaces uses **System Default**.

## Troubleshooting

### WorkSpaces won’t start

Extract the entire download again and check that the **app** folder is beside the launcher. On Windows, check that you installed the x64 **Desktop Runtime**. On Linux, run `./"JAM WorkSpaces"` in a terminal to see any error. If the launcher lost its execute permission, run `chmod +x "JAM WorkSpaces"` and try again.

### A window is missing or the wrong one moves

Open the app on the current desktop and choose **Refresh** in the editor. If the program moved or several windows look alike, clear the old entry, check the right window using its display and position, then choose **Save**.

Dialogs, fullscreen windows, protected apps and some pinned windows may be unavailable. GNOME also excludes partially maximized windows and some sandboxed apps. Apps can limit sizing and placement. On GNOME, resizing can bring a window forward.

### Arrange is unavailable

Select a checked window, then check the message below the layout menu. The chosen layout needs enough checked windows on that same display. Use **Display** to move another window there in the draft, or choose a layout with fewer windows.

### GNOME doesn’t ask for permission

Check `./app/wayland status` and your GNOME Shell version. Close WorkSpaces and try `GDK_BACKEND=wayland ./"JAM WorkSpaces"`. Keep GNOME’s version checks enabled. If extensions are blocked, use a compatible X11 session.

### Colors are missing or a theme won’t save

Close and reopen **Color themes** after replacing a file. A missing or damaged installed collection still lets you use and import personal themes. If neither file is available, you can still use **System Default** and the toolbar’s light and dark modes. WorkSpaces won’t recreate missing defaults. To remove a theme, you need permission to edit the file named in the confirmation and its folder.

### A setting won’t save or the layout file won’t open

Check free space and write access to your [settings folder](#find-your-saved-layouts). If a saved theme is unavailable, choose another theme or **System Default**.

If WorkSpaces can’t read your layouts, quit the app and make a private copy of the settings folder. Rename the damaged `workspaces.json` to an unused name. If `workspaces.json.bak` exists, copy it to `workspaces.json` and reopen WorkSpaces. Without a replacement file, the list starts empty. Keep your backup until you’ve checked the recovered layouts.

---

JAM WorkSpaces is source-available under the [MIT License with Commons Clause v1.0](LICENSE). The Windows package includes `app/dotnet-host-LICENSE.txt` and `app/dotnet-host-NOTICES.txt`. The separate GNOME companion includes JavaScript source under GPL version 2 or later. See `app/gnome/COPYING` in the Linux package.
