#!/bin/bash
# Copyright (C) 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
set -euo pipefail
cd -- "$(dirname -- "$0")/.."
if command -v node >/dev/null 2>&1; then
    cat src/Linux/gnome/windows.js tests/Linux/gnome-windows.js | node -
    cat src/Linux/gnome/bridge.js tests/Linux/gnome-bridge.js | node -
else
    echo 'Skipping GNOME Shell model checks (install Node.js to run).'
fi
dotnet build tests/Linux -c Release -warnaserror
testdll=tests/Linux/bin/Release/net10.0/WorkSpaces.Linux.Tests.dll
dotnet "$testdll"
sandbox=$(mktemp -d)
trap 'rm -rf -- "$sandbox"' EXIT
export HOME=$sandbox XDG_CONFIG_HOME=$sandbox/config XDG_CACHE_HOME=$sandbox/cache
export GSETTINGS_BACKEND=memory GDK_BACKEND=x11 XDG_SESSION_TYPE=x11
unset WAYLAND_DISPLAY WAYLAND_SOCKET DBUS_SESSION_BUS_ADDRESS
ulimit -c 0
xvfb-run -a -s '-screen 0 1440x900x24 -nolisten tcp' dbus-run-session -- bash -eu -c '
    openbox --sm-disable &
    manager=$!
    trap "kill $manager 2>/dev/null || true; wait $manager || true" EXIT
    for i in {1..100}; do
        if xprop -root _NET_SUPPORTING_WM_CHECK | grep -q "window id"; then break; fi
        sleep 0.05
    done
    timeout 45 dotnet "$1" --x11
    if command -v trayer >/dev/null 2>&1; then
        trayer --edge top --width 15 --height 24 &
        panel=$!
        trap "kill $panel $manager 2>/dev/null || true; wait || true" EXIT
        export JAM_WS_TEST_TRAY=1
    fi
    G_DEBUG=fatal-criticals timeout 45 dotnet "$1" --gui
' jam-tests "$testdll"
