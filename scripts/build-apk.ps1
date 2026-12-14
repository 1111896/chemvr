# ChemVR Quest/PICO Android APK build helper.
# Requires Unity 2022.3 LTS with Android Build Support and a valid license.
param(
    [string]$UnityPath,
    [string]$ProjectPath = (Split-Path -Parent $PSScriptRoot),
    [switch]$ValidateOnly
)

$ErrorActionPreference = 'Stop'
$projectPath = [System.IO.Path]::GetFullPath($ProjectPath)
$canonicalPackageId = 'com.chemistrylab.vrlab'

function Resolve-TuanjieEditor {
    param([string]$RequestedPath)

    if (-not [string]::IsNullOrWhiteSpace($RequestedPath)) {
        $requested = [System.IO.Path]::GetFullPath($RequestedPath)
        if (-not (Test-Path -LiteralPath $requested -PathType Leaf)) {
            throw "Tuanjie editor not found: $requested"
        }
        return $requested
    }

    $installRoot = 'D:\tuanjie'
    if (Test-Path -LiteralPath $installRoot) {
        $candidates = Get-ChildItem -LiteralPath $installRoot -Directory |
            Sort-Object Name -Descending |
            ForEach-Object {
                $editor = Join-Path $_.FullName 'Editor\Tuanjie.exe'
                if (Test-Path -LiteralPath $editor) { $editor }
            }
        $candidate = if ($ValidateOnly) {
            $candidates | Select-Object -First 1
        } else {
            $candidates |
                Where-Object {
                    Test-Path -LiteralPath (Join-Path (Split-Path -Parent $_) 'Data\PlaybackEngines\AndroidPlayer') -PathType Container
                } |
                Select-Object -First 1
        }
        if ($null -ne $candidate) {
            return [System.IO.Path]::GetFullPath($candidate)
        }
    }

    throw 'Tuanjie editor was not found. Pass -UnityPath "D:\path\to\Editor\Tuanjie.exe".'
}

function Resolve-Aapt {
    param([Parameter(Mandatory = $true)][string]$AndroidSupportDir)

    $buildTools = Join-Path $AndroidSupportDir 'SDK\build-tools'
    if (-not (Test-Path -LiteralPath $buildTools)) {
        throw "Android build-tools directory not found: $buildTools"
    }

    $candidate = Get-ChildItem -LiteralPath $buildTools -Directory |
        Sort-Object Name -Descending |
        ForEach-Object {
            $aapt = Join-Path $_.FullName 'aapt.exe'
            if (Test-Path -LiteralPath $aapt) { $aapt }
        } |
        Select-Object -First 1
    if ($null -eq $candidate) {
        throw "aapt.exe was not found under $buildTools"
    }
    return $candidate
}

$unityPath = Resolve-TuanjieEditor $UnityPath
$unityEditorDir = Split-Path -Parent $unityPath
$androidSupportDir = Join-Path $unityEditorDir 'Data\PlaybackEngines\AndroidPlayer'

if (-not (Test-Path -LiteralPath $unityPath)) {
    throw "Tuanjie editor not found: $unityPath"
}

    if (-not $ValidateOnly -and -not (Test-Path -LiteralPath $androidSupportDir)) {
    Write-Error "请先补装 Android Build Support（包含 SDK、NDK、OpenJDK）：$androidSupportDir"
    exit 1
}

Write-Host 'ChemVR Android APK Build' -ForegroundColor Green
Write-Host "Tuanjie: $unityPath"
Write-Host "Project: $projectPath"
Write-Host ''
Write-Host "Android support: $androidSupportDir"
Write-Host 'Running Tuanjie batch mode. This can take several minutes.' -ForegroundColor Cyan

