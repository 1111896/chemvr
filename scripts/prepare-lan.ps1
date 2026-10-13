# ChemVR LAN preparation script for Quest/PICO acceptance.
# Usage:
#   powershell -ExecutionPolicy Bypass -File scripts\prepare-lan.ps1
#   powershell -ExecutionPolicy Bypass -File scripts\prepare-lan.ps1 -Start
#   powershell -ExecutionPolicy Bypass -File scripts\prepare-lan.ps1 -Build -Start -Port 8080
param(
    [int]$Port = 8080,
    [switch]$Build,
    [switch]$Start
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$backend = Join-Path $root 'chemvr-springboot'
$jar = Join-Path $backend 'target\chemvr-springboot-1.0.0.jar'

Write-Host 'ChemVR LAN Preparation' -ForegroundColor Green
Write-Host "Root: $root"
Write-Host "Backend: $backend"
Write-Host "Port: $Port"

if ($Build -or -not (Test-Path -LiteralPath $jar)) {
    Write-Host ''
    Write-Host '== Building backend JAR ==' -ForegroundColor Cyan
    Push-Location $backend
    try {
        & mvn -q -f (Join-Path $backend 'pom.xml') -DskipTests package
        if ($LASTEXITCODE -ne 0) { throw 'mvn package failed.' }
        Write-Host 'mvn package: OK'
    }
    finally {
        Pop-Location
    }
}

if (-not (Test-Path -LiteralPath $jar)) {
    throw "JAR not found: $jar"
}

Write-Host ''
Write-Host '== Local IPv4 addresses ==' -ForegroundColor Cyan
$addresses = Get-NetIPAddress -AddressFamily IPv4 |
    Where-Object { $_.IPAddress -notmatch '^127\.' -and $_.IPAddress -notmatch '^169\.254\.' } |
    Select-Object -ExpandProperty IPAddress

if ($null -eq $addresses -or @($addresses).Count -eq 0) {
    Write-Host 'No usable IPv4 address found. Check your network adapter.' -ForegroundColor Yellow
} else {
    foreach ($addr in $addresses) {
        Write-Host "http://${addr}:$Port/api/v1/vr/system/status"
    }
}

Write-Host ''
Write-Host '== Firewall (run PowerShell as Administrator) ==' -ForegroundColor Cyan
Write-Host "New-NetFirewallRule -DisplayName 'ChemVR $Port' -Direction Inbound -Action Allow -Protocol TCP -LocalPort $Port"

if ($Start) {
    Write-Host ''
    Write-Host '== Starting backend for LAN devices ==' -ForegroundColor Cyan

    $existing = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
    if ($existing) {
        Write-Host "Port $Port is already listening; not starting another instance." -ForegroundColor Yellow
    } else {
        $outLog = Join-Path $env:TEMP 'chemvr-lan-out.log'
        $errLog = Join-Path $env:TEMP 'chemvr-lan-err.log'
        $quotedJar = '"' + $jar + '"'
        $args = @('-jar', $quotedJar, "--server.port=$Port", '--server.address=0.0.0.0')
        $proc = Start-Process -FilePath 'java' -ArgumentList $args -WorkingDirectory $backend -WindowStyle Hidden -RedirectStandardOutput $outLog -RedirectStandardError $errLog -PassThru
        Write-Host "Started PID $($proc.Id). Logs: $outLog / $errLog"

        $base = "http://localhost:$Port"
        $ready = $false
        for ($i = 0; $i -lt 90; $i++) {
            Start-Sleep -Seconds 1
            try {
                $status = Invoke-RestMethod -Uri "$base/api/v1/vr/system/status" -TimeoutSec 5
                if ($null -ne $status) { $ready = $true; break }
            } catch {
            }
        }
        if ($ready) {
            Write-Host 'Backend is ready.' -ForegroundColor Green
        } else {
            Write-Host 'Backend did not become ready within 90 seconds. Check the logs above.' -ForegroundColor Red
        }
    }
}

Write-Host ''
Write-Host 'Next: set Unity AppConfig.androidServerUrl to a WLAN URL above. Keep serverUrl=http://localhost:8080 for PC; set androidAiServerUrl only when Python AI/TTS on 8090 is running.' -ForegroundColor Green
