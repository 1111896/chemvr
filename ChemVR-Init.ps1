param(
    [ValidateSet('run', 'capture', 'verify', 'rebuild', 'configure', 'status')]
    [string]$Action = 'run',
    [string]$ConfigPath = (Join-Path $PSScriptRoot 'chemvr-launch.json')
)

$ErrorActionPreference = 'Stop'
$root = [System.IO.Path]::GetFullPath($PSScriptRoot)
$buildScript = Join-Path $root 'scripts\build-windows.ps1'
$verifyScript = Join-Path $root 'scripts\verify-showcase-capture.ps1'
$mainScene = Join-Path $root 'Assets\Scenes\ChemVRMain.unity'
$setupLog = Join-Path $root 'Logs\chemvr-scene-setup.log'
$captureLog = Join-Path $root 'Logs\chemvr-capture-latest.log'

function Write-Step {
    param([string]$Message)
    Write-Host ''
    Write-Host ('== {0} ==' -f $Message) -ForegroundColor Cyan
}

function Resolve-ProjectPath {
    param([Parameter(Mandatory = $true)][string]$Path)
    if ([System.IO.Path]::IsPathRooted($Path)) {
        return [System.IO.Path]::GetFullPath($Path)
    }
    return [System.IO.Path]::GetFullPath((Join-Path $root $Path))
}

function Read-LaunchConfig {
    param([Parameter(Mandatory = $true)][string]$Path)

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Config file not found: $Path"
    }

    try {
        $config = Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    catch {
        throw "Config file is not valid JSON: $Path. $($_.Exception.Message)"
    }

    $required = @(
        'tuanjiePath',
        'buildPath',
        'captureDirectory',
        'width',
        'height',
        'captureTimeoutSeconds',
        'buildStrategy',
        'openEvidenceAfterCapture'
    )
    foreach ($key in $required) {
        if ($null -eq $config.PSObject.Properties[$key]) {
            throw "Missing config value: $key. Edit $Path and add it."
        }
        if ($config.$key -is [string] -and [string]::IsNullOrWhiteSpace([string]$config.$key)) {
            throw "Config value is empty: $key"
        }
    }

    if ([int]$config.width -lt 640 -or [int]$config.height -lt 360) {
        throw 'Config width and height must be at least 640x360.'
    }
    if ([int]$config.captureTimeoutSeconds -lt 30) {
        throw 'Config captureTimeoutSeconds must be at least 30.'
    }
    if ([string]$config.buildStrategy -notin @('smart', 'always', 'never')) {
        throw 'Config buildStrategy must be smart, always, or never.'
    }

    return $config
}

