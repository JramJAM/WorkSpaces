# JAM WorkSpaces

## Overview

JAM WorkSpaces saves the way you arrange windows across your displays. Give each layout a name and select **Restore** whenever you want to use it again. Other apps stay open.

![Two saved workspaces with display previews and Restore buttons](docs/screenshots/workspaces.png)

## System Requirements

- Windows 11 on an x64 PC
- Microsoft .NET 10 Desktop Runtime for Windows x64

## Installation

1. Use the complete Windows build. If you have the source code, follow the build instructions in the source file `docs/development.md` to create it.
2. Keep **JAM WorkSpaces.exe** and the **app** folder together in a folder of your choice.
3. Double-click **JAM WorkSpaces.exe**. If you had a shortcut to the previous executable, update it to point to this file. If Windows asks for a runtime, install the x64 Desktop Runtime listed above and try again.

## Getting Started

1. Open the apps you want. Arrange the windows you want to see. Minimize any that you want to keep on the taskbar.
2. Choose **New workspace** and enter a name.
3. Check the windows you want to include. Use the display, size and small diagram to tell windows apart. Both visible and minimized windows are listed. If you move or minimize a window while choosing, select **Refresh**.
4. Select **Save**. You can keep up to 250 workspaces with up to 64 windows each.

## How to Use

### Restore a layout

Select **Restore** beside the workspace name. JAM WorkSpaces looks for matching windows, including minimized ones. It can open many local programs and packaged Windows apps. It waits for new windows to appear and reports the result for each one. Use **Cancel** or Esc to stop further work. Any apps already opened or moved stay where they are.

Windows saved as **Minimized** return to the taskbar. An app may appear briefly while starting. JAM WorkSpaces remembers the normal window size and position, and whether the window should reopen maximized, when Windows supplies those details.

The layout covers window positions, sizes and window states. Your apps decide which documents, tabs or accounts to open. If several windows belong to the same app, JAM WorkSpaces uses their original identities while available. It skips uncertain matches. When one saved window and one available window belong to the same app, it uses that window, even if the contents changed.

### Change or delete a workspace

- To rename a workspace, select **Edit**, change the name and select **Save**.
- To update positions or minimized states, arrange or minimize the windows, select **Edit**, then **Refresh**. Check the previews before saving. Uncheck a window to remove it. An entry marked **Saved position only** keeps its previous position until you replace or remove it.
- To remove the layout, select **Edit**, then **Delete** and confirm. This leaves the apps open.

![Editing a sample layout with windows on two displays](docs/screenshots/editor.png)

### Choose a color theme

Select the **palette** at the bottom right to open **Color themes**. Each of the 22 built-in themes shows a sample workspace and five colors. Select a card or use the arrow keys to try it. Home and End go to the first and last choices. A checkmark shows your selection. Changes apply immediately and stay in effect when you choose **Done** or press Esc.

![Color themes with Concrete Sage selected and sample workspace cards](docs/screenshots/themes.png)

The **sun** means light mode is active and the **moon** means dark mode is active. Select it to switch to the opposite Windows mode and leave any custom theme. JAM WorkSpaces remembers your choice. Switching to the mode Windows is using resumes **System Default**.

Choose **System Default** or hold Shift while selecting the sun or moon to follow Windows appearance and accent changes again. This is the starting setting. Windows contrast themes take priority.

### Keep your layouts private

JAM WorkSpaces works offline. It keeps your names, app paths or package IDs, window and process identifiers, display details and positions in your Windows profile. It never uploads layouts or sends telemetry. It does not record window titles, contents, screenshots or command lines.

If you saved layouts before the app was renamed, JAM WorkSpaces keeps using `%LOCALAPPDATA%\JAM Workspace`. You can keep your existing files where they are. If both folders contain saved data, the newer folder name takes priority.

For a fresh installation, paste `%LOCALAPPDATA%\JAM WorkSpaces` into File Explorer. The current file is `workspaces.json`. The previous save may remain in `workspaces.json.bak`. Both are readable by your account. Keep them private and use only your own trusted files because they identify programs to launch.

## Troubleshooting

- **A color choice does not stay saved.** Check disk space and write access to your settings folder. The app saves colors separately in `appearance.txt`. If the saved choice is unavailable, the app follows Windows until you choose another theme.
- **A window is missing from the list.** Check that it has a window on this desktop, then select **Refresh**. Apps hidden in the system tray may need to be opened first. Some dialogs, system windows and protected apps are unavailable.
- **An app did not open.** Check the system tray or start it yourself. Apps that need special launch options may require this step. If an app has moved, remove its old entry and select its current window.
- **Several windows look alike.** Arrange the intended windows, select **Edit** and **Refresh**, then replace any unmatched entries with the current windows. Reopening several closed windows of the same app may require manual setup.
- **A window has moved or changed size.** A missing display falls back to the main display. Positions adapt to the usable display area. Apps can impose size limits or override placement. Reconnect the display and restore again before updating the saved layout.
- **The file cannot be read.** Close the app. Move the damaged file to a safe location. If a backup exists, copy it to `workspaces.json` and reopen the app. Without a replacement file, the app starts empty.
