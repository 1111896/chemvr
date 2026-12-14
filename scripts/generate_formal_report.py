from __future__ import annotations

"""Build the formal ChemVR quarterly progress report.

This module intentionally keeps the evidence-rich engineering dossier separate
from the copy-ready form material.  It reuses the image normalisation,
diagram-generation, table, code-excerpt and page-number helpers from the
original report generator, while producing a clean formal title and a
technology-first narrative.
"""

import sys
from pathlib import Path
from xml.sax.saxutils import escape as xml_escape

from docx import Document
from docx.enum.table import WD_CELL_VERTICAL_ALIGNMENT, WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Cm, Pt, RGBColor

from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER
from reportlab.lib.styles import ParagraphStyle, getSampleStyleSheet
from reportlab.lib.units import cm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (
    BaseDocTemplate,
    Frame,
    Image as PdfImage,
    PageBreak,
    PageTemplate,
    Paragraph,
    Spacer,
    Table,
    TableStyle,
)


SCRIPT_DIR = Path(__file__).resolve().parent
ROOT = SCRIPT_DIR.parents[0]
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import generate_quarterly_report as base  # noqa: E402


OUT_DIR = ROOT / "outputs" / "quarterly_report_2026_q3"
DOCX_PATH = OUT_DIR / "ChemVR_2026年第三季度项目进展报告_正式版.docx"
PDF_PATH = OUT_DIR / "ChemVR_2026年第三季度项目进展报告_正式版.pdf"
VIDEO_PATH = OUT_DIR / "ChemVR_本机展示证据串联.mp4"
OUT_DIR.mkdir(parents=True, exist_ok=True)
VISUAL_V3_DIR = OUT_DIR / "visual_v3_candidates"
VISUAL_V4_DIR = OUT_DIR / "visual_v4_candidates"

# Keep the shared asset factory pointed at the common output directory.
base.OUT_DIR = OUT_DIR
base.DOCX_PATH = DOCX_PATH
base.PDF_PATH = PDF_PATH

# Premium visual assets are kept in versioned candidate folders so the formal
# report can adopt a reviewed set without changing raw evidence generation.
PREMIUM_CONCEPT = VISUAL_V4_DIR / "ChemVR_概念主视觉-v4-evidence-linked.png"
PREMIUM_ARCHITECTURE = VISUAL_V4_DIR / "VR技术架构图-v4.png"
PREMIUM_INTERACTION = VISUAL_V4_DIR / "VR交互闭环图-v4.png"
PREMIUM_EVIDENCE_MAP = VISUAL_V4_DIR / "VR本机运行证据总览-v4.png"


def _visual(preferred: Path, fallback: Path) -> Path:
    return preferred if preferred.exists() else fallback

NAVY = base.NAVY
BLUE = base.BLUE
CYAN = base.CYAN
GREEN = base.GREEN
AMBER = base.AMBER
RED = base.RED
PALE_GRAY = base.PALE_GRAY
MID_GRAY = base.MID_GRAY
GRID = base.GRID


def _appendix_local_items():
    return [
        (base.LIVE_DASHBOARD, "附录图A1 本机运行教师端数据总览（localhost页面）"),
        (base.LIVE_EXPERIMENTS, "附录图A2 本机运行实验管理页面（实验资源与状态）"),
        (base.LIVE_DANGER, "附录图A3 本机运行风险监控页面（等级与决策时间线）"),
        (base.LIVE_SYSTEM, "附录图A4 本机运行系统健康接口原始页面"),
        (base.LIVE_PYTHON, "附录图A5 本机运行Python辅助服务健康接口"),
        (base.LIVE_SYSTEM_CARD, "附录图A6 本机运行系统状态卡片"),
        (base.LIVE_PYTHON_CARD, "附录图A7 本机运行Python服务状态卡片"),
        (base.LIVE_BIGSCREEN, "附录图A8 本机运行数字大屏（演示数据快照）"),
        (base.LIVE_MONITOR, "附录图A9 本机运行系统可观测性监控"),
        (base.LIVE_STUDENTS, "附录图A10 本机运行学生管理页面"),
        (base.LIVE_SCORES, "附录图A11 本机运行成绩查询页面"),
        (base.LIVE_LOGS, "附录图A12 本机运行操作日志页面"),
        (base.LIVE_QA, "附录图A13 本机运行AI知识库页面"),
        (base.LIVE_ANALYSIS, "附录图A14 本机运行AI智能分析页面"),
        (base.VR_PROBE_BOARD, "附录图A15 本机运行Capture Probe遥测板"),
        (_visual(PREMIUM_ARCHITECTURE, base.VR_ARCHITECTURE), "附录图A16 VR技术架构设计图（设计资产）"),
        (_visual(PREMIUM_INTERACTION, base.VR_INTERACTION), "附录图A17 VR交互闭环设计图（目标体验）"),
    ]


def _appendix_capture_items():
    return [
        (base.CAPTURE_SAFE, "附录图B1 Unity展示程序安全操作原图"),
        (base.CAPTURE_DANGER, "附录图B2 Unity展示程序AI危险拦截原图"),
        (base.PLAYER_CAPTURE_DIR / "03_simulated_consequence.png", "附录图B3 Unity展示程序后果模拟原图"),
        (base.CAPTURE_QA, "附录图B4 Unity展示程序AI问答原图"),
        (base.PLAYER_CAPTURE_DIR / "05_learning_analytics.png", "附录图B5 Unity展示程序学情同步原图"),
    ]


def _asset(name: str) -> Path:
    return OUT_DIR / name


def _configure_docx(doc: Document) -> None:
    section = doc.sections[0]
    section.top_margin = Cm(1.35)
    section.bottom_margin = Cm(1.35)
    section.left_margin = Cm(1.55)
    section.right_margin = Cm(1.55)
    section.header_distance = Cm(0.6)
    section.footer_distance = Cm(0.65)
    styles = doc.styles
    for name in ["Normal", "Body Text", "List Bullet", "Heading 1", "Heading 2", "Title"]:
        try:
            style = styles[name]
        except KeyError:
            continue
        style.font.name = "Microsoft YaHei"
        style._element.rPr.rFonts.set(qn("w:eastAsia"), "Microsoft YaHei")
    styles["Normal"].font.size = Pt(10.5)
    styles["Normal"].font.color.rgb = RGBColor.from_string("1F2933")
    styles["Title"].font.name = "Microsoft YaHei"
    base.add_page_number(section.footer.paragraphs[0])


def _docx_title(doc: Document, text: str, size: float = 22) -> None:
    p = doc.add_paragraph()
    p.style = "Title"
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    base.add_text(p, text, bold=True, color="000000", size=size)
    base.set_para_spacing(p, after=7, line=1.0)


def _docx_image_page(doc: Document, path: Path, caption: str, width_cm: float = 16.6) -> None:
    if not path.exists():
        return
    doc.add_page_break()
    doc.add_picture(str(path), width=Cm(width_cm))
    base.add_caption(doc, caption)


def _docx_section_intro(doc: Document, title: str, body: str) -> None:
    base.add_heading(doc, title, 1)
    base.add_body(doc, body)


def _docx_code_page(doc: Document, title: str, code: str, source: str) -> None:
    doc.add_page_break()
    base.add_heading(doc, title, 2)
    base.add_code_block(doc, "关键实现片段", code, source)


