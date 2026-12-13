#!/usr/bin/env bash
# Builds and packs the Linux (net12.0-linux) packages, installs the maui-linux
# workload from them into the repository .dotnet, runs the Linux runtime tests
# and smoke-tests the gallery and 'dotnet new' apps.
#
# usage: ci.sh [configuration]
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
cd "$root"
export DOTNET_ROOT="${DOTNET_ROOT:-$root/.dotnet}"
# Some build steps (e.g. src/DotNet/DotNet.csproj) run 'dotnet' from PATH, as
# eng/pipelines/common/run-dotnet-preview.yml arranges on Azure Pipelines.
export PATH="$DOTNET_ROOT:$PATH"
dotnet="$DOTNET_ROOT/dotnet"
configuration="${1:-Release}"
results="$root/artifacts/TestResults/Linux/$configuration"
packages="$root/artifacts/packages/$configuration/Shipping"
mkdir -p "$results"

# The other platforms are packed on their own hosts. The Android workload must
# still be installed (./build.sh -restore does this) because the templates also
# target Android, so restoring them needs the android target platform.
properties=(
	-p:IncludeAndroidTargetFrameworks=false
	-p:IncludeIosTargetFrameworks=false
	-p:IncludeMacCatalystTargetFrameworks=false
	-p:IncludeMacOSTargetFrameworks=false
	-p:IncludeWindowsTargetFrameworks=false
)

"$dotnet" pack eng/Microsoft.Maui.Packages-linux.slnf -c "$configuration" "${properties[@]}"
"$dotnet" build src/DotNet/DotNet.csproj -t:Install -p:NugetArtifactsPath="$packages"

export GDK_BACKEND=x11 GSK_RENDERER=cairo GTK_A11Y=none
bash eng/scripts/linux/run-tests.sh "$configuration"
bash eng/scripts/linux/smoke.sh "$configuration"
