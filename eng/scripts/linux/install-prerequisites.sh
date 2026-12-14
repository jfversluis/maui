#!/usr/bin/env bash
# Installs the Ubuntu 24.04 packages that building, testing and smoke-testing
# net12.0-linux needs: GTK 4, WebKitGTK 6.0, an isolated X display and the
# screenshot/OCR tools that smoke.sh uses. PowerShell (pwsh), which packing the
# templates needs, is not in the Ubuntu archive and is only checked.
#
# This is the package list for the Linux CI agent image. 1ES agent images must
# have these preinstalled; CI only runs this script on hosted agents.
#
# usage: install-prerequisites.sh [--print | --check]
set -euo pipefail

packages=(
	libgtk-4-dev
	libwebkitgtk-6.0-dev
	gstreamer1.0-plugins-good
	xvfb
	dbus-x11
	openbox
	wmctrl
	xdotool
	imagemagick
	tesseract-ocr
	fonts-noto-color-emoji
	python3
)

case "${1:-}" in
--print)
	printf '%s\n' "${packages[@]}"
	exit 0
	;;
--check)
	missing=()
	for package in "${packages[@]}"; do
		dpkg-query -W -f='${Status}' "$package" 2>/dev/null | grep -q 'install ok installed' || missing+=("$package")
	done
	# Packing the templates runs eng/scripts/update-cgmanifest.ps1. Hosted and
	# 1ES Ubuntu images ship PowerShell outside apt, so check for the command.
	command -v pwsh >/dev/null || missing+=("pwsh (PowerShell)")
	if [ ${#missing[@]} -ne 0 ]; then
		echo "error: the agent image is missing: ${missing[*]}" >&2
		echo "Run eng/scripts/linux/install-prerequisites.sh when building the image." >&2
		exit 1
	fi
	echo "All Linux prerequisites are installed."
	exit 0
	;;
esac

sudo apt-get update
sudo apt-get install -y "${packages[@]}"
command -v pwsh >/dev/null || echo "warning: also install PowerShell (pwsh): https://learn.microsoft.com/powershell/scripting/install/install-ubuntu" >&2
