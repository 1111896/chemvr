param(
    [switch]$IncludeFullProject
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "outputs\quarterly_report_2026_q3"
$package = Join-Path $root "00_ChemVR_季度填报附件包_提交版"
$zip = Join-Path $root "00_ChemVR_季度填报附件包_提交版.zip"

# The old package at the project root is intentionally preserved.  This script
# only recreates the new 00_ package and never copies a package into itself.
$rootFull = [IO.Path]::GetFullPath($root).TrimEnd('\')
$packageFull = [IO.Path]::GetFullPath($package)
if ($packageFull -eq $rootFull -or -not $packageFull.StartsWith($rootFull + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw "Refusing to package outside the project root: $package"
}
if (Test-Path -LiteralPath $package -PathType Container) {
    Remove-Item -LiteralPath $package -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $package | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $package "本机运行证据") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $package "截图与视觉资产") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $package "项目支撑文档") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $package "源码证据") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $package "内部填报指南") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $package "视频证据") | Out-Null

function Copy-File([string]$Source, [string]$Destination) {
    if (-not (Test-Path -LiteralPath $Source -PathType Leaf)) {
        Write-Warning "Missing evidence file: $Source"
        return
    }
    Copy-Item -LiteralPath $Source -Destination $Destination -Force
}

# Formal deliverables stay at the package root.  Prefer the standalone
# evidence-rich report; keep the older mixed report outside this final package.
$formalPdf = Join-Path $out "ChemVR_2026年第三季度项目进展报告_正式版.pdf"
$formalDocx = Join-Path $out "ChemVR_2026年第三季度项目进展报告_正式版.docx"
if (-not (Test-Path -LiteralPath $formalPdf -PathType Leaf) -or
    -not (Test-Path -LiteralPath $formalDocx -PathType Leaf)) {
    throw "Standalone formal report is missing. Generate scripts\generate_formal_report.py before packaging."
}
Copy-File $formalPdf (Join-Path $package "ChemVR_2026年第三季度项目进展报告.pdf")
Copy-File $formalDocx (Join-Path $package "ChemVR_2026年第三季度项目进展报告.docx")
Copy-File (Join-Path $out "运行截图与代码证据索引.md") (Join-Path $package "运行截图与代码证据索引.md")
Copy-File (Join-Path $out "ChemVR_本机展示证据串联.mp4") (Join-Path $package "视频证据\ChemVR_本机展示证据串联.mp4")
Copy-File (Join-Path $out "ChemVR_本机连续录屏_正式版.mp4") (Join-Path $package "视频证据\ChemVR_本机连续录屏_正式版.mp4")
Copy-File (Join-Path $out "ChemVR_本机答辩展示合辑.mp4") (Join-Path $package "视频证据\ChemVR_本机答辩展示合辑.mp4")

# Internal copy/paste material is kept out of the formal root.
Copy-File (Join-Path $out "季度填报逐栏复制版.md") (Join-Path $package "内部填报指南\季度填报逐栏复制版.md")
Copy-File (Join-Path $out "填报速查卡.md") (Join-Path $package "内部填报指南\填报速查卡.md")

$localEvidence = @(
    "本机教师端数据快照.json",
    "本机接口响应快照.json",
    "本机运行-教师端数据总览-实时.png",
    "本机运行-教师端实验管理-实时.png",
    "本机运行-教师端学生管理-实时.png",
    "本机运行-教师端风险监控-实时.png",
    "本机运行-教师端成绩查询-实时.png",
    "本机运行-教师端操作日志-实时.png",
    "本机运行-教师端AI知识库-实时.png",
    "本机运行-教师端AI分析-实时.png",
    "本机运行-数字大屏-实时.png",
    "本机运行-系统监控-实时.png",
    "本机运行-系统健康接口.png",
    "本机运行-Python服务健康.png",
    "本机运行-系统健康卡片.png",
    "本机运行-Python服务状态卡.png",
    "本机运行-捕获探针遥测.png"
)
foreach ($name in $localEvidence) {
    Copy-File (Join-Path $out $name) (Join-Path $package "本机运行证据\$name")
}

$captureDir = Join-Path $root "Builds\Windows\CaptureEvidence"
if (Test-Path -LiteralPath $captureDir -PathType Container) {
    $captureOut = Join-Path $package "本机运行证据\Windows展示程序捕获"
    New-Item -ItemType Directory -Force -Path $captureOut | Out-Null
    Get-ChildItem -LiteralPath $captureDir -File | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $captureOut -Force
    }
}