$logDir = Join-Path $projectPath 'Logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$log = Join-Path $logDir 'chemvr-unity-build.log'
$method = if ($ValidateOnly) { 'ChemistryLab.EditorTools.QuestBuildValidator.RequireValid' } else { 'ChemistryLab.EditorTools.ChemVRAndroidBuilder.BuildApk' }
$apkPath = Join-Path $projectPath 'Builds\ChemVR.apk'
$buildStartedAt = [DateTime]::UtcNow
$reproCommand = ".\scripts\build-apk.ps1 -UnityPath `"$unityPath`""
$buildArguments = @(
    '-batchmode',
    '-nographics',
    '-quit',
    '-projectPath', $projectPath,
    '-executeMethod', $method,
    '-logFile', $log
)
$startInfo = [System.Diagnostics.ProcessStartInfo]::new()
$startInfo.FileName = $unityPath
$startInfo.WorkingDirectory = $projectPath
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
foreach ($argument in $buildArguments) {
    [void]$startInfo.ArgumentList.Add($argument)
}
$process = [System.Diagnostics.Process]::new()
$process.StartInfo = $startInfo
[void]$process.Start()
$deadline = (Get-Date).AddMinutes(60)
while ((Get-Date) -lt $deadline) {
    if ($process.HasExited) { break }
    Start-Sleep -Seconds 5
}
if (-not $process.HasExited) {
    try { $process.Kill() } catch {}
    Write-Error "Tuanjie batch mode 超时，日志：$log"
    Write-Host "Reproduce: $reproCommand" -ForegroundColor Yellow
    exit 1
}

$exitCode = $process.ExitCode
$process.Dispose()
$content = if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Encoding UTF8 -Raw } else { '' }
$failed = (
    $content -match '(?im)^\s*error CS\d+' -or
    $content -match '(?im)^\s*(?:ScriptCompilation|构建)\b.*(?:failed|failure|error|失败)' -or
    $content -match '(?im)^\s*(?:Unhandled Exception|Exception:|异常：)' -or
    $content -match '(?im)^\s*return code 1\b' -or
    $content -match '(?im)^\s*.*构建失败' -or
    $content -match '(?im)Build Finished,\s*Result:\s*Failure'
)
$succeeded = $content -match 'Exiting batchmode successfully|全部通过|构建成功|Build Finished,\s*Result:\s*Succeeded'
if ($exitCode -ne 0 -or $failed -or -not $succeeded) {
    Write-Host "Tuanjie batch mode failed. See $log" -ForegroundColor Red
    Write-Host "ExitCode=$exitCode"
    if (Test-Path -LiteralPath $log) {
        Get-Content -LiteralPath $log -Encoding UTF8 | Select-Object -Last 30
    } else {
        Write-Host "Log file was not created: $log" -ForegroundColor Yellow
    }
    Write-Host "Reproduce: $reproCommand" -ForegroundColor Yellow
    exit 1
}

if ($ValidateOnly) {
    Write-Host 'Quest 配置校验完成（此模式不要求安装 Android Build Support）。' -ForegroundColor Green
} else {
    if (-not (Test-Path -LiteralPath $apkPath)) {
        throw "Build reported success but the APK is missing: $apkPath"
    }

    $apk = Get-Item -LiteralPath $apkPath
    if ($apk.LastWriteTimeUtc -le $buildStartedAt) {
        throw "Build reported success but the APK is stale: $apkPath"
    }

    $aapt = Resolve-Aapt $androidSupportDir
    $badging = @(& $aapt dump badging $apkPath 2>&1)
    if ($LASTEXITCODE -ne 0) {
        throw "aapt could not inspect the APK: $apkPath"
    }
    $badgingText = $badging -join "`n"
    if ($badgingText -notmatch "package:\s+name='$([regex]::Escape($canonicalPackageId))'") {
        throw "APK package id is not $canonicalPackageId."
    }
    if ($badgingText -notmatch "native-code:.*'arm64-v8a'") {
        throw 'APK does not advertise the required arm64-v8a native code.'
    }
    if ($badgingText -notmatch "sdkVersion:'29'") {
        throw 'APK min SDK is not API 29.'
    }
    if ($badgingText -notmatch "targetSdkVersion:'34'") {
        throw 'APK target SDK is not API 34.'
    }

    $permissions = @(& $aapt dump permissions $apkPath 2>&1)
    if ($LASTEXITCODE -ne 0) {
        throw "aapt could not inspect APK permissions: $apkPath"
    }
    $permissionsText = $permissions -join "`n"
    foreach ($permission in @(
        'org.khronos.openxr.permission.OPENXR',
        'org.khronos.openxr.permission.OPENXR_SYSTEM'
    )) {
        if ($permissionsText -notmatch [regex]::Escape($permission)) {
            throw "APK is missing required OpenXR permission: $permission"
        }
    }

    $sha256 = (Get-FileHash -LiteralPath $apkPath -Algorithm SHA256).Hash
    Write-Host "PackageId=$canonicalPackageId"
    Write-Host 'Architecture=arm64-v8a'
    Write-Host 'MinSdk=29'
    Write-Host 'TargetSdk=34'
    Write-Host 'OpenXRPermissions=verified'
    Write-Host "SHA256=$sha256"
    $apk | Select-Object FullName, Length, LastWriteTimeUtc
    Write-Host "Build completed: $apkPath" -ForegroundColor Green
}
