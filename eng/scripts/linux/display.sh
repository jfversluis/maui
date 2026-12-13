#!/usr/bin/env bash
set -euo pipefail

# Give GTK focus and activation events without touching the host desktop.
exec xvfb-run -a -s '-screen 0 1280x900x24' dbus-run-session -- bash -c '
  set -euo pipefail
  log="$(mktemp)"
  manager=
  trap '\''[ -n "$manager" ] && kill "$manager" 2>/dev/null; rm -f "$log"'\'' EXIT
  ready=false
  # The window manager can exit while the X server is still settling under load, so retry it.
  for start in 1 2 3; do
    openbox >"$log" 2>&1 &
    manager=$!
    for attempt in $(seq 1 100); do
      kill -0 "$manager" 2>/dev/null || break
      if xdotool get_desktop >/dev/null 2>&1; then
        ready=true
        break 2
      fi
      sleep 0.1
    done
    echo "The isolated window manager exited during startup (attempt $start):" >&2
    cat "$log" >&2
    kill "$manager" 2>/dev/null || true
    sleep 0.5
  done
  if [ "$ready" != true ]; then
    echo "The isolated window manager did not become ready." >&2
    exit 1
  fi
  "$@"
' bash "$@"