function Get-BuildState {
    param(
        [Parameter(Mandatory = $true)][string]$BuildPath,
        [Parameter(Mandatory = $true)][string]$Strategy
    )

    if ($Strategy -eq 'always') {
        return [PSCustomObject]@{ IsStale = $true; Reason = 'buildStrategy is always'; BuildUtc = $null; LatestInput = $null }
    }
    if (-not (Test-Path -LiteralPath $BuildPath -PathType Leaf)) {
        return [PSCustomObject]@{ IsStale = $true; Reason = 'Windows build is missing'; BuildUtc = $null; LatestInput = $null }
    }

    $receiptPath = $BuildPath + '.build-info.txt'
    if (-not (Test-Path -LiteralPath $receiptPath -PathType Leaf)) {
        return [PSCustomObject]@{ IsStale = $true; Reason = 'Build receipt is missing'; BuildUtc = $null; LatestInput = $null }
    }

    $dataDirectory = Join-Path (Split-Path -Parent $BuildPath) (([System.IO.Path]::GetFileNameWithoutExtension($BuildPath)) + '_Data')
    $assemblyPath = Join-Path $dataDirectory 'Managed\Assembly-CSharp.dll'
    if (-not (Test-Path -LiteralPath $assemblyPath -PathType Leaf)) {
        return [PSCustomObject]@{ IsStale = $true; Reason = 'Assembly-CSharp.dll is missing from the player'; BuildUtc = $null; LatestInput = $null }
    }

    $receipt = Get-Content -LiteralPath $receiptPath -Raw -Encoding UTF8
    if ($receipt -notmatch '(?m)^Result=Succeeded\r?$') {
        return [PSCustomObject]@{ IsStale = $true; Reason = 'Build receipt does not report success'; BuildUtc = $null; LatestInput = $null }
    }
    if ($receipt -notmatch '(?m)^UTC=(.+)\r?$') {
        return [PSCustomObject]@{ IsStale = $true; Reason = 'Build receipt has no UTC timestamp'; BuildUtc = $null; LatestInput = $null }
    }

    try {
        $receiptUtc = [DateTime]::Parse($Matches[1]).ToUniversalTime()
    }
    catch {
        return [PSCustomObject]@{ IsStale = $true; Reason = 'Build receipt UTC timestamp is invalid'; BuildUtc = $null; LatestInput = $null }
    }

    if ($receipt -notmatch '(?m)^AssemblyCSharpUtc=(.+)\r?$') {
        return [PSCustomObject]@{ IsStale = $true; Reason = 'Build receipt has no AssemblyCSharpUtc timestamp'; BuildUtc = $null; LatestInput = $null }
    }
    try {
        $receiptAssemblyUtc = [DateTime]::Parse($Matches[1]).ToUniversalTime()
    }
    catch {
        return [PSCustomObject]@{ IsStale = $true; Reason = 'Build receipt AssemblyCSharpUtc timestamp is invalid'; BuildUtc = $null; LatestInput = $null }
    }

    $assemblyUtc = (Get-Item -LiteralPath $assemblyPath).LastWriteTimeUtc
    if ([Math]::Abs(($assemblyUtc - $receiptAssemblyUtc).TotalSeconds) -gt 2) {
        return [PSCustomObject]@{ IsStale = $true; Reason = 'Assembly-CSharp.dll does not match the build receipt'; BuildUtc = $receiptUtc; LatestInput = $null }
    }

    $buildUtc = $receiptUtc
    $buildManagedInputs = @(
        (Join-Path $root 'ProjectSettings\ProjectSettings.asset'),
        (Join-Path $root 'Assets\XR\Settings\OpenXR Package Settings.asset')
    )
    $inputRoots = @('Assets', 'Packages', 'ProjectSettings') | ForEach-Object { Join-Path $root $_ }
    $latestInput = $inputRoots |
        Where-Object { Test-Path -LiteralPath $_ -PathType Container } |
        ForEach-Object { Get-ChildItem -LiteralPath $_ -Recurse -File -ErrorAction SilentlyContinue } |
        Where-Object { $_.FullName -notin $buildManagedInputs } |
        Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1

    if ($null -ne $latestInput -and $latestInput.LastWriteTimeUtc -gt $buildUtc) {
        $relative = $latestInput.FullName.Substring($root.Length).TrimStart('\', '/')
        return [PSCustomObject]@{
            IsStale = $true
            Reason = "Project input is newer than the player: $relative"
            BuildUtc = $buildUtc
            LatestInput = $latestInput
        }
    }

    return [PSCustomObject]@{
        IsStale = $false
        Reason = 'Player contains the latest project inputs'
        BuildUtc = $buildUtc
        LatestInput = $latestInput
    }
}

function Initialize-MainScene {
    param([Parameter(Mandatory = $true)][string]$TuanjiePath)

    if (Test-Path -LiteralPath $mainScene -PathType Leaf) { return }
    Write-Step 'Initialize ChemVR scene'
    Write-Host "Scene is missing: $mainScene"
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $setupLog) | Out-Null
    $arguments = @(
        '-batchmode',
        '-nographics',
        '-quit',
        '-projectPath', ('"' + $root + '"'),
        '-executeMethod', 'ChemistryLab.Editor.VRSceneAutoSetup.CreatePlayableScene',
        '-logFile', ('"' + $setupLog + '"')
    )
    $process = Start-Process -FilePath $TuanjiePath -ArgumentList $arguments -WorkingDirectory $root -PassThru
    if (-not $process.WaitForExit(10 * 60 * 1000)) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        throw "Scene initialization timed out. See $setupLog"
    }
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $mainScene -PathType Leaf)) {
        throw "Scene initialization failed. See $setupLog"
    }
}

