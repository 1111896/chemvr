param([switch]$Build)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$wslRoot = (& wsl.exe wslpath -a -u $root).Trim()
$command = "cd '$wslRoot' && bash scripts/wsl-up.sh"
& wsl.exe -d Ubuntu --exec bash -lc $command
exit $LASTEXITCODE
