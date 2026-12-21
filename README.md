# JAM WorkSpaces

## Overview

JAM WorkSpaces saves the way you arrange windows across your displays. Give each layout a name and select **Restore** whenever you want to use it again. Other apps stay open.

![Two saved workspaces with display previews and Restore buttons](docs/screenshots/workspaces.png)

## System Requirements

- Windows 11 on an x64 PC
- Microsoft .NET 10 Desktop Runtime for Windows x64

## Installation

1. Open the [latest JAM WorkSpaces release](https://github.com/JramJAM/WorkSpaces/releases/latest). Under **Assets**, download the **JAM WorkSpaces** ZIP for Windows. Skip the source code archives.
2. In File Explorer, right-click the ZIP and choose **Extract All**. Choose a new folder and finish extracting the entire ZIP.
3. Open the extracted **JAM WorkSpaces** folder. Keep **JAM WorkSpaces.exe** and the **app** folder together. You can read this guide offline in `app/README.md`.
4. Double-click **JAM WorkSpaces.exe**. If Windows asks for a runtime, install the x64 Desktop Runtime listed above and try again.

If you used an earlier build, close it first. Leave your saved layouts in your Windows profile and update any shortcuts to point to the new executable.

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

## License

Copyright (C) 2026 JramJAM

JAM WorkSpaces is source-available under [MIT + Commons Clause](LICENSE). The MIT License is subject to the Commons Clause v1.0. You may use the software personally or internally at work, study and modify the source, and share original or modified copies, including forks and derivative works, free of charge. Keep the copyright and permission notices and the Commons Clause together.

The license excludes the right to “Sell” the software as defined in the Commons Clause. This includes paid products or services whose value comes entirely or substantially from the software’s functionality, including qualifying hosting, consulting or support services.

This change leaves rights previously granted under GPLv3 or later intact. Check the license for the revision you use.

For the matching source code, open the [GitHub releases](https://github.com/JramJAM/WorkSpaces/releases), find the release you downloaded and choose **Source code (zip)** under **Assets**. The source includes build instructions in `docs/development.md`.

In the Windows package, open `app/LICENSE` for the full license. The Microsoft .NET host has separate terms in `app/dotnet-host-LICENSE.txt` and `app/dotnet-host-NOTICES.txt`.