def _formal_docx() -> None:
    base.create_vr_visual_assets()
    logo_path = base.normalize_image(base.LOGO, "chemvr-logo-normalized.png")
    concept_path = _visual(PREMIUM_CONCEPT, base.normalize_image(base.CONCEPT, "chemvr-concept-normalized.png"))
    mentor_path = base.normalize_image(base.MENTOR, "chemvr-mentor-normalized.png")
    acceptance_path = base.normalize_image(base.ACCEPTANCE, "chemvr-acceptance-normalized.png")

    doc = Document()
    _configure_docx(doc)

    # Formal cover
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    if logo_path.exists():
        p.add_run().add_picture(str(logo_path), width=Cm(2.7))
    base.set_para_spacing(p, after=6, line=1.0)
    _docx_title(doc, "ChemVR 2026年第三季度项目进展报告", 22)
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    base.add_text(p, "AI + VR 高危化学实验虚拟仿真教学系统", color=BLUE, size=13)
    base.set_para_spacing(p, after=15, line=1.0)
    base.add_table(
        doc,
        ["项目维度", "阶段信息"],
        [
            ["项目名称", "基于AI与VR的虚拟仿真化学实验"],
            ["报告周期", "2026年第三季度"],
            ["编制日期", "2026年10月16日"],
            ["总体状态", "正常推进：核心软件、运行证据和验收工具已形成"],
            ["本季度经费", "0元暂填，以财务台账为准"],
            ["证据范围", "Unity Windows本机捕获、localhost服务截图、接口响应、代码与自动化校验"],
        ],
        widths=[3.3, 12.2],
        header_fill=BLUE,
    )
    base.add_body(
        doc,
        "本报告以项目进展、工程证据、实验资源、智能安全闭环和后续验收为主线，区分“本机已验证”“工程已具备”和“待现场验收”三类状态。演示数据用于验证页面与数据结构，不替代真实课堂样本；目标指标将在形成匿名原始数据后计算。",
    )
    if concept_path.exists():
        doc.add_picture(str(concept_path), width=Cm(16.8))
        base.add_caption(doc, "ChemVR虚拟实验室场景概念图（设计资产，用于说明目标体验与视觉方向）")
    doc.add_page_break()

    # Reader navigation and evidence legend
    _docx_title(doc, "报告导航与证据口径", 20)
    base.add_body(
        doc,
        "本报告按“项目结论—技术架构—交互闭环—智能安全—教师端—服务契约—本机运行证据—质量门禁—教学评价—验收归档”的顺序组织。概念图用于说明目标体验与设计方向；本机截图、接口响应、Unity捕获清单和代码片段用于证明当前工程状态。",
    )
    base.add_table(
        doc,
        ["阅读区段", "重点内容", "证据类型"],
        [
            ["一至四", "项目进展、VR架构、交互闭环、AI安全与探针", "工程实现 + 设计资产"],
            ["五至七", "八个实验资源、教师端大屏、服务接口与健康状态", "本机页面 + 接口 + 代码"],
            ["八至十二", "Unity阶段证据、质量门禁、教学评价、后续验收", "本机捕获 + 归档口径"],
            ["附录 A 至 C", "运行原图、Unity五阶段原图、核心代码片段", "逐项复核材料"],
        ],
        widths=[3.3, 8.4, 5.1],
        header_fill=NAVY,
    )
    base.add_body(
        doc,
        "状态标签：本机已验证 = 在当前 Windows/localhost 环境有可复现输出；工程已具备 = 代码、接口或配置已形成但仍需现场条件；待现场验收 = 需要 Quest/PICO、权限、局域网或真实课堂样本。报告中的“0元暂填”仅表示当前填报口径，最终以财务台账为准。",
    )
    if PREMIUM_EVIDENCE_MAP.exists():
        nav_image = doc.add_paragraph()
        nav_image.alignment = WD_ALIGN_PARAGRAPH.CENTER
        nav_image.add_run().add_picture(str(PREMIUM_EVIDENCE_MAP), width=Cm(16.8))
        base.add_caption(doc, "证据边界地图（设计资产，用于区分概念目标、本机运行输出与待现场验收内容）")
    doc.add_page_break()

    _docx_section_intro(
        doc,
        "一 项目概况与季度结论",
        "ChemVR面向高危化学实验教学，采用Unity VR客户端、Spring Boot业务服务、Python辅助服务和教师端实时页面组成一体化系统。本季度的核心进展是：由单一场景演示推进到八个实验资源、危险操作分级干预、AI问答兜底、教师端过程数据和可复现捕获证据并行建设。",
    )
    base.add_table(
        doc,
        ["方向", "本季度进展", "证据状态", "下一步"],
        [
            ["VR实验场景", "实验台、器材、步骤引导、世界空间状态UI和桌面展示程序形成统一演示链路", "Unity工程与Windows本机运行已验证", "Quest/PICO逐项真机验收"],
            ["AI安全", "危险规则、CRITICAL拦截、二次确认、后果模拟和本地问答形成闭环", "接口、代码和5阶段捕获已验证", "真机权限和多设备联动"],
            ["实时大屏", "教师端总览、风险时间线、学生、成绩、操作日志、AI知识库和分析页已具备", "localhost页面与接口本机已运行", "局域网压力与课堂样本"],
            ["工程质量", "构建配置、捕获探针、健康探针、自动化脚本和归档清单已沉淀", "脚本、manifest、代码证据已形成", "现场验收结果回填"],
        ],
        widths=[2.5, 6.1, 4.1, 3.3],
        header_fill=NAVY,
    )
    base.add_body(
        doc,
        "季度结论：项目核心工程链路已经形成，能够在本机复现VR展示、AI安全演示、实时教师端数据和服务状态。头显安装、手柄/裸手、麦克风与摄像头权限、局域网联动以及真实教学效果仍需在目标设备和真实场景中完成验收。",
    )

    _docx_section_intro(
        doc,
        "二 VR技术架构与数据流",
        "系统把学生动作、危险判断、AI解释、教师端回流和证据归档串成一条可追溯链路。架构设计强调“规则可配置、服务可降级、事件可回放、证据可复现”，并将演示数据与真实课堂数据分开。",
    )
    _docx_image_page(doc, _visual(PREMIUM_ARCHITECTURE, base.VR_ARCHITECTURE), "图1 ChemVR VR系统架构图：头显交互、AI安全、业务服务、Python辅助和教师端看板（设计资产）")
    base.add_table(
        doc,
        ["层级", "核心模块", "输入", "输出", "工程边界"],
        [
            ["体验层", "Unity VR实验室 / XR Interaction Toolkit", "器材、实验步骤、控制器或裸手动作", "抓取、倾倒、传送、世界空间UI", "Windows镜像已验证，头显体验待现场"],
            ["安全层", "DangerWarningController / 规则服务", "操作序列、实验状态、危险词与器材状态", "等级、原因、提示、暂停、继续/取消", "规则与接口已形成"],
            ["智能层", "本地知识库、Vosk、OpenCV接口", "问题文本、语音状态、图像帧", "回答、语音状态、视觉分析结果", "服务侧已联调，权限待验收"],
            ["业务层", "Spring Boot / SSE / REST", "runId、学生、实验、事件、成绩", "日志、风险时间线、教师快照", "localhost本机已运行"],
            ["证据层", "Capture Probe / manifest / 归档目录", "阶段标签、文件、FPS、运行时错误", "PNG、清单、复现路径", "5阶段捕获已完成"],
        ],
        widths=[2.2, 4.0, 4.6, 4.2, 3.0],
        header_fill=BLUE,
    )

    _docx_section_intro(
        doc,
        "三 VR交互闭环与学习反馈",
        "VR交互不是静态场景浏览，而是“动作发生—风险理解—自主决策—后果模拟—过程记录—教师回流”的闭环。正确路径和危险路径都保留可解释反馈，便于形成安全意识与过程性评价。",
    )
    _docx_image_page(doc, _visual(PREMIUM_INTERACTION, base.VR_INTERACTION), "图2 VR交互闭环图：从真实动作到AI解释、后果模拟和教师端反馈（设计资产）")
    base.add_table(
        doc,
        ["环节", "学生动作", "系统反馈", "记录字段", "验收口径"],
        [
            ["进入实验", "选择实验并进入对应工位", "世界空间步骤卡、目标器材高亮", "experimentId、runId、设备", "8个资源均有配置"],
            ["器材操作", "抓取试管、量筒、镊子、酒精灯、药勺", "碰撞、吸附、射线、触觉与提示", "动作类型、器材、时间", "交互脚本与场景证据"],
            ["液体与固体", "酸入水、量取、倾倒、搅拌、镊取钠块", "液柱、体积读数、反应VFX、溢出记录", "体积、目标容器、步骤", "本机展示与工程校验"],
            ["安全干预", "故意执行水入酸、未开通风橱等动作", "提示、警告、CRITICAL、二次确认", "危险类型、等级、选择", "捕获帧与规则接口"],
            ["反馈回流", "取消危险或继续观察后果，向AI提问", "后果模拟、答案、步骤分数、教师时间线", "decision、qa、score", "服务接口与看板链路"],
        ],
        widths=[2.0, 4.1, 4.9, 3.5, 3.0],
        header_fill=GREEN,
    )

    _docx_section_intro(
        doc,
        "四 AI安全干预与捕获探针",
        "AI能力在本项目中承担两类职责：一是对高危动作进行规则化、可解释的提前干预；二是围绕实验知识提供本地问答和降级服务。捕获探针将阶段标签、屏幕尺寸、FPS、运行时错误和证据文件写入manifest，保证演示画面有可复核的工程记录。",
    )
    base.add_table(
        doc,
        ["风险等级", "典型动作", "AI/规则动作", "学生决策", "教师端证据"],
        [
            ["1 提示", "液体超过试管容量、读数偏差", "提示语、计数、轻微扣分", "调整后继续", "步骤日志"],
            ["2 警告", "试管口朝向他人、酒精灯对点", "暂停当前动作、警告音", "继续体验或取消", "风险时间线"],
            ["3 危险", "直接闻气体、水入浓硫酸", "红色面板、原因解释、二次确认", "取消或继续观察后果", "危险事件详情"],
            ["4 极度危险", "未开通风橱制氯气、钠水高危", "强制拦截、步骤锁定、条件门禁", "先满足安全条件或退出", "高危分析"],
        ],
        widths=[2.1, 4.1, 5.2, 3.6, 2.9],
        header_fill=RED,
    )
    _docx_image_page(doc, base.VR_PROBE_BOARD, "图3 捕获探针遥测板：阶段文件、FPS、运行时错误与manifest状态")
    _docx_image_page(doc, base.VR_PLAYER_CAPTURE_BOARD, "图4 Unity Windows展示程序本机运行证据总览：1600×900、平均约50 FPS、RuntimeErrors=0")
    manifest_path = base.PLAYER_CAPTURE_DIR / "capture-manifest.txt"
    if manifest_path.exists():
        base.add_code_block(doc, "捕获清单摘要", base.file_excerpt(manifest_path, 1, 20), "Builds/Windows/CaptureEvidence/capture-manifest.txt")

    _docx_section_intro(
        doc,
        "五 八个实验资源矩阵",
        "八个实验采用统一的“器材—步骤—风险—评分—AI提示”结构。高危实验强化条件门禁和后果模拟，基础实验强化观察、判断和过程性评价；资源配置可由实验ID和布局资产驱动扩展。",
    )
    base.add_table(
        doc,
        ["编号", "实验资源", "器材与关键步骤", "风险控制", "AI/评价反馈", "证据"],
        [
            ["1", "浓硫酸稀释", "烧杯、量筒、玻璃棒；量取、酸入水、搅拌", "水入酸CRITICAL、飞溅后果、体积读数", "安全顺序问答、温度/步骤评分", "捕获帧、规则接口"],
            ["2", "酸碱中和滴定", "滴定管、指示剂、逐滴加入、终点判断", "过量滴加、读数视差", "终点解释、误差分析、过程分", "实验指导书、看板"],
            ["3", "沉淀反应", "试管、滴管、硫酸铜等溶液、现象观察", "试管口朝人、过量取液", "现象问答、观察记录", "资源配置、日志"],
            ["4", "二氧化碳制取与检验", "发生装置、导管、集气、石灰水检验", "装置漏气、直接闻气体", "装置连接检查、结论评分", "实验资源页"],
            ["5", "过氧化氢催化分解", "过氧化氢、二氧化锰、气泡观察", "密闭加热、火源靠近", "变量解释、反应速率反馈", "步骤配置"],
            ["6", "氯气制备与尾气处理", "通风橱、发生器、洗气瓶、尾气吸收", "未开橱门、毒气泄漏", "Critical门禁、尾气流程问答", "氯气工位、规则"],
            ["7", "钠与水反应", "镊子、钠块、水槽、防护挡板", "手抓钠块、用量过大、放热燃烧", "镊取门禁、后果模拟、评分", "钠水工位、日志"],
            ["8", "焰色反应", "酒精灯、金属盐、玻璃丝、火焰观察", "对点火源、玻璃灼热", "颜色识别、元素判断、观察分", "资源页、AI分析"],
        ],
        widths=[1.0, 2.7, 5.1, 4.2, 3.5, 2.2],
        header_fill=GREEN,
    )

    _docx_section_intro(
        doc,
        "六 实时教师端大屏与学情闭环",
        "教师端把VR动作、风险、问答、成绩和会话状态组织到同一时间线。大屏负责班级态势与关键指标，风险页负责事件解释，学生/成绩/日志页负责个体回溯，AI知识库和分析页负责发现共性误区。当前截图来自本机演示数据入口，证明页面和接口能够消费完整数据结构。",
    )
    _docx_image_page(doc, base.LIVE_BIGSCREEN, "图5 教师端数字大屏：实时KPI、VR·AI·Web联动、风险分布和事件时间线")
    _docx_image_page(doc, base.LIVE_DASHBOARD, "图6 教师端数据总览：实验、学生、操作与风险的统一快照")
    _docx_image_page(doc, base.LIVE_DANGER, "图7 教师端风险监控：等级、原因、学生决策和时间线")
    _docx_image_page(doc, base.LIVE_MONITOR, "图8 系统可观测性页面：健康探针、JVM、连接池与HTTP指标")
    _docx_image_page(doc, base.LIVE_STUDENTS, "图9 学生管理页面：班级、学生和注册信息")
    _docx_image_page(doc, base.LIVE_SCORES, "图10 成绩查询页面：步骤完成、风险次数、分数和耗时")
    _docx_image_page(doc, base.LIVE_LOGS, "图11 操作日志页面：按时间回溯实验动作")
    _docx_image_page(doc, base.LIVE_QA, "图12 AI知识库页面：知识条目、问题主题和问答统计")
    _docx_image_page(doc, base.LIVE_ANALYSIS, "图13 AI智能分析页面：风险频次、教学建议和学生排行")
    base.add_table(
        doc,
        ["数据层", "关键字段", "教师视图", "教学用途"],
        [
            ["操作层", "动作、器材、步骤、时间、runId", "操作日志", "定位卡点和路径"],
            ["安全层", "危险类型、等级、原因、decision", "风险时间线", "复盘安全意识"],
            ["问答层", "问题、来源、答案、topic", "知识库/AI分析", "发现共性误区"],
            ["成绩层", "完成步骤、耗时、扣分、总分", "成绩/报告", "形成过程性评价"],
            ["会话层", "studentId、experimentId、device、开始/结束", "实时总览", "追踪完整实验"],
        ],
        widths=[2.4, 5.2, 4.4, 4.3],
        header_fill=BLUE,
    )

    _docx_section_intro(
        doc,
        "七 服务状态与接口契约",
        "服务层提供统一的REST和SSE契约，VR客户端、教师端和自动化脚本使用同一套事件模型。离线问答、语音状态和视觉状态都通过健康接口显式暴露，网络异常时保留本地降级路径。",
    )
    _docx_image_page(doc, base.LIVE_SYSTEM_CARD, "图14 Spring Boot系统状态卡：speech、vision、qa和全离线状态")
    _docx_image_page(doc, base.LIVE_PYTHON_CARD, "图15 Python辅助服务状态卡：Vosk就绪、LLM可选和健康响应")
    base.add_code_block(
        doc,
        "系统状态响应",
        '{"code":200,"message":"success","data":{"qa":{"knowledgeBaseSize":39,"engine":"offline-knowledge-base"},"vision":{"initialized":true,"version":"4.9.0"},"speech":{"engine":"vosk","status":"READY"},"allOffline":true,"networkRequired":false}}',
        "本机访问 /api/v1/vr/system/status",
    )
    base.add_table(
        doc,
        ["接口", "方法", "职责", "当前证据"],
        [
            ["/api/v1/vr/system/status", "GET", "汇总语音、视觉、问答与离线状态", "本机HTTP 200"],
            ["/api/v1/vr/danger/check", "POST", "识别危险操作并返回等级与原因", "规则接口与冒烟测试"],
            ["/api/v1/vr/danger/intercept", "POST", "记录拦截、二次确认与学生选择", "风险页面与日志"],
            ["/api/v1/vr/qa", "POST", "本地知识库问答与降级响应", "AI知识库页面"],
            ["/api/v1/teacher/realtime", "GET", "教师端权威实时快照", "大屏与总览页"],
            ["/api/v1/teacher/realtime/stream", "GET", "SSE刷新通知", "页面实时联动"],
        ],
        widths=[5.0, 1.5, 6.0, 3.8],
        header_fill=BLUE,
    )
    _docx_code_page(
        doc,
        "七点一 危险规则接口",
        base.file_excerpt(ROOT / "chemvr-springboot/src/main/java/com/example/chemvr/controller/VRApiController.java", 144, 164),
        "chemvr-springboot/src/main/java/com/example/chemvr/controller/VRApiController.java:144-164",
    )
    _docx_code_page(
        doc,
        "七点二 AI问答本地兜底",
        base.file_excerpt(ROOT / "Assets/Scripts/AI/AIQuestionAnswering.cs", 148, 169),
        "Assets/Scripts/AI/AIQuestionAnswering.cs:148-169",
    )
    _docx_code_page(
        doc,
        "七点三 捕获探针状态机",
        base.file_excerpt(ROOT / "Assets/Scripts/UI/VRShowcaseCaptureProbe.cs", 75, 165),
        "Assets/Scripts/UI/VRShowcaseCaptureProbe.cs:75-165",
    )

    _docx_section_intro(
        doc,
        "八 Unity本机运行证据",
        "Windows展示程序使用同一套VR场景、实验流程和安全控制器，启动捕获参数后按阶段标签记录五张证据帧。该证据证明桌面镜像和运行时状态机可复现，不等同于Quest/PICO头显录屏。",
    )
    for image, caption in [
        (base.CAPTURE_SAFE, "图16 安全路径：XR输入、目标锁定、酸入水和步骤状态"),
        (base.CAPTURE_DANGER, "图17 AI拦截：水入浓硫酸、CRITICAL原因和学生决策"),
        (base.PLAYER_CAPTURE_DIR / "03_simulated_consequence.png", "图18 后果模拟：确认后果分支、温度变化和可控体验"),
        (base.CAPTURE_QA, "图19 AI问答：实验上下文、答案展示和会话回放"),
        (base.PLAYER_CAPTURE_DIR / "05_learning_analytics.png", "图20 学情同步：教师回流、证据计数和Capture Probe"),
    ]:
        _docx_image_page(doc, image, caption)
    base.add_table(
        doc,
        ["捕获字段", "本机结果", "解释"],
        [
            ["Result", "COMPLETED", "捕获流程正常结束"],
            ["Screen", "1600x900", "桌面镜像分辨率"],
            ["AverageFPS", "50.3", "本轮捕获平均帧率"],
            ["Screenshots", "5", "五个阶段文件均写入"],
            ["RuntimeErrors", "0", "捕获过程未记录运行时错误"],
            ["EvidenceRecords", "5", "每张证据帧均有大小、时间和屏幕字段"],
        ],
        widths=[3.2, 3.3, 10.4],
        header_fill=NAVY,
    )

    _docx_section_intro(
        doc,
        "九 自动化验证与质量门禁",
        "项目将配置校验、工程编译、服务健康、危险规则、捕获清单和归档目录纳入可重复的验证路径。验证结果用于说明工程状态，不替代真机权限与课堂实证。",
    )
    base.add_table(
        doc,
        ["验证层", "执行入口", "检查内容", "产出"],
        [
            ["Unity运行时代码", "dotnet build Assembly-CSharp.csproj --no-restore", "脚本、组件与交互逻辑", "编译日志"],
            ["Unity编辑器代码", "dotnet build Assembly-CSharp-Editor.csproj --no-restore", "构建配置与校验工具", "编辑器编译日志"],
            ["Spring Boot", "mvn -q test / package", "服务、规则、问答、SSE", "测试与JAR"],
            ["服务冒烟", "scripts/smoke.ps1", "健康、危险、问答、视觉与语音", "控制台断言"],
            ["展示程序", "scripts/build-windows.ps1", "Windows构建和捕获参数", "EXE与PNG"],
            ["证据一致性", "scripts/verify-showcase-capture.ps1", "manifest、文件数量、FPS、错误数", "验证汇总"],
        ],
        widths=[3.0, 5.2, 5.3, 3.4],
        header_fill=GREEN,
    )
    _docx_code_page(
        doc,
        "九点一 冒烟测试危险入口",
        base.file_excerpt(ROOT / "scripts/smoke.ps1", 97, 119),
        "scripts/smoke.ps1:97-119",
    )

    _docx_section_intro(
        doc,
        "十 教学评价设计与指标口径",
        "项目把教学效果拆成可采集变量：安全知识、操作完成、危险决策、AI提问、过程时间和满意度。当前不使用预设数字替代实测结果，后续由匿名原始数据生成统计表和图表。",
    )
    base.add_table(
        doc,
        ["环节", "对象", "工具", "核心指标", "留存材料"],
        [
            ["前测", "参与试用学生", "安全知识与操作测验", "知识基线、错误类型", "匿名答卷"],
            ["VR实验", "学生小组", "指定实验与操作日志", "完成率、耗时、危险次数", "日志、录屏"],
            ["AI问答", "学生个人", "文本/语音问题", "主题、响应、追问", "问答日志"],
            ["后测", "同一批学生", "等价难度测验", "得分变化、错误迁移", "匿名答卷"],
            ["满意度", "学生与教师", "Likert问卷", "易用性、沉浸感、安全感", "问卷汇总"],
            ["观察", "教师/研究者", "课堂观察表", "卡顿、求助、协作、违规", "观察记录"],
        ],
        widths=[2.0, 3.3, 4.7, 4.5, 3.3],
        header_fill=GREEN,
    )
    base.add_table(
        doc,
        ["指标组", "当前口径", "目标口径", "证据要求"],
        [
            ["内容覆盖", "8个实验资源已配置", "8/8真机可完成", "实验录屏与步骤日志"],
            ["安全能力", "规则与分级干预已形成", "已知危险全部命中并可解释", "接口返回与事件日志"],
            ["智能辅助", "知识库39条，离线兜底", "高频问题可追溯，异常有降级", "问答日志与状态接口"],
            ["语音/视觉", "Vosk/OpenCV服务侧可用", "授权、采集、返回与提示完整", "权限截图、帧日志"],
            ["教学效果", "采集工具与统计模型已准备", "由真实样本计算提升与满意度", "匿名原始数据"],
        ],
        widths=[3.1, 5.0, 5.2, 4.5],
        header_fill=BLUE,
    )

    _docx_section_intro(
        doc,
        "十一 后续验收与风险闭环",
        "后续工作以“设备可运行、数据可追溯、教学效果可量化”为主线。每项风险都有对应的责任证据和归档位置，避免把设计资产、桌面镜像或演示数据误读为头显与课堂结论。",
    )
    base.add_table(
        doc,
        ["阶段", "重点任务", "交付物", "通过标准"],
        [
            ["设备准备", "补装Android Build Support并产出APK", "Quest/PICO包、安装记录", "设备可安装、启动、回到实验室"],
            ["交互验收", "手柄、裸手、传送、射线、触觉、器材语义", "录屏、验收表、日志", "关键动作可重复、无阻断性错误"],
            ["智能联调", "麦克风、摄像头、局域网和降级链路", "权限记录、接口日志", "授权/拒绝/降级状态可追踪"],
            ["教学实证", "匿名试用、前后测、问卷和观察", "原始数据与汇总图表", "样本、口径、统计脚本完整"],
            ["归档推广", "版本冻结、资源清单、使用手册", "结题材料与演示包", "文件名、日期、runId和证据关联"],
        ],
        widths=[2.2, 5.1, 5.0, 5.0],
        header_fill=AMBER,
    )
    base.add_table(
        doc,
        ["风险", "影响", "现有措施", "闭环证据"],
        [
            ["Android构建环境", "暂不能现场安装", "构建脚本与配置门禁已形成", "APK和构建日志"],
            ["头显权限", "语音/视觉体验待确认", "服务状态和降级分支已形成", "权限截图、录屏"],
            ["网络稳定性", "实时刷新可能延迟", "SSE与轮询双通道", "局域网压力记录"],
            ["课堂样本", "效果指标不能预设", "前后测、问卷、观察表已准备", "匿名原始数据"],
            ["证据误读", "演示数据被当作实测", "图注和目录分离demo/field", "归档目录规范"],
        ],
        widths=[3.1, 4.0, 6.0, 4.2],
        header_fill=RED,
    )

    _docx_section_intro(
        doc,
        "十二 材料归档清单",
        "正式报告、可编辑源文件、运行截图、捕获清单、代码索引、实验资源和真机验收记录按照版本号与日期归档。正式报告不依赖填报页面的特定栏目，能够独立阅读和复核。",
    )
    base.add_table(
        doc,
        ["归档项", "文件或目录", "用途", "状态"],
        [
            ["正式报告", "ChemVR_2026年第三季度项目进展报告_正式版.pdf/.docx", "主阅读材料", "本脚本生成"],
            ["运行证据", "outputs/quarterly_report_2026_q3/本机运行-*.png", "localhost页面与服务状态", "本机已生成"],
            ["Unity证据", "Builds/Windows/CaptureEvidence/", "五阶段PNG与manifest", "本机已生成"],
            ["源码索引", "outputs/quarterly_report_2026_q3/运行截图与代码证据索引.md", "代码路径和复现入口", "已整理"],
            ["实验资源", "docs/实验指导书.md、Assets/Apparatus/", "八个实验与工位资产", "已形成"],
            ["真机材料", "screenshots/acceptance-日期/", "Quest/PICO权限、录屏与日志", "现场补齐"],
        ],
        widths=[2.7, 7.0, 5.0, 2.6],
        header_fill=NAVY,
    )
    base.add_body(
        doc,
        "本季度经费按0元暂填，后续以财务台账复核。完成真机和教学实证后，只需将新增录屏、权限截图、匿名数据和验收日期放入对应归档目录，并更新版本清单。",
    )

    # Evidence appendix: keep the main narrative concise while making the
    # submission package rich enough for a reviewer to inspect every local
    # runtime surface and every Unity capture frame.
    _docx_section_intro(
        doc,
        "附录 A 本机运行证据原图",
        "本附录保留本机服务和教师端页面的逐张原图，便于复核页面入口、字段结构和演示数据快照。页面证据来自 localhost；演示数据用于验证链路，不替代真实课堂样本。",
    )
    for image, caption in _appendix_local_items():
        _docx_image_page(doc, image, caption)

    _docx_section_intro(
        doc,
        "附录 B Unity五阶段原图与视频说明",
        "以下为Unity Windows展示程序的五张阶段原图，与包内MP4中的前段本机证据使用同一批文件。视频文件名为“ChemVR_本机展示证据串联.mp4”，内容还包括教师端、探针、系统状态和设计资产的平滑串联展示，不等同于Quest/PICO真机录屏。",
    )
    for image, caption in _appendix_capture_items():
        _docx_image_page(doc, image, caption)
    base.add_table(
        doc,
        ["视频/帧证据", "来源", "用途", "证据边界"],
        [
            ["ChemVR_本机展示证据串联.mp4", "本机运行证据 + 设计资产串联", "课堂汇报和附件预览", "不是头显实录"],
            ["01-05阶段PNG", "Builds/Windows/CaptureEvidence", "安全、拦截、后果、问答、学情阶段", "桌面镜像"],
            ["capture-manifest.txt", "Unity Capture Probe", "分辨率、FPS、错误数、时间戳", "捕获质量记录"],
        ],
        widths=[5.4, 5.0, 4.4, 4.1],
        header_fill=NAVY,
    )

    _docx_section_intro(
        doc,
        "附录 C 核心代码证据",
        "代码附录保留关键控制器和数据墙的实际片段，便于从截图回溯到工程实现。代码证据说明实现路径，不替代设备权限和课堂实证。",
    )
    for title, relative, start, end in [
        ("附录C.1 VR展示流程控制器", "Assets/Scripts/UI/VRShowcaseDirector.cs", 1, 150),
        ("附录C.2 VR数据墙与教师回流", "Assets/Scripts/UI/VRDataWall.cs", 1, 180),
        ("附录C.3 自动倾倒与反应演示", "Assets/Scripts/UI/AutoPourDemo.cs", 1, 180),
        ("附录C.4 空间提示与步骤引导", "Assets/Scripts/UI/ShowcaseSpatialCues.cs", 1, 170),
    ]:
        path = ROOT / relative
        if path.exists():
            _docx_code_page(doc, title, base.file_excerpt(path, start, end), relative)

    doc.save(DOCX_PATH)


