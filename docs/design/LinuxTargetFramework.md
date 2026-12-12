# First-class Linux target framework (`net12.0-linux`) and workload

Status: **proposal, not implemented**. The Linux GTK4 backend ships today as opt-in
packages on plain `net12.0`. This document lists what a first-class Linux platform
would require, and a staged plan, so that each stage can be decided and reviewed on
its own.

## Current state

Apps reference `Microsoft.Maui.Platforms.Linux.Gtk4` (plus the optional
`.Essentials` and `.BlazorWebView` packages) from a `net12.0` executable and opt in
explicitly:

```csharp
builder
	.UseMauiAppLinuxGtk4<App>()
	.AddLinuxGtk4Essentials()      // optional
	.AddLinuxGtk4BlazorWebView();  // optional
```

The GTK handlers live in their own assemblies. They are registered by the hosting
extension and not by `[ElementHandler]`, because Controls cannot reference a package
that already references Controls (see [HandlerResolution.md](HandlerResolution.md)).
Templates use a Linux-specific variant (`maui-linux-gtk4`), and the standard
`maui` template and Controls.Sample do not target Linux. The Linux CI stage
(`eng/pipelines/arcade/stage-linux-gtk4.yml`) builds and packs these packages and
runs native and desktop smoke tests on Ubuntu 24.04.

This layer is reasonable for previews and early adopters. A first-class platform
means `<TargetFrameworks>...;net12.0-linux</TargetFrameworks>` in a standard
MAUI project works like the other platforms do.

## 1. SDK and runtime asks