function Invoke-WindowsBuild {
    param(
        [Parameter(Mandatory = $true)][string]$TuanjiePath,
        [Parameter(Mandatory = $true)][string]$Reason
    )

    if (-not (Test-Path -LiteralPath $TuanjiePath -PathType Leaf)) {
        throw "Tuanjie editor not found: $TuanjiePath"
    }
    if (-not (Test-Path -LiteralPath $buildScript -PathType Leaf)) {
        throw "Build helper not found: $buildScript"
    }

    Initialize-MainScene -TuanjiePath $TuanjiePath
    Write-Step 'Build latest VR player'
    Write-Host "Reason: $Reason"
    & $buildScript -UnityPath $TuanjiePath -ProjectPath $root
    $buildExitCode = if ($null -eq $LASTEXITCODE) { 0 } else { [int]$LASTEXITCODE }
    if ($buildExitCode -ne 0) {
        throw "Windows build failed with exit code $buildExitCode."
    }
}

function Ensure-CurrentBuild {
    param(
        [Parameter(Mandatory = $true)][string]$BuildPath,
        [Parameter(Mandatory = $true)][string]$TuanjiePath,
        [Parameter(Mandatory = $true)][string]$Strategy,
        [switch]$Force
    )

    $state = if ($Force) {
        [PSCustomObject]@{ IsStale = $true; Reason = 'Forced rebuild requested'; BuildUtc = $null; LatestInput = $null }
    }
    else {
        Get-BuildState -BuildPath $BuildPath -Strategy $Strategy
    }

    if ($state.IsStale) {
        if ($Strategy -eq 'never' -and -not $Force) {
            if (-not (Test-Path -LiteralPath $BuildPath -PathType Leaf)) {
                throw "VR build is missing and buildStrategy is never: $BuildPath"
            }
            Write-Host "Build may be stale: $($state.Reason)" -ForegroundColor Yellow
        }
        else {
            Invoke-WindowsBuild -TuanjiePath $TuanjiePath -Reason $state.Reason
            $state = Get-BuildState -BuildPath $BuildPath -Strategy 'smart'
            if ($state.IsStale) {
                throw "Build completed but freshness verification failed: $($state.Reason)"
            }
        }
    }
    else {
        Write-Host "Build is current: $($state.Reason)" -ForegroundColor Green
    }
}

function Test-CaptureManifest {
    param(
        [Parameter(Mandatory = $true)][string]$ManifestPath,
        [Parameter(Mandatory = $true)][DateTime]$RunStartedUtc
    )

    if (-not (Test-Path -LiteralPath $ManifestPath -PathType Leaf)) { return $false }
    try {
        $manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8
        if ($manifest -notmatch '(?m)^Result=COMPLETED\r?$') { return $false }
        if ($manifest -notmatch '(?m)^StartedUTC=(.+)\r?$') { return $false }
        $manifestStartedUtc = [DateTime]::Parse($Matches[1]).ToUniversalTime()
        return $manifestStartedUtc -ge $RunStartedUtc.AddSeconds(-5)
    }
    catch {
        return $false
    }
}

function Start-InteractivePlayer {
    param(
        [Parameter(Mandatory = $true)][string]$BuildPath,
        [Parameter(Mandatory = $true)][int]$Width,
        [Parameter(Mandatory = $true)][int]$Height
    )

    Write-Step 'Launch interactive VR preview'
    Write-Host 'F8: interactive showcase; F9: deterministic evidence capture.'
    Start-Process -FilePath $BuildPath -ArgumentList @(
        '-screen-fullscreen', '0',
        '-screen-width', $Width,
        '-screen-height', $Height
    ) -WorkingDirectory (Split-Path -Parent $BuildPath) | Out-Null
}

