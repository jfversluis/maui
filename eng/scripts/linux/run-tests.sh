#!/usr/bin/env bash
# Runs the Linux (net12.0-linux) runtime tests. Managed tests run in one process;
# tests that need a real GTK main loop run one class per process on an isolated
# display, because GTK owns process-global thread state.
#
# usage: run-tests.sh [configuration]
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
cd "$root"
dotnet="${DOTNET_ROOT:-$root/.dotnet}/dotnet"
configuration="${1:-Release}"
results="$root/artifacts/TestResults/Linux/$configuration"
properties=(
	-p:IncludeAndroidTargetFrameworks=false
	-p:IncludeIosTargetFrameworks=false
	-p:IncludeMacCatalystTargetFrameworks=false
	-p:IncludeMacOSTargetFrameworks=false
	-p:IncludeWindowsTargetFrameworks=false
)

# <project directory> <native opt-in variable> <native attribute pattern>
suites=(
	"src/Controls/tests/LinuxRuntimeTests|RUN_GTK_RUNTIME_TESTS|\\[GtkRuntime(Fact|Theory)"
	"src/Essentials/test/LinuxRuntimeTests|ESSENTIALS_NATIVE_GTK|\\[NativeGtkFact"
)

status=0
for suite in "${suites[@]}"; do
	IFS='|' read -r directory variable attribute <<<"$suite"
	project="$(ls "$directory"/*.csproj)"
	name="$(basename "$project" .csproj)"

	"$dotnet" build "$project" -c "$configuration" "${properties[@]}"
	"$dotnet" test --project "$project" -c "$configuration" --no-build "${properties[@]}" \
		--report-trx --results-directory "$results/$name/managed" || status=1

	for file in $(grep -lE "$attribute" "$directory"/*.cs); do
		class="$(basename "$file" .cs)"
		class="${class%%.*}"
		env "$variable=1" bash eng/scripts/linux/display.sh "$dotnet" test --project "$project" \
			-c "$configuration" --no-build "${properties[@]}" \
			--report-trx --results-directory "$results/$name/$class" -- --filter-class "*.$class" || status=1
	done
done
exit "$status"
