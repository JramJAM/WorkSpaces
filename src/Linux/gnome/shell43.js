// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: GPL-2.0-or-later

const {Clutter, Gio, GLib, Meta} = imports.gi;
const {main: Main, modalDialog: ModalDialog, dialog: Dialog} = imports.ui;

function init() {
    return new WorkSpacesBridge();
}
