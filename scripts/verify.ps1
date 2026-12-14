# ChemVR one-command verification script.
# Usage:
#   powershell -ExecutionPolicy Bypass -File scripts\verify.ps1
#   powershell -ExecutionPolicy Bypass -File scripts\verify.ps1 -SkipUnity
#   powershell -ExecutionPolicy Bypass -File scripts\verify.ps1 -SkipPackage
param(
    [switch]$SkipUnity,
    [switch]$SkipPackage
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$backend = Join-Path $root 'chemvr-springboot'
$pom = Join-Path $backend 'pom.xml'
$asm = Join-Path $root 'Assembly-CSharp.csproj'
$asmEditor = Join-Path $root 'Assembly-CSharp-Editor.csproj'
$androidManifest = Join-Path $root 'Assets\Plugins\Android\AndroidManifest.xml'
$xrSettings = Join-Path $root 'Assets\XR\XRGeneralSettingsPerBuildTarget.asset'

function Step {
    param([string]$Name)
    Write-Host ''
    Write-Host ('== {0} ==' -f $Name) -ForegroundColor Cyan
}

function Fail {
    param([string]$Message)
    Write-Host ('FAIL: {0}' -f $Message) -ForegroundColor Red
    exit 1
}

function Invoke-DotnetBuild {
    param(
        [Parameter(Mandatory = $true)][string]$ProjectPath,
        [Parameter(Mandatory = $true)][string[]]$Properties
    )

    $arguments = @('build', $ProjectPath, '--no-restore', '-m:1', '-v:minimal') + $Properties
    Write-Host ('dotnet ' + ($arguments -join ' '))

    # Native stderr is surfaced as ErrorRecord objects under
    # $ErrorActionPreference = Stop, which can corrupt $LASTEXITCODE even when
    # MSBuild completed successfully. Read both streams through ProcessStartInfo
    # and trust the child process' explicit ExitCode instead.
    $dotnetPath = (Get-Command dotnet -ErrorAction Stop).Source
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $dotnetPath
    $startInfo.Arguments = (($arguments | ForEach-Object {
        '"' + ([string]$_).Replace('\', '\').Replace('"', '\"') + '"'
    }) -join ' ')
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    try {
        [void]$process.Start()
        $stdoutTask = $process.StandardOutput.ReadToEndAsync()
        $stderrTask = $process.StandardError.ReadToEndAsync()
        $process.WaitForExit()
        $stdout = $stdoutTask.GetAwaiter().GetResult()
        $stderr = $stderrTask.GetAwaiter().GetResult()
        $exitCode = $process.ExitCode
    }
    finally {
        $process.Dispose()
    }

    $output = @()
    if ($stdout) { $output += $stdout -split "`r?`n" }
    if ($stderr) { $output += $stderr -split "`r?`n" }
    $output | Where-Object { $_ -ne '' } | ForEach-Object { Write-Host $_ }

    if ($exitCode -ne 0) {
        $summary = ($output | Select-Object -Last 6) -join ' | '
        Fail "dotnet build failed for $ProjectPath (exit=$exitCode). Summary: $summary"
    }

    $text = $output -join "`n"
    if ($text -match '(?im)(?:\b|^)(?:[1-9]\d*)\s+(?:error|errors|错误)') {
        Fail "dotnet build reported compiler errors for $ProjectPath."
    }
    Write-Host "dotnet build: OK ($ProjectPath)"
}

function Get-JavaMajorVersion {
    param([Parameter(Mandatory = $true)][string]$JavaExecutable)

    if (-not (Test-Path -LiteralPath $JavaExecutable)) {
        return $null
    }

    # java -version writes to stderr. Invoking it through the PowerShell
    # pipeline becomes a terminating ErrorRecord when ErrorActionPreference is
    # Stop, which used to prevent the Java 17+ fallback search from running.
    # Read both streams through ProcessStartInfo instead.
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $JavaExecutable
    $startInfo.Arguments = '-version'
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true

    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    try {
        [void]$process.Start()
        $stdout = $process.StandardOutput.ReadToEnd()
        $stderr = $process.StandardError.ReadToEnd()
        $process.WaitForExit()
    }
    finally {
        $process.Dispose()
    }

    $versionText = "$stdout`n$stderr"
    if ($versionText -match 'version "(\d+)') {
        return [int]$Matches[1]
    }
    return $null
}

function Resolve-JavaHome {
    $current = $env:JAVA_HOME
    if ($current -and (Test-Path (Join-Path $current 'bin\javac.exe'))) {
        $major = Get-JavaMajorVersion -JavaExecutable (Join-Path $current 'bin\java.exe')
        if ($null -ne $major -and $major -ge 17) {
            return $current
        }
    }

    $candidates = @(
        'C:\Program Files\Java\jdk-21.0.10',
        'C:\Program Files\Java\latest',
        'C:\Program Files\Java\jdk-17',
        'C:\Program Files\Eclipse Adoptium\jdk-17*'
    )
    foreach ($candidate in $candidates) {
        $resolved = Resolve-Path -Path $candidate -ErrorAction SilentlyContinue
        foreach ($path in @($resolved)) {
            $java = Join-Path $path.Path 'bin\java.exe'
            $javac = Join-Path $path.Path 'bin\javac.exe'
            if (-not (Test-Path $java) -or -not (Test-Path $javac)) { continue }
            $major = Get-JavaMajorVersion -JavaExecutable $java
            if ($null -ne $major -and $major -ge 17) {
                return $path.Path
            }
        }
    }
    return $null
}

Write-Host 'ChemVR Verification' -ForegroundColor Green
Write-Host "Root: $root"
Write-Host "Backend: $backend"

Step '1. Backend unit and integration tests'
if (-not (Get-Command mvn -ErrorAction SilentlyContinue)) {
    Fail 'mvn was not found. Install Maven and add it to PATH.'
}
Push-Location $backend
try {
    $javaHome = Resolve-JavaHome
    if (-not $javaHome) {
        Fail 'Java 17+ was not found. Maven is currently pointed at an older runtime.'
    }
    $env:JAVA_HOME = $javaHome
    $env:Path = (Join-Path $javaHome 'bin') + ';' + $env:Path
    $env:MAVEN_OPTS = (($env:MAVEN_OPTS + ' -Dfile.encoding=UTF-8').Trim())
    Write-Host "Using Java: $javaHome"
    & mvn -q -f $pom test
    if ($LASTEXITCODE -ne 0) { Fail 'mvn test failed.' }
    Write-Host 'mvn test: OK'
}
finally {
    Pop-Location
}

if (-not $SkipPackage) {
    Step '2. Backend packaging'
    Push-Location $backend
    try {
        # The Spring Boot classifier produces an executable jar beside the
        # thin jar, so packaging does not need to replace the live executable.
        & mvn -q -f $pom '-DskipTests' package
        if ($LASTEXITCODE -ne 0) { Fail 'mvn package failed.' }
        $verifyJar = Join-Path $backend 'target\chemvr-springboot-1.0.0-exec.jar'
        if (-not (Test-Path $verifyJar)) {
            Fail 'mvn package reported success but the verification jar is missing.'
        }
        $jarEntries = @(jar tf $verifyJar 2>$null)
        if ($LASTEXITCODE -ne 0 -or -not ($jarEntries -contains 'BOOT-INF/')) {
            Fail 'mvn package produced a jar without Spring Boot BOOT-INF dependencies.'
        }
        Write-Host 'mvn package: OK (Spring Boot executable classifier)'
    }
    finally {
        Pop-Location
    }
}

if (-not $SkipUnity) {
    Step '3. Unity client C# compilation'
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        Fail 'dotnet was not found.'
    }
    # Unity/Tuanjie projects can make dotnet pick an unrelated SDK metadata
    # location. Pin the installed Windows Kit used by this project so the
    # verification command works consistently on the demonstration machine.
    $windowsSdk = 'C:\Program Files (x86)\Windows Kits\10'
    $windowsSdkReferences = Join-Path $windowsSdk 'References'
    if (-not (Test-Path -LiteralPath $windowsSdk) -or -not (Test-Path -LiteralPath $windowsSdkReferences)) {
        Fail "Windows SDK was not found at $windowsSdk. Install Windows 10/11 SDK before compiling Unity assemblies."
    }
    $unityBuildProperties = @(
        "-p:TargetPlatformSdkPath=$windowsSdk",
        "-p:TargetPlatformSdkMetadataLocation=$windowsSdkReferences",
        '-p:TargetPlatformDisplayName=Windows'
    )
    Invoke-DotnetBuild -ProjectPath $asm -Properties $unityBuildProperties
    Invoke-DotnetBuild -ProjectPath $asmEditor -Properties $unityBuildProperties
    Write-Host 'Unity C# build: OK'
}

Step '4. Android manifest prerequisites'
if (-not (Test-Path -LiteralPath $androidManifest)) {
    Fail 'AndroidManifest.xml is missing under Assets\Plugins\Android.' 
}
$manifestText = Get-Content -LiteralPath $androidManifest -Raw -Encoding UTF8
foreach ($permission in @('INTERNET', 'ACCESS_NETWORK_STATE', 'RECORD_AUDIO', 'CAMERA', 'usesCleartextTraffic="true"')) {
    if ($manifestText -notmatch [regex]::Escape($permission)) {
        Fail "AndroidManifest.xml is missing $permission"
    }
}
Write-Host 'Android manifest: OK'

if (-not (Test-Path -LiteralPath $xrSettings)) {
    Fail 'XRGeneralSettingsPerBuildTarget.asset is missing.'
}
$xrText = Get-Content -LiteralPath $xrSettings -Raw -Encoding UTF8
$androidOpenXrPattern = '(?ms)m_Name: Android Providers.*?m_AutomaticLoading: 1.*?m_AutomaticRunning: 1.*?m_Loaders:\s+- \{fileID: 11400000, guid: 138e006f14e349844b35a0a0b0f92c8b, type: 2\}'
if ($xrText -notmatch $androidOpenXrPattern) {
    Fail 'Android XR providers do not contain an automatically loaded OpenXR loader.'
}
Write-Host 'Android OpenXR provider: OK'

Write-Host ''
Write-Host 'All automated checks passed.' -ForegroundColor Green
Write-Host 'Next: build the Windows player and run the local capture evidence check:'
Write-Host '  .\scripts\build-windows.ps1'
Write-Host '  .\Builds\Windows\ChemVR.exe -chemvr-capture -screen-fullscreen 0 -screen-width 1600 -screen-height 900'
Write-Host '  .\scripts\verify-showcase-capture.ps1'
Write-Host 'Real-device acceptance remains a separate optional track; this verification does not require a headset.'
