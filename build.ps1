# Runs the automated tests and publishes single-file executables for Windows and Linux to dist.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

dotnet test tests/GripTriggerOSC.Tests -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

foreach ($rid in 'win-x64', 'linux-x64') {
    dotnet publish src/GripTriggerOSC -c Release -r $rid -o "dist/$rid"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Write-Host 'Done: dist\win-x64\GripTriggerOSC.exe, dist\linux-x64\GripTriggerOSC'
