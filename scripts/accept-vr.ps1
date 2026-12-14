# ChemVR Quest/PICO acceptance helper.
# The script automates ADB installation, launch, device metadata and log
# capture. Human interaction and headset recording remain manual evidence.
param(
    [string]$ApkPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'Builds\ChemVR.apk'),
    [string]$PackageId = 'com.chemistrylab.vrlab',
    [string]$Serial,
    [string]$AdbPath,
    [string]$EvidenceRoot = (Join-Path (Split-Path -Parent $PSScriptRoot) 'screenshots\acceptance-2026-10-28'),
    [int]$LaunchWaitSeconds = 10,
    [switch]$SelfTest,
    [switch]$UninstallFirst
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$apk = [System.IO.Path]::GetFullPath($ApkPath)
$evidence = [System.IO.Path]::GetFullPath($EvidenceRoot)

function Resolve-Adb {
    param([string]$RequestedPath)

    if (-not [string]::IsNullOrWhiteSpace($RequestedPath)) {
        $resolved = [System.IO.Path]::GetFullPath($RequestedPath)
        if (-not (Test-Path -LiteralPath $resolved -PathType Leaf)) {
            throw "adb.exe was not found: $resolved"
        }
        return $resolved
    }

    $fromPath = Get-Command adb.exe -ErrorAction SilentlyContinue
    if ($null -ne $fromPath) {
        return $fromPath.Source
    }

    $candidates = @()
    foreach ($sdkRoot in @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT)) {
        if (-not [string]::IsNullOrWhiteSpace($sdkRoot)) {
            $candidates += (Join-Path $sdkRoot 'platform-tools\adb.exe')
        }
    }
    $tuanjieRoot = 'D:\tuanjie'
    if (Test-Path -LiteralPath $tuanjieRoot -PathType Container) {
        $candidates += Get-ChildItem -LiteralPath $tuanjieRoot -Directory |
            Sort-Object Name -Descending |
            ForEach-Object {
                Join-Path $_.FullName 'Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
            }
    }
    $androwsRoot = 'D:\Program Files\Tencent\Androws\Application'
    if (Test-Path -LiteralPath $androwsRoot -PathType Container) {
        $candidates += Get-ChildItem -LiteralPath $androwsRoot -Directory |
            Sort-Object Name -Descending |
            ForEach-Object { Join-Path $_.FullName 'adb.exe' }
    }

    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            return [System.IO.Path]::GetFullPath($candidate)
        }
    }
    throw 'adb.exe was not found. Install Android Platform-Tools or pass -AdbPath.'
}

function Invoke-Adb {
    param(
        [Parameter(Mandatory = $true)][string[]]$Arguments,
        [switch]$AllowFailure
    )

    $args = @()
    if (-not [string]::IsNullOrWhiteSpace($Serial)) {
        $args += @('-s', $Serial)
    }
    $args += $Arguments
    $output = @(& $script:adb @args 2>&1)
    $exitCode = $LASTEXITCODE
    if (-not $AllowFailure -and $exitCode -ne 0) {
        throw "adb command failed (exit=$exitCode): adb $($args -join ' ')`n$($output -join "`n")"
    }
    return [PSCustomObject]@{
        ExitCode = $exitCode
        Output = $output
        Text = ($output -join "`n")
    }
}

function Get-DeviceDiscoveryDiagnostics {
    $mdns = Invoke-Adb @('mdns', 'services') -AllowFailure
    $mdnsLines = @(
        $mdns.Output |
            ForEach-Object { [string]$_ } |
            Where-Object { $_ -match '^_' }
    )

    $pnpAvailable = $null -ne (Get-Command Get-PnpDevice -ErrorAction SilentlyContinue)
    $pnpDevices = @()
    $pnpError = $null
    if ($pnpAvailable) {
        try {
            $pnpDevices = @(
                Get-PnpDevice -PresentOnly -ErrorAction Stop |
                    Where-Object {
                        $_.FriendlyName -match '(?i)quest|pico|oculus|meta|android|adb' -or
                        $_.Class -match '(?i)Android'
                    } |
                    ForEach-Object {
                        [ordered]@{
                            status = $_.Status
                            class = $_.Class
                            friendlyName = $_.FriendlyName
                            instanceId = $_.InstanceId
                        }
                    }
            )
        }
        catch {
            $pnpAvailable = $false
            $pnpError = $_.Exception.Message
        }
    }

    $pnpHeadsetFound = @(
        $pnpDevices |
            Where-Object {
                $_.friendlyName -match '(?i)quest|pico|oculus|meta' -or
                $_.class -match '(?i)Meta Quest|PICO'
            }
    ).Count -gt 0

    return [ordered]@{
        adbMdnsServicesFound = ($mdnsLines.Count -gt 0)
        adbMdnsServicesOutput = $mdns.Text
        windowsPnpAvailable = $pnpAvailable
        windowsPnpQuestPicoFound = $pnpHeadsetFound
        windowsPnpDevices = $pnpDevices
        windowsPnpError = $pnpError
    }
}

