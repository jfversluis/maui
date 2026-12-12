#!/usr/bin/env bash
# Runs the Controls.Sample gallery and unmodified 'dotnet new' MAUI apps on Linux,
# drives them through an isolated X display and checks what is actually rendered.
#
# usage: smoke.sh [configuration] [all|gallery|maui|maui-blazor]
# The maui-linux workload must already be installed into the repository .dotnet
# (see eng/scripts/linux/ci.sh).
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
dotnet="${DOTNET_ROOT:-$root/.dotnet}/dotnet"

capture() {
	kill -0 "$app"
	import -window "$window" "$1.png"
	# OCR a 2x grayscale copy plus a thresholded negative, so light text on
	# coloured backgrounds (buttons, flyouts) is recognised as well as dark text.
	: >"$1.txt"
	: >"$1.tsv"
	for variant in plain negate; do
		local options=(-colorspace Gray -resize 200%)
		[ "$variant" = plain ] || options+=(-threshold 50% -negate)
		convert "$1.png" "${options[@]}" "$1.$variant.ocr.png"
		# Sparse (11) and automatic (3) segmentation each miss different labels.
		for segmentation in 11 3; do
			tesseract "$1.$variant.ocr.png" "$1.ocr" --psm "$segmentation" txt tsv 2>>"$evidence/ocr.log"
			cat "$1.ocr.txt" >>"$1.txt"
			cat "$1.ocr.tsv" >>"$1.tsv"
		done
		rm -f "$1.$variant.ocr.png" "$1.ocr.txt" "$1.ocr.tsv"
	done
}

expect_visible() {
	local name="$1" pattern="$2"
	for attempt in $(seq 1 50); do
		capture "$evidence/$name"
		if grep -Eq "$pattern" "$evidence/$name.txt"; then
			return
		fi
		sleep 0.2
	done
	echo "Expected visible text: $pattern" >&2
	cat "$evidence/$name.txt" >&2
	return 1
}

click_word() {
	local word="$1" image="$2" x y
	if read -r x y < <(awk -F'\t' -v word="$word" '$12 == word { print int(($7 + $9 / 2) / 2), int(($8 + $10 / 2) / 2); exit }' "$image.tsv"); then
		xdotool mousemove --window "$window" "$x" "$y" click 1
		return
	fi
	echo "Could not locate visible word '$word' in $image.png." >&2
	cat "$image.txt" >&2
	return 1
}

# Clicks at an offset from a recognised word, for controls whose own label OCR
# reads unreliably (e.g. the small Bootstrap button in the Blazor template).
click_offset_from_word() {
	local word="$1" image="$2" dx="$3" dy="$4" x y
	if read -r x y < <(awk -F'\t' -v word="$word" '$12 == word { print int($7 / 2), int(($8 + $10 / 2) / 2); exit }' "$image.tsv"); then
		xdotool mousemove --window "$window" "$((x + dx))" "$((y + dy))" click 1
		return
	fi
	echo "Could not locate visible word '$word' in $image.png." >&2
	cat "$image.txt" >&2
	return 1
}

expect_geometry() {
	xdotool getwindowgeometry --shell "$window" >"$evidence/resized-geometry.txt"
	grep -qx "WIDTH=$1" "$evidence/resized-geometry.txt" && grep -qx "HEIGHT=$2" "$evidence/resized-geometry.txt" || {
		echo "error: window did not resize to $1x$2" >&2
		cat "$evidence/resized-geometry.txt" >&2
		return 1
	}
}

