# Synchronize the latest ADB acceptance run into the closeout summary and report.
param(
    [string]$EvidenceRoot = (Join-Path (Split-Path -Parent $PSScriptRoot) 'screenshots\acceptance-2026-10-28'),
    [string]$SummaryPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'outputs\vr_acceptance_2026-10-28\run-summary.json'),
    [string]$ReportPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'outputs\vr_acceptance_2026-10-28\VR结项验收报告.md')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$evidence = [System.IO.Path]::GetFullPath($EvidenceRoot)
$summaryFile = [System.IO.Path]::GetFullPath($SummaryPath)
$reportFile = [System.IO.Path]::GetFullPath($ReportPath)
$runFile = Join-Path $evidence 'vr-acceptance-run.json'

foreach ($requiredFile in @($runFile, $summaryFile, $reportFile)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Required VR acceptance artifact is missing: $requiredFile"
    }
}

$run = Get-Content -LiteralPath $runFile -Raw -Encoding UTF8 | ConvertFrom-Json
$summary = Get-Content -LiteralPath $summaryFile -Raw -Encoding UTF8 | ConvertFrom-Json
if ($run.packageId -ne $summary.formalPackageId) {
    throw "Acceptance package id '$($run.packageId)' does not match formal package id '$($summary.formalPackageId)'."
}
if ($run.apkSha256 -and $run.apkSha256 -ne $summary.apk.sha256) {
    throw 'Acceptance APK SHA256 does not match the closeout APK receipt.'
}

function Set-JsonProperty {
    param(
        [Parameter(Mandatory = $true)][psobject]$Object,
        [Parameter(Mandatory = $true)][string]$Name,
        [AllowNull()][object]$Value
    )
    $property = $Object.PSObject.Properties[$Name]
    if ($null -ne $property) {
        $property.Value = $Value
    } else {
        $Object | Add-Member -MemberType NoteProperty -Name $Name -Value $Value
    }
}