A platform TFM is resolved by the .NET SDK only when something declares the
target platform. Otherwise the build fails with NETSDK1139 ("target platform
identifier ... was not recognized").

- **Platform declaration through the workload (no SDK code change needed).**
  Tizen (`net*-tizen`) shows that a workload can own a TFM: its auto-imported
  targets set `TargetPlatformSupported`, `TargetPlatformVersion` and
  `SupportedOSPlatformVersion`, and add `SdkSupportedTargetPlatformIdentifier`.
  A MAUI Linux workload can do the same.
- **Ask: naming and ownership of `linux` with the SDK/runtime teams.** `linux` is
  a generic OS name. It already appears as a RID (`linux-x64`), as an
  `OperatingSystem.IsLinux()`/`[SupportedOSPlatform("linux")]` platform name and in
  NuGet asset selection. A MAUI-owned `net12.0-linux` TPI should be agreed with
  the .NET SDK, runtime and NuGet owners before shipping. Two alternatives:
  - a UI-toolkit-specific identifier (`net12.0-gtk`);
  - keeping plain `net12.0` with RID-based selection.

  This is the first blocking decision.
- **Ask: platform-compatibility analyzer behavior.** Code in a `-linux` TFM should
  be treated as `linux`-only by CA1416 without extra attributes, matching how
  `-android` and `-windows` behave. This needs confirmation, and possibly a
  `SupportedPlatform` item from the workload.
- **No runtime pack is required.** CoreCLR already ships `linux-x64`/`linux-arm64`
  apphosts and runtime packs. GTK, WebKitGTK and GStreamer remain distro
  dependencies, called through GirCore. Native AOT on Linux is supported by the
  runtime but unverified for GirCore. Trim/AOT warnings in GirCore must be audited
  before AOT is claimed.

## 2. Core/Controls and the GirCore dependency

To use `[ElementHandler]` and lazy `*ForControls` mapper remaps like the other
platforms, the GTK handlers must live in Core and Controls themselves:

- Add `net12.0-linux` to `MauiPlatforms` (`Directory.Build.props`), behind an
  `IncludeLinuxTargetFrameworks` switch like the existing per-platform switches.
- Move the GTK platform views and handlers into `*.Linux.cs` files in
  `src/Core/src` and `src/Controls/src`. Handler interfaces then get a real
  `PlatformView` alias for Linux (see
  [ExternalPlatformBackends.md](ExternalPlatformBackends.md)).
- Essentials gets a `net12.0-linux` asset, replacing `AddLinuxGtk4Essentials()`.
- BlazorWebView gets a `net12.0-linux` asset backed by WebKitGTK 6.

**The open question is whether Core may depend on GirCore.** On Android, iOS
and Windows the native bindings come from the SDK or workload. On Linux they would
come from third-party `GirCore.*` NuGet packages. Options:

| Option | Pros | Cons |
|---|---|---|
| A. Core/Controls `net12.0-linux` assets reference GirCore directly | Simplest; same pattern as other platforms | GirCore becomes a transitive dependency of every Linux MAUI app. Its versioning, servicing, security response and licensing (MIT) need an ownership agreement |
| B. MAUI-owned binding package (fork, or generated with GirCore's generator) | Microsoft controls servicing | Significant ongoing maintenance |
| C. Keep handlers in separate packages; add `[ElementHandler]`-like discovery for external assemblies | No Core dependency | Diverges from the first-party pattern; still needs a new public extension mechanism |

Recommendation: A, pinned and with a servicing agreement with GirCore
maintainers. Fall back to B if that agreement is not possible. Either way, the
current `Microsoft.Maui.Platforms.Linux.Gtk4*` packages are retired or become
thin compatibility shims.

## 3. Workload and installer changes

Changes in `src/Workload/Microsoft.NET.Sdk.Maui.Manifest`:

- A new `maui-linux` workload (`extends: ["maui-blazor"]`). Add it to
  `maui-desktop`, or keep it standalone until it is supported.
- `platforms` restricted to Linux hosts if building is Linux-only. Cross-building
  `net12.0-linux` from Windows/macOS should work, because nothing is native at
  build time; this needs a decision.
- Auto-imported targets that declare the `linux` TPI (section 1) and set Linux
  defaults: `OutputType=Exe`, `RuntimeIdentifier` defaulting to the host
  `linux-*` RID, and Resizetizer outputs (app icon PNG, `.desktop` file).
- `WorkloadDependencies.in.json`, `Rollback.in.json` and the
  installer/MSI generation in `src/Workload` (see [WorkloadMsi.md](WorkloadMsi.md)).
  Even if Linux is not offered on Windows, the manifest is shared, so all three
  must stay consistent.
- Release manifests and the `ci-official` pack stage. Today the Linux stage is
  wired only into `eng/pipelines/ci.yml`.

Distribution of native dependencies is out of scope for the workload. Docs must
list the apt/dnf packages, as the backend README does now. Flatpak and Snap
packaging can be a later milestone.

## 4. Templates and Controls.Sample

- `maui` (`maui-mobile`) and `maui-blazor` templates: add `net12.0-linux` to
  `TargetFrameworks`, conditioned on the OS or on an opt-in template parameter,
  and add `Platforms/Linux/Program.cs`. Retire the separate `maui-linux-gtk4`
  template once this lands.
- Controls.Sample and the device-test infrastructure: add a Linux head so that
  the existing gallery and the shared DeviceTests run on GTK. This replaces the
  imported GTK-specific gallery as the parity measure.
- Integration tests (`src/TestUtils/src/Microsoft.Maui.IntegrationTests`): add
  Linux template build/run categories, following the existing `RunOn*` pattern.

## 5. Staged milestones

| Milestone | Scope | Exit criteria |
|---|---|---|
| M0 (this branch) | Opt-in packages on `net12.0`, Linux template, CI build/pack and native/desktop smoke on Ubuntu 24.04 ARM64 | Done locally; `ci-official` and AMD64 unverified |
| M1: Decisions | TPI name and ownership with SDK/runtime/NuGet; GirCore dependency option and servicing agreement; supported distros and architectures | Written agreement; no code |
| M2: TFM bring-up | Workload-declared TPI behind `IncludeLinuxTargetFrameworks`; Core/Controls/Essentials/BlazorWebView `net12.0-linux` assets; handlers moved with `[ElementHandler]` | Repo builds with Linux on; Linux CI stage runs existing unit tests plus Linux handler tests; other platforms unchanged |
| M3: Workload and packs | `maui-linux` workload, manifest, rollback and installer entries; `ci-official` packing; AMD64 CI | `dotnet workload install maui-linux` from local packs; packs present in official build output |
| M4: Templates and gallery | Standard templates and Controls.Sample target Linux; shared DeviceTests on GTK; integration-test categories | New `dotnet new maui` app runs on Linux in CI; device-test pass rate tracked |
| M5: Support bar | Accessibility (AT-SPI), Wayland, Native AOT/trimming, published parity matrix, docs | Agreed parity and quality bar met before the experimental label is removed |

The opt-in packages stay usable until M3, so early adopters are not blocked by
the decisions in M1.