def _pdf_styles():
    font_path = Path("C:/Windows/Fonts/simhei.ttf")
    if font_path.exists():
        pdfmetrics.registerFont(TTFont("SimHei", str(font_path)))
        font = "SimHei"
    else:
        font = "Helvetica"
    styles = getSampleStyleSheet()
    return font, {
        "title": ParagraphStyle("FormalTitle", parent=styles["Title"], fontName=font, fontSize=21, leading=27, alignment=TA_CENTER, textColor=colors.black, spaceAfter=6),
        "subtitle": ParagraphStyle("FormalSubtitle", parent=styles["Normal"], fontName=font, fontSize=11.5, leading=17, alignment=TA_CENTER, textColor=colors.HexColor("#1464A5"), spaceAfter=11),
        "h1": ParagraphStyle("FormalH1", parent=styles["Heading1"], fontName=font, fontSize=14.5, leading=19, textColor=colors.HexColor("#0B1F3A"), spaceBefore=10, spaceAfter=6),
        "h2": ParagraphStyle("FormalH2", parent=styles["Heading2"], fontName=font, fontSize=11.5, leading=15, textColor=colors.HexColor("#1464A5"), spaceBefore=7, spaceAfter=4),
        "body": ParagraphStyle("FormalBody", parent=styles["BodyText"], fontName=font, fontSize=9.3, leading=14.5, textColor=colors.HexColor("#1F2933"), spaceAfter=6),
        "small": ParagraphStyle("FormalSmall", parent=styles["BodyText"], fontName=font, fontSize=8.0, leading=10.5, textColor=colors.HexColor("#68737D"), spaceAfter=4),
        "cell": ParagraphStyle("FormalCell", parent=styles["BodyText"], fontName=font, fontSize=7.35, leading=9.7, textColor=colors.HexColor("#1F2933"), spaceAfter=0),
        "header": ParagraphStyle("FormalHeader", parent=styles["BodyText"], fontName=font, fontSize=7.45, leading=9.6, alignment=TA_CENTER, textColor=colors.white, spaceAfter=0),
        "code": ParagraphStyle("FormalCode", parent=styles["BodyText"], fontName="Courier", fontSize=6.45, leading=7.8, leftIndent=6, rightIndent=6, textColor=colors.HexColor("#253746"), backColor=colors.HexColor("#F4F6F8"), spaceAfter=2),
    }


