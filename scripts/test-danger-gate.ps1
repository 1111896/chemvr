param(
    [string]$EditorPath = 'D:\tuanjie\2022.3.62t17\Editor\Tuanjie.exe',
    [string]$ProjectPath = (Split-Path -Parent $PSScriptRoot),
    [string]$LogPath,
    [ValidateRange(1, 30)]
    [int]$TimeoutMinutes = 10
)

$ErrorActionPreference = 'Stop'
$ProjectPath = [System.IO.Path]::GetFullPath($ProjectPath)
if ([string]::IsNullOrWhiteSpace($LogPath)) {
    $LogPath = Join-Path $ProjectPath ('Logs\danger-gate-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
}
$LogPath = [System.IO.Path]::GetFullPath($LogPath)
if (-not (Test-Path -LiteralPath $EditorPath -PathType Leaf)) {
    throw "Editor not found: $EditorPath"
}
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $LogPath) | Out-Null

$startInfo = [System.Diagnostics.ProcessStartInfo]::new()
$startInfo.FileName = $EditorPath
$startInfo.Arguments = "-batchmode -nographics -quit -projectPath `"$ProjectPath`" -executeMethod ChemistryLab.EditorTools.ChemVRDangerGateSelfTest.SelfTest -logFile `"$LogPath`""
$startInfo.WorkingDirectory = $ProjectPath
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
$startInfo.WindowStyle = [System.Diagnostics.ProcessWindowStyle]::Hidden
$process = [System.Diagnostics.Process]::new()
$process.StartInfo = $startInfo
$startedAt = [DateTime]::UtcNow
try {
    [void]$process.Start()
    $deadline = [DateTime]::UtcNow.AddMinutes($TimeoutMinutes)
    while (-not $process.WaitForExit(1000)) {
        if ([DateTime]::UtcNow -ge $deadline) {
            $process.Kill()
            $process.WaitForExit()
            throw "Danger gate check timed out. Log: $LogPath"
        }
    }
    $exitCode = $process.ExitCode
}
finally {
    $process.Dispose()
}

if (-not (Test-Path -LiteralPath $LogPath -PathType Leaf)) {
    throw "No editor log (exit=$exitCode)."
}
if ((Get-Item -LiteralPath $LogPath).LastWriteTimeUtc -lt $startedAt.AddSeconds(-2)) {
    throw "Editor log is stale: $LogPath"
}
$content = Get-Content -LiteralPath $LogPath -Encoding UTF8 -Raw
$content -split '\r?\n' | Where-Object { $_ -match '\[ChemVR\]\[DangerGate\]' } | Write-Output
$summary = [regex]::Match($content, '\[ChemVR\]\[DangerGate\] SUMMARY total=(\d+) failed=(\d+)')
$hasError = $content -match 'error CS|Crash!!!|Fatal Error|\[ChemVR\]\[DangerGate\] FAIL'
if ($exitCode -ne 0 -or -not $summary.Success -or [int]$summary.Groups[2].Value -ne 0 -or $hasError) {
    throw "Danger gate check failed (exit=$exitCode). Log: $LogPath"
}
Write-Output "Danger gate check passed. Log: $LogPath"
