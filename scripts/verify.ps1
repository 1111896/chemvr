# ChemVR one-command verification script.
# Usage:
#   powershell -ExecutionPolicy Bypass -File scripts\verify.ps1
#   powershell -ExecutionPolicy Bypass -File scripts\verify.ps1 -SkipUnity
#   powershell -ExecutionPolicy Bypass -File scripts\verify.ps1 -SkipPackage
param(
    [switch]$SkipUnity,
    [switch]$SkipPackage
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$backend = Join-Path $root 'chemvr-springboot'
$pom = Join-Path $backend 'pom.xml'
$asm = Join-Path $root 'Assembly-CSharp.csproj'
$asmEditor = Join-Path $root 'Assembly-CSharp-Editor.csproj'
$androidManifest = Join-Path $root 'Assets\Plugins\Android\AndroidManifest.xml'
$xrSettings = Join-Path $root 'Assets\XR\XRGeneralSettingsPerBuildTarget.asset'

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

Write-Host 'ChemVR Verification' -ForegroundColor Green
Write-Host "Root: $root"
Write-Host "Backend: $backend"

Step '1. Backend unit and integration tests'
if (-not (Get-Command mvn -ErrorAction SilentlyContinue)) {
    Fail 'mvn was not found. Install Maven and add it to PATH.'
}
Push-Location $backend
try {
    & mvn -q -f $pom test
    if ($LASTEXITCODE -ne 0) { Fail 'mvn test failed.' }
    Write-Host 'mvn test: OK'
}
finally {
    Pop-Location
}

if (-not $SkipPackage) {
    Step '2. Backend packaging'
    Push-Location $backend
    try {
        & mvn -q -f $pom -DskipTests package
        if ($LASTEXITCODE -ne 0) { Fail 'mvn package failed.' }
        Write-Host 'mvn package: OK'
    }
    finally {
        Pop-Location
    }
}

if (-not $SkipUnity) {
    Step '3. Unity client C# compilation'
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        Fail 'dotnet was not found.'
    }
    # Unity/Tuanjie projects can make dotnet pick an unrelated SDK metadata
    # location. Pin the installed Windows Kit used by this project so the
    # verification command works consistently on the demonstration machine.
    $windowsSdk = 'C:\Program Files (x86)\Windows Kits\10'
    $windowsSdkReferences = Join-Path $windowsSdk 'References'
    if (-not (Test-Path -LiteralPath $windowsSdk) -or -not (Test-Path -LiteralPath $windowsSdkReferences)) {
        Fail "Windows SDK was not found at $windowsSdk. Install Windows 10/11 SDK before compiling Unity assemblies."
    }
    $unityBuildProperties = @(
        "-p:TargetPlatformSdkPath=$windowsSdk",
        "-p:TargetPlatformSdkMetadataLocation=$windowsSdkReferences",
        '-p:TargetPlatformDisplayName=Windows'
    )
    & dotnet build $asm --no-restore -v:minimal @unityBuildProperties
    if ($LASTEXITCODE -ne 0) { Fail 'Assembly-CSharp compilation failed.' }
    & dotnet build $asmEditor --no-restore -v:minimal @unityBuildProperties
    if ($LASTEXITCODE -ne 0) { Fail 'Assembly-CSharp-Editor compilation failed.' }
    Write-Host 'Unity C# build: OK'
}

Step '4. Android manifest prerequisites'
if (-not (Test-Path -LiteralPath $androidManifest)) {
    Fail 'AndroidManifest.xml is missing under Assets\Plugins\Android.' 
}
$manifestText = Get-Content -LiteralPath $androidManifest -Raw -Encoding UTF8
foreach ($permission in @('INTERNET', 'ACCESS_NETWORK_STATE', 'RECORD_AUDIO', 'CAMERA', 'usesCleartextTraffic="true"')) {
    if ($manifestText -notmatch [regex]::Escape($permission)) {
        Fail "AndroidManifest.xml is missing $permission"
    }
}
Write-Host 'Android manifest: OK'

if (-not (Test-Path -LiteralPath $xrSettings)) {
    Fail 'XRGeneralSettingsPerBuildTarget.asset is missing.'
}
$xrText = Get-Content -LiteralPath $xrSettings -Raw -Encoding UTF8
$androidOpenXrPattern = '(?ms)m_Name: Android Providers.*?m_AutomaticLoading: 1.*?m_AutomaticRunning: 1.*?m_Loaders:\s+- \{fileID: 11400000, guid: 138e006f14e349844b35a0a0b0f92c8b, type: 2\}'
if ($xrText -notmatch $androidOpenXrPattern) {
    Fail 'Android XR providers do not contain an automatically loaded OpenXR loader.'
}
Write-Host 'Android OpenXR provider: OK'

Write-Host ''
Write-Host 'All automated checks passed.' -ForegroundColor Green
Write-Host 'Next: complete real-device acceptance using Assets\Documentation\真机验收脚本.md'
