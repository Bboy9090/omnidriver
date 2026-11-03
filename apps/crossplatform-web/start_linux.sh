#!/usr/bin/env bash
# OmniDriver 2.0 - Linux Launcher
cd "$(dirname "$0")"

echo "========================================================"
echo "  Starting OmniDriver 2.0 (Linux Edition)               "
echo "  Cross-Platform Driver Matcher & Hardware Telemetry    "
echo "========================================================"

if ! command -v node >/dev/null 2>&1; then
    echo "[ERROR] Node.js is required. Install via: sudo apt install nodejs (or dnf/pacman)"
    exit 1
fi

node server.js &
SERVER_PID=$!
sleep 2

# Open browser if graphical desktop is active
if [ -n "$DISPLAY" ] || [ -n "$WAYLAND_DISPLAY" ]; then
    xdg-open http://localhost:54321 2>/dev/null || sensible-browser http://localhost:54321 2>/dev/null || true
fi

wait $SERVER_PID