def _pdf_table(headers, rows, widths, styles, header_fill=NAVY):
    data = [[Paragraph(f"<b>{xml_escape(str(h))}</b>", styles["header"]) for h in headers]]
    data += [[Paragraph(xml_escape(str(v)).replace("\n", "<br/>"), styles["cell"]) for v in row] for row in rows]
    table = Table(data, colWidths=[w * cm for w in widths], repeatRows=1, hAlign="CENTER")
    commands = [
        ("BACKGROUND", (0, 0), (-1, 0), colors.HexColor("#" + header_fill)),
        ("GRID", (0, 0), (-1, -1), 0.35, colors.HexColor("#D7E0E8")),
        ("VALIGN", (0, 0), (-1, -1), "MIDDLE"),
        ("LEFTPADDING", (0, 0), (-1, -1), 5),
        ("RIGHTPADDING", (0, 0), (-1, -1), 5),
        ("TOPPADDING", (0, 0), (-1, -1), 5),
        ("BOTTOMPADDING", (0, 0), (-1, -1), 5),
    ]
    for idx in range(1, len(data)):
        if idx % 2 == 0:
            commands.append(("BACKGROUND", (0, idx), (-1, idx), colors.HexColor("#F4F6F8")))
    table.setStyle(TableStyle(commands))
    return table


