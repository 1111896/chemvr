# ChemVR Quest/PICO Android APK build helper.
# Requires Unity 2022.3 LTS with Android Build Support and a valid license.
param(
    [string]$UnityPath,
    [string]$ProjectPath = (Split-Path -Parent $PSScriptRoot),
    [switch]$ValidateOnly
)

$ErrorActionPreference = 'Stop'
$projectPath = [System.IO.Path]::GetFullPath($ProjectPath)

function Resolve-TuanjieEditor {
    param([string]$RequestedPath)

    if (-not [string]::IsNullOrWhiteSpace($RequestedPath)) {
        return [System.IO.Path]::GetFullPath($RequestedPath)
    }

    $preferred = 'D:\tuanjie\2022.3.62t15\Editor\Tuanjie.exe'
    if (Test-Path -LiteralPath $preferred) {
        return $preferred
    }

    $installRoot = 'D:\tuanjie'
    if (Test-Path -LiteralPath $installRoot) {
        $candidate = Get-ChildItem -LiteralPath $installRoot -Directory |
            Sort-Object Name -Descending |
            ForEach-Object {
                $editor = Join-Path $_.FullName 'Editor\Tuanjie.exe'
                if (Test-Path -LiteralPath $editor) { $editor }
            } |
            Select-Object -First 1
        if ($null -ne $candidate) {
            return $candidate
        }
    }

    throw 'Tuanjie editor was not found. Pass -UnityPath "D:\path\to\Editor\Tuanjie.exe".'
}

$unityPath = Resolve-TuanjieEditor $UnityPath
$unityEditorDir = Split-Path -Parent $unityPath
$androidSupportDir = Join-Path $unityEditorDir 'Data\PlaybackEngines\AndroidPlayer'

if (-not (Test-Path -LiteralPath $unityPath)) {
    throw "Tuanjie editor not found: $unityPath"
}

if (-not (Test-Path -LiteralPath $androidSupportDir)) {
    Write-Error "请先补装 Android Build Support（包含 SDK、NDK、OpenJDK）：$androidSupportDir"
    exit 1
}

Write-Host 'ChemVR Android APK Build' -ForegroundColor Green
Write-Host "Tuanjie: $unityPath"
Write-Host "Project: $projectPath"
Write-Host ''
Write-Host "Android support: $androidSupportDir"
Write-Host 'Running Tuanjie batch mode. This can take several minutes.' -ForegroundColor Cyan

$log = Join-Path $env:TEMP 'chemvr-unity-build.log'
$method = if ($ValidateOnly) { 'ChemistryLab.EditorTools.QuestBuildValidator.RequireValid' } else { 'ChemistryLab.EditorTools.ChemVRAndroidBuilder.BuildApk' }
$argLine = "-batchmode -nographics -quit -projectPath `"$projectPath`" -executeMethod $method -logFile `"$log`""
$process = Start-Process -FilePath $unityPath -ArgumentList $argLine -PassThru -NoNewWindow
$deadline = (Get-Date).AddMinutes(60)
while ((Get-Date) -lt $deadline) {
    if (-not (Get-Process -Id $process.Id -ErrorAction SilentlyContinue)) { break }
    Start-Sleep -Seconds 5
}
if (Get-Process -Id $process.Id -ErrorAction SilentlyContinue) {
    Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
    Write-Error "Tuanjie batch mode 超时，日志：$log"
    exit 1
}

$content = if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Encoding UTF8 -Raw } else { '' }
$failed = $content -match 'error CS|ScriptCompilation|未通过|Exception|构建失败|return code 1'
$succeeded = $content -match 'Exiting batchmode successfully|全部通过|构建成功'
if ($failed -or -not $succeeded) {
    Write-Host "Tuanjie batch mode failed. See $log" -ForegroundColor Red
    if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Encoding UTF8 | Select-Object -Last 30 }
    exit 1
}

if ($ValidateOnly) {
    Write-Host 'Quest 配置校验完成。' -ForegroundColor Green
} else {
    Write-Host 'Build completed. Check Builds\ChemVR.apk (或 D:\ChemVRBuild\Builds\ChemVR.apk).' -ForegroundColor Green
}
