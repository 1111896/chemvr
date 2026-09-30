# 任务8：VR 侧自动化验证批处理
# 团结引擎（Tuanjie 2022.3.62t15）asmdef 引用内置程序集存在解析 bug
# （"Assembly-CSharp" 名字与 GUID 两种写法均不进编译引用列表，测试程序集无法编译），
# 因此 EditMode 等价验证改用批处理自检入口：
#   ChemVRPourSetup.SelfTest        —— 任务4 读数判定 4 项 + 体积守恒 1000 次随机转移
#   ChemVRPourSetup.RequireValid    —— 倾倒接线校验
#   ChemVRAudioSetup.RequireValid   —— 音频接线校验
#   ChemVRShaderSetup.RequireValid  —— Shader/VFX 校验
#   ChemVRHandsSetup.RequireValid   —— 裸手挂载校验
#   ChemVRContentSetup.RequireT9    —— 资产登记/字体工程化校验
#   ChemVRContentSetup.RequireValid  —— 8 实验试剂覆盖校验
# 用法: powershell -ExecutionPolicy Bypass -File scripts\run-unity-tests.ps1 [-EditorPath <Tuanjie.exe>] [-ProjectPath <dir>]
param(
    [string]$EditorPath = "D:\tuanjie\2022.3.62t15\Editor\Tuanjie.exe",
    [string]$ProjectPath = "C:\Users\臣臣\Desktop\My project (1)"
)

$ErrorActionPreference = "Stop"

function Run-Batch([string]$label, [string]$method) {
    $logPath = Join-Path $env:TEMP ("chemvr-" + $label + ".log")
    Write-Host ("===== " + $label + " =====")
    $argLine = "-batchmode -quit -projectPath `"$ProjectPath`" -executeMethod $method -logFile `"$logPath`""
    $p = Start-Process -FilePath $EditorPath -ArgumentList $argLine -PassThru -NoNewWindow
    $deadline = (Get-Date).AddMinutes(10)
    while ((Get-Date) -lt $deadline) {
        $pp = Get-Process -Id $p.Id -ErrorAction SilentlyContinue
        if (-not $pp) { break }
        Start-Sleep -Seconds 5
    }
    $pp = Get-Process -Id $p.Id -ErrorAction SilentlyContinue
    if ($pp) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    if (-not (Test-Path -LiteralPath $logPath)) { Write-Host ($label + " 失败：无日志"); exit 1 }
    $content = Get-Content -LiteralPath $logPath -Encoding UTF8 -Raw
    $successMarker = $content -match "Exiting batchmode successfully now|Exiting batchmode successfully|全部通过"
    $failureMarker = $content -match "Fatal Error|Crash!!!|ScriptCompilation[^\r\n]*(failed|error)|error CS|未通过|构建失败|Tundra build failed|Exception"
    if ($successMarker -and -not $failureMarker) {
        Write-Host ($label + " 通过（日志确认 batchmode 成功）")
    } else {
        Write-Host ($label + " 失败，日志尾部：")
        Get-Content -LiteralPath $logPath -Encoding UTF8 | Select-Object -Last 15
        exit 1
    }
}

Run-Batch "chemvr-selftest-editmode" "ChemistryLab.EditorTools.ChemVRPourSetup.SelfTest"
Run-Batch "chemvr-valid-pour" "ChemistryLab.EditorTools.ChemVRPourSetup.RequireValid"
Run-Batch "chemvr-valid-audio" "ChemistryLab.EditorTools.ChemVRAudioSetup.RequireValid"
Run-Batch "chemvr-valid-shader" "ChemistryLab.EditorTools.ChemVRShaderSetup.RequireValid"
Run-Batch "chemvr-valid-hands" "ChemistryLab.EditorTools.ChemVRHandsSetup.RequireValid"
Run-Batch "chemvr-valid-content" "ChemistryLab.EditorTools.ChemVRContentSetup.RequireValid"
Run-Batch "chemvr-valid-t9" "ChemistryLab.EditorTools.ChemVRContentSetup.RequireT9"
Run-Batch "chemvr-valid-stations" "ChemistryLab.EditorTools.ChemVRLabStationsSetup.RequireValid"

Write-Host "===== 自动化验证全部通过 ====="
