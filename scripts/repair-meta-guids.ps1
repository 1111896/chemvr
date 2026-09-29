#requires -Version 5.1
<#
  ChemVR meta GUID 修复脚本
  现象：部分 .meta 的 guid 被写成 base64 串（非 Unity/团结引擎标准的 32 位十六进制），
        引擎无法据此建立脚本/资产引用，导致场景与预制体中相关组件丢失（missing / 被清理）。
  做法：扫描所有非 32hex 的 meta guid，按 MD5(旧guid) 确定性映射为新的合法 32hex guid，
        校验全局唯一后写回；同时把所有序列化文件中的旧 guid 引用替换为新 guid。
  用法：
    powershell -ExecutionPolicy Bypass -File scripts\repair-meta-guids.ps1              # dry-run，只报告
    powershell -ExecutionPolicy Bypass -File scripts\repair-meta-guids.ps1 -Apply        # 实际修复（含备份）
#>
param(
    [switch]$Apply,
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'
$AssetsRoot = Join-Path $ProjectRoot 'Assets'

function Get-GuidLine {
    param([string]$Path)
    foreach ($l in [System.IO.File]::ReadAllLines($Path)) {
        if ($l.StartsWith('guid:')) { return $l }
    }
    return $null
}

function New-DeterministicGuid {
    param([string]$Seed)
    $md5 = [System.Security.Cryptography.MD5]::Create()
    try {
        $bytes = $md5.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($Seed))
        $sb = New-Object System.Text.StringBuilder
        foreach ($b in $bytes) { [void]$sb.Append($b.ToString('x2')) }
        return $sb.ToString()
    }
    finally { $md5.Dispose() }
}

Write-Host "== ChemVR meta GUID 修复 =="
Write-Host ("项目根目录: {0}" -f $ProjectRoot)
Write-Host ("模式: {0}" -f ($(if ($Apply) { '实际修复(-Apply)' } else { 'dry-run（仅报告）' })))

# 1) 收集全部 meta 及其 guid
$allMeta = Get-ChildItem -LiteralPath $AssetsRoot -Recurse -File -Filter '*.meta'
$validGuids = New-Object System.Collections.Generic.HashSet[string]
$bad = New-Object System.Collections.Generic.List[object]

foreach ($m in $allMeta) {
    $line = Get-GuidLine -Path $m.FullName
    if (-not $line) { continue }
    $g = $line.Substring(5).Trim()
    if ($g -match '^[0-9a-f]{32}$') {
        [void]$validGuids.Add($g)
    }
    else {
        $bad.Add([pscustomobject]@{ Meta = $m; OldGuid = $g }) | Out-Null
    }
}

Write-Host ("meta 总数: {0}，合法 guid: {1}，待修复: {2}" -f $allMeta.Count, $validGuids.Count, $bad.Count)

# 2) 为损坏 guid 确定性生成新 guid，并做全局唯一校验
$map = New-Object 'System.Collections.Generic.Dictionary[string,string]'   # 旧 -> 新
$newUsed = New-Object System.Collections.Generic.HashSet[string]
$collisions = New-Object System.Collections.Generic.List[string]

foreach ($item in $bad) {
    $new = New-DeterministicGuid -Seed $item.OldGuid
    if ($map.ContainsKey($item.OldGuid)) { continue }   # 同一旧 guid 共享一个新 guid
    if ($validGuids.Contains($new) -or -not $newUsed.Add($new)) {
        # 极小概率冲突：追加路径盐再哈希
        $new = New-DeterministicGuid -Seed ($item.OldGuid + '|' + $item.Meta.FullName)
        if ($validGuids.Contains($new) -or -not $newUsed.Add($new)) {
            $collisions.Add($item.Meta.FullName) | Out-Null
            continue
        }
    }
    $map[$item.OldGuid] = $new
}

if ($collisions.Count -gt 0) {
    Write-Host "存在无法消解的 guid 冲突，已中止（未写入任何文件）：" -ForegroundColor Red
    $collisions | ForEach-Object { Write-Host "  $_" }
    exit 1
}

Write-Host ("生成新 guid 映射: {0} 条，全局唯一性校验通过。" -f $map.Count)

# 3) 统计序列化文件中对旧 guid 的引用
$serialExt = @('.unity', '.prefab', '.asset', '.controller', '.mat', '.physicMaterial', '.asmdef', '.json', '.preset')
$serialFiles = Get-ChildItem -LiteralPath $AssetsRoot -Recurse -File | Where-Object { $serialExt -contains $_.Extension.ToLowerInvariant() }
$refHits = 0
foreach ($f in $serialFiles) {
    $text = $null
    try { $text = [System.IO.File]::ReadAllText($f.FullName) } catch { continue }
    foreach ($old in $map.Keys) {
        if ($text.Contains($old)) { $refHits++ }
    }
}
Write-Host ("序列化文件中对旧 guid 的引用点: {0}" -f $refHits)

if (-not $Apply) {
    Write-Host "dry-run 完成，未修改任何文件。加 -Apply 执行实际修复。"
    exit 0
}

# 4) 备份
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupRoot = Join-Path $ProjectRoot ("outputs\meta-backup-" + $stamp)
New-Item -ItemType Directory -Force -Path $backupRoot | Out-Null

# 5) 写回 meta guid
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$changedMeta = 0
foreach ($item in $bad) {
    if (-not $map.ContainsKey($item.OldGuid)) { continue }
    $rel = $item.Meta.FullName.Substring($ProjectRoot.Length + 1)
    $bakPath = Join-Path $backupRoot $rel
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $bakPath) | Out-Null
    [System.IO.File]::Copy($item.Meta.FullName, $bakPath, $true)

    $lines = [System.IO.File]::ReadAllLines($item.Meta.FullName)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i].StartsWith('guid:')) {
            $lines[$i] = 'guid: ' + $map[$item.OldGuid]
        }
    }
    [System.IO.File]::WriteAllText($item.Meta.FullName, ($lines -join "`r`n") + "`r`n", $utf8NoBom)
    $changedMeta++
}
Write-Host ("已修复 meta: {0}" -f $changedMeta)

# 6) 替换序列化文件中的旧 guid 引用
$changedRefs = 0
foreach ($f in $serialFiles) {
    $text = $null
    try { $text = [System.IO.File]::ReadAllText($f.FullName) } catch { continue }
    $original = $text
    foreach ($old in $map.Keys) {
        if ($text.Contains($old)) { $text = $text.Replace($old, $map[$old]) }
    }
    if ($text -ne $original) {
        $rel = $f.FullName.Substring($ProjectRoot.Length + 1)
        $bakPath = Join-Path $backupRoot $rel
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $bakPath) | Out-Null
        [System.IO.File]::Copy($f.FullName, $bakPath, $true)
        [System.IO.File]::WriteAllText($f.FullName, $text, $utf8NoBom)
        $changedRefs++
    }
}
Write-Host ("替换引用的序列化文件: {0}" -f $changedRefs)

# 7) 输出映射表
$mapCsv = Join-Path $ProjectRoot 'outputs\guid-repair-map.csv'
$rows = foreach ($kv in $map) { [pscustomobject]@{ oldGuid = $kv.Key; newGuid = $kv.Value } }
$rows | Export-Csv -LiteralPath $mapCsv -NoTypeInformation -Encoding UTF8
Write-Host ("映射表已输出: {0}" -f $mapCsv)
Write-Host ("备份目录: {0}" -f $backupRoot)
Write-Host "修复完成。"
