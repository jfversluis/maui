#!/usr/bin/env bash
# Provisions the pinned SDK, the workloads and the build tasks on a Linux agent.
#
# The workloads are installed the way the other Linux CI jobs install them
# (eng/pipelines/arcade/setup-test-env.yml): by building src/DotNet/DotNet.csproj
# directly, then building the build tasks with BuildTaskOnlyBuild. './build.sh -restore' treats warnings as errors, and NuGet on Linux
# reports the test-signed preview Android manifest as NU3018/NU3042.
#
# usage: provision.sh [configuration]
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
cd "$root"
configuration="${1:-Release}"
excluded=(
	/p:IncludeIosTargetFrameworks=false
	/p:IncludeMacCatalystTargetFrameworks=false
	/p:IncludeMacOSTargetFrameworks=false
	/p:IncludeWindowsTargetFrameworks=false
)

# Install the SDK pinned by global.json into .dotnet without the workloads.
./build.sh -restore -configuration "$configuration" \
	-projects "$root/Microsoft.Maui.BuildTasks.slnf" \
	/p:SkipInitInternalTooling=true /p:IncludeAndroidTargetFrameworks=false "${excluded[@]}"

# The MAUI templates also target Android, so 'dotnet new maui' needs the android workload.
DOTNET_MULTILEVEL_LOOKUP=0 .dotnet/dotnet build src/DotNet/DotNet.csproj \
	-p:InstallDotNet=false -nodeReuse:false -bl:artifacts/log/provision-workloads.binlog

# Reused MSBuild nodes started before the workloads were installed keep a stale workload
# resolver (NETSDK1139), so they are shut down first, as setup-test-env.yml does.
.dotnet/dotnet build-server shutdown

.dotnet/dotnet build "$root/Microsoft.Maui.BuildTasks.slnf" -c "$configuration" \
	-p:BuildTaskOnlyBuild=true -bl:artifacts/log/provision-buildtasks.binlog
