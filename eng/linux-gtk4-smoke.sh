#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
dotnet="${DOTNET_ROOT:-$root/.dotnet}/dotnet"

capture() {
  kill -0 "$app"
  import -window "$window" "$1.png"
  tesseract "$1.png" "$1" --psm 11 txt tsv 2>>"$evidence/ocr.log"
}

expect_visible() {
  local name="$1" pattern="$2"
  for attempt in $(seq 1 30); do
    capture "$evidence/$name"
    if grep -Eq "$pattern" "$evidence/$name.txt"; then
      return
    fi
    sleep 0.1
  done
  echo "Expected visible text: $pattern" >&2
  cat "$evidence/$name.txt" >&2
  return 1
}

click_word() {
  local word="$1" image="$2" recognition="$2.tsv" x y
  for segmentation in 11 6; do
    if [ "$segmentation" = 6 ]; then
      recognition="$image-block.tsv"
      tesseract "$image.png" "$image-block" --psm 6 tsv 2>>"$evidence/ocr.log"
    fi
    if read -r x y < <(awk -v word="$word" '$12 == word { print int($7 + $9 / 2), int($8 + $10 / 2); exit }' "$recognition"); then
      xdotool mousemove --window "$window" "$x" "$y" click 1
      return
    fi
  done
  echo "Could not locate visible word '$word' in $image.png." >&2
  cat "$image.txt" >&2
  return 1
}

desktop() {
  local assembly="$1" title="$2" mode="$3"
  evidence="$4"
  mkdir -p "$evidence"
  "$dotnet" "$assembly" >"$evidence/runtime.log" 2>&1 &
  app=$!
  trap 'code=$?; kill "$app" 2>/dev/null || true; wait "$app" 2>/dev/null || true; if [ "$code" -ne 0 ]; then cat "$evidence/runtime.log" >&2; fi; exit "$code"' EXIT
  window=""
  for attempt in $(seq 1 100); do
    kill -0 "$app"
    window="$(xdotool search --onlyvisible --name "^${title}$" 2>/dev/null | head -1 || true)"
    [ -z "$window" ] || break
    sleep 0.1
  done
  test -n "$window"
  xdotool windowactivate --sync "$window"
  expect_geometry() {
    grep -qx "WIDTH=$1" "$evidence/resized-geometry.txt" && grep -qx "HEIGHT=$2" "$evidence/resized-geometry.txt" || {
      echo "error: window did not resize to $1x$2" >&2
      cat "$evidence/resized-geometry.txt" >&2
      return 1
    }
  }
  xdotool getwindowgeometry --shell "$window" >"$evidence/initial-geometry.txt"

  if [ "$mode" = gallery ]; then
    expect_visible home 'MAUI on Linux'
    click_word Controls "$evidence/home"
    expect_visible controls-before '^Clicks: 0$'
    for attempt in 1 2 3; do
      click_word 'me!' "$evidence/controls-before"
    done
    expect_visible controls-clicked '^Clicks: 3$'
    click_word Type "$evidence/controls-before"
    xdotool type --clearmodifiers 'Linux GTK4 input'
    expect_visible controls-input '^Echo: Linux GTK4 input$'
    click_word Controls "$evidence/home"
    xdotool key --delay 100 Down Down
    expect_visible layouts 'Layout Demos'
    xdotool windowsize --sync "$window" 900 650
    expect_visible layouts-resized 'Layout Demos'
    xdotool getwindowgeometry --shell "$window" >"$evidence/resized-geometry.txt"
    expect_geometry 900 650
    xdotool key End
    xdotool key --delay 100 Up Up Up Up Up Up Up
    expect_visible navigation-before 'Nav Depth 1'
    click_word Push "$evidence/navigation-before"
    expect_visible navigation-pushed 'Nav Depth 2'
    click_word Back "$evidence/navigation-pushed"
    expect_visible navigation-popped 'Nav Depth 1'
  else
    expect_visible before '^Click count: 0$'
    click_word me "$evidence/before"
    expect_visible clicked '^Click count: 1$'
    xdotool windowsize --sync "$window" 800 600
    expect_visible resized '^Click count: 1$'
    xdotool getwindowgeometry --shell "$window" >"$evidence/resized-geometry.txt"
    expect_geometry 800 600
  fi

  # Request a graceful close through the window manager; synthetic alt+F4 key
  # events were occasionally dropped under Xvfb/Openbox.
  wmctrl -i -c "$window"
  wait "$app"
  trap - EXIT
  echo APPLICATION_EXIT_CODE=0 >"$evidence/exit-code.txt"
}

