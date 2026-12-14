param(
    [int]$DurationSeconds = 30
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$ffmpeg = 'C:\Program Files\EVCapture\ffmpeg.exe'
$player = Join-Path $root 'Builds\Windows\ChemVR.exe'
$log = Join-Path $root 'Logs\chemvr-continuous-capture.log'
$output = Join-Path $root 'outputs\quarterly_report_2026_q3\ChemVR_本机连续录屏_正式版.mp4'

foreach ($path in @($ffmpeg, $player)) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Required capture file is missing: $path"
    }
}

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $output) | Out-Null
if (Test-Path -LiteralPath $output) {
    Remove-Item -LiteralPath $output -Force
}

$playerArgs = @(
    '-chemvr-capture',
    '-screen-fullscreen', '0',
    '-screen-width', '1600',
    '-screen-height', '900',
    '-logFile', $log
)
$playerProcess = Start-Process -FilePath $player -ArgumentList $playerArgs -WorkingDirectory $root -PassThru

try {
    $windowReady = $false
    for ($i = 0; $i -lt 80; $i++) {
        $playerProcess.Refresh()
        if ($playerProcess.MainWindowHandle -ne 0) {
            $windowReady = $true
            break
        }
        Start-Sleep -Milliseconds 250
    }
    if (-not $windowReady) {
        throw 'ChemVR showcase window did not become visible.'
    }

    # Keep the player in the foreground and start the desktop grab only after
    # its window is visible. This avoids the browser/editor desktop that can
    # appear during the cold-start frame.
    Start-Sleep -Milliseconds 2500
    $ffmpegArgs = @(
        '-y',
        '-hide_banner',
        '-loglevel', 'warning',
        '-f', 'gdigrab',
        '-framerate', '30',
        '-draw_mouse', '1',
        '-video_size', '1600x900',
        '-i', 'desktop',
        '-vf', 'scale=1280:720:flags=lanczos',
        '-c:v', 'libx264',
        '-preset', 'veryfast',
        '-crf', '18',
        '-pix_fmt', 'yuv420p',
        '-movflags', '+faststart',
        '-metadata', 'title=ChemVR 本机连续运行录屏',
        '-metadata', 'comment=ChemVR Windows窗口连续运行展示，不等同于 Quest/PICO 真机录屏',
        $output
    )
    $captureInfo = [Diagnostics.ProcessStartInfo]::new()
    $captureInfo.FileName = $ffmpeg
    $captureInfo.WorkingDirectory = $root
    $captureInfo.UseShellExecute = $false
    $captureInfo.CreateNoWindow = $true
    $captureInfo.RedirectStandardInput = $true
    foreach ($arg in $ffmpegArgs) {
        [void]$captureInfo.ArgumentList.Add($arg)
    }
    $capture = [Diagnostics.Process]::new()
    $capture.StartInfo = $captureInfo
    if (-not $capture.Start()) {
        throw 'Unable to start ffmpeg window capture.'
    }

    if (-not $playerProcess.WaitForExit(45000)) {
        Stop-Process -Id $playerProcess.Id -Force -ErrorAction SilentlyContinue
        throw 'ChemVR showcase capture exceeded 45 seconds.'
    }
    if ($null -ne $capture -and -not $capture.HasExited) {
        # Ask ffmpeg to finalize the MP4 cleanly at the exact end of the
        # player-side showcase instead of recording the desktop after exit.
        [void]$capture.StandardInput.WriteLine('q')
        $capture.StandardInput.Close()
        $capture.WaitForExit(10000)
    }
}
finally {
    if ($null -ne $capture -and -not $capture.HasExited) {
        $capture.WaitForExit(($DurationSeconds + 10) * 1000)
    }
    if ($null -ne $capture -and -not $capture.HasExited) {
        Stop-Process -Id $capture.Id -Force -ErrorAction SilentlyContinue
    }
    if ($null -ne $capture) {
        $capture.Dispose()
    }
}

if (-not (Test-Path -LiteralPath $output)) {
    throw "Continuous recording was not created: $output"
}

$recording = Get-Item -LiteralPath $output
Write-Host "Continuous recording: $($recording.FullName)"
Write-Host "Bytes: $($recording.Length)"
Write-Host "Player exit code: $($playerProcess.ExitCode)"
