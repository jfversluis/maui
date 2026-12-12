# Linux GTK4 integration

This is the staged integration of the GTK4 backend from
[`dotnet/maui-labs`](https://github.com/dotnet/maui-labs/tree/828879d7a857b3e3bbfb54ec56b3fd66e0137e7d/platforms/Linux.Gtk4),
imported at commit `828879d7a857b3e3bbfb54ec56b3fd66e0137e7d`.
The original MIT license is preserved in [LICENSE](LICENSE).

The backend is built from this repository's Core, Controls, Essentials, Graphics,
and Blazor projects, using the SDK in the repository's `global.json` and the
same package version as MAUI. No released MAUI package substitutes for these
project references.

## Integration boundary

This branch is work toward Linux support, not an announcement of organizational
support or parity. The initial layer retains a separate GTK hosting package and
an explicit `UseMauiAppLinuxGtk4<App>()` entry point. Its handler registrations
override the platform-neutral Controls handlers; they are not the first-party
`ElementHandler` defaults used by Android, Apple and Windows builds.
Applications can keep a shared UI library and add a Linux executable head.
There is not yet a `net12.0-linux` TFM or `dotnet workload install maui-linux`.

The shipping package set includes the GTK backend, Linux Essentials, GTK
BlazorWebView and Linux project templates. They require system native libraries;
the NuGet packages do not bundle a Linux distribution or GTK.

## Native prerequisites

On Ubuntu 24.04 or later, install GTK 4.12+, WebKitGTK 6, and a display server.
For headless testing, also install Xvfb and D-Bus:

```sh
sudo apt-get update
sudo apt-get install -y libgtk-4-dev libwebkitgtk-6.0-dev xvfb dbus-x11
```

The automated desktop smoke tests additionally use Openbox, wmctrl, xdotool,
ImageMagick, Tesseract, Python 3 and Noto color emoji fonts; the Linux CI stage
installs these test dependencies.

WebKit's process sandbox remains enabled. Restricted container environments
must support its user-namespace sandbox; this backend does not disable it.

Ubuntu 23.10 and later restrict unprivileged user namespaces with AppArmor, so
any app that creates a WebKit view (BlazorWebView, the gallery) aborts with
`bwrap: setting up uid map: Permission denied` unless its executable has an
AppArmor profile that grants `userns`. For local runs and CI, grant it to the
repository's `dotnet` host:

```sh
bash eng/linux-gtk4-apparmor.sh .dotnet/dotnet
```

Deployed apps need an equivalent profile for their own executable (or a
packaging format that provides one). Do not set
`WEBKIT_DISABLE_SANDBOX_THIS_IS_DANGEROUS` or disable the system restriction.

## Gallery and templates

Build the repository's build tasks before building the GTK gallery:

```sh
./build.sh -restore -build -configuration Debug -projects "$PWD/Microsoft.Maui.BuildTasks.slnf"
./.dotnet/dotnet run --project src/Platforms/Linux.Gtk4/samples/Linux.Gtk4.Sample
```

The gallery exercises GTK controls, layouts, Shell/navigation, Cairo graphics,
Linux Essentials, and Blazor. The `maui-linux-gtk4` template supports optional
Essentials (on by default) and Blazor (`--blazor true`).
The Blazor option generates a Razor component, host page and interactive counter,
not just service registrations.
Install the locally packed template package, then generate an app and restore
against the locally packed package directory before running it.

## Local validation and CI

After provisioning the pinned SDK and building BuildTasks in the corresponding
configuration, run:

```sh
bash eng/linux-gtk4.sh Release
```

This builds the complete GTK solution dependency graph, validates public API
baselines, packs the Linux package closure, and runs managed and native tests.
GTK native test classes run in separate processes with isolated displays because
GTK initialization is process-global. The final desktop smoke step generates
default, Essentials-free and Blazor apps from the packed template in a temporary
directory outside the repository. NuGet source mapping and package-origin checks
require every MAUI dependency to come from the locally built packages.

The smoke tests send real pointer and keyboard events, verify visible counter
and text changes with OCR, resize windows, exercise gallery navigation, and
require a clean application exit. Screenshots, OCR text, geometry, runtime logs
and package origins are saved under
`artifacts/TestResults/LinuxGtk4/<configuration>/smoke`.
Individual smoke selections are available for diagnosis:

```sh
bash eng/linux-gtk4-smoke.sh Release default
bash eng/linux-gtk4-smoke.sh Release minimal
bash eng/linux-gtk4-smoke.sh Release blazor
bash eng/linux-gtk4-smoke.sh Release gallery
```

The Linux CI stage runs the complete command and publishes test results and
desktop evidence. The normal shipping package filter includes the four GTK
packages; the Linux validation stage does not publish a second, partial MAUI
release or invoke a release feed.

Full WebKit rendering requires its nested process sandbox, not merely working
user namespaces. In the initial Apple container environment, WebKit's
`bwrap` launcher could create namespaces but mounting the child `/proc` failed
with `EPERM`; the gallery then aborted before rendering Blazor. This is a
runtime-validation blocker, not a passing Blazor result. The sandbox is not
disabled by the backend, templates or test scripts.

## Next integration layer

A first-class Linux TFM is deliberately separate from this staged package layer.
It requires SDK/NuGet target-platform recognition and corresponding MAUI SDK,
workload and platform-asset selection; defining `LINUX` alone is not sufficient.
GTK-dependent native views and handlers must move into Linux Core/Controls
assets before Controls can declare their built-in `ElementHandler` attributes.
Referencing the current GTK hosting package from Controls would instead create
a dependency cycle, because that package already consumes Controls.

The eventual GTK executable host should consume those platform assets rather
than replace handler defaults through application registrations. That layer also
needs the existing Controls gallery and standard MAUI templates to target Linux,
plus release/runtime coverage across supported distributions and architectures.
The separate packages and explicit hosting entry point keep that work separable
from this initial import.
See [docs/design/LinuxTargetFramework.md](../../../docs/design/LinuxTargetFramework.md)
for the proposed TFM/workload design and staged milestones.

## Known gaps

Porting an implementation is not proof of control or accessibility parity.
Camera capture needs GStreamer and a usable V4L2 camera; it must not substitute a
test source. Secure storage needs `secret-tool` and an unlocked Secret Service
provider and must not fall back to plaintext. GeoClue location uses foreground
polling. Sensors, telephony and several other Essentials APIs remain unsupported
on this desktop backend. Native AOT, distro/architecture coverage, assistive
technology, portal integration and rendering parity require separate validation.
GTK allocation/theme warnings observed while switching gallery pages also need
follow-up; successful interactions are not evidence of warning-free rendering.
The existing MAUI Controls gallery and this imported GTK gallery are distinct;
running the latter alone does not validate the former.
