#!/usr/bin/env bash
# Exports the Windows build of the demo to build/windows/Dimenship.exe.
#
# GODOT is the Godot 4.7.1 (.NET) executable; a console build prints the export's progress.
# Export templates for 4.7.1.stable.mono must be installed (Editor > Manage Export Templates).
# The export preset ("Windows Desktop") is dimenship/export_presets.cfg, and its include filter is
# what puts the content and the demo's checkpoints, which are JSON, into the package.
# Afterwards, `build/windows/Dimenship.exe --headless -- --verify-checkpoints` asks the build
# whether its checkpoints load; it exits 0 only if every one does.
set -euo pipefail

if [[ -z "${GODOT:-}" ]]; then
    echo "usage: GODOT=<path to the Godot 4.7.1 .NET executable> tools/export-demo.sh" >&2
    exit 2
fi

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
mkdir -p build/windows

"$GODOT" --headless --path dimenship --export-release "Windows Desktop" ../build/windows/Dimenship.exe