function Test-QuestPicoIdentity {
    param(
        [string]$Manufacturer,
        [string]$Model
    )

    return (
        $Manufacturer -match '(?i)meta|oculus|pico' -or
        $Model -match '(?i)quest|pico'
    )
}

function Write-ManualChecklist {
    param(
        [string]$DeviceLabel = 'Pending authorized Quest/PICO connection',
        [string]$ApkHash = 'Available after APK inspection'
    )

    $instructions = @"
ChemVR manual headset evidence

Package: $PackageId
Device: $DeviceLabel
APK SHA256: $ApkHash

Record and name evidence by acceptance item:
04-xr-origin.mp4
05-experiment-selection.mp4
06-water-into-acid-warning.mp4
07-danger-continue-cancel.mp4
08-teacher-danger-log.png
09-voice-recognition.mp4
10-ai-answer.mp4
11-qa-log.png
12-vision-frame.log
13-tilt-warning.mp4
14-camera-denied-fallback.mp4
15-score-dashboard.png
16-student-report.png
17-preview-isolation.png
18-device-install.png
19-lan-status.json
20-controller-haptics.mp4
21-mic-camera-permissions.mp4

This checklist is for evidence organization. It does not mark any acceptance
item passed. The script separately records installation, launch and device logs.
"@
    $instructions | Set-Content -LiteralPath (Join-Path $evidence 'MANUAL_RECORDING_CHECKLIST.txt') -Encoding UTF8
}

function Sync-AcceptanceSummary {
    $syncScript = Join-Path $PSScriptRoot 'sync-vr-acceptance.ps1'
    if (-not (Test-Path -LiteralPath $syncScript -PathType Leaf)) {
        throw "Acceptance summary sync script is missing: $syncScript"
    }
    & $syncScript -EvidenceRoot $evidence
}

if ($SelfTest) {
    $identityCases = @(
        @{ Manufacturer = 'Oculus'; Model = 'Quest 3'; Expected = $true },
        @{ Manufacturer = 'Meta'; Model = 'Quest Pro'; Expected = $true },
        @{ Manufacturer = 'PICO'; Model = 'PICO 4'; Expected = $true },
        @{ Manufacturer = 'Samsung'; Model = 'Galaxy S24'; Expected = $false },
        @{ Manufacturer = 'Realme'; Model = 'Neo 3'; Expected = $false },
        @{ Manufacturer = 'Google'; Model = 'sdk_gphone64_x86_64'; Expected = $false }
    )
    foreach ($case in $identityCases) {
        $actual = Test-QuestPicoIdentity -Manufacturer $case.Manufacturer -Model $case.Model
        if ($actual -ne $case.Expected) {
            throw "Headset identity self-test failed for $($case.Manufacturer) $($case.Model)."
        }
    }
    Write-Host "Quest/PICO device identity self-test passed ($($identityCases.Count) cases)." -ForegroundColor Green
    return
}

function Write-BlockedEvidence {
    param(
        [Parameter(Mandatory = $true)][string]$Reason,
        [Parameter(Mandatory = $true)][string]$DevicesText
    )

    $apkItem = Get-Item -LiteralPath $apk -ErrorAction SilentlyContinue
    $apkHash = if ($apkItem) {
        (Get-FileHash -LiteralPath $apk -Algorithm SHA256).Hash
    } else {
        $null
    }
    $blockedRun = [ordered]@{
        generatedAt = (Get-Date).ToUniversalTime().ToString('O')
        status = 'blocked'
        reason = $Reason
        packageId = $PackageId
        apk = $apk
        apkBytes = if ($apkItem) { $apkItem.Length } else { 0 }
        apkSha256 = $apkHash
        adbPath = $script:adb
        adbDevicesOutput = $DevicesText
        discoveryDiagnostics = $script:discoveryDiagnostics
        evidenceRoot = $evidence
        manualChecklist = 'MANUAL_RECORDING_CHECKLIST.txt'
        manualRecordingRequired = $true
        manualItems = @(4..21)
        reproduceCommand = ".\scripts\accept-vr.ps1"
    }
    $blockedRun | ConvertTo-Json -Depth 8 |
        Set-Content -LiteralPath (Join-Path $evidence 'vr-acceptance-run.json') -Encoding UTF8
    $blockedText = @"
ChemVR VR acceptance is blocked.

Reason: $Reason
Package: $PackageId
ADB: $script:adb
Evidence root: $evidence

adb devices -l:
$DevicesText

Re-run after connecting and authorizing a Quest/PICO headset:
  .\scripts\accept-vr.ps1
"@
    $blockedText | Set-Content -LiteralPath (Join-Path $evidence 'BLOCKED.txt') -Encoding UTF8
    Sync-AcceptanceSummary
}

