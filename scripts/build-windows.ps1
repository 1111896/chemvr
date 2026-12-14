# ChemVR Windows demonstration build helper.
# Requires an activated Tuanjie/Unity 2022.3 editor with Windows Build Support.
param(
    [string]$UnityPath,
    [string]$ProjectPath = (Split-Path -Parent $PSScriptRoot),
    [ValidateRange(1, 60)]
    [int]$TimeoutMinutes = 10
)

$ErrorActionPreference = 'Stop'
$projectPath = [System.IO.Path]::GetFullPath($ProjectPath)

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
    if (Test-Path -LiteralPath $installRoot -PathType Container) {
        $candidate = Get-ChildItem -LiteralPath $installRoot -Directory |
            Sort-Object Name -Descending |
            ForEach-Object {
                $editor = Join-Path $_.FullName 'Editor\Tuanjie.exe'
                if (Test-Path -LiteralPath $editor -PathType Leaf) { $editor }
            } |
            Select-Object -First 1
        if ($null -ne $candidate) {
            return [System.IO.Path]::GetFullPath($candidate)
        }
    }

    throw 'Tuanjie editor was not found. Pass -UnityPath "D:\path\to\Editor\Tuanjie.exe".'
}

function Get-ManagedAssemblyTypeNames {
    param([Parameter(Mandatory = $true)][string]$AssemblyPath)

    # Windows PowerShell 5.1 does not load System.Reflection.Metadata by
    # default, while PowerShell 7 normally does. Keep the strong PE metadata
    # check when available and use a narrowly scoped metadata-string fallback
    # so the build gate remains usable on either supported shell.
    $peReaderType = [Type]::GetType('System.Reflection.PortableExecutable.PEReader, System.Reflection.Metadata', $false)
    if ($null -eq $peReaderType) {
        $bytes = [System.IO.File]::ReadAllBytes($AssemblyPath)
        $utf8 = [System.Text.Encoding]::UTF8.GetString($bytes)
        $unicode = [System.Text.Encoding]::Unicode.GetString($bytes)
        $knownTypes = [ordered]@{
            'VRShowcaseCaptureProbe' = 'ChemistryLab.UI.VRShowcaseCaptureProbe'
            'ShowcaseSpatialCues' = 'ChemistryLab.UI.ShowcaseSpatialCues'
        }
        return @($knownTypes.GetEnumerator() | Where-Object {
            $utf8.Contains($_.Key) -or $unicode.Contains($_.Key)
        } | ForEach-Object { $_.Value })
    }

    # Read PE metadata directly. Loading a Unity player assembly into
    # PowerShell can pull in the player runtime and make this build check
    # depend on the current .NET load context.
    $stream = $null
    $peReader = $null
    $metadataProvider = $null
    try {
        $stream = [System.IO.File]::OpenRead($AssemblyPath)
        $peReader = $peReaderType::new($stream)
        if (-not $peReader.HasMetadata) {
            throw "Managed assembly has no metadata: $AssemblyPath"
        }

        $metadataProvider = [System.Reflection.Metadata.MetadataReaderProvider]::FromMetadataImage(
            $peReader.GetMetadata().GetContent())
        $reader = $metadataProvider.GetMetadataReader()
        $typeNames = @(
            foreach ($handle in $reader.TypeDefinitions) {
                $definition = $reader.GetTypeDefinition($handle)
                $namespace = $reader.GetString($definition.Namespace)
                $name = $reader.GetString($definition.Name)
                if ([string]::IsNullOrEmpty($namespace)) { $name }
                else { $namespace + '.' + $name }
            }
        )
        return $typeNames
    }
    finally {
        if ($metadataProvider -ne $null) { $metadataProvider.Dispose() }
        if ($peReader -ne $null) { $peReader.Dispose() }
        if ($stream -ne $null) { $stream.Dispose() }
    }
}

$unityPath = Resolve-TuanjieEditor $UnityPath
if (-not (Test-Path -LiteralPath $unityPath)) {
    throw "Tuanjie editor not found: $unityPath"
}

$output = Join-Path $projectPath 'Builds\Windows\ChemVR.exe'
$log = Join-Path $projectPath 'Logs\chemvr-build-windows.log'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $log) | Out-Null

Write-Host 'ChemVR Windows Demonstration Build' -ForegroundColor Green
Write-Host "Tuanjie: $unityPath"
Write-Host "Project: $projectPath"
Write-Host "Output: $output"
Write-Host 'Running Tuanjie batch mode. Confirm the editor license is activated before recording.' -ForegroundColor Cyan

