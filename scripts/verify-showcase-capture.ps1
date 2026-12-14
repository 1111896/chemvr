# Verifies the player-side evidence produced by -chemvr-capture.
# It is read-only: no screenshots or manifests are changed by this script.
param(
    [string]$CaptureDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'Builds\Windows\CaptureEvidence')
)

$ErrorActionPreference = 'Stop'
$capturePath = [System.IO.Path]::GetFullPath($CaptureDirectory)
$expectedFiles = @(
    '01_safe_path.png',
    '02_ai_intercept.png',
    '03_simulated_consequence.png',
    '04_ai_question_answer.png',
    '05_learning_analytics.png'
)

function Fail {
    param([string]$Message)
    Write-Host "FAIL: $Message" -ForegroundColor Red
    exit 1
}

function Get-PngMetadata {
    param([string]$Path)

    $stream = [System.IO.File]::OpenRead($Path)
    try {
        $header = New-Object byte[] 24
        $read = $stream.Read($header, 0, $header.Length)
    }
    finally {
        $stream.Dispose()
    }

    if ($read -ne 24) { throw "PNG header is truncated: $Path" }
    $signature = @(137, 80, 78, 71, 13, 10, 26, 10)
    for ($i = 0; $i -lt $signature.Length; $i++) {
        if ($header[$i] -ne $signature[$i]) { throw "Not a PNG file: $Path" }
    }
    if ([Text.Encoding]::ASCII.GetString($header, 12, 4) -ne 'IHDR') {
        throw "PNG does not contain an IHDR header: $Path"
    }

    [PSCustomObject]@{
        Width = ([int]$header[16] -shl 24) -bor ([int]$header[17] -shl 16) -bor ([int]$header[18] -shl 8) -bor [int]$header[19]
        Height = ([int]$header[20] -shl 24) -bor ([int]$header[21] -shl 16) -bor ([int]$header[22] -shl 8) -bor [int]$header[23]
    }
}

if (-not (Test-Path -LiteralPath $capturePath -PathType Container)) {
    Fail "Capture directory does not exist: $capturePath"
}

$manifestPath = Join-Path $capturePath 'capture-manifest.txt'
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
    Fail "capture-manifest.txt is missing: $manifestPath"
}

$manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8
if ($manifest -notmatch '(?m)^Result=COMPLETED\r?$') {
    Fail 'Capture manifest does not report COMPLETED.'
}
if ($manifest -notmatch '(?m)^StartedUTC=(.+)\r?$') {
    Fail 'Capture manifest does not contain StartedUTC.'
}
$startedUtc = [DateTime]::Parse($Matches[1]).ToUniversalTime()
# NTFS timestamps can be rounded slightly earlier than the capture start
# instant. Keep the same small tolerance used by the runtime probe.
$freshnessFloor = $startedUtc.AddSeconds(-5)
if ($manifest -notmatch '(?m)^Screenshots=(\d+)\r?$') {
    Fail 'Capture manifest does not contain Screenshots.'
}
if ([int]$Matches[1] -ne $expectedFiles.Count) {
    Fail "Capture manifest reports $($Matches[1]) screenshots; expected $($expectedFiles.Count)."
}
if ($manifest -notmatch '(?m)^RuntimeErrors=(\d+)\r?$') {
    Fail 'Capture manifest does not contain RuntimeErrors.'
}
if ([int]$Matches[1] -ne 0) {
    Fail "Capture manifest reports $($Matches[1]) runtime error(s)."
}
if ($manifest -notmatch '(?m)^AverageFPS=([0-9]+(?:\.[0-9]+)?)\r?$') {
    Fail 'Capture manifest does not contain AverageFPS.'
}
$averageFps = 0.0
if (-not [double]::TryParse($Matches[1], [Globalization.NumberStyles]::Float,
        [Globalization.CultureInfo]::InvariantCulture, [ref]$averageFps)) {
    Fail 'Capture manifest contains an invalid AverageFPS value.'
}
if ($averageFps -lt 25.0) {
    Fail "Capture average frame rate is too low ($averageFps FPS); target at least 25 FPS."
}
if ($manifest -notmatch '(?m)^EvidenceRecords=(\d+)\r?$') {
    Fail 'Capture manifest does not contain EvidenceRecords.'
}
if ([int]$Matches[1] -ne $expectedFiles.Count) {
    Fail "Capture manifest reports $($Matches[1]) evidence record(s); expected $($expectedFiles.Count)."
}

$results = @()
foreach ($fileName in $expectedFiles) {
    $path = Join-Path $capturePath $fileName
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        Fail "Expected evidence frame is missing: $fileName"
    }

    $item = Get-Item -LiteralPath $path
    if ($item.Length -lt 1024) { Fail "Evidence frame is too small: $fileName" }
    if ($item.LastWriteTimeUtc -lt $freshnessFloor) {
        Fail "Evidence frame predates this capture run: $fileName"
    }

    try {
        $png = Get-PngMetadata $path
    }
    catch {
        Fail $_.Exception.Message
    }
    if ($png.Width -lt 1280 -or $png.Height -lt 720) {
        Fail "Evidence frame has an unusable resolution ($($png.Width)x$($png.Height)): $fileName"
    }

    $results += [PSCustomObject]@{
        Frame = $fileName
        Resolution = "$($png.Width)x$($png.Height)"
        SizeKB = [Math]::Round($item.Length / 1KB, 1)
        Written = $item.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')
    }
}

Write-Host 'ChemVR showcase evidence: OK' -ForegroundColor Green
Write-Host "Directory: $capturePath"
Write-Host "Started UTC: $($startedUtc.ToString('O'))"
Write-Host "Average FPS: $averageFps"
$results | Format-Table -AutoSize