function Invoke-Capture {
    param(
        [Parameter(Mandatory = $true)][string]$BuildPath,
        [Parameter(Mandatory = $true)][string]$CaptureDirectory,
        [Parameter(Mandatory = $true)][int]$Width,
        [Parameter(Mandatory = $true)][int]$Height,
        [Parameter(Mandatory = $true)][int]$TimeoutSeconds,
        [Parameter(Mandatory = $true)][bool]$OpenEvidence
    )

    Write-Step 'Capture step-by-step VR evidence'
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $captureLog) | Out-Null
    $runStartedUtc = [DateTime]::UtcNow
    $process = Start-Process -FilePath $BuildPath -ArgumentList @(
        '-chemvr-capture',
        '-screen-fullscreen', '0',
        '-screen-width', $Width,
        '-screen-height', $Height,
        '-logFile', ('"' + $captureLog + '"')
    ) -WorkingDirectory (Split-Path -Parent $BuildPath) -PassThru

    $manifestPath = Join-Path $CaptureDirectory 'capture-manifest.txt'
    $deadline = $runStartedUtc.AddSeconds($TimeoutSeconds)
    $completed = $false
    do {
        Start-Sleep -Seconds 1
        $completed = Test-CaptureManifest -ManifestPath $manifestPath -RunStartedUtc $runStartedUtc
    } while (-not $completed -and [DateTime]::UtcNow -lt $deadline)

    if (-not $process.HasExited) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        $process.WaitForExit(5000) | Out-Null
    }
    if (-not $completed) {
        throw "Capture did not complete within $TimeoutSeconds seconds. See $captureLog"
    }

    & $verifyScript -CaptureDirectory $CaptureDirectory
    $verifyExitCode = if ($null -eq $LASTEXITCODE) { 0 } else { [int]$LASTEXITCODE }
    if ($verifyExitCode -ne 0) {
        throw "Capture verification failed with exit code $verifyExitCode."
    }
    if ($OpenEvidence) {
        Start-Process explorer.exe -ArgumentList @($CaptureDirectory) | Out-Null
    }
}

$config = Read-LaunchConfig -Path $ConfigPath
$tuanjiePath = Resolve-ProjectPath ([string]$config.tuanjiePath)
$buildPath = Resolve-ProjectPath ([string]$config.buildPath)
$captureDirectory = Resolve-ProjectPath ([string]$config.captureDirectory)
$strategy = [string]$config.buildStrategy

if ($Action -eq 'configure') {
    Write-Host 'ChemVR launch configuration' -ForegroundColor Cyan
    Write-Host "Config: $ConfigPath"
    Write-Host "Tuanjie: $tuanjiePath"
    Write-Host "Build: $buildPath"
    Write-Host "Evidence: $captureDirectory"
    Write-Host "Resolution: $([int]$config.width)x$([int]$config.height)"
    Write-Host "Capture timeout: $([int]$config.captureTimeoutSeconds) seconds"
    Write-Host "Build strategy: $strategy"
    if (-not (Test-Path -LiteralPath $tuanjiePath -PathType Leaf)) {
        throw "Tuanjie editor not found: $tuanjiePath"
    }
    Write-Host 'Configuration is valid.' -ForegroundColor Green
    exit 0
}

if ($Action -eq 'status') {
    $state = Get-BuildState -BuildPath $buildPath -Strategy $strategy
    $statusText = if ($state.IsStale) { 'STALE' } else { 'CURRENT' }
    $statusColor = if ($state.IsStale) { 'Yellow' } else { 'Green' }
    Write-Host "Build path: $buildPath"
    Write-Host "Status: $statusText" -ForegroundColor $statusColor
    Write-Host "Reason: $($state.Reason)"
    if ($null -ne $state.BuildUtc) { Write-Host "Build UTC: $($state.BuildUtc.ToString('O'))" }
    if ($null -ne $state.LatestInput) { Write-Host "Latest input: $($state.LatestInput.FullName)" }
    exit 0
}

if ($Action -eq 'verify') {
    & $verifyScript -CaptureDirectory $captureDirectory
    exit $LASTEXITCODE
}

if ($Action -eq 'rebuild') {
    Ensure-CurrentBuild -BuildPath $buildPath -TuanjiePath $tuanjiePath -Strategy $strategy -Force
    Write-Host 'Forced rebuild completed.' -ForegroundColor Green
    exit 0
}

Ensure-CurrentBuild -BuildPath $buildPath -TuanjiePath $tuanjiePath -Strategy $strategy

if ($Action -eq 'capture') {
    Invoke-Capture `
        -BuildPath $buildPath `
        -CaptureDirectory $captureDirectory `
        -Width ([int]$config.width) `
        -Height ([int]$config.height) `
        -TimeoutSeconds ([int]$config.captureTimeoutSeconds) `
        -OpenEvidence ([bool]$config.openEvidenceAfterCapture)
    exit 0
}

Start-InteractivePlayer -BuildPath $buildPath -Width ([int]$config.width) -Height ([int]$config.height)
