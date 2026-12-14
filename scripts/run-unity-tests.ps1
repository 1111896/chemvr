# ChemVR VR-side batch self-checks.
# The Tuanjie editor logs each stage under Logs/unity-batch.
param(
    [string]$EditorPath,
    [string]$ProjectPath = (Split-Path -Parent $PSScriptRoot),
    [ValidateRange(1, 60)]
    [int]$TimeoutMinutes = 10
)

$ErrorActionPreference = "Stop"
$ProjectPath = [System.IO.Path]::GetFullPath($ProjectPath)

if ([string]::IsNullOrWhiteSpace($EditorPath)) {
    $installRoot = 'D:\tuanjie'
    $EditorPath = if (Test-Path -LiteralPath $installRoot -PathType Container) {
        Get-ChildItem -LiteralPath $installRoot -Directory |
            Sort-Object Name -Descending |
            ForEach-Object {
                $candidate = Join-Path $_.FullName 'Editor\Tuanjie.exe'
                if (Test-Path -LiteralPath $candidate -PathType Leaf) { $candidate }
            } |
            Select-Object -First 1
    } else {
        $null
    }
}

if ([string]::IsNullOrWhiteSpace($EditorPath)) {
    throw 'Tuanjie editor not found. Pass -EditorPath "D:\path\to\Editor\Tuanjie.exe".'
}
$EditorPath = [System.IO.Path]::GetFullPath($EditorPath)
$LogDirectory = Join-Path $ProjectPath 'Logs\unity-batch'
New-Item -ItemType Directory -Force -Path $LogDirectory | Out-Null

if (-not (Test-Path -LiteralPath $ProjectPath -PathType Container)) {
    throw "Unity project directory not found: $ProjectPath"
}
if (-not (Test-Path -LiteralPath $EditorPath -PathType Leaf)) {
    throw "Tuanjie editor not found: $EditorPath"
}

function Run-Batch([string]$label, [string]$method) {
    $logPath = Join-Path $LogDirectory ("$label-$runId.log")
    $repro = "powershell -ExecutionPolicy Bypass -File .\scripts\run-unity-tests.ps1 -EditorPath `"$EditorPath`" -ProjectPath `"$ProjectPath`""
    $arguments = "-batchmode -quit -projectPath `"$ProjectPath`" -executeMethod $method -logFile `"$logPath`""
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $EditorPath
    $startInfo.Arguments = $arguments
    $startInfo.WorkingDirectory = $ProjectPath
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true

    Write-Host "===== $label ====="
    Write-Host "Log: $logPath"
    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    $startedAt = [DateTime]::UtcNow
    try {
        [void]$process.Start()
        $deadline = (Get-Date).AddMinutes($TimeoutMinutes)
        while (-not $process.WaitForExit(1000)) {
            if ((Get-Date) -ge $deadline) {
                try { $process.Kill() } catch {}
                $process.WaitForExit()
                throw "$label timed out after $TimeoutMinutes minute(s). Log: $logPath. Reproduce: $repro"
            }
        }
        $exitCode = $process.ExitCode
    }
    finally {
        $process.Dispose()
    }

    if (-not (Test-Path -LiteralPath $logPath -PathType Leaf)) {
        throw "$label produced no editor log (exit=$exitCode). Reproduce: $repro"
    }
    $logItem = Get-Item -LiteralPath $logPath
    if ($logItem.LastWriteTimeUtc -lt $startedAt.AddSeconds(-2)) {
        throw "$label log is stale: $logPath"
    }

    $content = Get-Content -LiteralPath $logPath -Encoding UTF8 -Raw
    $successMarker = $content -match "Exiting batchmode successfully now|Exiting batchmode successfully|全部通过"
    $failureMarker = $content -match "Fatal Error|Crash!!!|ScriptCompilation[^\r\n]*(failed|error)|error CS|未通过|构建失败|Tundra build failed|Exception"
    if ($exitCode -eq 0 -and $successMarker -and -not $failureMarker) {
        Write-Host "$label passed (exit=$exitCode)." -ForegroundColor Green
        return
    }

    Write-Host "$label failed (exit=$exitCode; successMarker=$successMarker; failureMarker=$failureMarker)." -ForegroundColor Red
    Write-Host "Reproduce: $repro" -ForegroundColor Yellow
    Write-Host "Log: $logPath" -ForegroundColor Yellow
    Get-Content -LiteralPath $logPath -Encoding UTF8 | Select-Object -Last 20
    throw "Unity batch self-check failed: $label"
}

$runId = (Get-Date).ToUniversalTime().ToString('yyyyMMdd-HHmmss')
$checks = @(
    @('chemvr-selftest-editmode', 'ChemistryLab.EditorTools.ChemVRPourSetup.SelfTest'),
    @('chemvr-valid-pour', 'ChemistryLab.EditorTools.ChemVRPourSetup.RequireValid'),
    @('chemvr-valid-audio', 'ChemistryLab.EditorTools.ChemVRAudioSetup.RequireValid'),
    @('chemvr-valid-shader', 'ChemistryLab.EditorTools.ChemVRShaderSetup.RequireValid'),
    @('chemvr-valid-hands', 'ChemistryLab.EditorTools.ChemVRHandsSetup.RequireValid'),
    @('chemvr-valid-content', 'ChemistryLab.EditorTools.ChemVRContentSetup.RequireValid'),
    @('chemvr-valid-t9', 'ChemistryLab.EditorTools.ChemVRContentSetup.RequireT9'),
    @('chemvr-valid-stations', 'ChemistryLab.EditorTools.ChemVRLabStationsSetup.RequireValid')
)

foreach ($check in $checks) {
    Run-Batch -label $check[0] -method $check[1]
}

Write-Host "Unity batch self-checks passed. Logs: $LogDirectory" -ForegroundColor Green