$visualEvidence = @(
    "VR本机运行证据总览.png",
    "VR展示程序本机运行截图.png",
    "chemvr-mentor-normalized.png",
    "chemvr-logo-normalized.png",
    "chemvr-acceptance-normalized.png"
)
foreach ($name in $visualEvidence) {
    Copy-File (Join-Path $out $name) (Join-Path $package "截图与视觉资产\$name")
}
# Keep the strongest reviewed v4 assets at the visual-assets root so the
# first directory opened by a reviewer immediately shows the polished visual.
Copy-File (Join-Path $out "visual_v4_candidates\ChemVR_概念主视觉-v4-evidence-linked.png") (Join-Path $package "截图与视觉资产\ChemVR_概念主视觉-v4-evidence-linked.png")
Copy-File (Join-Path $out "visual_v4_candidates\VR技术架构图-v4.png") (Join-Path $package "截图与视觉资产\VR技术架构图-v4.png")
Copy-File (Join-Path $out "visual_v4_candidates\VR交互闭环图-v4.png") (Join-Path $package "截图与视觉资产\VR交互闭环图-v4.png")
Copy-File (Join-Path $out "visual_v4_candidates\VR本机运行证据总览-v4.png") (Join-Path $package "截图与视觉资产\VR本机运行证据总览-v4.png")

# Keep reviewed v4 candidates separate from the evidence originals.  They are
# optional design assets, not proof of runtime completion.
$candidateOut = Join-Path $package "截图与视觉资产\视觉资产候选"
New-Item -ItemType Directory -Force -Path $candidateOut | Out-Null
$candidateNames = @(
    "ChemVR_概念主视觉-v4-evidence-linked.png",
    "ChemVR_概念主视觉-v4-light.png",
    "ChemVR_概念主视觉-v4-dark.png",
    "VR技术架构图-v4.png",
    "VR交互闭环图-v4.png",
    "VR本机运行证据总览-v4.png",
    "VISUAL_AUDIT_v4.md"
)
foreach ($name in $candidateNames) {
    Copy-File (Join-Path $out "visual_v4_candidates\$name") (Join-Path $candidateOut $name)
}

