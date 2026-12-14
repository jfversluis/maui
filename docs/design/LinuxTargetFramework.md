# First-class Linux target framework (`net12.0-linux`) and workload

Status: **implemented on a development branch, experimental**. Linux (GTK 4) is
built like the other MAUI platforms: a `net12.0-linux` target framework, handlers
in Core and Controls registered with `[ElementHandler]`, a `maui-linux` workload,
and the standard templates targeting Linux. Some decisions below still need
agreement outside this repository before the platform can be supported.

The backend was ported from
[dotnet/maui-labs](https://github.com/dotnet/maui-labs) `platforms/Linux.Gtk4`
(commit `828879d7a857`, MIT, .NET Foundation). An earlier stage on this branch
shipped it as opt-in `Microsoft.Maui.Platforms.Linux.Gtk4*` packages with
`UseMauiAppLinuxGtk4`/`AddLinuxGtk4*` calls; that layer has been removed.

## What an app looks like

```xml
<TargetFrameworks>net12.0-android</TargetFrameworks>
<TargetFrameworks Condition="$([MSBuild]::IsOSPlatform('linux'))">$(TargetFrameworks);net12.0-linux</TargetFrameworks>
```

`MauiProgram` is unchanged (`UseMauiApp<App>()`, `AddMauiBlazorWebView()`), and
`Platforms/Linux/Program.cs` starts a `MauiGtkApplication`, like
`Platforms/Windows/App.xaml.cs` does on Windows. GTK 4, WebKitGTK 6 and
GStreamer come from the distribution (on Ubuntu 24.04:
`libgtk-4-1 libwebkitgtk-6.0-4 gstreamer1.0-plugins-good`). WebView playback of
patent-encumbered formats such as H.264 additionally needs a decoder such as
`gstreamer1.0-libav`, which apps must list as a distribution dependency.

## 1. Target platform and SDK

The .NET SDK does not know a `linux` target platform identifier, so a
`net12.0-linux` project fails with NETSDK1139 unless something declares it. Like
Tizen, the MAUI SDK pack declares it in `Microsoft.Maui.Sdk.Linux.targets`
(`TargetPlatformSupported`, `TargetPlatformVersion=1.0`,
`SdkSupportedTargetPlatformIdentifier`) for projects that set `UseMaui`,
`UseMauiCore` or `UseMauiEssentials`. The repository does the same in
`Directory.Build.props` (`IncludeLinuxTargetFrameworks`, `LinuxMauiPlatforms`).

Still needed upstream:

- **Agreement on the `linux` name** with the .NET SDK, runtime and NuGet owners.
  `linux` is also a RID prefix and an `OperatingSystem`/`SupportedOSPlatform`
  name. Alternatives are `net12.0-gtk` or plain `net12.0` with RID selection.
- **SDK knowledge of the TPI.** Without it, the declaration only exists after the
  MAUI workload is imported. NuGet writes assets to `lib/net12.0-linux1.0`
  because of the declared version; consumers resolve it correctly.
- **CA1416 behavior** for `-linux` code, matching `-android` and `-windows`.
- No runtime pack is needed: CoreCLR ships `linux-x64`/`linux-arm64`. Native AOT
  and trimming with GirCore are not verified.

## 2. Core, Controls and GirCore

Option A from the original proposal was chosen: Core, Controls, Essentials,
Graphics and BlazorWebView have `net12.0-linux` assets that reference the
`GirCore.*` bindings directly (`GirCorePackageVersion`, currently 0.8.1).

- Platform views and handlers are `*.Linux.cs` files and `Linux` folders in
  `src/Core/src` and `src/Controls/src`. Built-in controls use `[ElementHandler]`
  and lazy `*ForControls` remaps, as described in
  [HandlerResolution.md](HandlerResolution.md).
- Graphics draws with Cairo (`src/Graphics`), Essentials implements the Linux
  APIs it can (some return "not supported", see below), and BlazorWebView uses
  WebKitGTK 6 with the WebKit sandbox enabled.
- GirCore becomes a transitive dependency of every Linux MAUI app. Its
  versioning, servicing and security response need an ownership agreement with
  the GirCore maintainers. The fallback is a MAUI-owned binding package.

## 3. Workload and packs

- `maui-linux` (`extends: ["maui-blazor"]`) is part of `maui` and `maui-desktop`.
- `src/DotNet/DotNet.csproj -t:Install` installs `maui-linux` and `maui-android`
  on a Linux host (`LocalLinuxWorkloadIds` selects a subset).
- `eng/Microsoft.Maui.Packages-linux.slnf` packs the Linux package set without
  the Apple and Windows TFMs. Full packs include `net12.0-linux` assets because
  `IncludeLinuxTargetFrameworks` defaults to true.
- Not yet done: the Visual Studio workload (`vs-workload`) skips `maui-linux`.
  A local macOS Release pack includes `lib/net12.0-linux1.0` in Core, Controls,
  Essentials, Graphics and BlazorWebView; the Windows pack has not been inspected.

## 4. Templates and samples

- `maui` and `maui-blazor` add `net12.0-linux` when created or built on Linux and
  include `Platforms/Linux`. The multi-project template has no Linux head yet.
- `src/Controls/samples/Controls.Sample` targets Linux on Linux hosts
  (`MauiSamplePlatforms`).

## 5. Tests and CI

- `src/Controls/tests/LinuxRuntimeTests` and
  `src/Essentials/test/LinuxRuntimeTests` hold the Linux tests. Native GTK tests
  are opted in with `RUN_GTK_RUNTIME_TESTS=1` / `ESSENTIALS_NATIVE_GTK=1` and run
  one class per process under a virtual display.
- `eng/pipelines/arcade/stage-linux.yml` (Ubuntu 24.04) runs
  `eng/scripts/linux/ci.sh`. That script:
  1. packs the Linux package set;
  2. installs the local workload;
  3. runs `run-tests.sh`;
  4. runs `smoke.sh`, which drives the Controls gallery and fresh `dotnet new maui`
     and `maui-blazor` apps restored from the local packages under Xvfb, checking
     them with OCR and window geometry.
- `webkit-apparmor.sh` grants the unprivileged user namespace that WebKit's
  sandbox needs on Ubuntu 24.04, to one executable per profile. Run locally with
  `eng/scripts/linux/webkit-apparmor.sh .dotnet/dotnet && eng/scripts/linux/ci.sh Release`
  (the script uses `sudo` itself).
  Ubuntu 23.10+ sets
  `kernel.apparmor_restrict_unprivileged_userns=1`, so an app that hosts a
  WebView or BlazorWebView needs an equivalent profile for the binary that
  actually starts it: `dotnet` for `dotnet App.dll`, or the app's apphost.
  Otherwise bwrap fails with `setting up uid map: Permission denied`, WebKit
  reports `Failed to fully launch dbus-proxy`, and the process aborts.
  Grant it with `eng/scripts/linux/webkit-apparmor.sh /path/to/App`.
  Do not disable the WebKit sandbox to work around this.
- `eng/scripts/linux/install-prerequisites.sh` holds the package list
  (`--print`, `--check`, or install). Public CI (`ci.yml`) uses the hosted
  `ubuntu-24.04` image and installs the packages in the job.
- `ci-official.yml` includes the same stage only when `runLinuxValidation` is
  true (default false). 1ES forbids installing packages during the job, so the
  stage runs `--check` on the `LinuxGtkPool` image `1ESPT-Ubuntu24.04-Gtk4`.
  That image does not exist yet; MAUI infra has to create it from
  `install-prerequisites.sh`. The stage does not use a container job, because
  the default seccomp profile blocks the user namespace that the WebKit
  sandbox needs. The shipped Linux assets come from the existing Pack stage,
  since `IncludeLinuxTargetFrameworks` is true on every host, including Windows.
- Signing and governance: GirCore is a NuGet dependency and is not embedded in
  MAUI packages, so it needs no `FileSignInfo` entry, and component governance
  detects it from restore. Before shipping, someone needs to confirm the
  provenance of the original labs backend: its labs third-party notice names
  `nickreynolds/MauiGtk`.
- `Core.DeviceTests` builds for `net12.0-linux` and runs with `dotnet test` under
  Xvfb and D-Bus through the GTK runner in `DeviceTests.Runners`. The latest
  full local ARM64 run had 1765 tests: 1370 passed, 358 failed and 37 skipped.
  Most failures are in five categories:
  - `ContainerView`/`WrapperView` tests (95): Linux applies clip and shadow
    without a wrapper view.
  - Native bounding box for an explicit Width/Height (84): Linux leaves the size
    to MAUI layout, and these tests host the native view outside it.
  - Keyboard input purpose (52): GTK has no distinct text or chat purposes.
  - Font family and size (32).
  - Image, Border and Stroke (17 each).
  The rest are in Shapes/GraphicsView, SearchBar spellcheck and prediction,
  Editor placeholder, and picker auto-scaling. The font, image, shape and
  placeholder failures have not been investigated yet. The Controls, Essentials
  and BlazorWebView device-test projects and the integration-test `RunOn*`
  categories still have no Linux head.
- A fork CI run built, packed, tested and smoke-tested `linux-x64` end to end.
  Local validation runs on ARM64 (Ubuntu 24.04).
- A manual Wayland smoke test ran a template app under headless Weston. GTK
  needs a session D-Bus there (`dbus-run-session`). CI covers X11 only.

## 6. Known gaps

Controls and Core:

- Label HTML and TextTransform.
- Shell flyout limits.
- CollectionView reordering; ListView is not virtualized.
- Menu item icons are not shown; no ToolbarPlacement or DynamicOverflow.
- Touch long-press does not open a ContextFlyout (right-click and the
  context-menu key do).
- No Maps; Controls.Sample hides its Maps gallery on Linux.
- No Linux platform-specifics.
- Dialogs need a window manager.
- Animated GIF frames shorter than 100 ms are shown at 100 ms (GdkPixbuf
  clamps the delay).
- A button or ImageButton with an explicit size smaller than its padding plus
  border grows instead of clipping, because GTK cannot allocate a widget below
  its CSS minimum size.
- WebView `Navigating` cannot cancel in-page link clicks, and
  `ProcessTerminated` is not raised.

Essentials and BlazorWebView:

- Geolocation and media picking have no provider.
- `SemanticScreenReader.Announce` needs a window.
- BlazorWebView `ProcessTerminated` is not raised.

Accessibility (AT-SPI), Wayland in CI, HiDPI and Native AOT also need work
before support can be claimed.

## 7. Milestones

| Milestone | Scope | State |
|---|---|---|
| M1: Decisions | TPI name and ownership; GirCore servicing; supported distros and architectures | Open |
| M2: TFM bring-up | Workload-declared TPI; `net12.0-linux` assets; `[ElementHandler]` handlers | Done on branch |
| M3: Workload and packs | `maui-linux` workload; Linux pack set; CI stage | Done on branch; `ci-official` stage waits for the 1ES image; `vs-workload` open |
| M4: Templates and gallery | Templates and Controls.Sample on Linux; File > New smoke in CI | Done on branch; Core.DeviceTests run on Linux with known failures; other device-test heads and integration tests open |
| M5: Support bar | Accessibility, Wayland, AOT, parity matrix, docs | Open |
