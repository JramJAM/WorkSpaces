#!/bin/bash
set -euo pipefail
sudo apt-get update -qq
sudo apt-get install -y --no-install-recommends libgtk-3-0t64 libxcb1 libxcb-res0 libxcb-randr0 \
    xvfb xauth openbox x11-utils dbus-daemon trayer weston python3-dbus python3-gi \
    libayatana-appindicator3-1 fonts-dejavu-core
[[ ${1:-} == test ]] || exit 0
node --version
dotnet build tests/Linux -c Release -warnaserror
./scripts/test-linux.sh
export XDG_RUNTIME_DIR
XDG_RUNTIME_DIR=$(mktemp -d)
export WAYLAND_DISPLAY=wayland-test
weston --backend=headless-backend.so --socket="$WAYLAND_DISPLAY" --idle-time=0 --no-config &
pid=$!
trap 'kill "$pid" || true' EXIT
for i in {1..100}; do
    [[ -S $XDG_RUNTIME_DIR/$WAYLAND_DISPLAY ]] && break
    sleep 0.1
done
# Use Ubuntu's Python for its D-Bus and GTK bindings.
ln -s /usr/bin/python3 "$XDG_RUNTIME_DIR/python3"
PATH="$XDG_RUNTIME_DIR:$PATH" ./scripts/test-indicator.sh
