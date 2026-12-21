// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: GPL-2.0-or-later

// Operate only on the current desktop, in Mutter's logical coordinates.
// Never expose window titles, arbitrary object properties or application commands.
function onDesktop(window) {
    // With primary-only workspaces, Mutter marks ordinary windows on
    // secondary displays as sticky as soon as they cross the boundary.
    return !window.is_on_all_workspaces() ||
        (window.get_monitor() >= 0 && window.get_monitor() !== global.display.get_primary_monitor() &&
            Meta.prefs_get_workspaces_only_on_primary() && !window.is_always_on_all_workspaces());
}

function eligible(window, ownerPid) {
    const flags = window.get_maximized();
    return window.get_client_type() === Meta.WindowClientType.WAYLAND &&
        window.get_window_type() === Meta.WindowType.NORMAL &&
        window.get_pid() > 0 && window.get_pid() !== ownerPid &&
        window.get_stable_sequence() > 0 && !window.is_skip_taskbar() &&
        !window.get_transient_for() && onDesktop(window) &&
        !window.is_override_redirect() && !window.is_fullscreen() &&
        (flags === 0 || flags === Meta.MaximizeFlags.BOTH);
}

function box(rect) {
    return {x: rect.x, y: rect.y, w: rect.width, h: rect.height};
}

function monitors(workspace, connectors) {
    const result = [];
    const primary = global.display.get_primary_monitor();
    for (let i = 0; i < global.display.get_n_monitors(); i++) {
        const rect = global.display.get_monitor_geometry(i);
        const id = connectors.get(rect.x + ',' + rect.y) ?? 'logical-' + i;
        result.push({id, primary: primary === i, ...box(workspace.get_work_area_for_monitor(i))});
    }
    return result;
}

function snapshot(pid, connectors, observed) {
    const workspace = global.workspace_manager.get_active_workspace();
    const displays = monitors(workspace, connectors);
    const windows = [];
    observed.clear();
    for (const win of workspace.list_windows()) {
        if (!eligible(win, pid))
            continue;
        const monitor = win.get_monitor();
        const frame = win.get_frame_rect();
        if (!displays[monitor] || frame.width < 1 || frame.height < 1)
            continue;
        const id = win.get_stable_sequence();
        windows.push({id, pid: win.get_pid(), monitor, ...box(frame),
            maximized: win.get_maximized() === Meta.MaximizeFlags.BOTH,
            minimized: win.minimized, canMinimize: win.can_minimize()});
        observed.set(id, win);
    }
    return {workspace: workspace.index(), displays, windows};
}

function validFrame(request, areas) {
    const {x, y, w, h} = request;
    if (![x, y, w, h].every(Number.isSafeInteger) || w < 1 || h < 1 ||
        w > 32767 || h > 32767 || Math.abs(x) > 1000000 || Math.abs(y) > 1000000)
        return false;
    // Allow Undo to restore a partially off-screen frame, keeping a
    // reachable part of the top edge on one of the connected displays.
    return areas.some(a => Math.min(x + w, a.x + a.w) - Math.max(x, a.x) >= Math.min(48, w) &&
        y >= a.y - 16 && y < a.y + a.h - 16);
}

function change(request, ownerPid, observed) {
    const unsupported = {ok: false, reason: 'unsupported'};
    const stale = {ok: false, reason: 'stale'};
    if (!request || !Number.isSafeInteger(request.id) || !Number.isSafeInteger(request.pid))
        return unsupported;
    const workspace = global.workspace_manager.get_active_workspace();
    const win = observed.get(request.id);
    if (!win || workspace.index() !== request.workspace || !workspace.list_windows().includes(win) ||
        !eligible(win, ownerPid) || win.get_pid() !== request.pid ||
        win.get_stable_sequence() !== request.id)
        return stale;

    switch (request.action) {
    case 'move': {
        if (win.minimized || win.get_maximized() || !win.allows_move() ||
            !validFrame(request, monitors(workspace, new Map())))
            return unsupported;
        const {x, y, w, h} = request;
        const frame = win.get_frame_rect();
        if (frame.width === w && frame.height === h)
            win.move_frame(true, x, y);
        else if (win.allows_resize()) {
            // Mutter may withhold frame callbacks from an obscured Wayland
            // client. Reveal this target without requesting keyboard focus.
            win.raise();
            win.move_resize_frame(true, x, y, w, h);
        } else
            return unsupported;
        break;
    }
    case 'show':
        win.unminimize();
        break;
    case 'minimize':
        if (!win.can_minimize())
            return unsupported;
        win.minimize();
        break;
    case 'maximize':
        if (!win.can_maximize())
            return unsupported;
        win.raise();
        win.maximize(Meta.MaximizeFlags.BOTH);
        break;
    case 'unmaximize':
        win.raise();
        win.unmaximize(Meta.MaximizeFlags.BOTH);
        break;
    default:
        return unsupported;
    }
    return {ok: true};
}