if [ "${1:-}" = --desktop ]; then
  shift
  desktop "$@"
  exit
fi

configuration="${1:-Release}"
selection="${2:-all}"
case "$selection" in
  all|default|minimal|blazor|gallery) ;;
  *) echo "Unknown smoke selection: $selection" >&2; exit 1 ;;
esac
results="$root/artifacts/TestResults/LinuxGtk4/$configuration/smoke"
packages="$root/artifacts/packages/$configuration/Shipping"
export GDK_BACKEND=x11 GSK_RENDERER=cairo GTK_A11Y=none
mkdir -p "$results"

if [ "$selection" = all ] || [ "$selection" = gallery ]; then
  timeout --kill-after=10s 90s bash "$root/eng/linux-gtk4-display.sh" \
    bash "$root/eng/linux-gtk4-smoke.sh" --desktop \
    "$root/artifacts/bin/Linux.Gtk4.Sample/$configuration/net12.0/Linux.Gtk4.Sample.dll" \
    'MAUI Linux GTK4 Gallery' gallery "$results/gallery"
fi

if [ "$selection" != gallery ]; then
  work="$(mktemp -d "${TMPDIR:-/tmp}/maui-linux-gtk4-consumer.XXXXXX")"
  trap 'rm -rf -- "$work"' EXIT
  export DOTNET_CLI_HOME="$work/cli"
  export DOTNET_CLI_TELEMETRY_OPTOUT=1
  cp "$root/global.json" "$work/global.json"
  packages_xml="$(printf '%s' "$packages" | sed -e 's/&/\&amp;/g' -e 's/"/\&quot;/g' -e 's/</\&lt;/g')"
  cat >"$work/NuGet.Config" <<EOF
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$packages_xml" />
    <add key="public" value="https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet-public/nuget/v3/index.json" />
    <add key="preview" value="https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet12/nuget/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local">
      <package pattern="Microsoft.Maui.*" />
      <package pattern="Microsoft.AspNetCore.Components.WebView.Maui" />
    </packageSource>
    <packageSource key="public"><package pattern="*" /></packageSource>
    <packageSource key="preview"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
EOF
  shopt -s nullglob
  templates=()
  for package in "$packages"/Microsoft.Maui.Platforms.Linux.Gtk4.Templates.*.nupkg; do
    [[ "$package" = *.symbols.nupkg ]] || templates+=("$package")
  done
  if [ "${#templates[@]}" -ne 1 ]; then
    echo "Expected one locally packed GTK template, found ${#templates[@]}." >&2
    exit 1
  fi
  "$dotnet" new install "${templates[0]}"

  for variant in default minimal blazor; do
    [ "$selection" = all ] || [ "$selection" = "$variant" ] || continue
    options=()
    [ "$variant" != minimal ] || options=(--essentials false)
    [ "$variant" != blazor ] || options=(--blazor true)
    project="$work/$variant"
    evidence="$results/$variant"
    mkdir -p "$evidence"
    "$dotnet" new maui-linux-gtk4 -n LinuxGtk4Smoke -o "$project" "${options[@]}"
    "$dotnet" build "$project/LinuxGtk4Smoke.csproj" -c "$configuration" \
      --configfile "$work/NuGet.Config" --packages "$work/packages"
    python3 - "$work/packages" "$packages" "$evidence/package-origins.json" <<'PY'
import json
import pathlib
import sys

cache, local, output = map(pathlib.Path, sys.argv[1:])
origins = []
for package in cache.iterdir():
    if not (package.name.startswith("microsoft.maui.") or package.name == "microsoft.aspnetcore.components.webview.maui"):
        continue
    for version in package.iterdir():
        metadata = json.loads((version / ".nupkg.metadata").read_text())
        if pathlib.Path(metadata["source"]).resolve() != local.resolve():
            raise SystemExit(f"{package.name}/{version.name} was not restored from locally built packages")
        origins.append({"id": package.name, "version": version.name, "source": metadata["source"]})
if not origins:
    raise SystemExit("No locally built MAUI packages were consumed")
output.write_text(json.dumps(origins, indent=2) + "\n")
PY
    timeout --kill-after=10s 90s bash "$root/eng/linux-gtk4-display.sh" \
      bash "$root/eng/linux-gtk4-smoke.sh" --desktop \
      "$project/bin/$configuration/net12.0/LinuxGtk4Smoke.dll" LinuxGtk4Smoke "$variant" "$evidence"
  done
fi
