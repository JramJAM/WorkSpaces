# JAM WorkSpaces for Linux

This build saves and restores arrangements of windows on GNOME Wayland with the optional companion, or on a local X11 desktop. Your settings stay on this computer.

## Getting started

Use a Linux x64 desktop with .NET 10 Runtime, GTK 3 and XCB. On Ubuntu 26.04 these packages are named `dotnet-runtime-10.0`, `libgtk-3-0t64` and `libxcb1`. For X11, add `libxcb-res0` to identify windows and `libxcb-randr0` for separate displays. Keep the executable **JAM WorkSpaces** next to the lowercase **app** directory. Launch it from the file manager or run `./"JAM WorkSpaces"` in a terminal. Once the prerequisites are installed, the app works offline.

## Connect to GNOME Wayland

Check `echo "$XDG_SESSION_TYPE"` and `gnome-shell --version` from your desktop terminal. The companion supports **wayland** with GNOME Shell **43** or **46 through 50**. Shell extensions run inside your desktop. Only install a copy you trust.

1. From the directory containing **JAM WorkSpaces**, run `./app/wayland install` as your regular user. This copies the matching extension into the user extensions directory. It does not change system settings or replace an existing copy.
2. Save your work, sign out and back into Wayland, and return to the same directory. Run `./app/wayland enable` and check `./app/wayland status`. If your desktop blocks extensions, ask your administrator or use a supported X11 session. Keep GNOME's version checks enabled.
3. Open `./"JAM WorkSpaces"` and choose **Connect to GNOME**. Note the six-digit code, confirm and keep the window focused. Choose **Allow this session** only when GNOME shows that same code. Deny unexpected requests. WorkSpaces should now show **GNOME connected**.
4. Open your apps on the same virtual desktop before capturing or applying a layout. Pick **Disconnect** to return to the original desktop connection. Disconnecting, exiting the app, disabling the extension or locking the screen ends access. Connect again after unlocking. Switching connections clears Undo.

To turn the companion off, run `./app/wayland disable`. To uninstall it, then run `./app/wayland remove` from the same build. This preserves your layouts and refuses to remove a modified installation. Before upgrading the companion, disable and remove the original with its own helper, then repeat setup with the new copy. Its directory is `$XDG_DATA_HOME/gnome-shell/extensions/jam-workspaces@jramjam.github.io`, with `~/.local/share` as the default data directory.

If the prompt does not appear, check the extension status, close WorkSpaces and start it again as a native Wayland app with `GDK_BACKEND=wayland ./"JAM WorkSpaces"`. Confirm that the active session runs a supported version of GNOME Shell. If access ends during a change, review the affected windows before trying again.

## Using workspaces

1. Arrange the apps you want on your current desktop. Choose **New workspace**, enter a name and check the windows to save.
2. In the visual editor, drag a window or resize it from its lower-right corner. Hold **Ctrl** while dragging to bypass **Snap to edges**. Use the arrow keys to move, Shift with the arrows to resize and Ctrl for single pixels. You can also choose a **Quick layout** and press **Arrange** to place two, three or four checked windows on the selected display. These edits leave your apps in place.
3. **Refresh** updates matched windows with their current positions and states. **Save** stores up to 64 selected windows in each of 250 workspaces. **Focus mode** also minimizes other eligible windows when you apply the workspace.
4. **Apply** puts matching windows in place. **Cancel** or Esc stops further work. **Undo** returns surviving windows to their prior positions and leaves newly opened apps open. Only the last restore can be undone during this session.
5. Click a saved preview or choose **Edit** to change, rename or delete a workspace. **Quick Update** saves matching windows as they are now and keeps unmatched entries. Saving with different displays connected preserves your other monitor arrangements.

Use **Hide to tray** and the icon menu to apply, undo or capture. On X11 this needs an XEmbed notification area. On Wayland it needs an AppIndicator panel and the Ayatana library (`libayatana-appindicator3-1` on Ubuntu 26.04). If the button is missing, keep the window open.

Open **Color themes** to preview and apply a theme. **Add/remove themes** lets you import, export and remove JSON themes. The toolbar sun or moon switches modes or linked versions. Shift-click or right-click it to follow the desktop again. High contrast takes priority.

## Desktop support

- Use a local X11 session with an EWMH window manager that publishes the client list and current desktop and supports move and resize requests. XRes 1.2 must identify window owners. RandR 1.5 enables individual monitor layouts. Other setups may show one combined screen.
- WorkSpaces sees ordinary windows owned by your account on the current virtual desktop. Dialogs, fullscreen windows, windows pinned across workspaces on the main display and some protected apps are excluded. If GNOME limits workspaces to the primary display, windows on secondary displays are shared across workspaces. Applying a layout or Focus mode can affect those shared windows. The window manager and the app can limit positioning, sizing or state changes.
- The GNOME connection handles native Wayland windows only. Partially maximized windows, windows without a verifiable local process and some sandboxed apps are unavailable. Resizing or maximizing may bring a window forward. Layouts use logical display coordinates. Stacking order and keyboard focus are outside Undo.
- Without the companion, Wayland can expose XWayland windows only when its X11 window manager permits it. Keep native and X11 layouts separate. Start apps yourself on Wayland. WSLg alone cannot manage Windows applications and may lack the Linux client list. Other compositors have no native integration here.
- On X11, WorkSpaces can reopen eligible system applications with a matching desktop entry and native executable in `/usr/bin`. Start other apps yourself. It never replays arguments. When a match is uncertain, open and arrange the windows again and update the workspace. Interpreter-hosted apps need their original window.
- The settings directory is `$XDG_CONFIG_HOME/jam-workspaces` or `~/.config/jam-workspaces`. Keep it private. Layouts contain program paths, process and window identities and display geometry. No titles, screenshots or command lines are saved. Use only trusted layouts. Close WorkSpaces before moving files. If `workspaces.json` is damaged, move it aside and copy `workspaces.json.bak` to `workspaces.json` when available. Theme choices live separately in `palettes-v1/appearance.dat` and `palettes-v1/color-themes.json`.

In the Linux package, see `app/LICENSE` for the application license (MIT with Commons Clause). The separate GNOME Shell extension is distributed as JavaScript source under GPL version 2 or later. See `app/gnome/COPYING`.
