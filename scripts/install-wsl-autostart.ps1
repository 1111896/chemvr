$ErrorActionPreference = 'Stop'

$wsl = Join-Path $env:WINDIR 'System32\wsl.exe'
$taskName = 'ChemVR WSL Docker'
$user = "$env:USERDOMAIN\$env:USERNAME"

# WSL mirrored networking lets Quest devices reach the published port on the
# Windows LAN address. Preserve other user WSL settings while setting this mode.
$wslConfigPath = Join-Path $HOME '.wslconfig'
$wslLines = [System.Collections.Generic.List[string]]::new()
if (Test-Path -LiteralPath $wslConfigPath) {
    foreach ($line in [System.IO.File]::ReadAllLines($wslConfigPath)) {
        $wslLines.Add($line)
    }
}
$wsl2Start = -1
for ($i = 0; $i -lt $wslLines.Count; $i++) {
    if ($wslLines[$i] -match '^\s*\[wsl2\]\s*$') {
        $wsl2Start = $i
        break
    }
}
$networkingModeIndex = -1
$hostAddressLoopbackIndex = -1
$wsl2End = $wslLines.Count
if ($wsl2Start -ge 0) {
    for ($i = $wsl2Start + 1; $i -lt $wslLines.Count; $i++) {
        if ($wslLines[$i] -match '^\s*\[[^\]]+\]\s*$') {
            $wsl2End = $i
            break
        }
        if ($wslLines[$i] -match '^\s*networkingMode\s*=') {
            $networkingModeIndex = $i
        }
        if ($wslLines[$i] -match '^\s*hostAddressLoopback\s*=') {
            $hostAddressLoopbackIndex = $i
        }
    }
}
$wslConfigChanged = $false
if ($wsl2Start -lt 0) {
    if ($wslLines.Count -gt 0 -and $wslLines[$wslLines.Count - 1] -ne '') {
        $wslLines.Add('')
    }
    $wslLines.Add('[wsl2]')
    $wslLines.Add('networkingMode=mirrored')
    $wslLines.Add('hostAddressLoopback=true')
    $wslConfigChanged = $true
} elseif ($networkingModeIndex -ge 0) {
    if ($wslLines[$networkingModeIndex] -notmatch '^\s*networkingMode\s*=\s*mirrored\s*$') {
        $wslLines[$networkingModeIndex] = 'networkingMode=mirrored'
        $wslConfigChanged = $true
    }
    if ($hostAddressLoopbackIndex -ge 0) {
        if ($wslLines[$hostAddressLoopbackIndex] -notmatch '^\s*hostAddressLoopback\s*=\s*true\s*$') {
            $wslLines[$hostAddressLoopbackIndex] = 'hostAddressLoopback=true'
            $wslConfigChanged = $true
        }
    } else {
        $insertAt = [Math]::Min($wsl2End, $wslLines.Count)
        $wslLines.Insert($insertAt, 'hostAddressLoopback=true')
        $wslConfigChanged = $true
    }
} else {
    $wslLines.Insert($wsl2End, 'networkingMode=mirrored')
    $wslLines.Insert($wsl2End + 1, 'hostAddressLoopback=true')
    $wslConfigChanged = $true
}
if ($wslConfigChanged) {
    [System.IO.File]::WriteAllLines(
        $wslConfigPath,
        $wslLines.ToArray(),
        [System.Text.UTF8Encoding]::new($false))
}

# Limit inbound WSL traffic to port 8080 and peers on the local subnet.
$wslCreatorId = '{40E0AC32-46A5-438A-A0B2-2B479E8F2E90}'
$hyperVRuleName = 'ChemVR-WSL-8080'
$hyperVRule = Get-NetFirewallHyperVRule -Name $hyperVRuleName -ErrorAction SilentlyContinue
if ($hyperVRule) {
    Set-NetFirewallHyperVRule -Name $hyperVRuleName `
        -Direction Inbound -VMCreatorId $wslCreatorId -Protocol TCP `
        -LocalPorts 8080 -RemoteAddresses LocalSubnet -Action Allow -Enabled True
} else {
    New-NetFirewallHyperVRule -Name $hyperVRuleName `
        -DisplayName 'ChemVR WSL API from local network' `
        -Direction Inbound -VMCreatorId $wslCreatorId -Protocol TCP `
        -LocalPorts 8080 -RemoteAddresses LocalSubnet -Action Allow -Enabled True | Out-Null
}

$hostFirewallRuleName = 'ChemVR-WSL-8080-LAN'
$hostFirewallRule = Get-NetFirewallRule -Name $hostFirewallRuleName -ErrorAction SilentlyContinue
if ($hostFirewallRule) {
    Set-NetFirewallRule -Name $hostFirewallRuleName -Enabled True `
        -Direction Inbound -Action Allow -Profile Any -Protocol TCP `
        -LocalPort 8080 -RemoteAddress LocalSubnet
} else {
    New-NetFirewallRule -Name $hostFirewallRuleName `
        -DisplayName 'ChemVR WSL API from local network' `
        -Direction Inbound -Action Allow -Profile Any -Protocol TCP `
        -LocalPort 8080 -RemoteAddress LocalSubnet | Out-Null
}

# Docker Desktop's broken login entry would still show its socket error popup.
$dockerRunKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if (Get-ItemProperty -Path $dockerRunKey -Name 'Docker Desktop' -ErrorAction SilentlyContinue) {
    Remove-ItemProperty -Path $dockerRunKey -Name 'Docker Desktop'
    Write-Host 'Disabled Docker Desktop auto-start; Docker Desktop remains installed.'
}

$action = New-ScheduledTaskAction `
    -Execute $wsl `
    -Argument '-d Ubuntu --exec /usr/bin/sleep infinity'
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
$settings = New-ScheduledTaskSettingsSet `
    -ExecutionTimeLimit ([TimeSpan]::Zero) `
    -StartWhenAvailable `
    -AllowStartIfOnBatteries `
    -DontStopIfGoingOnBatteries
$principal = New-ScheduledTaskPrincipal `
    -UserId $user `
    -LogonType Interactive `
    -RunLevel Limited

Register-ScheduledTask `
    -TaskName $taskName `
    -Action $action `
    -Trigger $trigger `
    -Settings $settings `
    -Principal $principal `
    -Description 'Keep Ubuntu WSL running so its systemd Docker Engine and ChemVR containers recover after sign-in.' `
    -Force | Out-Null

if ($wslConfigChanged) {
    Stop-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
    & $wsl --shutdown
    if ($LASTEXITCODE -ne 0) {
        throw 'Could not restart WSL to apply mirrored networking.'
    }
}

$task = Get-ScheduledTask -TaskName $taskName
if ($wslConfigChanged -or $task.State -ne 'Running') {
    Start-ScheduledTask -TaskName $taskName
}
Write-Host "Registered and started '$taskName' for $user."
Write-Host 'WSL mirrored networking and LAN-only TCP 8080 rules are configured.'