$formalSupportDocs = @(
    "项目申报书.md",
    "项目完成度审计.md",
    "运行截图与代码证据索引.md",
    "真机验收操作指引.md",
    "教学实证采集方案.md",
    "教学实证采集工具包.md",
    "实验指导书.md",
    "使用手册.md",
    "VR侧改进说明.md",
    "VR专项证据索引.md",
    "APK构建与真机部署指引.md"
)
foreach ($name in $formalSupportDocs) {
    $source = Join-Path $root ("ChemVR_季度填报附件包_提交版\项目支撑文档\" + $name)
    Copy-File $source (Join-Path $package "项目支撑文档\$name")
}

$sourceEvidence = @(
    "Assets\Scripts\UI\VRShowcaseDirector.cs",
    "Assets\Scripts\UI\VRShowcaseCaptureProbe.cs",
    "Assets\Scripts\UI\ShowcaseSpatialCues.cs",
    "Assets\Scripts\UI\AutoPourDemo.cs",
    "Assets\Scripts\UI\VRDataWall.cs",
    "Assets\Scripts\AI\AIQuestionAnswering.cs",
    "chemvr-springboot\src\main\java\com\example\chemvr\controller\VRApiController.java",
    "scripts\capture_local_evidence.js",
    "scripts\generate_quarterly_report.py",
    "scripts\generate_formal_report.py",
    "scripts\create_evidence_reel.py",
    "scripts\capture_continuous_reel.ps1",
    "scripts\verify-showcase-capture.ps1"
)
foreach ($relative in $sourceEvidence) {
    $source = Join-Path $root $relative
    $target = Join-Path $package ("源码证据\" + ([IO.Path]::GetFileName($relative)))
    Copy-File $source $target
}

$readme = @"
ChemVR 季度填报附件包（提交版）
生成日期：2026-10-16

核心内容：
- 63页正式项目进展报告（PDF / DOCX，位于包根部）
- 教师端 localhost 实时页面、AI页面、系统健康和探针截图
- Unity Windows展示程序 5阶段原图与 capture-manifest.txt
- 本机捕获探针遥测板（FPS、运行时错误、阶段文件、manifest）
- 本机展示证据串联 MP4（帧串联预览）
- 本机连续证据录屏正式版 MP4（Unity/localhost证据帧平滑串联）
- 本机答辩展示合辑 MP4（本机运行证据 + 设计资产 + 证据边界）
- v4目标体验主视觉、系统架构图、交互闭环图、证据边界图、服务状态卡和源码证据

目录约定：
- 包根部：正式项目进展报告、运行证据索引和提交说明；
- 内部填报指南\：季度填报逐栏复制版、填报速查卡，仅供填报准备使用；
- 项目支撑文档\：正式项目佐证、验收指引和实证工具，不放内部填报指南；
- 本包为项目根目录下的独立 00_ 提交包，未嵌套旧包，也不包含 ZIP 自身。

视频说明：
- `视频证据\ChemVR_本机展示证据串联.mp4` 是由本机运行证据帧生成的展示串联预览；
- `视频证据\ChemVR_本机连续录屏_正式版.mp4` 是由本机 Unity/localhost证据帧制作的 1280×720 平滑串联预览；
- `视频证据\ChemVR_本机答辩展示合辑.mp4` 包含安全路径、AI拦截、后果模拟、AI问答、学情同步、探针、系统状态以及设计资产；
- 视频中的本机页面和Unity帧用于证明当前工程链路，概念图和架构图均明确标注为设计资产；
- 以上视频均不是 Quest/PICO 头显现场录屏，真机录屏应在设备验收后补入 `screenshots\acceptance-日期\`。

证据边界：
- localhost 页面、Unity Windows截图和 manifest 为本机运行证据；
- 教师端页面中的演示数据用于验证页面/接口链路，不等同于真实课堂样本；
- Unity Windows桌面镜像不等同于 Quest/PICO 真机录屏；
- 真机权限、课堂效果和教学实证数据按验收指引后续归档。
"@
Set-Content -LiteralPath (Join-Path $package "README_提交说明.txt") -Value $readme -Encoding UTF8

$guideReadme = @"
内部填报指南

本目录仅用于季度填报准备，不属于正式项目成果报告正文。
建议先阅读“填报速查卡.md”，再按“季度填报逐栏复制版.md”逐栏粘贴并根据平台实际字段复核。
"@
Set-Content -LiteralPath (Join-Path $package "内部填报指南\README_使用说明.txt") -Value $guideReadme -Encoding UTF8

$videoReadme = @"
本机展示证据串联视频

文件：ChemVR_本机展示证据串联.mp4
来源：Builds\Windows\CaptureEvidence 五阶段PNG、本机教师端数字大屏、Capture Probe遥测板、系统状态卡片
用途：附件预览、答辩串联、证明本机证据之间的叙事顺序
边界：这是桌面运行帧串联预览，不是 Quest/PICO 头显现场录屏；真机录屏需在设备验收后追加。

本机连续证据录屏正式版

文件：ChemVR_本机连续录屏_正式版.mp4
来源：本机 Unity/localhost证据帧的平滑串联预览
用途：展示安全操作、AI拦截、后果模拟、AI问答、教师端大屏、探针和系统健康状态
边界：这是本机证据帧录屏，不是 Quest/PICO 头显现场录屏；真机录屏需在设备验收后追加。

本机答辩展示合辑

文件：ChemVR_本机答辩展示合辑.mp4
内容：本机运行证据帧、教师端页面、探针状态和设计资产的连续展示，适合答辩时一键播放。
边界：合辑是本机证据与设计资产预览，不是 Quest/PICO 头显现场录屏。
"@
Set-Content -LiteralPath (Join-Path $package "视频证据\README_视频说明.txt") -Value $videoReadme -Encoding UTF8

if ($IncludeFullProject) {
    Write-Warning "IncludeFullProject is reserved for local archival and is not included in the submission ZIP."
}

if (Test-Path -LiteralPath $zip -PathType Leaf) {
    Remove-Item -LiteralPath $zip -Force
}
Compress-Archive -LiteralPath $package -DestinationPath $zip -CompressionLevel Optimal -Force

Write-Output "PACKAGE=$package"
Write-Output "ZIP=$zip"
Write-Output ("FILES=" + ((Get-ChildItem -LiteralPath $package -Recurse -File).Count))
Write-Output ("ZIP_BYTES=" + (Get-Item -LiteralPath $zip).Length)
