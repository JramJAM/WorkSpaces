// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: GPL-2.0-or-later

const APP_ID = 'io.github.JramJAM.WorkSpaces';
const PATH = '/io/github/JramJAM/WorkSpaces';
const API = '<node><interface name="io.github.JramJAM.WorkSpaces1">' +
    ['Connect', 'Disconnect', 'Snapshot', 'Change'].map(name =>
        '<method name="' + name + '"><arg type="s" direction="in"/>' +
        '<arg type="s" direction="out"/></method>').join('') + '</interface></node>';
const DENIED = {ok: false, reason: 'denied'};

function reply(invocation, result) {
    invocation.return_value(new GLib.Variant('(s)', [JSON.stringify(result)]));
}

function waylandSession() {
    // Newer Mutter no longer exports the X11/Wayland compositor switch.
    return typeof Meta.is_wayland_compositor === 'function'
        ? Meta.is_wayland_compositor() : GLib.getenv('XDG_SESSION_TYPE') === 'wayland' ||
            Boolean(GLib.getenv('WAYLAND_DISPLAY') || GLib.getenv('WAYLAND_SOCKET'));
}

function activeSession() {
    return waylandSession() && !Main.sessionMode.isLocked && !Main.sessionMode.isGreeter;
}

// Ask the bus daemon for the authenticated caller. The well-known name by
// itself is insufficient: another client can claim it while the app is closed.
function busLookup(method, name) {
    return new Promise((resolve, reject) => {
        Gio.DBus.session.call('org.freedesktop.DBus', '/org/freedesktop/DBus',
            'org.freedesktop.DBus', method, new GLib.Variant('(s)', [name]),
            null, Gio.DBusCallFlags.NO_AUTO_START, 1500, null, (bus, result) => {
                try {
                    resolve(bus.call_finish(result).deepUnpack()[0]);
                } catch (error) {
                    reject(error);
                }
            });
    });
}

class WorkSpacesBridge {
    enable() {
        if (!waylandSession())
            return;
        this._observed = new Map();
        this._connectors = new Map();
        this._object = Gio.DBusExportedObject.wrapJSObject(API, this);
        this._object.export(Gio.DBus.session, PATH);
        this._monitors = Main.layoutManager.connect('monitors-changed', () => this._readConnectors());
        this._mode = Main.sessionMode.connect('updated', () => {
            if (!activeSession())
                this._revoke();
        });
        this._readConnectors();
    }

    disable() {
        this._object?.unexport();
        this._object = null;
        if (this._monitors)
            Main.layoutManager.disconnect(this._monitors);
        this._monitors = 0;
        if (this._mode)
            Main.sessionMode.disconnect(this._mode);
        this._mode = 0;
        this._generation = null;
        this._revoke();
    }

    _readConnectors() {
        // Match logical monitor origins to connectors. Do not retain hardware
        // details or propagate serial numbers to the application.
        const generation = this._generation = {};
        this._connectors.clear();
        this._observed.clear();
        Gio.DBus.session.call('org.gnome.Mutter.DisplayConfig', '/org/gnome/Mutter/DisplayConfig',
            'org.gnome.Mutter.DisplayConfig', 'GetCurrentState', null, null,
            Gio.DBusCallFlags.NO_AUTO_START, 1500, null, (bus, result) => {
                if (generation !== this._generation)
                    return;
                try {
                    const logical = bus.call_finish(result).deepUnpack()[2];
                    for (const [x, y, , , , outputs] of logical) {
                        const id = outputs.map(o => o[0]).sort().join('+');
                        if (id)
                            this._connectors.set(x + ',' + y, id);
                    }
                } catch {
                    // A nested compositor may expose logical indices only.
                }
            });
    }

    _revoke() {
        this._finish(false);
        this._owner = null;
        this._observed?.clear();
        if (this._watch)
            Gio.bus_unwatch_name(this._watch);
        this._watch = 0;
    }

