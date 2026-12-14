param(
    [switch]$BuildJava,
    [ValidateRange(1024, 65535)]
    [int]$PythonPort = 8090
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$backend = Join-Path $root 'backend'
$javaBackend = Join-Path $root 'chemvr-springboot'
$jar = Join-Path $javaBackend 'target\chemvr-springboot-1.0.0-exec.jar'
$python = Join-Path $backend '.venv\Scripts\python.exe'
$pythonUrl = "http://127.0.0.1:$PythonPort"

function Test-PortListening([int]$Port) {
    try {
        return [bool](Test-NetConnection -ComputerName 'localhost' -Port $Port -InformationLevel Quiet -WarningAction SilentlyContinue)
    }
    catch {
        return $false
    }
}

function Wait-HttpEndpoint([string]$Name, [string]$Url, [string]$LogPath, [int]$Attempts = 60) {
    Write-Host "Waiting for $Name..."
    for ($i = 0; $i -lt $Attempts; $i++) {
        try {
            & curl.exe -fsS --max-time 2 $Url 1>$null 2>$null
        }
        catch {
            # curl uses a non-zero exit code while the service is still starting.
        }
        if ($LASTEXITCODE -eq 0) {
            Write-Host "${Name}: UP ($Url)" -ForegroundColor Green
            return $true
        }
        Start-Sleep -Seconds 1
    }

    Write-Host "$Name did not become ready. Check $LogPath." -ForegroundColor Red
    return $false
}

function Assert-ExecutableJar([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Executable Spring Boot JAR not found: $Path`nRun scripts\start-all.ps1 -BuildJava."
    }
    $entries = @(jar tf $Path 2>$null)
    if ($LASTEXITCODE -ne 0 -or -not ($entries -contains 'BOOT-INF/')) {
        throw "JAR is not a Spring Boot executable archive: $Path"
    }
}

if (-not (Test-Path -LiteralPath $python)) {
    throw "Python virtual environment not found: $python`nRun backend\start.bat once to create it."
}

if ($BuildJava -or -not (Test-Path -LiteralPath $jar)) {
    Push-Location $javaBackend
    try {
        & mvn -q -DskipTests package
        if ($LASTEXITCODE -ne 0) { throw 'Java backend build failed.' }
    }
    finally {
        Pop-Location
    }
}
Assert-ExecutableJar $jar

$logDir = Join-Path $root 'logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

if (-not (Test-PortListening $PythonPort)) {
    Start-Process -FilePath $python `
        -ArgumentList '-m','uvicorn','app.main:app','--host','0.0.0.0','--port',"$PythonPort" `
        -WorkingDirectory $backend `
        -WindowStyle Hidden `
        -RedirectStandardOutput (Join-Path $logDir 'python-ai.out.log') `
        -RedirectStandardError (Join-Path $logDir 'python-ai.err.log') | Out-Null
    Write-Host "Started Python AI service on $pythonUrl"
}
else {
    Write-Host "Python AI service already listening on port $PythonPort"
}

if (-not (Test-PortListening 8080)) {
    # Use a relative JAR path from the Java project directory. Passing the
    # absolute workspace path through Start-Process can corrupt non-ASCII
    # Windows paths before Java sees the argument.
    Start-Process -FilePath 'java' `
        -ArgumentList '-jar','target\chemvr-springboot-1.0.0-exec.jar','--server.port=8080','--server.address=0.0.0.0',"--chemvr.ai.python-url=$pythonUrl" `
        -WorkingDirectory $javaBackend `
        -WindowStyle Hidden `
        -RedirectStandardOutput (Join-Path $logDir 'java.out.log') `
        -RedirectStandardError (Join-Path $logDir 'java.err.log') | Out-Null
    Write-Host 'Starting Java backend; waiting for Spring Boot readiness...'
}
else {
    Write-Host 'Java backend already listening on port 8080; checking readiness...'
    if ($PythonPort -ne 8090) {
        Write-Warning 'The running Java service keeps its original AI URL until restarted.'
    }
}

$javaReady = Wait-HttpEndpoint `
    -Name 'Java backend' `
    -Url 'http://localhost:8080/api/v1/vr/system/status' `
    -LogPath 'logs\java.err.log'

$pythonReady = Wait-HttpEndpoint `
    -Name 'Python AI service' `
    -Url "$pythonUrl/health" `
    -LogPath 'logs\python-ai.err.log'

if ($javaReady -and $pythonReady) {
    Write-Host 'ChemVR full stack is ready:' -ForegroundColor Green
    Write-Host '  Teacher dashboard: http://localhost:8080/'
    Write-Host '  Java API health:   http://localhost:8080/api/v1/vr/system/status'
    Write-Host "  Python AI health:  $pythonUrl/health"
    exit 0
}

exit 1
