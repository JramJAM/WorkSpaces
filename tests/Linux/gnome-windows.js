// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: GPL-2.0-or-later

// Run with windows.js in the same script. No display or session bus.
const assert = require('node:assert/strict');
const Meta = {
    prefs_get_workspaces_only_on_primary: () => true,
    WindowClientType: {WAYLAND: 1},
    WindowType: {NORMAL: 0},
    MaximizeFlags: {BOTH: 3},
};
const area = {x: -900, y: 40, width: 900, height: 660};
const changes = [];
const target = {
    get_maximized: () => 0,
    get_client_type: () => 1,
    get_window_type: () => 0,
    get_pid: () => 42,
    get_stable_sequence: () => 17,
    is_skip_taskbar: () => false,
    get_transient_for: () => null,
    is_on_all_workspaces: () => false,
    is_override_redirect: () => false,
    is_fullscreen: () => false,
    get_monitor: () => 0,
    get_frame_rect: () => area,
    can_minimize: () => true,
    allows_resize: () => true,
    allows_move: () => true,
    minimized: false,
    raise: () => changes.push('raised'),
    move_resize_frame: (...args) => changes.push(args),
};
const workspace = {
    index: () => 2,
    get_work_area_for_monitor: () => area,
    list_windows: () => [target, {...target, get_client_type: () => 0},
        {...target, get_pid: () => 41}, {...target, get_window_type: () => 3},
        {...target, get_transient_for: () => target}, {...target, get_maximized: () => 1},
        {...target, is_on_all_workspaces: () => true}, {...target, is_fullscreen: () => true}],
};
global.workspace_manager = {get_active_workspace: () => workspace};
global.display = {
    get_monitor_geometry: () => area,
    get_primary_monitor: () => 0,
    get_n_monitors: () => 1,
};
const secondary = {...target, get_monitor: () => 1, is_on_all_workspaces: () => true,
    is_always_on_all_workspaces: () => false};
assert.equal(eligible(secondary, 41), true);
assert.equal(eligible({...secondary, is_always_on_all_workspaces: () => true}, 41), false);
Meta.prefs_get_workspaces_only_on_primary = () => false;
assert.equal(eligible(secondary, 41), false);
const observed = new Map();
const request = {workspace: 2, pid: 42, id: 17, action: 'move', x: -800, y: 100, w: 500, h: 300};
const act = overrides => change({...request, ...overrides}, 41, observed);
assert.equal(act({}).reason, 'stale');
const data = snapshot(41, new Map([['-900,40', 'DP-1']]), observed);
assert.equal(data.displays[0].id, 'DP-1');
assert.deepEqual(data.windows, [{id: 17, pid: 42, monitor: 0, x: -900, y: 40, w: 900, h: 660,
    maximized: false, minimized: false, canMinimize: true}]);
for (const edit of [{workspace: 0}, {pid: 99}, {id: 18}, {action: 'close'}, {action: 'launch'},
    {x: 900}, {y: -900}, {w: 0}, {h: 999999}, {w: 500.5}, {x: '20'}])
    assert.equal(act(edit).ok, false);
assert.deepEqual(changes, []);
assert.equal(act({}).ok, true);
assert.deepEqual(changes, ['raised', [true, -800, 100, 500, 300]]);
workspace.list_windows = () => [{...target}];
assert.equal(act({}).reason, 'stale');
for (const modern of [false, true]) {
    const client = {...target, can_maximize: () => true,
        maximize: (...args) => changes.push(['maximize', ...args]),
        unmaximize: (...args) => changes.push(['unmaximize', ...args])};
    if (modern) {
        delete client.get_maximized;
        assert.equal(eligible(client, 41), false);
        client.maximized_horizontally = client.maximized_vertically = false;
    }
    workspace.list_windows = () => [client];
    assert.equal(snapshot(41, new Map(), observed).windows[0].maximized, false);
    assert.equal(act({action: 'maximize'}).ok, true);
    assert.deepEqual(changes.at(-1), modern ? ['maximize'] : ['maximize', 3]);
    if (modern) {
        client.maximized_vertically = true;
        assert.equal(eligible(client, 41), false);
        client.maximized_horizontally = true;
    } else {
        client.get_maximized = () => Meta.MaximizeFlags.BOTH;
    }
    assert.equal(snapshot(41, new Map(), observed).windows[0].maximized, true);
    assert.equal(act({}).ok, false);
    assert.equal(act({action: 'unmaximize'}).ok, true);
    assert.deepEqual(changes.at(-1), modern ? ['unmaximize'] : ['unmaximize', 3]);
}
console.log('GNOME Shell eligibility, privacy fields, stale targets, frames and action restrictions passed.');
