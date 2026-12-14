# ChemVR CI pipeline.
# Runs backend verification, optional Unity batch checks, smoke, and capture evidence.
# Any failed stage exits with code 1.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File scripts\ci.ps1
#   powershell -ExecutionPolicy Bypass -File scripts\ci.ps1 -SkipUnityTests
#   powershell -ExecutionPolicy Bypass -File scripts\ci.ps1 -SkipSmoke
#   powershell -ExecutionPolicy Bypass -File scripts\ci.ps1 -SkipShowcaseCapture
param(
    [switch]$SkipUnityTests,
    [switch]$SkipSmoke,
    [switch]$SkipShowcaseCapture,
    [string]$UnityPath,
    [int]$SmokePort = 0
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$gitDir = Join-Path $root '.git'

function Step {
    param([string]$Name)
    Write-Host ''
    Write-Host ('== {0} ==' -f $Name) -ForegroundColor Cyan
}

function Fail {
    param([string]$Message)
    Write-Host ('FAIL: {0}' -f $Message) -ForegroundColor Red
    exit 1
}

function Resolve-SmokePort {
    param([int]$RequestedPort)

    if ($RequestedPort -gt 0) {
        $listener = Get-NetTCPConnection -LocalPort $RequestedPort -State Listen -ErrorAction SilentlyContinue
        if ($null -ne $listener) {
            Fail "Requested smoke port $RequestedPort is already in use. Re-run with -SmokePort <unused-port>."
        }
        return $RequestedPort
    }

    foreach ($candidate in 18080..18089) {
        $listener = Get-NetTCPConnection -LocalPort $candidate -State Listen -ErrorAction SilentlyContinue
        if ($null -eq $listener) {
            return $candidate
        }
    }
    Fail 'No free smoke port found in 18080-18089. Stop stale smoke services or pass -SmokePort.'
}

Write-Host 'ChemVR CI Pipeline' -ForegroundColor Green
Write-Host "Root: $root"

Step '0. Repository sanity'
if (-not (Test-Path -LiteralPath $gitDir)) {
    Fail 'Project has no .git repository. Run: git init && git add -A && git commit'
}
Push-Location $root
try {
    & git rev-parse --short HEAD
    if ($LASTEXITCODE -ne 0) { Fail 'git rev-parse failed.' }
}
finally {
    Pop-Location
}

Step '1. Backend tests, packaging, Unity compile, Android prerequisites'
& (Join-Path $PSScriptRoot 'verify.ps1')
if ($LASTEXITCODE -ne 0) { Fail 'verify.ps1 failed.' }

Step '1.1 Quest/PICO device identity gate'
try {
    & (Join-Path $PSScriptRoot 'accept-vr.ps1') -SelfTest
}
catch {
    Fail "accept-vr.ps1 -SelfTest failed: $($_.Exception.Message)"
}

if (-not $SkipUnityTests) {
    Step '2. Unity Editor batchmode self-checks (run-unity-tests.ps1)'
    $unityTests = Join-Path $PSScriptRoot 'run-unity-tests.ps1'
    if ([string]::IsNullOrWhiteSpace($UnityPath)) {
        & $unityTests
    } else {
        & $unityTests -EditorPath $UnityPath
    }
    if ($LASTEXITCODE -ne 0) { Fail 'run-unity-tests.ps1 failed.' }
}

if (-not $SkipSmoke) {
    Step '3. Runtime smoke test (starts packaged jar, asserts core loop)'
    $resolvedSmokePort = Resolve-SmokePort $SmokePort
    Write-Host "Smoke port: $resolvedSmokePort"
    & (Join-Path $PSScriptRoot 'smoke.ps1') -Port $resolvedSmokePort
    if ($LASTEXITCODE -ne 0) { Fail 'smoke.ps1 failed.' }
}

if (-not $SkipShowcaseCapture) {
    Step '4. Windows showcase capture evidence'
    & (Join-Path $PSScriptRoot 'verify-showcase-capture.ps1')
    if ($LASTEXITCODE -ne 0) { Fail 'verify-showcase-capture.ps1 failed.' }
}

Write-Host ''
Write-Host 'CI: ALL PASSED' -ForegroundColor Green