desktop() {
	local assembly="$1" mode="$2"
	evidence="$3"
	mkdir -p "$evidence"
	"$dotnet" "$assembly" >"$evidence/runtime.log" 2>&1 &
	app=$!
	trap 'code=$?; kill "$app" 2>/dev/null || true; wait "$app" 2>/dev/null || true; if [ "$code" -ne 0 ]; then cat "$evidence/runtime.log" >&2; fi; exit "$code"' EXIT
	window=""
	for attempt in $(seq 1 300); do
		kill -0 "$app"
		window="$(xdotool search --onlyvisible --pid "$app" 2>/dev/null | head -1 || true)"
		[ -z "$window" ] || break
		sleep 0.1
	done
	test -n "$window"
	xdotool windowactivate --sync "$window"
	xdotool getwindowgeometry --shell "$window" >"$evidence/initial-geometry.txt"

	case "$mode" in
	gallery)
		expect_visible home 'Layouts'
		click_word Layouts "$evidence/home"
		expect_visible layouts 'AbsoluteLayout'
		xdotool windowsize --sync "$window" 900 650
		expect_visible layouts-resized 'AbsoluteLayout'
		expect_geometry 900 650
		;;
	maui)
		expect_visible before 'Click me'
		for attempt in 1 2 3; do
			click_word Click "$evidence/before"
			sleep 0.3
		done
		expect_visible clicked 'Clicked 3 times'
		xdotool windowsize --sync "$window" 800 600
		expect_visible resized 'Clicked 3 times'
		expect_geometry 800 600
		;;
	maui-blazor)
		expect_visible home 'Hello, world'
		click_word Counter "$evidence/home"
		expect_visible counter 'Current count: 0'
		click_offset_from_word Current "$evidence/counter" 30 48
		expect_visible clicked 'Current count: 1'
		;;
	esac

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
	all|gallery|maui|maui-blazor) ;;
	*) echo "Unknown smoke selection: $selection" >&2; exit 1 ;;
esac
results="$root/artifacts/TestResults/Linux/$configuration/smoke"
packages="$root/artifacts/packages/$configuration/Shipping"
mkdir -p "$results"

run_desktop() {
	timeout --kill-after=10s 180s bash "$root/eng/scripts/linux/display.sh" \
		bash "$root/eng/scripts/linux/smoke.sh" --desktop "$@"
}

if [ "$selection" = all ] || [ "$selection" = gallery ]; then
	"$dotnet" build "$root/src/Controls/samples/Controls.Sample/Maui.Controls.Sample.csproj" \
		-c "$configuration" -f net12.0-linux \
		-p:IncludeAndroidTargetFrameworks=false -p:IncludeIosTargetFrameworks=false \
		-p:IncludeMacCatalystTargetFrameworks=false -p:IncludeMacOSTargetFrameworks=false \
		-p:IncludeWindowsTargetFrameworks=false
	run_desktop "$root/artifacts/bin/Maui.Controls.Sample/$configuration/net12.0-linux/Maui.Controls.Sample.dll" \
		gallery "$results/gallery"
fi

[ "$selection" != gallery ] || exit 0

work="$(mktemp -d "${TMPDIR:-/tmp}/maui-linux-new.XXXXXX")"
trap 'rm -rf -- "$work"' EXIT
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cat >"$work/NuGet.Config" <<'XML'
<configuration>
	<packageSources>
		<clear />
		<add key="public" value="https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet-public/nuget/v3/index.json" />
		<add key="preview" value="https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet12/nuget/v3/index.json" />
	</packageSources>
</configuration>
XML
core="$(ls "$packages"/Microsoft.Maui.Core.[0-9]*.nupkg | grep -v symbols | head -1)"
version="$(basename "$core" .nupkg)"
version="${version#Microsoft.Maui.Core.}"

for template in maui maui-blazor; do
	[ "$selection" = all ] || [ "$selection" = "$template" ] || continue
	project="$work/$template/LinuxNew"
	evidence="$results/$template"
	mkdir -p "$evidence"
	# Unmodified File > New: the MAUI packages come from the installed workload's library packs.
	"$dotnet" new "$template" -n LinuxNew -o "$project"
	"$dotnet" build "$project/LinuxNew.csproj" -c "$configuration" -f net12.0-linux \
		--configfile "$work/NuGet.Config" --packages "$work/packages"
	resolved="$(ls "$work/packages/microsoft.maui.core")"
	if [ "$resolved" != "$version" ]; then
		echo "error: $template restored Microsoft.Maui.Core $resolved instead of the locally built $version" >&2
		exit 1
	fi
	echo "Microsoft.Maui.Core $resolved" >"$evidence/package-version.txt"
	run_desktop "$project/bin/$configuration/net12.0-linux/LinuxNew.dll" "$template" "$evidence"
done
