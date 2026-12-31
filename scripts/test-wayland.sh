#!/bin/bash
# Copyright (C) 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
set -euo pipefail
# The private Xvfb server supplies Weston's virtual seat. Only Weston sees
# DISPLAY. XWayland is disabled and GTK clients use the private socket.
sandbox=$(mktemp -d)
trap 'rm -rf -- "$sandbox"' EXIT
export HOME=$sandbox XDG_CONFIG_HOME=$sandbox/config XDG_CACHE_HOME=$sandbox/cache
export XDG_RUNTIME_DIR=$sandbox XDG_DATA_HOME=$sandbox/data WAYLAND_DISPLAY=wayland-test
export GSETTINGS_BACKEND=memory NO_AT_BRIDGE=1
unset WAYLAND_SOCKET DBUS_SESSION_BUS_ADDRESS XDG_SESSION_TYPE XDG_CURRENT_DESKTOP GDK_BACKEND
ulimit -c 0
xvfb-run -a -s '-screen 0 1920x1200x24 -nolisten tcp' dbus-run-session -- bash -eu -c '
    weston --backend=x11-backend.so --renderer=pixman --width=1600 --height=1000 \
        --socket="$WAYLAND_DISPLAY" --idle-time=0 --no-config &
    pid=$!
    trap "kill $pid 2>/dev/null || true; wait $pid || true" EXIT
    unset DISPLAY XAUTHORITY
    for i in {1..100}; do
        [[ -S $XDG_RUNTIME_DIR/$WAYLAND_DISPLAY ]] && break
        kill -0 "$pid"
        sleep .1
    done
    [[ -S $XDG_RUNTIME_DIR/$WAYLAND_DISPLAY ]]
    if [[ $# == 1 ]]; then
        # The extracted launcher must select Wayland without a GTK override.
        result=$(timeout 30 "$1" --smoke-test)
        echo "$result"
        [[ $result == *GdkWaylandDisplay* ]]
    else
        GDK_BACKEND=wayland G_DEBUG=fatal-criticals timeout 65 \
            dotnet tests/Linux/bin/Release/net10.0/WorkSpaces.Linux.Tests.dll --gui
        ./scripts/test-indicator.sh --no-build
    fi
' jam-wayland "$@"
