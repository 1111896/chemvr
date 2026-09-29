# ChemVR 一键 CI 流水线。
# 串行执行：后端测试与打包 → Unity 双程序集编译与 Android 前置检查 → 引擎批处理自检 → 运行冒烟实测。
# 任意一步失败即退出码 1，不得跳过或声称通过。
#
# 用法：
#   powershell -ExecutionPolicy Bypass -File scripts\ci.ps1                  # 全量
#   powershell -ExecutionPolicy Bypass -File scripts\ci.ps1 -SkipUnityTests  # 无引擎环境（跳过引擎批处理自检）
#   powershell -ExecutionPolicy Bypass -File scripts\ci.ps1 -SkipSmoke       # 跳过启动服务的冒烟（快查）
param(
    [switch]$SkipUnityTests,
    [switch]$SkipSmoke
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$gitDir = Join-Path $root '.git'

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

Write-Host 'ChemVR CI Pipeline' -ForegroundColor Green
Write-Host "Root: $root"

Step '0. Repository sanity'
if (-not (Test-Path -LiteralPath $gitDir)) {
    Fail 'Project has no .git repository. Run: git init && git add -A && git commit'
}
Push-Location $root
try {
    & git rev-parse --short HEAD
    if ($LASTEXITCODE -ne 0) { Fail 'git rev-parse failed.' }
}
finally {
    Pop-Location
}

Step '1. Backend tests, packaging, Unity compile, Android prerequisites'
& (Join-Path $PSScriptRoot 'verify.ps1')
if ($LASTEXITCODE -ne 0) { Fail 'verify.ps1 failed.' }

if (-not $SkipUnityTests) {
    Step '2. Unity Editor batchmode self-checks (run-unity-tests.ps1)'
    $editor = 'D:\tuanjie\2022.3.62t15\Editor\Tuanjie.exe'
    if (-not (Test-Path -LiteralPath $editor)) {
        Fail "Tuanjie editor not found: $editor (pass -SkipUnityTests to skip)"
    }
    & (Join-Path $PSScriptRoot 'run-unity-tests.ps1')
    if ($LASTEXITCODE -ne 0) { Fail 'run-unity-tests.ps1 failed.' }
}

if (-not $SkipSmoke) {
    Step '3. Runtime smoke test (starts packaged jar, asserts core loop)'
    & (Join-Path $PSScriptRoot 'smoke.ps1')
    if ($LASTEXITCODE -ne 0) { Fail 'smoke.ps1 failed.' }
}

Write-Host ''
Write-Host 'CI: ALL PASSED' -ForegroundColor Green