def _pdf_image(path: Path, caption: str, styles, width=17.0, height=9.5):
    if not path.exists():
        return []
    image = PdfImage(str(path), width=width * cm, height=height * cm)
    image.hAlign = "CENTER"
    return [image, Paragraph(caption, styles["small"])]


def _pdf_code(text: str, source: str, styles):
    return [
        Paragraph(xml_escape(text).replace("\n", "<br/>"), styles["code"]),
        Paragraph(f"来源：{xml_escape(source)}", styles["small"]),
    ]


def _formal_pdf() -> None:
    base.create_vr_visual_assets()
    logo_path = base.normalize_image(base.LOGO, "chemvr-logo-normalized.png")
    concept_path = _visual(PREMIUM_CONCEPT, base.normalize_image(base.CONCEPT, "chemvr-concept-normalized.png"))
    font, styles = _pdf_styles()

    def P(text, style="body"):
        return Paragraph(str(text).replace("\n", "<br/>"), styles[style])

    doc = BaseDocTemplate(
        str(PDF_PATH),
        pagesize=(21 * cm, 29.7 * cm),
        leftMargin=1.55 * cm,
        rightMargin=1.55 * cm,
        topMargin=1.35 * cm,
        bottomMargin=1.45 * cm,
        title="ChemVR 2026年第三季度项目进展报告",
        author="ChemVR 项目组",
    )

    def footer(canvas, document):
        canvas.saveState()
        canvas.setStrokeColor(colors.HexColor("#D7E0E8"))
        canvas.line(1.55 * cm, 1.18 * cm, 19.45 * cm, 1.18 * cm)
        canvas.setFont(font, 8)
        canvas.setFillColor(colors.HexColor("#68737D"))
        canvas.drawString(1.55 * cm, 0.72 * cm, "ChemVR 项目季度进展报告")
        canvas.drawRightString(19.45 * cm, 0.72 * cm, str(document.page))
        canvas.restoreState()

    frame = Frame(doc.leftMargin, doc.bottomMargin, doc.width, doc.height, id="normal")
    doc.addPageTemplates([PageTemplate(id="main", frames=frame, onPage=footer)])
    story = []
    if logo_path.exists():
        logo = PdfImage(str(logo_path), width=2.2 * cm, height=2.2 * cm)
        logo.hAlign = "CENTER"
        story += [logo, Spacer(1, 0.1 * cm)]
    story += [
        P("ChemVR 2026年第三季度项目进展报告", "title"),
        P("AI + VR 高危化学实验虚拟仿真教学系统", "subtitle"),
        _pdf_table(
            ["项目维度", "阶段信息"],
            [
                ["项目名称", "基于AI与VR的虚拟仿真化学实验"],
                ["报告周期", "2026年第三季度"],
                ["编制日期", "2026年10月16日"],
                ["总体状态", "正常推进：核心软件、运行证据和验收工具已形成"],
                ["本季度经费", "0元暂填，以财务台账为准"],
                ["证据范围", "Unity Windows本机捕获、localhost服务截图、接口响应、代码与自动化校验"],
            ],
            [3.3, 15.2],
            styles,
            BLUE,
        ),
        P("本报告以项目进展、工程证据、实验资源、智能安全闭环和后续验收为主线，区分本机已验证、工程已具备和待现场验收三类状态。演示数据用于验证页面与数据结构，不替代真实课堂样本。"),
    ]
    if concept_path.exists():
        story += _pdf_image(concept_path, "ChemVR虚拟实验室场景概念图（设计资产，用于说明目标体验与视觉方向）", styles, 17.0, 9.7)
    story.append(PageBreak())

    story += [
        P("报告导航与证据口径", "h1"),
        P("本报告按项目结论、技术架构、交互闭环、智能安全、教师端、服务契约、本机运行证据、质量门禁、教学评价和验收归档的顺序组织。概念图用于说明目标体验与设计方向；本机截图、接口响应、Unity捕获清单和代码片段用于证明当前工程状态。"),
        _pdf_table(
            ["阅读区段", "重点内容", "证据类型"],
            [
                ["一至四", "项目进展、VR架构、交互闭环、AI安全与探针", "工程实现 + 设计资产"],
                ["五至七", "八个实验资源、教师端大屏、服务接口与健康状态", "本机页面 + 接口 + 代码"],
                ["八至十二", "Unity阶段证据、质量门禁、教学评价、后续验收", "本机捕获 + 归档口径"],
                ["附录 A 至 C", "运行原图、Unity五阶段原图、核心代码片段", "逐项复核材料"],
            ],
            [3.3, 8.4, 5.1],
            styles,
            NAVY,
        ),
        P("状态标签：本机已验证 = 在当前 Windows/localhost 环境有可复现输出；工程已具备 = 代码、接口或配置已形成但仍需现场条件；待现场验收 = 需要 Quest/PICO、权限、局域网或真实课堂样本。报告中的“0元暂填”仅表示当前填报口径，最终以财务台账为准。"),
    ]
    story += _pdf_image(
        PREMIUM_EVIDENCE_MAP,
        "证据边界地图（设计资产，用于区分概念目标、本机运行输出与待现场验收内容）",
        styles,
        17.0,
        9.56,
    )
    story += [
        PageBreak(),
        P("一 项目概况与季度结论", "h1"),
        P("ChemVR面向高危化学实验教学，采用Unity VR客户端、Spring Boot业务服务、Python辅助服务和教师端实时页面组成一体化系统。本季度由单一场景演示推进到八个实验资源、危险操作分级干预、AI问答兜底、教师端过程数据和可复现捕获证据并行建设。"),
        _pdf_table(
            ["方向", "本季度进展", "证据状态", "下一步"],
            [
                ["VR实验场景", "实验台、器材、步骤引导、世界空间状态UI和桌面展示程序形成统一演示链路", "Unity工程与Windows本机运行已验证", "Quest/PICO逐项真机验收"],
                ["AI安全", "危险规则、CRITICAL拦截、二次确认、后果模拟和本地问答形成闭环", "接口、代码和5阶段捕获已验证", "真机权限和多设备联动"],
                ["实时大屏", "教师端总览、风险时间线、学生、成绩、操作日志、AI知识库和分析页已具备", "localhost页面与接口本机已运行", "局域网压力与课堂样本"],
                ["工程质量", "构建配置、捕获探针、健康探针、自动化脚本和归档清单已沉淀", "脚本、manifest、代码证据已形成", "现场验收结果回填"],
            ],
            [2.5, 6.1, 4.1, 3.3],
            styles,
            NAVY,
        ),
        P("季度结论：项目核心工程链路已经形成，能够在本机复现VR展示、AI安全演示、实时教师端数据和服务状态。头显安装、手柄/裸手、麦克风与摄像头权限、局域网联动以及真实教学效果仍需在目标设备和真实场景中完成验收。"),
        PageBreak(),
        P("二 VR技术架构与数据流", "h1"),
        P("系统把学生动作、危险判断、AI解释、教师端回流和证据归档串成一条可追溯链路。架构设计强调规则可配置、服务可降级、事件可回放、证据可复现，并将演示数据与真实课堂数据分开。"),
    ]
    story += _pdf_image(
        _visual(PREMIUM_ARCHITECTURE, base.VR_ARCHITECTURE),
        "图1 ChemVR VR系统架构图：头显交互、AI安全、业务服务、Python辅助和教师端看板（设计资产）",
        styles,
        17.0,
        9.8,
    )
    story += [
        _pdf_table(
            ["层级", "核心模块", "输入", "输出", "工程边界"],
            [
                ["体验层", "Unity VR实验室 / XR Interaction Toolkit", "器材、实验步骤、控制器或裸手动作", "抓取、倾倒、传送、世界空间UI", "Windows镜像已验证，头显体验待现场"],
                ["安全层", "DangerWarningController / 规则服务", "操作序列、实验状态、危险词与器材状态", "等级、原因、提示、暂停、继续/取消", "规则与接口已形成"],
                ["智能层", "本地知识库、Vosk、OpenCV接口", "问题文本、语音状态、图像帧", "回答、语音状态、视觉分析结果", "服务侧已联调，权限待验收"],
                ["业务层", "Spring Boot / SSE / REST", "runId、学生、实验、事件、成绩", "日志、风险时间线、教师快照", "localhost本机已运行"],
                ["证据层", "Capture Probe / manifest / 归档目录", "阶段标签、文件、FPS、运行时错误", "PNG、清单、复现路径", "5阶段捕获已完成"],
            ],
            [2.2, 4.0, 4.6, 4.2, 3.0],
            styles,
            BLUE,
        ),
        PageBreak(),
        P("三 VR交互闭环与学习反馈", "h1"),
        P("VR交互不是静态场景浏览，而是动作发生、风险理解、自主决策、后果模拟、过程记录和教师回流的闭环。正确路径和危险路径都保留可解释反馈，便于形成安全意识与过程性评价。"),
    ]
    story += _pdf_image(
        _visual(PREMIUM_INTERACTION, base.VR_INTERACTION),
        "图2 VR交互闭环图：从真实动作到AI解释、后果模拟和教师端反馈（设计资产）",
        styles,
        17.0,
        9.8,
    )
    story.append(
        _pdf_table(
            ["环节", "学生动作", "系统反馈", "记录字段", "验收口径"],
            [
                ["进入实验", "选择实验并进入对应工位", "世界空间步骤卡、目标器材高亮", "experimentId、runId、设备", "8个资源均有配置"],
                ["器材操作", "抓取试管、量筒、镊子、酒精灯、药勺", "碰撞、吸附、射线、触觉与提示", "动作类型、器材、时间", "交互脚本与场景证据"],
                ["液体与固体", "酸入水、量取、倾倒、搅拌、镊取钠块", "液柱、体积读数、反应VFX、溢出记录", "体积、目标容器、步骤", "本机展示与工程校验"],
                ["安全干预", "故意执行水入酸、未开通风橱等动作", "提示、警告、CRITICAL、二次确认", "危险类型、等级、选择", "捕获帧与规则接口"],
                ["反馈回流", "取消危险或继续观察后果，向AI提问", "后果模拟、答案、步骤分数、教师时间线", "decision、qa、score", "服务接口与看板链路"],
            ],
            [2.0, 4.1, 4.9, 3.5, 3.0],
            styles,
            GREEN,
        )
    )
    story += [PageBreak(), P("四 AI安全干预与捕获探针", "h1"), P("AI能力承担危险动作的规则化、可解释提前干预，以及实验知识的本地问答和降级服务。捕获探针把阶段标签、屏幕尺寸、FPS、运行时错误和证据文件写入manifest。")]
    story.append(
        _pdf_table(
            ["风险等级", "典型动作", "AI/规则动作", "学生决策", "教师端证据"],
            [
                ["1 提示", "液体超过试管容量、读数偏差", "提示语、计数、轻微扣分", "调整后继续", "步骤日志"],
                ["2 警告", "试管口朝向他人、酒精灯对点", "暂停当前动作、警告音", "继续体验或取消", "风险时间线"],
                ["3 危险", "直接闻气体、水入浓硫酸", "红色面板、原因解释、二次确认", "取消或继续观察后果", "危险事件详情"],
                ["4 极度危险", "未开通风橱制氯气、钠水高危", "强制拦截、步骤锁定、条件门禁", "先满足安全条件或退出", "高危分析"],
            ],
            [2.1, 4.1, 5.2, 3.6, 2.9],
            styles,
            RED,
        )
    )
    story += _pdf_image(base.VR_PROBE_BOARD, "图3 捕获探针遥测板：阶段文件、FPS、运行时错误与manifest状态", styles, 17.0, 10.2)
    story += _pdf_image(base.VR_PLAYER_CAPTURE_BOARD, "图4 Unity Windows展示程序本机运行证据总览：1600×900、平均约50 FPS、RuntimeErrors=0", styles, 17.0, 10.4)
    manifest_path = base.PLAYER_CAPTURE_DIR / "capture-manifest.txt"
    if manifest_path.exists():
        story += _pdf_code(base.file_excerpt(manifest_path, 1, 20), "Builds/Windows/CaptureEvidence/capture-manifest.txt", styles)

    story += [PageBreak(), P("五 八个实验资源矩阵", "h1"), P("八个实验采用统一的器材、步骤、风险、评分和AI提示结构。高危实验强化条件门禁和后果模拟，基础实验强化观察、判断和过程性评价。")]
    story.append(
        _pdf_table(
            ["编号", "实验资源", "器材与关键步骤", "风险控制", "AI/评价反馈", "证据"],
            [
                ["1", "浓硫酸稀释", "烧杯、量筒、玻璃棒；量取、酸入水、搅拌", "水入酸CRITICAL、飞溅后果、体积读数", "安全顺序问答、温度/步骤评分", "捕获帧、规则接口"],
                ["2", "酸碱中和滴定", "滴定管、指示剂、逐滴加入、终点判断", "过量滴加、读数视差", "终点解释、误差分析、过程分", "实验指导书、看板"],
                ["3", "沉淀反应", "试管、滴管、硫酸铜等溶液、现象观察", "试管口朝人、过量取液", "现象问答、观察记录", "资源配置、日志"],
                ["4", "二氧化碳制取与检验", "发生装置、导管、集气、石灰水检验", "装置漏气、直接闻气体", "装置连接检查、结论评分", "实验资源页"],
                ["5", "过氧化氢催化分解", "过氧化氢、二氧化锰、气泡观察", "密闭加热、火源靠近", "变量解释、反应速率反馈", "步骤配置"],
                ["6", "氯气制备与尾气处理", "通风橱、发生器、洗气瓶、尾气吸收", "未开橱门、毒气泄漏", "Critical门禁、尾气流程问答", "氯气工位、规则"],
                ["7", "钠与水反应", "镊子、钠块、水槽、防护挡板", "手抓钠块、用量过大、放热燃烧", "镊取门禁、后果模拟、评分", "钠水工位、日志"],
                ["8", "焰色反应", "酒精灯、金属盐、玻璃丝、火焰观察", "对点火源、玻璃灼热", "颜色识别、元素判断、观察分", "资源页、AI分析"],
            ],
            [1.0, 2.7, 5.1, 4.2, 3.5, 2.2],
            styles,
            GREEN,
        )
    )

    story += [PageBreak(), P("六 实时教师端大屏与学情闭环", "h1"), P("教师端把VR动作、风险、问答、成绩和会话状态组织到同一时间线。当前截图来自本机演示数据入口，证明页面和接口能够消费完整数据结构。")]
    for path, caption in [
        (base.LIVE_BIGSCREEN, "图5 教师端数字大屏：实时KPI、VR·AI·Web联动、风险分布和事件时间线"),
        (base.LIVE_DASHBOARD, "图6 教师端数据总览：实验、学生、操作与风险的统一快照"),
        (base.LIVE_DANGER, "图7 教师端风险监控：等级、原因、学生决策和时间线"),
        (base.LIVE_MONITOR, "图8 系统可观测性页面：健康探针、JVM、连接池与HTTP指标"),
        (base.LIVE_STUDENTS, "图9 学生管理页面：班级、学生和注册信息"),
        (base.LIVE_SCORES, "图10 成绩查询页面：步骤完成、风险次数、分数和耗时"),
        (base.LIVE_LOGS, "图11 操作日志页面：按时间回溯实验动作"),
        (base.LIVE_QA, "图12 AI知识库页面：知识条目、问题主题和问答统计"),
        (base.LIVE_ANALYSIS, "图13 AI智能分析页面：风险频次、教学建议和学生排行"),
    ]:
        story += [PageBreak()] + _pdf_image(path, caption, styles, 17.0, 9.5)
    story.append(
        _pdf_table(
            ["数据层", "关键字段", "教师视图", "教学用途"],
            [
                ["操作层", "动作、器材、步骤、时间、runId", "操作日志", "定位卡点和路径"],
                ["安全层", "危险类型、等级、原因、decision", "风险时间线", "复盘安全意识"],
                ["问答层", "问题、来源、答案、topic", "知识库/AI分析", "发现共性误区"],
                ["成绩层", "完成步骤、耗时、扣分、总分", "成绩/报告", "形成过程性评价"],
                ["会话层", "studentId、experimentId、device、开始/结束", "实时总览", "追踪完整实验"],
            ],
            [2.4, 5.2, 4.4, 4.3],
            styles,
            BLUE,
        )
    )

    story += [PageBreak(), P("七 服务状态与接口契约", "h1"), P("服务层提供统一REST和SSE契约，VR客户端、教师端和自动化脚本使用同一套事件模型。离线问答、语音状态和视觉状态都通过健康接口显式暴露。")]
    story += _pdf_image(base.LIVE_SYSTEM_CARD, "图14 Spring Boot系统状态卡：speech、vision、qa和全离线状态", styles, 17.0, 8.6)
    story += _pdf_image(base.LIVE_PYTHON_CARD, "图15 Python辅助服务状态卡：Vosk就绪、LLM可选和健康响应", styles, 17.0, 8.6)
    story += _pdf_code('{"code":200,"message":"success","data":{"qa":{"knowledgeBaseSize":39,"engine":"offline-knowledge-base"},"vision":{"initialized":true,"version":"4.9.0"},"speech":{"engine":"vosk","status":"READY"},"allOffline":true,"networkRequired":false}}', "本机访问 /api/v1/vr/system/status", styles)
    story += _pdf_code(base.file_excerpt(ROOT / "chemvr-springboot/src/main/java/com/example/chemvr/controller/VRApiController.java", 144, 164), "chemvr-springboot/src/main/java/com/example/chemvr/controller/VRApiController.java:144-164", styles)
    story += _pdf_code(base.file_excerpt(ROOT / "Assets/Scripts/AI/AIQuestionAnswering.cs", 148, 169), "Assets/Scripts/AI/AIQuestionAnswering.cs:148-169", styles)
    story += [
        _pdf_table(
            ["接口", "方法", "职责", "当前证据"],
            [
                ["/api/v1/vr/system/status", "GET", "汇总语音、视觉、问答与离线状态", "本机HTTP 200"],
                ["/api/v1/vr/danger/check", "POST", "识别危险操作并返回等级与原因", "规则接口与冒烟测试"],
                ["/api/v1/vr/danger/intercept", "POST", "记录拦截、二次确认与学生选择", "风险页面与日志"],
                ["/api/v1/vr/qa", "POST", "本地知识库问答与降级响应", "AI知识库页面"],
                ["/api/v1/teacher/realtime", "GET", "教师端权威实时快照", "大屏与总览页"],
                ["/api/v1/teacher/realtime/stream", "GET", "SSE刷新通知", "页面实时联动"],
            ],
            [5.0, 1.5, 6.0, 3.8],
            styles,
            BLUE,
        ),
    ]

    story += [PageBreak(), P("八 Unity本机运行证据", "h1"), P("Windows展示程序使用同一套VR场景、实验流程和安全控制器，启动捕获参数后按阶段标签记录五张证据帧。该证据证明桌面镜像和运行时状态机可复现，不等同于Quest/PICO头显录屏。")]
    capture_items = [
        (base.CAPTURE_SAFE, "图16 安全路径：XR输入、目标锁定、酸入水和步骤状态"),
        (base.CAPTURE_DANGER, "图17 AI拦截：水入浓硫酸、CRITICAL原因和学生决策"),
        (base.PLAYER_CAPTURE_DIR / "03_simulated_consequence.png", "图18 后果模拟：确认后果分支、温度变化和可控体验"),
        (base.CAPTURE_QA, "图19 AI问答：实验上下文、答案展示和会话回放"),
        (base.PLAYER_CAPTURE_DIR / "05_learning_analytics.png", "图20 学情同步：教师回流、证据计数和Capture Probe"),
    ]
    for path, caption in capture_items:
        story += [PageBreak()] + _pdf_image(path, caption, styles, 17.0, 9.5)
    story.append(
        _pdf_table(
            ["捕获字段", "本机结果", "解释"],
            [
                ["Result", "COMPLETED", "捕获流程正常结束"],
                ["Screen", "1600x900", "桌面镜像分辨率"],
                ["AverageFPS", "50.3", "本轮捕获平均帧率"],
                ["Screenshots", "5", "五个阶段文件均写入"],
                ["RuntimeErrors", "0", "捕获过程未记录运行时错误"],
                ["EvidenceRecords", "5", "每张证据帧均有大小、时间和屏幕字段"],
            ],
            [3.2, 3.3, 10.4],
            styles,
            NAVY,
        )
    )

    story += [
        PageBreak(),
        P("九 自动化验证与质量门禁", "h1"),
        P("项目将配置校验、工程编译、服务健康、危险规则、捕获清单和归档目录纳入可重复验证路径。"),
        _pdf_table(
            ["验证层", "执行入口", "检查内容", "产出"],
            [
                ["Unity运行时代码", "dotnet build Assembly-CSharp.csproj --no-restore", "脚本、组件与交互逻辑", "编译日志"],
                ["Unity编辑器代码", "dotnet build Assembly-CSharp-Editor.csproj --no-restore", "构建配置与校验工具", "编辑器编译日志"],
                ["Spring Boot", "mvn -q test / package", "服务、规则、问答、SSE", "测试与JAR"],
                ["服务冒烟", "scripts/smoke.ps1", "健康、危险、问答、视觉与语音", "控制台断言"],
                ["展示程序", "scripts/build-windows.ps1", "Windows构建和捕获参数", "EXE与PNG"],
                ["证据一致性", "scripts/verify-showcase-capture.ps1", "manifest、文件数量、FPS、错误数", "验证汇总"],
            ],
            [3.0, 5.2, 5.3, 3.4],
            styles,
            GREEN,
        ),
    ]
    story += _pdf_code(base.file_excerpt(ROOT / "scripts/smoke.ps1", 97, 119), "scripts/smoke.ps1:97-119", styles)

    story += [
        PageBreak(),
        P("十 教学评价设计与指标口径", "h1"),
        P("项目把教学效果拆成可采集变量：安全知识、操作完成、危险决策、AI提问、过程时间和满意度。当前不使用预设数字替代实测结果，后续由匿名原始数据生成统计表和图表。"),
        _pdf_table(
            ["环节", "对象", "工具", "核心指标", "留存材料"],
            [
                ["前测", "参与试用学生", "安全知识与操作测验", "知识基线、错误类型", "匿名答卷"],
                ["VR实验", "学生小组", "指定实验与操作日志", "完成率、耗时、危险次数", "日志、录屏"],
                ["AI问答", "学生个人", "文本/语音问题", "主题、响应、追问", "问答日志"],
                ["后测", "同一批学生", "等价难度测验", "得分变化、错误迁移", "匿名答卷"],
                ["满意度", "学生与教师", "Likert问卷", "易用性、沉浸感、安全感", "问卷汇总"],
                ["观察", "教师/研究者", "课堂观察表", "卡顿、求助、协作、违规", "观察记录"],
            ],
            [2.0, 3.3, 4.7, 4.5, 3.3],
            styles,
            GREEN,
        ),
        _pdf_table(
            ["指标组", "当前口径", "目标口径", "证据要求"],
            [
                ["内容覆盖", "8个实验资源已配置", "8/8真机可完成", "实验录屏与步骤日志"],
                ["安全能力", "规则与分级干预已形成", "已知危险全部命中并可解释", "接口返回与事件日志"],
                ["智能辅助", "知识库39条，离线兜底", "高频问题可追溯，异常有降级", "问答日志与状态接口"],
                ["语音/视觉", "Vosk/OpenCV服务侧可用", "授权、采集、返回与提示完整", "权限截图、帧日志"],
                ["教学效果", "采集工具与统计模型已准备", "由真实样本计算提升与满意度", "匿名原始数据"],
            ],
            [3.1, 5.0, 5.2, 4.5],
            styles,
            BLUE,
        ),
    ]

    story += [
        PageBreak(),
        P("十一 后续验收与风险闭环", "h1"),
        P("后续工作以设备可运行、数据可追溯、教学效果可量化为主线。每项风险都有对应的责任证据和归档位置，避免把设计资产、桌面镜像或演示数据误读为头显与课堂结论。"),
        _pdf_table(
            ["阶段", "重点任务", "交付物", "通过标准"],
            [
                ["设备准备", "补装Android Build Support并产出APK", "Quest/PICO包、安装记录", "设备可安装、启动、回到实验室"],
                ["交互验收", "手柄、裸手、传送、射线、触觉、器材语义", "录屏、验收表、日志", "关键动作可重复、无阻断性错误"],
                ["智能联调", "麦克风、摄像头、局域网和降级链路", "权限记录、接口日志", "授权/拒绝/降级状态可追踪"],
                ["教学实证", "匿名试用、前后测、问卷和观察", "原始数据与汇总图表", "样本、口径、统计脚本完整"],
                ["归档推广", "版本冻结、资源清单、使用手册", "结题材料与演示包", "文件名、日期、runId和证据关联"],
            ],
            [2.2, 5.1, 5.0, 5.0],
            styles,
            AMBER,
        ),
        _pdf_table(
            ["风险", "影响", "现有措施", "闭环证据"],
            [
                ["Android构建环境", "暂不能现场安装", "构建脚本与配置门禁已形成", "APK和构建日志"],
                ["头显权限", "语音/视觉体验待确认", "服务状态和降级分支已形成", "权限截图、录屏"],
                ["网络稳定性", "实时刷新可能延迟", "SSE与轮询双通道", "局域网压力记录"],
                ["课堂样本", "效果指标不能预设", "前后测、问卷、观察表已准备", "匿名原始数据"],
                ["证据误读", "演示数据被当作实测", "图注和目录分离demo/field", "归档目录规范"],
            ],
            [3.1, 4.0, 6.0, 4.2],
            styles,
            RED,
        ),
    ]

    story += [
        PageBreak(),
        P("十二 材料归档清单", "h1"),
        P("正式报告、可编辑源文件、运行截图、捕获清单、代码索引、实验资源和真机验收记录按照版本号与日期归档。正式报告能够独立阅读和复核。"),
        _pdf_table(
            ["归档项", "文件或目录", "用途", "状态"],
            [
                ["正式报告", "ChemVR_2026年第三季度项目进展报告_正式版.pdf/.docx", "主阅读材料", "本脚本生成"],
                ["运行证据", "outputs/quarterly_report_2026_q3/本机运行-*.png", "localhost页面与服务状态", "本机已生成"],
                ["Unity证据", "Builds/Windows/CaptureEvidence/", "五阶段PNG与manifest", "本机已生成"],
                ["源码索引", "outputs/quarterly_report_2026_q3/运行截图与代码证据索引.md", "代码路径和复现入口", "已整理"],
                ["实验资源", "docs/实验指导书.md、Assets/Apparatus/", "八个实验与工位资产", "已形成"],
                ["真机材料", "screenshots/acceptance-日期/", "Quest/PICO权限、录屏与日志", "现场补齐"],
            ],
            [2.7, 7.0, 5.0, 2.6],
            styles,
            NAVY,
        ),
        P("本季度经费按0元暂填，后续以财务台账复核。完成真机和教学实证后，将新增录屏、权限截图、匿名数据和验收日期放入对应归档目录，并更新版本清单。"),
    ]

    story += [
        PageBreak(),
        P("附录 A 本机运行证据原图", "h1"),
        P("本附录保留本机服务和教师端页面的逐张原图，便于复核页面入口、字段结构和演示数据快照。页面证据来自 localhost；演示数据用于验证链路，不替代真实课堂样本。"),
    ]
    for image, caption in _appendix_local_items():
        story += [PageBreak()] + _pdf_image(image, caption, styles, 17.0, 9.5)

    story += [
        PageBreak(),
        P("附录 B Unity五阶段原图与视频说明", "h1"),
        P("以下为Unity Windows展示程序的五张阶段原图，与包内MP4中的前段本机证据使用同一批文件。视频文件名为“ChemVR_本机展示证据串联.mp4”，内容还包括教师端、探针、系统状态和设计资产的平滑串联展示，不等同于Quest/PICO真机录屏。"),
    ]
    for image, caption in _appendix_capture_items():
        story += [PageBreak()] + _pdf_image(image, caption, styles, 17.0, 9.5)
    story.append(
        _pdf_table(
            ["视频/帧证据", "来源", "用途", "证据边界"],
            [
                ["ChemVR_本机展示证据串联.mp4", "本机运行证据 + 设计资产串联", "课堂汇报和附件预览", "不是头显实录"],
                ["01-05阶段PNG", "Builds/Windows/CaptureEvidence", "安全、拦截、后果、问答、学情阶段", "桌面镜像"],
                ["capture-manifest.txt", "Unity Capture Probe", "分辨率、FPS、错误数、时间戳", "捕获质量记录"],
            ],
            [5.4, 5.0, 4.4, 4.1],
            styles,
            NAVY,
        )
    )

    story += [
        PageBreak(),
        P("附录 C 核心代码证据", "h1"),
        P("代码附录保留关键控制器和数据墙的实际片段，便于从截图回溯到工程实现。代码证据说明实现路径，不替代设备权限和课堂实证。"),
    ]
    for title, relative, start, end in [
        ("附录C.1 VR展示流程控制器", "Assets/Scripts/UI/VRShowcaseDirector.cs", 1, 150),
        ("附录C.2 VR数据墙与教师回流", "Assets/Scripts/UI/VRDataWall.cs", 1, 180),
        ("附录C.3 自动倾倒与反应演示", "Assets/Scripts/UI/AutoPourDemo.cs", 1, 180),
        ("附录C.4 空间提示与步骤引导", "Assets/Scripts/UI/ShowcaseSpatialCues.cs", 1, 170),
    ]:
        path = ROOT / relative
        if path.exists():
            story += [PageBreak()] + _pdf_code(base.file_excerpt(path, start, end), relative, styles)

    doc.build(story)


if __name__ == "__main__":
    _formal_docx()
    _formal_pdf()
    print(DOCX_PATH)
    print(PDF_PATH)
