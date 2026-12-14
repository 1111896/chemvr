$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$wslRoot = (& wsl.exe wslpath -a -u $root).Trim()
& wsl.exe -d Ubuntu --exec bash -lc "cd '$wslRoot' && bash scripts/wsl-status.sh"
exit $LASTEXITCODE