function Write-AdbUnavailableEvidence {
    param(
        [Parameter(Mandatory = $true)][string]$Reason
    )

    $apkItem = Get-Item -LiteralPath $apk -ErrorAction SilentlyContinue
    $apkHash = if ($apkItem) {
        (Get-FileHash -LiteralPath $apk -Algorithm SHA256).Hash
    } else {
        $null
    }
    $run = [ordered]@{
        generatedAt = (Get-Date).ToUniversalTime().ToString('O')
        status = 'blocked'
        reason = $Reason
        packageId = $PackageId
        apk = $apk
        apkBytes = if ($apkItem) { $apkItem.Length } else { 0 }
        apkSha256 = $apkHash
        adbPath = $null
        adbDevicesOutput = 'adb.exe unavailable; device detection was not attempted.'
        discoveryDiagnostics = [ordered]@{
            adbMdnsServicesFound = $false
            adbMdnsServicesOutput = 'adb.exe unavailable; mDNS discovery was not attempted.'
            windowsPnpAvailable = $null -ne (Get-Command Get-PnpDevice -ErrorAction SilentlyContinue)
            windowsPnpQuestPicoFound = $false
            windowsPnpDevices = @()
            windowsPnpError = $null
        }
        evidenceRoot = $evidence
        manualChecklist = 'MANUAL_RECORDING_CHECKLIST.txt'
        manualRecordingRequired = $true
        manualItems = @(4..21)
        reproduceCommand = ".\scripts\accept-vr.ps1 -AdbPath <path-to-adb.exe>"
    }
    $run | ConvertTo-Json -Depth 8 |
        Set-Content -LiteralPath (Join-Path $evidence 'vr-acceptance-run.json') -Encoding UTF8
    @"
ChemVR VR acceptance is blocked.

Reason: $Reason
Package: $PackageId
APK: $apk
Evidence root: $evidence

ADB was not available, so device discovery, installation, launch, and logcat
capture were not attempted. Install Android Platform-Tools or pass -AdbPath.

Re-run after restoring adb:
  .\scripts\accept-vr.ps1 -AdbPath <path-to-adb.exe>
"@ | Set-Content -LiteralPath (Join-Path $evidence 'BLOCKED.txt') -Encoding UTF8
    Write-ManualChecklist -ApkHash $apkHash
    Sync-AcceptanceSummary
}

function Write-DeviceFailureEvidence {
    param(
        [Parameter(Mandatory = $true)][string]$Status,
        [Parameter(Mandatory = $true)][string]$Stage,
        [Parameter(Mandatory = $true)][string]$Reason,
        [Parameter(Mandatory = $true)][object]$DeviceInfo,
        [string]$InstallText = '',
        [string]$LaunchText = '',
        [string]$PackagePathText = '',
        [string]$ProcessId = '',
        [string]$LogcatText = ''
    )

    $run = [ordered]@{
        generatedAt = (Get-Date).ToUniversalTime().ToString('O')
        status = $Status
        stage = $Stage
        reason = $Reason
        packageId = $PackageId
        adbPath = $script:adb
        apk = $apk
        apkBytes = (Get-Item -LiteralPath $apk).Length
        apkSha256 = $apkHash
        serial = $Serial
        device = $DeviceInfo
        discoveryDiagnostics = $script:discoveryDiagnostics
        installed = ($InstallText -match '(?i)success')
        launchCommandSucceeded = ($LaunchText -notmatch '(?i)(error|failed|failure)' -and -not [string]::IsNullOrWhiteSpace($LaunchText))
        processId = $ProcessId
        packagePath = $PackagePathText
        evidenceRoot = $evidence
        manualChecklist = 'MANUAL_RECORDING_CHECKLIST.txt'
        manualRecordingRequired = $true
        manualItems = @(4..21)
    }
    $run | ConvertTo-Json -Depth 10 |
        Set-Content -LiteralPath (Join-Path $evidence 'vr-acceptance-run.json') -Encoding UTF8
    $failureText = @"
ChemVR VR acceptance failed after recognizing a Quest/PICO device.

Stage: $Stage
Reason: $Reason
Package: $PackageId
Evidence root: $evidence

Re-run after resolving the stage failure:
  .\scripts\accept-vr.ps1
"@
    $failureText | Set-Content -LiteralPath (Join-Path $evidence 'FAILED.txt') -Encoding UTF8
    if (-not [string]::IsNullOrWhiteSpace($LogcatText)) {
        $LogcatText | Set-Content -LiteralPath (Join-Path $evidence 'logcat.txt') -Encoding UTF8
    }
    Sync-AcceptanceSummary
}

