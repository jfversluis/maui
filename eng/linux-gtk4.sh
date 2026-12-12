#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
dotnet="${DOTNET_ROOT:-$root/.dotnet}/dotnet"
configuration="${1:-Release}"
backend=src/Platforms/Linux.Gtk4
results="$root/artifacts/TestResults/LinuxGtk4/$configuration"
mkdir -p "$results"

properties=(
  -p:IncludeAndroidTargetFrameworks=false
  -p:IncludeIosTargetFrameworks=false
  -p:IncludeMacCatalystTargetFrameworks=false
  -p:IncludeMacOSTargetFrameworks=false
  -p:IncludeWindowsTargetFrameworks=false
)

"$dotnet" build "$backend/Linux.Gtk4.slnx" -c "$configuration" "${properties[@]}"
"$dotnet" pack eng/Microsoft.Maui.Packages-linux.slnf -c "$configuration" "${properties[@]}"

export GDK_BACKEND=x11 GSK_RENDERER=cairo GTK_A11Y=none
export GTK_TEST_ARTIFACTS="$results/screenshots"
for project in Linux.Gtk4.Tests/Linux.Gtk4.Tests Essentials.Tests/Linux.Gtk4.Essentials.Tests; do
  "$dotnet" test --project "$backend/tests/$project.csproj" -c "$configuration" \
    "${properties[@]}" --report-trx --results-directory "$results/$(basename "$project")/managed"
done

# GTK owns process-global thread state. Each native class gets a new process and display.
for class in \
  WindowSizingTests ContentViewTransformTests ContentViewClippingTests \
  ContentViewRootLayoutTests BorderHandlerTests CollectionViewHandlerTests \
  ShellNavigationRuntimeTests ShellNavigationBarRuntimeTests \
  ModalNavigationRuntimeTests GtkSynchronizationContextTests \
  GtkLayoutPanelChildVisibilityTests GtkRootLayoutDriverTests GtkViewRenderingTests \
  GtkTransformTests GtkSignalLifetimeTests EntryTextTests PickerSelectionTests \
  ResourceFontRuntimeTests ResourceImageRuntimeTests StartupLayoutTests \
  GtkBlazorWebViewLifetimeTests BlazorWebViewSizingTests; do
  RUN_GTK_RUNTIME_TESTS=1 MAUI_GTK_RUNTIME_TESTS=1 \
    bash eng/linux-gtk4-display.sh "$dotnet" test \
    --project "$backend/tests/Linux.Gtk4.Tests/Linux.Gtk4.Tests.csproj" \
    -c "$configuration" --no-build "${properties[@]}" \
    --report-trx --results-directory "$results/$class" -- --filter-class "*.$class"
done
ESSENTIALS_NATIVE_GTK=1 bash eng/linux-gtk4-display.sh "$dotnet" test \
  --project "$backend/tests/Essentials.Tests/Linux.Gtk4.Essentials.Tests.csproj" \
  -c "$configuration" --no-build "${properties[@]}" \
  --report-trx --results-directory "$results/NativeFacadeTests" -- --filter-class "*.NativeFacadeTests"
ESSENTIALS_NATIVE_GTK=1 bash eng/linux-gtk4-display.sh "$dotnet" test \
  --project "$backend/tests/Essentials.Tests/Linux.Gtk4.Essentials.Tests.csproj" \
  -c "$configuration" --no-build "${properties[@]}" \
  --report-trx --results-directory "$results/MediaPickerTests" -- --filter-class "*.MediaPickerTests"

bash eng/linux-gtk4-smoke.sh "$configuration"
