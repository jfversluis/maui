#!/usr/bin/env bash
set -euo pipefail

# Give GTK focus and activation events without touching the host desktop.
exec xvfb-run -a -s '-screen 0 1280x900x24' dbus-run-session -- bash -c '
  set -euo pipefail
  openbox >/dev/null 2>&1 &
  manager=$!
  trap '\''kill "$manager" 2>/dev/null || true'\'' EXIT
  ready=false
  for attempt in $(seq 1 100); do
    kill -0 "$manager"
    if xdotool get_desktop >/dev/null 2>&1; then
      ready=true
      break
    fi
    sleep 0.1
  done
  if [ "$ready" != true ]; then
    echo "The isolated window manager did not become ready." >&2
    exit 1
  fi
  "$@"
' bash "$@"