if (-not (Test-Path -LiteralPath $apk -PathType Leaf)) {
    throw "APK not found: $apk"
}
if ($PackageId -ne 'com.chemistrylab.vrlab') {
    throw "The formal ChemVR package id is com.chemistrylab.vrlab, not $PackageId."
}

New-Item -ItemType Directory -Force -Path $evidence | Out-Null
$apkHash = (Get-FileHash -LiteralPath $apk -Algorithm SHA256).Hash
Write-ManualChecklist -ApkHash $apkHash

try {
    $script:adb = Resolve-Adb $AdbPath
}
catch {
    $adbReason = $_.Exception.Message
    Write-AdbUnavailableEvidence -Reason $adbReason
    throw $adbReason
}

Write-Host 'ChemVR VR Device Acceptance' -ForegroundColor Green
Write-Host "ADB: $script:adb"
Write-Host "APK: $apk"
Write-Host "Evidence: $evidence"

$null = Invoke-Adb @('start-server')
$devices = Invoke-Adb @('devices', '-l')
$devices.Text | Set-Content -LiteralPath (Join-Path $evidence 'adb-devices.txt') -Encoding UTF8
$script:discoveryDiagnostics = Get-DeviceDiscoveryDiagnostics
$deviceLines = @(
    $devices.Output |
        ForEach-Object { [string]$_ } |
        Where-Object { $_ -match '^\S+\s+(device|unauthorized|offline)\b' }
)
$authorized = @($deviceLines | Where-Object { $_ -match '^\S+\s+device\b' })

if (-not [string]::IsNullOrWhiteSpace($Serial)) {
    if (-not ($authorized | Where-Object { $_ -match ('^' + [regex]::Escape($Serial) + '\s+device\b') })) {
        Write-BlockedEvidence -Reason "Requested device serial is not authorized: $Serial" -DevicesText $devices.Text
        throw "Requested device serial is not authorized: $Serial`n$($devices.Text)"
    }
} elseif ($authorized.Count -eq 0) {
    Write-BlockedEvidence -Reason 'No authorized Quest/PICO device found.' -DevicesText $devices.Text
    throw "No authorized Quest/PICO device found. Enable developer mode and USB debugging, then retry.`n$($devices.Text)"
} elseif ($authorized.Count -gt 1) {
    Write-BlockedEvidence -Reason 'Multiple authorized devices found; pass -Serial.' -DevicesText $devices.Text
    throw "Multiple authorized devices found. Re-run with -Serial <serial>.`n$($authorized -join "`n")"
} else {
    $Serial = ($authorized[0] -split '\s+')[0]
}

$deviceManufacturer = (Invoke-Adb @('shell', 'getprop', 'ro.product.manufacturer')).Text.Trim()
$deviceModel = (Invoke-Adb @('shell', 'getprop', 'ro.product.model')).Text.Trim()
if (-not (Test-QuestPicoIdentity -Manufacturer $deviceManufacturer -Model $deviceModel)) {
    $identity = "manufacturer='$deviceManufacturer', model='$deviceModel'"
    Write-BlockedEvidence -Reason "Authorized ADB device is not recognized as Quest/PICO: $identity" -DevicesText $devices.Text
    throw "Authorized ADB device is not recognized as Quest/PICO: $identity"
}

$deviceInfo = [ordered]@{
    serial = $Serial
    model = $deviceModel
    manufacturer = $deviceManufacturer
    androidVersion = (Invoke-Adb @('shell', 'getprop', 'ro.build.version.release')).Text.Trim()
    sdk = (Invoke-Adb @('shell', 'getprop', 'ro.build.version.sdk')).Text.Trim()
    adbDevices = $devices.Text
}
$deviceInfo | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $evidence 'device-info.json') -Encoding UTF8

if ($UninstallFirst) {
    $uninstall = Invoke-Adb @('uninstall', $PackageId) -AllowFailure
    $uninstall.Text | Set-Content -LiteralPath (Join-Path $evidence 'uninstall-output.txt') -Encoding UTF8
}

$install = Invoke-Adb @('install', '-r', $apk) -AllowFailure
$install.Text | Set-Content -LiteralPath (Join-Path $evidence 'install-output.txt') -Encoding UTF8
if ($install.ExitCode -ne 0 -or $install.Text -notmatch '(?i)success') {
    Write-DeviceFailureEvidence `
        -Status 'install-failed' `
        -Stage 'install' `
        -Reason "ADB install failed (exit=$($install.ExitCode))." `
        -DeviceInfo $deviceInfo `
        -InstallText $install.Text
    throw "ADB install did not report success. See $(Join-Path $evidence 'install-output.txt')"
}

