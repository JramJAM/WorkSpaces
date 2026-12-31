#!/bin/bash
# Copyright (C) 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
set -euo pipefail
cd -- "$(dirname -- "$0")/.."
: "${WAYLAND_DISPLAY:?Use an isolated Wayland compositor}"
if [[ ${1:-} != --no-build ]]; then dotnet build tests/Linux -c Release; fi
sandbox=$(mktemp -d)
trap 'rm -rf -- "$sandbox"' EXIT
export HOME=$sandbox XDG_CONFIG_HOME=$sandbox/config XDG_CACHE_HOME=$sandbox/cache
export XDG_DATA_HOME=$sandbox/data GSETTINGS_BACKEND=memory GDK_BACKEND=wayland
export JAM_WS_TEST_PANEL=1 NO_AT_BRIDGE=1
unset DISPLAY
ulimit -c 0
timeout 40 dbus-run-session -- "${JAM_WS_TEST_PYTHON:-python3}" - <<'PY'
import subprocess
import dbus
import dbus.service
from dbus.mainloop.glib import DBusGMainLoop
from gi.repository import GLib

DBusGMainLoop(set_as_default=True)
bus = dbus.SessionBus()
name = "org.kde.StatusNotifierWatcher"
panel = dbus.service.BusName(name, bus=bus, do_not_queue=True)
loop = GLib.MainLoop()

class Watcher(dbus.service.Object):
    checked = False

    @dbus.service.method(name, in_signature="s", out_signature="", sender_keyword="sender")
    def RegisterStatusNotifierItem(self, path, sender):
        GLib.timeout_add(700, self.inspect_menu, sender, path)

    def inspect_menu(self, sender, path):
        try:
            properties = dbus.Interface(bus.get_object(sender, path), "org.freedesktop.DBus.Properties")
            menu = properties.Get("org.kde.StatusNotifierItem", "Menu")
            commands = dbus.Interface(bus.get_object(sender, menu), "com.canonical.dbusmenu")
            _, (_, _, children) = commands.GetLayout(0, 1, ["label"])
            labels = {item[1].get("label") for item in children}
            self.checked = {"Open JAM WorkSpaces", "Apply workspace", "Undo", "Exit"} <= labels
        finally:
            bus.release_name(name)
        return False

watcher = Watcher(bus, "/StatusNotifierWatcher")
with subprocess.Popen(["dotnet", "tests/Linux/bin/Release/net10.0/WorkSpaces.Linux.Tests.dll",
                       "--indicator"]) as app:
    def check_exit():
        if app.poll() is None:
            return True
        loop.quit()
        return False

    GLib.timeout_add(100, check_exit)
    loop.run()
    if app.returncode or not watcher.checked:
        raise SystemExit("Indicator test failed")
    print("Wayland tray menu exported over the private session bus.")
PY
