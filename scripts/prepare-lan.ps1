# ChemVR LAN preparation script for Quest/PICO acceptance.
# Usage:
#   powershell -ExecutionPolicy Bypass -File scripts\prepare-lan.ps1
#   powershell -ExecutionPolicy Bypass -File scripts\prepare-lan.ps1 -Start
#   powershell -ExecutionPolicy Bypass -File scripts\prepare-lan.ps1 -Build -Start -Port 8080
param(
    [int]$Port = 8080,
    [int]$AiPort = 8090,
    [switch]$Build,
    [switch]$Start,
    [switch]$ConfigureAppConfig
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$backend = Join-Path $root 'chemvr-springboot'
$jar = Join-Path $backend 'target\chemvr-springboot-1.0.0-exec.jar'
$appConfig = Join-Path $root 'Assets\Resources\AppConfig.asset'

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
$jarEntries = @(jar tf $jar 2>$null)
if ($LASTEXITCODE -ne 0 -or -not ($jarEntries -contains 'BOOT-INF/')) {
    throw "JAR is not a Spring Boot executable archive: $jar"
}

Write-Host ''
Write-Host '== Local IPv4 addresses ==' -ForegroundColor Cyan
$addresses = @()
try {
    $addresses = @(
        Get-NetIPAddress -AddressFamily IPv4 -ErrorAction Stop |
            Where-Object {
                $_.IPAddress -notmatch '^127\.' -and
                $_.IPAddress -notmatch '^169\.254\.' -and
                $_.InterfaceAlias -notmatch '(?i)vEthernet|Hyper-V|WSL|Loopback'
            } |
            Sort-Object InterfaceAlias |
            Select-Object -ExpandProperty IPAddress
    )
}
catch {
    Write-Host 'Get-NetIPAddress unavailable; falling back to .NET network interface discovery.' -ForegroundColor Yellow
    $addresses = @(
        [System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
            Where-Object {
                $_.OperationalStatus -eq [System.Net.NetworkInformation.OperationalStatus]::Up -and
                $_.NetworkInterfaceType -in @(
                    [System.Net.NetworkInformation.NetworkInterfaceType]::Ethernet,
                    [System.Net.NetworkInformation.NetworkInterfaceType]::Wireless80211
                ) -and
                $_.Name -notmatch '(?i)vEthernet|Hyper-V|WSL|Loopback|Virtual|VPN'
            } |
            ForEach-Object {
                $_.GetIPProperties().UnicastAddresses |
                    ForEach-Object { $_.Address.ToString() } |
                    Where-Object {
                        $_ -match '^\d{1,3}(?:\.\d{1,3}){3}$' -and
                        $_ -notmatch '^127\.' -and
                        $_ -notmatch '^169\.254\.'
                    }
            }
    )
}
$addresses = @($addresses | Sort-Object -Unique)

if ($null -eq $addresses -or @($addresses).Count -eq 0) {
    Write-Host 'No usable IPv4 address found. Check your network adapter.' -ForegroundColor Yellow
} else {
    foreach ($addr in $addresses) {
        Write-Host "http://${addr}:$Port/api/v1/vr/system/status"
        Write-Host "http://${addr}:$AiPort/health"
    }
    $lanAddress = @($addresses)[0]

    if ($ConfigureAppConfig) {
        if (-not (Test-Path -LiteralPath $appConfig -PathType Leaf)) {
            throw "AppConfig asset not found: $appConfig"
        }
        $asset = Get-Content -LiteralPath $appConfig -Raw -Encoding UTF8
        $asset = $asset -replace '(?m)^\s*androidServerUrl:.*$', "  androidServerUrl: http://${lanAddress}:$Port"
        $asset = $asset -replace '(?m)^\s*androidAiServerUrl:.*$', "  androidAiServerUrl: http://${lanAddress}:$AiPort"
        Set-Content -LiteralPath $appConfig -Value $asset -Encoding UTF8
        Write-Host "Updated AppConfig.androidServerUrl to http://${lanAddress}:$Port"
        Write-Host "Updated AppConfig.androidAiServerUrl to http://${lanAddress}:$AiPort"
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
        $args = @('-jar', ('"' + $jar + '"'), "--server.port=$Port", '--server.address=0.0.0.0')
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
if ($ConfigureAppConfig) {
    Write-Host 'AppConfig updated. Rebuild the Android APK before installing it on the headset.' -ForegroundColor Green
} else {
    Write-Host 'Use -ConfigureAppConfig to write the selected WLAN URL into AppConfig.asset before rebuilding.' -ForegroundColor Green
}
Write-Host 'Keep serverUrl=http://localhost:8080 for PC; set androidAiServerUrl only when Python AI/TTS on 8090 is running.' -ForegroundColor Green
