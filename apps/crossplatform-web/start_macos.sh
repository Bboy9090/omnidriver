#!/usr/bin/env bash
# OmniDriver 2.0 - macOS Launcher
cd "$(dirname "$0")"

echo "========================================================"
echo "  Starting OmniDriver 2.0 (macOS Edition)               "
echo "  Cross-Platform Driver Matcher & Hardware Telemetry    "
echo "========================================================"

if ! command -v node >/dev/null 2>&1; then
    echo "[ERROR] Node.js is required. Install via: brew install node"
    exit 1
fi

node server.js &
SERVER_PID=$!
sleep 2

# Open default macOS browser
open http://localhost:54321

wait $SERVER_PID
