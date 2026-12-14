param(
    [int]$DurationSeconds = 21,
    [int]$Width = 1600,
    [int]$Height = 900
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$ffmpeg = "C:\Program Files\EVCapture\ffmpeg.exe"
$player = Join-Path $root "Builds\Windows\ChemVR.exe"
$log = Join-Path $root "Logs\chemvr-continuous-record.log"
$out = Join-Path $root "outputs\quarterly_report_2026_q3\ChemVR_本机连续录屏_正式版.mp4"

if (-not (Test-Path -LiteralPath $ffmpeg -PathType Leaf)) {
    throw "ffmpeg not found: $ffmpeg"
}
if (-not (Test-Path -LiteralPath $player -PathType Leaf)) {
    throw "Windows player not found: $player"
}
if ($DurationSeconds -lt 10) {
    throw "DurationSeconds must be at least 10 seconds."
}

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $out) | Out-Null
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $log) | Out-Null
if (Test-Path -LiteralPath $out -PathType Leaf) {
    Remove-Item -LiteralPath $out -Force
}

# Fullscreen mode owns the complete 1707x1067 desktop. Crop the 16:10
# letterbox and scale the recorded mirror to a portable 1280x720 deliverable.
$playerArgs = @(
    "-screen-fullscreen", "1",
    "-screen-width", "$Width",
    "-screen-height", "$Height",
    "-chemvr-capture",
    "-logFile", ('"' + $log + '"')
)
$playerProcess = Start-Process -FilePath $player -ArgumentList $playerArgs `
    -WorkingDirectory (Split-Path -Parent $player) -PassThru
Start-Sleep -Seconds 1

$cropHeight = [int]([math]::Round(2560 * 9 / 16))
$cropTop = [int]([math]::Round((1600 - $cropHeight) / 2))
$filter = "crop=2560:${cropHeight}:0:${cropTop},scale=1280:720:flags=lanczos,format=yuv420p"
$ffmpegArgs = '-y -hide_banner -loglevel error -f gdigrab -framerate 30 -draw_mouse 0 ' +
    '-i desktop -t ' + $DurationSeconds + ' -vf "' + $filter + '" ' +
    '-c:v libx264 -preset slow -crf 19 -movflags +faststart ' +
    '-metadata "title=ChemVR 本机连续运行展示（Windows桌面镜像）" ' +
    '-metadata "comment=本机 Windows 展示程序连续桌面捕获；不等同于 Quest/PICO 真机录屏" ' +
    '"' + $out + '"'
$recorder = Start-Process -FilePath $ffmpeg -ArgumentList $ffmpegArgs `
    -WorkingDirectory $root -WindowStyle Hidden -PassThru

$recorder.WaitForExit()
if (-not $playerProcess.HasExited) {
    $playerProcess.WaitForExit(5000) | Out-Null
}
if ($recorder.ExitCode -ne 0) {
    throw "ffmpeg exited with code $($recorder.ExitCode)."
}
if (-not (Test-Path -LiteralPath $out -PathType Leaf)) {
    throw "Capture did not produce an output video: $out"
}

$item = Get-Item -LiteralPath $out
Write-Output "VIDEO=$($item.FullName)"
Write-Output "BYTES=$($item.Length)"
Write-Output "PLAYER_EXIT=$($playerProcess.ExitCode)"