$deviceAcceptance = $summary.deviceAcceptance
Set-JsonProperty $deviceAcceptance 'status' $run.status
Set-JsonProperty $deviceAcceptance 'questOrPicoConnected' ($null -ne $run.device)
Set-JsonProperty $deviceAcceptance 'deviceDiscoveryAttempted' ([string]$run.adbDevicesOutput -notmatch '^adb\.exe unavailable')
Set-JsonProperty $deviceAcceptance 'adbServerRestartedBeforeLastRun' ([bool]$run.adbServerRestartedBeforeLastRun)
Set-JsonProperty $deviceAcceptance 'adbPath' $run.adbPath
Set-JsonProperty $deviceAcceptance 'adbDevicesOutput' $run.adbDevicesOutput
Set-JsonProperty $deviceAcceptance 'lastRunUtc' $run.generatedAt
Set-JsonProperty $deviceAcceptance 'command' 'scripts/accept-vr.ps1'
Set-JsonProperty $deviceAcceptance 'evidenceRoot' ([System.IO.Path]::GetRelativePath($root, $evidence).Replace('\', '/'))
Set-JsonProperty $deviceAcceptance 'manualChecklist' $run.manualChecklist
Set-JsonProperty $deviceAcceptance 'manualRecordingRequired' ([bool]$run.manualRecordingRequired)
Set-JsonProperty $deviceAcceptance 'manualItemsPending' @($run.manualItems)

if ($run.discoveryDiagnostics) {
    Set-JsonProperty $deviceAcceptance 'adbMdnsServicesFound' ([bool]$run.discoveryDiagnostics.adbMdnsServicesFound)
    Set-JsonProperty $deviceAcceptance 'adbMdnsServicesOutput' $run.discoveryDiagnostics.adbMdnsServicesOutput
    Set-JsonProperty $deviceAcceptance 'windowsPnpAvailable' ([bool]$run.discoveryDiagnostics.windowsPnpAvailable)
    Set-JsonProperty $deviceAcceptance 'windowsPnpQuestPicoFound' ([bool]$run.discoveryDiagnostics.windowsPnpQuestPicoFound)
    Set-JsonProperty $deviceAcceptance 'windowsPnpDevices' @($run.discoveryDiagnostics.windowsPnpDevices)
    Set-JsonProperty $deviceAcceptance 'windowsPnpError' $run.discoveryDiagnostics.windowsPnpError
}

$isInstalled = $run.status -eq 'installed-and-launched' -and
    [bool]$run.installed -and
    [bool]$run.launchCommandSucceeded -and
    -not [string]::IsNullOrWhiteSpace([string]$run.packagePath)
Set-JsonProperty $summary.status 'questPicoDeviceVerified' $isInstalled
Set-JsonProperty $summary.status 'manualRecordingRequired' ([bool]$run.manualRecordingRequired)
Set-JsonProperty $summary.status 'formalItemsPendingRealDevice' @($run.manualItems)
Set-JsonProperty $summary 'generatedAtUtc' ([DateTime]::UtcNow.ToString('O'))

$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
$summaryTemp = "$summaryFile.tmp"
[System.IO.File]::WriteAllText(
    $summaryTemp,
    ($summary | ConvertTo-Json -Depth 20) + [Environment]::NewLine,
    $utf8NoBom
)
Move-Item -LiteralPath $summaryTemp -Destination $summaryFile -Force

$report = Get-Content -LiteralPath $reportFile -Raw -Encoding UTF8
$safeDevices = ([string]$run.adbDevicesOutput).TrimEnd()
$runTime = try {
    ([DateTime]$run.generatedAt).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')
}
catch {
    ([DateTime]::Parse([string]$run.generatedAt)).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')
}
if ($run.status -eq 'installed-and-launched') {
    $device = $run.device
    $manufacturer = ([string]$device.manufacturer) -replace '[\r\n`|]', ' '
    $model = ([string]$device.model) -replace '[\r\n`|]', ' '
    $serial = ([string]$device.serial) -replace '[\r\n`|]', ' '
    $processId = ([string]$run.processId) -replace '[\r\n`|]', ' '
    $stateText = @(
        ("设备识别为 {0} {1}，序列号 {2}。APK {3} 已安装，启动命令成功，进程 ID：{4}。安装、启动、设备信息和 logcat 已保存在 {5}/。" -f
            $manufacturer, $model, $serial, $summary.formalPackageId, $processId, $deviceAcceptance.evidenceRoot),
        '',
        '本轮 ADB 设备列表：',
        '',
        '```text',
        $safeDevices,
        '```',
        '',
        '仍需人工完成验收表第 4–21 项并按清单保存头显录屏/截图。设备连接和安装启动不代表交互验收全部通过。'
    ) -join "`n"
} elseif ($run.status -eq 'blocked') {
    $reason = ([string]$run.reason) -replace '[\r\n`|]', ' '
    $discoveryAttempted = -not ([string]$run.adbDevicesOutput -match '^adb\.exe unavailable')
    if (-not $discoveryAttempted) {
        $pnpStatus = if (-not $run.discoveryDiagnostics.windowsPnpAvailable) {
            '无法查询'
        } elseif ($run.discoveryDiagnostics.windowsPnpQuestPicoFound) {
            '发现头显条目'
        } else {
            '未发现头显条目'
        }
        $stateText = @(
            "最近一次验收执行：$runTime UTC。",
            '',
            "验收受阻：$reason",
            'ADB 未启动，因此本轮没有执行设备列表、授权状态或 mDNS 探测。',
            "Windows 即插即用：$pnpStatus。",
            '',
            '```text',
            $safeDevices,
            '```',
            '',
            '安装、启动、设备信息和 logcat 均未尝试。验收脚本已保存本次 APK 指纹和工具缺失状态。安装 Android Platform-Tools 或提供 adb.exe 路径后重新运行：',
            '',
            '```powershell',
            '.\scripts\accept-vr.ps1 -AdbPath <path-to-adb.exe>',
            '```'
        ) -join "`n"
    } else {
    $diagnosticsText = @()
    if ($run.discoveryDiagnostics) {
        $pnpStatus = if (-not $run.discoveryDiagnostics.windowsPnpAvailable) {
            '无法查询'
        } elseif ($run.discoveryDiagnostics.windowsPnpQuestPicoFound) {
            '发现头显条目'
        } else {
            '未发现头显条目'
        }
        $mdnsStatus = if ($run.discoveryDiagnostics.adbMdnsServicesFound) {
            '发现服务'
        } else {
            '未发现服务'
        }
        $diagnosticsText = @(
            "Windows 即插即用：$pnpStatus；ADB mDNS：$mdnsStatus。"
        )
        if ($run.discoveryDiagnostics.windowsPnpError) {
            $pnpError = ([string]$run.discoveryDiagnostics.windowsPnpError) -replace '[\r\n`|]', ' '
            $diagnosticsText += "Windows 设备枚举错误：$pnpError"
        }
    }
    $diagnosticsLine = ($diagnosticsText -join ' ')
    $stateText = @(
        "最近一次设备检测：$runTime UTC。",
        '',
        "本轮检测受阻：$reason",
        $diagnosticsLine,
        '',
        '```text',
        $safeDevices,
        '```',
        '',
        "未发现已授权的 Quest/PICO。验收脚本已将阻塞状态、APK 指纹及 ADB 输出保存在 $($deviceAcceptance.evidenceRoot)/，并生成 $($deviceAcceptance.evidenceRoot)/$($run.manualChecklist) 供第 4–21 项归档；清单不代表项目已通过。接入并授权头显后，在项目根目录重新运行：",
        '',
        '```powershell',
        '.\scripts\accept-vr.ps1',
        '```'
    ) -join "`n"
    }
} else {
    $stage = ([string]$run.stage) -replace '[\r\n`|]', ' '
    $reason = ([string]$run.reason) -replace '[\r\n`|]', ' '
    $stateText = @(
        "最近一次设备检测：$runTime UTC。",
        '',
        "设备身份已通过，但验收在 $stage 阶段失败：$reason",
        '',
        '设备信息、安装/启动输出和可能的 logcat 已保存到验收证据目录。当前不能把该设备或验收项标记为通过；修复失败阶段后重新运行：',
        '',
        '```powershell',
        '.\scripts\accept-vr.ps1',
        '```'
    ) -join "`n"
}

$lanAddress = [string]$summary.automatedChecks[-1].wlanIpv4
$replacement = @"
## 真机状态与后续验收

$stateText

第 19 项使用 `prepare-lan.ps1` 当次发现的 WLAN 地址，最近发现值为 $lanAddress，地址可能随网络变化。
"@
$acceptanceSectionPattern = '(?s)## 真机状态与后续验收\s+.*?(?=\s+## 交付物)'
if (-not [regex]::IsMatch($report, $acceptanceSectionPattern)) {
    throw 'Could not locate the VR device acceptance section in the closeout report.'
}
$updatedReport = [regex]::Replace($report, $acceptanceSectionPattern, $replacement)
$reportTemp = "$reportFile.tmp"
[System.IO.File]::WriteAllText($reportTemp, $updatedReport, $utf8NoBom)
Move-Item -LiteralPath $reportTemp -Destination $reportFile -Force

Write-Host "VR closeout summary synchronized from $runFile" -ForegroundColor Green
