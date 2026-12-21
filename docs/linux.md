# JAM WorkSpaces for Linux

This development build saves and restores arrangements of windows on a local X11 desktop. Your settings stay on this computer.

## Getting started

Use a Linux x64 desktop with .NET 10 Runtime, GTK 3 and the XCB, XCB RandR and XCB Res libraries. On Ubuntu 26.04 these packages are named `dotnet-runtime-10.0`, `libgtk-3-0t64`, `libxcb1`, `libxcb-randr0` and `libxcb-res0`. Keep the executable **JAM WorkSpaces** next to the lowercase **app** directory. Launch it from the file manager or run `./"JAM WorkSpaces"` in a terminal. Once the prerequisites are installed, the app works offline.

1. Arrange the apps you want on your current desktop. Choose **New workspace**, enter a name and check the windows to save.
2. In the visual editor, drag a window or resize it from its lower-right corner. Use the arrow keys to move, Shift with the arrows to resize and Ctrl for single pixels. You can select the display and window state or reset the selected window. These edits leave your apps in place.
3. **Refresh** updates matched windows with their current positions and states. **Save** stores up to 64 selected windows in each of 250 workspaces. **Focus mode** also minimizes other eligible windows when you apply the workspace.
4. **Apply** puts matching windows in place. **Cancel** or Esc stops further work. **Undo** returns surviving windows to their prior positions and leaves newly opened apps open. Only the last restore can be undone during this session.
5. **Quick Update** saves matching windows as they are now and keeps unmatched entries. **Edit** lets you rename or delete a workspace. Saving with different displays connected preserves your other monitor arrangements.

On desktops with an XEmbed notification area, use **Hide to tray** and the icon menu to apply, undo or capture. Otherwise keep the window open. **Color themes** offers System Default, light and dark modes and JSON theme import and removal. High contrast takes priority. Shift-click the appearance switch to follow the desktop again.

## Desktop support

- Use a local X11 session with an EWMH window manager that publishes the client list and current desktop and supports move and resize requests. XRes 1.2 must identify window owners. RandR 1.5 enables individual monitor layouts. Other setups may show one combined screen.
- WorkSpaces sees ordinary windows owned by your account on the current virtual desktop. Dialogs, fullscreen windows, sticky windows and some protected apps are excluded. The window manager and the app can limit positioning, sizing or state changes.
- Native Wayland windows are inaccessible. Some compositors allow access to XWayland windows only. Open those apps yourself. WSLg cannot manage Windows applications and may lack the client list required for Linux capture. If capture is unavailable, use a full X11 session.
- On X11, WorkSpaces can reopen eligible system applications with a matching desktop entry and native executable in `/usr/bin`. Start other apps yourself. It never replays arguments. When a match is uncertain, open and arrange the windows again and update the workspace. Interpreter-hosted apps need their original window.
- The settings directory is `$XDG_CONFIG_HOME/jam-workspaces` or `~/.config/jam-workspaces`. Keep it private. Layouts contain program paths, process and window identities and display geometry. No titles, screenshots or command lines are saved. Use only trusted layouts. Close WorkSpaces before moving files. If `workspaces.json` is damaged, move it aside and copy `workspaces.json.bak` to `workspaces.json` when available. Theme choices live separately in `appearance.txt` and `themes.json`.

See `LICENSE` beside this guide for the MIT License with Commons Clause.
