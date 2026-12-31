// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: GPL-2.0-or-later

// Run with bridge.js. Only fake bus senders, no live Shell or input.
const assert = require('node:assert/strict');
const Meta = {};
const Main = {sessionMode: {isLocked: false, isGreeter: false}};
const GLib = {
    getenv: name => name === 'WAYLAND_DISPLAY' ? 'wayland-test' : null,
    Variant: class {
        constructor(_type, [text]) { this.result = JSON.parse(text); }
    },
};
const Gio = {bus_unwatch_name: () => {}};
const bridge = new WorkSpacesBridge();
bridge._object = {};
bridge._owner = {sender: ':1.1', pid: 42};
bridge._observed = new Map([[5, {}]]);
let requested = false;
bridge._authorize = async () => { requested = true; };
const replies = [];
const caller = sender => ({
    get_sender: () => sender,
    return_value: value => replies.push(value.result),
});
assert.equal(activeSession(), true);
Meta.is_wayland_compositor = () => false;
assert.equal(activeSession(), false);
delete Meta.is_wayland_compositor;
bridge.ConnectAsync(['123456'], caller(':1.2'));
assert.deepEqual(replies.pop(), DENIED);
assert.equal(bridge._owner.pid, 42);
bridge.ConnectAsync(['123456'], caller(':1.1'));
assert.equal(requested, true);
assert.equal(bridge._owner, null);
assert.equal(bridge._observed.size, 0);
assert.equal(replies.length, 0);
Main.sessionMode.isLocked = true;
bridge._finish(true);
assert.deepEqual(replies.pop(), DENIED);
assert.equal(bridge._owner, null);
console.log('GNOME session detection, sender isolation and fresh approval passed.');
