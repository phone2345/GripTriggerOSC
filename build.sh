#!/usr/bin/env bash
# Runs the automated tests and publishes single-file executables for Windows and Linux to dist.
set -euo pipefail
cd "$(dirname "$0")"

dotnet test tests/GripTriggerOSC.Tests -c Release

for rid in win-x64 linux-x64; do
    dotnet publish src/GripTriggerOSC -c Release -r "$rid" -o "dist/$rid"
done

chmod +x dist/linux-x64/GripTriggerOSC
echo "Done: dist/win-x64/GripTriggerOSC.exe, dist/linux-x64/GripTriggerOSC"