$buildStartedAt = [DateTime]::UtcNow
$arguments = @(
    '-batchmode',
    '-nographics',
    '-quit',
    '-projectPath', ('"' + $projectPath + '"'),
    '-executeMethod', 'ChemVRBuildScript.BuildWindows64',
    '-logFile', ('"' + $log + '"')
)
$buildProcess = Start-Process -FilePath $unityPath -ArgumentList $arguments -WorkingDirectory $projectPath -PassThru
$timeoutMilliseconds = [int64]$TimeoutMinutes * 60 * 1000
if (-not $buildProcess.WaitForExit($timeoutMilliseconds)) {
    Stop-Process -Id $buildProcess.Id -Force -ErrorAction SilentlyContinue
    throw "Tuanjie build timed out after $TimeoutMinutes minute(s). Check the license window and $log."
}

$exitCode = $buildProcess.ExitCode
if ($exitCode -ne 0) {
    throw "Tuanjie build exited with code $exitCode. See $log"
}

if (-not (Test-Path -LiteralPath $output)) {
    throw "Build reported success but the executable is missing: $output"
}

$artifact = Get-Item -LiteralPath $output
$dataDirectory = Join-Path (Split-Path -Parent $output) 'ChemVR_Data'
$buildReceipt = $output + '.build-info.txt'
$managedAssembly = Join-Path $dataDirectory 'Managed\Assembly-CSharp.dll'
$freshnessCandidates = @(
    $buildReceipt,
    $output,
    $managedAssembly,
    (Join-Path $dataDirectory 'level0'),
    (Join-Path $dataDirectory 'globalgamemanagers')
)
$freshArtifacts = @(
    $freshnessCandidates |
        Where-Object { Test-Path -LiteralPath $_ } |
        ForEach-Object { Get-Item -LiteralPath $_ } |
        Where-Object { $_.LastWriteTimeUtc -gt $buildStartedAt }
)

# Unity/Tuanjie can preserve the executable timestamp when the player runtime
# binary itself is unchanged. The managed assembly, scene payload, or the
# receipt written only after BuildPipeline succeeds are valid build evidence.
if ($freshArtifacts.Count -eq 0) {
    throw "Build did not refresh the Windows player payload; existing package is stale. See $log"
}

$showcaseSources = @(
    (Join-Path $projectPath 'Assets\Scripts\UI\VRShowcaseCaptureProbe.cs'),
    (Join-Path $projectPath 'Assets\Scripts\UI\ShowcaseSpatialCues.cs')
)
foreach ($source in $showcaseSources) {
    if (-not (Test-Path -LiteralPath $source)) {
        throw "Required showcase source is missing: $source"
    }
}
if (-not (Test-Path -LiteralPath $managedAssembly)) {
    throw "Build succeeded but the managed showcase assembly is missing: $managedAssembly"
}

$newestShowcaseSource = $showcaseSources |
    ForEach-Object { Get-Item -LiteralPath $_ } |
    Sort-Object LastWriteTimeUtc -Descending |
    Select-Object -First 1
$managedAssemblyFile = Get-Item -LiteralPath $managedAssembly
if ($managedAssemblyFile.LastWriteTimeUtc -lt $newestShowcaseSource.LastWriteTimeUtc) {
    throw "Managed assembly is older than the newest showcase source ($($newestShowcaseSource.Name)); package is stale."
}

$requiredShowcaseTypes = @(
    'ChemistryLab.UI.VRShowcaseCaptureProbe',
    'ChemistryLab.UI.ShowcaseSpatialCues'
)
$compiledTypeNames = Get-ManagedAssemblyTypeNames -AssemblyPath $managedAssembly
$missingShowcaseTypes = @($requiredShowcaseTypes | Where-Object { $_ -notin $compiledTypeNames })
if ($missingShowcaseTypes.Count -gt 0) {
    throw "Build package is missing required showcase types: $($missingShowcaseTypes -join ', ')"
}

$artifact | Select-Object FullName, Length, LastWriteTime, LastWriteTimeUtc
$refreshedPayloadPaths = $freshArtifacts | ForEach-Object { $_.FullName }
Write-Host ('Refreshed payload: ' + ($refreshedPayloadPaths -join ', '))
Write-Host ('Verified showcase types: ' + ($requiredShowcaseTypes -join ', '))
if (Test-Path -LiteralPath $buildReceipt) {
    Get-Content -LiteralPath $buildReceipt -Raw | Write-Host
}
Write-Host 'Build completed. Use this fresh package for the final VR capture.' -ForegroundColor Green
