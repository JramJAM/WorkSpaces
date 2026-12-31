#!/bin/bash
set -euo pipefail
sudo apt-get update -qq
sudo apt-get install -y --no-install-recommends libgtk-3-0t64 libxcb1 libxcb-res0 libxcb-randr0 \
    xvfb xauth openbox x11-utils dbus-daemon trayer weston python3-dbus python3-gi \
    libayatana-appindicator3-1 fonts-dejavu-core
[[ ${1:-} == test ]] || exit 0
node --version
./scripts/test-linux.sh
# Use Ubuntu's Python for its D-Bus and GTK bindings.
JAM_WS_TEST_PYTHON=/usr/bin/python3 bash scripts/test-wayland.sh