$null = Invoke-Adb @('logcat', '-c')
$launch = Invoke-Adb @('shell', 'monkey', '-p', $PackageId, '1') -AllowFailure
$launch.Text | Set-Content -LiteralPath (Join-Path $evidence 'launch-output.txt') -Encoding UTF8
Start-Sleep -Seconds ([Math]::Max(1, $LaunchWaitSeconds))

$packagePath = Invoke-Adb @('shell', 'pm', 'path', $PackageId) -AllowFailure
if ($launch.ExitCode -ne 0) {
    $failedLogcat = Invoke-Adb @('logcat', '-d', '-v', 'threadtime') -AllowFailure
    Write-DeviceFailureEvidence `
        -Status 'launch-failed' `
        -Stage 'launch' `
        -Reason "ADB launch failed (exit=$($launch.ExitCode))." `
        -DeviceInfo $deviceInfo `
        -InstallText $install.Text `
        -LaunchText $launch.Text `
        -PackagePathText $packagePath.Text `
        -LogcatText $failedLogcat.Text
    throw "ADB launch failed. See $(Join-Path $evidence 'launch-output.txt')"
}
if ($packagePath.ExitCode -ne 0 -or $packagePath.Text -notmatch 'package:') {
    $failedLogcat = Invoke-Adb @('logcat', '-d', '-v', 'threadtime') -AllowFailure
    Write-DeviceFailureEvidence `
        -Status 'package-not-installed' `
        -Stage 'package-verification' `
        -Reason "Package path was not found after launch (exit=$($packagePath.ExitCode))." `
        -DeviceInfo $deviceInfo `
        -InstallText $install.Text `
        -LaunchText $launch.Text `
        -PackagePathText $packagePath.Text `
        -LogcatText $failedLogcat.Text
    throw "Package is not installed after launch: $PackageId"
}
$pidInfo = Invoke-Adb @('shell', 'pidof', $PackageId) -AllowFailure
$logcat = Invoke-Adb @('logcat', '-d', '-v', 'threadtime') -AllowFailure
$logcat.Text | Set-Content -LiteralPath (Join-Path $evidence 'logcat.txt') -Encoding UTF8

$run = [ordered]@{
    generatedAt = (Get-Date).ToUniversalTime().ToString('O')
    status = 'installed-and-launched'
    packageId = $PackageId
    adbPath = $script:adb
    apk = $apk
    apkBytes = (Get-Item -LiteralPath $apk).Length
    apkSha256 = $apkHash
    serial = $Serial
    device = $deviceInfo
    discoveryDiagnostics = $script:discoveryDiagnostics
    installed = $true
    launchCommandSucceeded = ($launch.ExitCode -eq 0)
    processId = $pidInfo.Text.Trim()
    packagePath = $packagePath.Text.Trim()
    evidenceRoot = $evidence
    manualChecklist = 'MANUAL_RECORDING_CHECKLIST.txt'
    manualRecordingRequired = $true
    manualItems = @(4..21)
}
$run | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $evidence 'vr-acceptance-run.json') -Encoding UTF8

Write-ManualChecklist -DeviceLabel "$($deviceInfo.model) [$Serial]" -ApkHash $apkHash
Sync-AcceptanceSummary

Write-Host 'ADB installation and launch evidence captured.' -ForegroundColor Green
Write-Host "Manual recording checklist: $(Join-Path $evidence 'MANUAL_RECORDING_CHECKLIST.txt')"