    _finish(allow) {
        const pending = this._pending;
        if (!pending)
            return;
        this._pending = null;
        if (pending.timer)
            GLib.Source.remove(pending.timer);
        pending.dialog?.close();
        if (allow && this._object && pending.pid && activeSession()) {
            this._owner = {sender: pending.sender, pid: pending.pid};
            reply(pending.invocation, {ok: true});
        } else {
            reply(pending.invocation, DENIED);
            if (this._watch)
                Gio.bus_unwatch_name(this._watch);
            this._watch = 0;
        }
    }

    ConnectAsync([code], invocation) {
        // The app may have lost a snapshot reply while Shell still holds
        // its grant. A new pairing code always requires fresh approval.
        if (this._owner && this._permitted(invocation))
            this._revoke();
        if (!activeSession() || this._pending || this._owner || !/^[0-9]{6}$/.test(code)) {
            reply(invocation, DENIED);
            return;
        }
        const pending = {invocation, sender: invocation.get_sender()};
        this._pending = pending;
        this._authorize(pending, code).catch(() => {
            if (pending === this._pending)
                this._finish(false);
        });
    }

    async _authorize(pending, code) {
        const {sender} = pending;
        const [owner, pid] = await Promise.all([
            busLookup('GetNameOwner', APP_ID), busLookup('GetConnectionUnixProcessID', sender),
        ]);
        if (pending !== this._pending)
            return;
        const focus = global.display.get_focus_window();
        if (!activeSession() || owner !== sender || !focus ||
            focus.get_client_type() !== Meta.WindowClientType.WAYLAND ||
            focus.get_window_type() !== Meta.WindowType.NORMAL ||
            focus.get_pid() !== pid || focus.get_gtk_application_id() !== APP_ID ||
            focus.get_gtk_unique_bus_name() !== sender) {
            this._finish(false);
            return;
        }

        pending.pid = pid;
        this._watch = Gio.bus_watch_name_on_connection(Gio.DBus.session, APP_ID,
            Gio.BusNameWatcherFlags.NONE, (_bus, _name, current) => {
                if (current !== sender)
                    this._revoke();
            }, () => this._revoke());
        const dialog = pending.dialog = new ModalDialog.ModalDialog();
        dialog.contentLayout.add_child(new Dialog.MessageDialogContent({
            title: 'Allow JAM WorkSpaces to arrange windows?',
            description: 'Only allow if you started this request and the code matches: ' + code +
                '\n\nWorkSpaces can read window positions and move, resize, maximize or minimize ' +
                'Wayland windows on your active desktop until you close it or lock the screen.',
        }));
        dialog.setButtons([
            {label: 'Deny', key: Clutter.KEY_Escape, default: true, action: () => this._finish(false)},
            {label: 'Allow this session', action: () => this._finish(true)},
        ]);
        dialog.connect('closed', () => {
            if (pending === this._pending)
                this._finish(false);
        });
        pending.timer = GLib.timeout_add_seconds(GLib.PRIORITY_DEFAULT, 50, () => {
            pending.timer = 0;
            this._finish(false);
            return GLib.SOURCE_REMOVE;
        });
        if (!dialog.open())
            this._finish(false);
    }

    _permitted(invocation) {
        return this._object && this._owner?.sender === invocation.get_sender() && activeSession();
    }

    DisconnectAsync([input], invocation) {
        if (input || !this._permitted(invocation)) {
            reply(invocation, DENIED);
            return;
        }
        this._revoke();
        reply(invocation, {ok: true});
    }

    SnapshotAsync([input], invocation) {
        if (input || !this._permitted(invocation)) {
            reply(invocation, DENIED);
            return;
        }
        try {
            reply(invocation, snapshot(this._owner.pid, this._connectors, this._observed));
        } catch {
            this._observed.clear();
            reply(invocation, {ok: false, reason: 'unsupported'});
        }
    }

    ChangeAsync([input], invocation) {
        if (!this._permitted(invocation)) {
            reply(invocation, DENIED);
            return;
        }
        try {
            if (input.length <= 512) {
                reply(invocation, change(JSON.parse(input), this._owner.pid, this._observed));
                return;
            }
        } catch {
            // A window can disappear between the snapshot and the request.
        }
        reply(invocation, {ok: false, reason: 'unsupported'});
    }
}
