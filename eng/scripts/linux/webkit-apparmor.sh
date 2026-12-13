#!/usr/bin/env bash
set -euo pipefail

# Ubuntu 23.10+ restricts unprivileged user namespaces, which WebKitGTK's
# sandbox needs. Grant them only to the given executable, as Ubuntu does for
# its own WebKit apps, instead of disabling the sandbox or the restriction.
if [ $# -ne 1 ]; then
  echo "usage: $0 <executable>" >&2
  exit 2
fi

restriction=/proc/sys/kernel/apparmor_restrict_unprivileged_userns
if [ ! -r "$restriction" ] || [ "$(cat "$restriction")" != 1 ]; then
  echo "Unprivileged user namespaces are not restricted by AppArmor; no profile needed."
  exit 0
fi

executable=$(readlink -f "$1")
if [ ! -x "$executable" ]; then
  echo "error: '$1' is not an executable" >&2
  exit 1
fi

name=maui-linux-webkit-$(printf %s "$executable" | sha256sum | cut -c1-12)
profile=/etc/apparmor.d/$name
sudo tee "$profile" >/dev/null <<EOF
abi <abi/4.0>,
include <tunables/global>

profile $name $executable flags=(unconfined) {
  userns,
}
EOF
sudo apparmor_parser -r "$profile"
echo "Granted user namespaces to $executable via $profile."
