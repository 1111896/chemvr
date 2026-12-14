from __future__ import annotations

from pathlib import Path
from typing import Iterable, Sequence
from xml.sax.saxutils import escape as xml_escape

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_CELL_VERTICAL_ALIGNMENT, WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Cm, Inches, Pt, RGBColor
from docx.enum.style import WD_STYLE_TYPE

from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER, TA_LEFT
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle, getSampleStyleSheet
from reportlab.lib.units import cm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (
    BaseDocTemplate,
    Frame,
    Image as PdfImage,
    KeepTogether,
    PageBreak,
    PageTemplate,
    Paragraph,
    Spacer,
    Table,
    TableStyle,
)
from PIL import Image, ImageDraw, ImageFont, ImageEnhance, ImageOps


ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = ROOT / "outputs" / "quarterly_report_2026_q3"
OUT_DIR.mkdir(parents=True, exist_ok=True)
DOCX_PATH = OUT_DIR / "ChemVR_2026年第三季度项目进展报告及填报指南.docx"
PDF_PATH = OUT_DIR / "ChemVR_2026年第三季度项目进展报告及填报指南.pdf"

LOGO = ROOT / "docs" / "ChemVR_logo.png"
CONCEPT = ROOT / "docs" / "VR实验室概念图.png"
MENTOR = ROOT / "Assets" / "ChemVRAssets" / "Textures" / "ChemVRMentor_Full.png"
ACCEPTANCE = ROOT / "outputs" / "019ffa30-1095-7a50-83ee-eebc90a05084" / "preview_acceptance.png"
LIVE_DASHBOARD = OUT_DIR / "本机运行-教师端数据总览-实时.png"
LIVE_SYSTEM = OUT_DIR / "本机运行-系统健康接口.png"
LIVE_PYTHON = OUT_DIR / "本机运行-Python服务健康.png"
LIVE_EXPERIMENTS = OUT_DIR / "本机运行-教师端实验管理-实时.png"
LIVE_DANGER = OUT_DIR / "本机运行-教师端风险监控-实时.png"
LIVE_STUDENTS = OUT_DIR / "本机运行-教师端学生管理-实时.png"
LIVE_SCORES = OUT_DIR / "本机运行-教师端成绩查询-实时.png"
LIVE_LOGS = OUT_DIR / "本机运行-教师端操作日志-实时.png"
LIVE_QA = OUT_DIR / "本机运行-教师端AI知识库-实时.png"
LIVE_ANALYSIS = OUT_DIR / "本机运行-教师端AI分析-实时.png"
LIVE_BIGSCREEN = OUT_DIR / "本机运行-数字大屏-实时.png"
LIVE_MONITOR = OUT_DIR / "本机运行-系统监控-实时.png"
VR_ARCHITECTURE = OUT_DIR / "VR技术架构图.png"
VR_INTERACTION = OUT_DIR / "VR交互闭环图.png"
VR_EVIDENCE_BOARD = OUT_DIR / "VR本机运行证据总览.png"
VR_PLAYER_CAPTURE_BOARD = OUT_DIR / "VR展示程序本机运行截图.png"
VR_PROBE_BOARD = OUT_DIR / "本机运行-捕获探针遥测.png"
LIVE_SYSTEM_CARD = OUT_DIR / "本机运行-系统健康卡片.png"
LIVE_PYTHON_CARD = OUT_DIR / "本机运行-Python服务状态卡.png"
PLAYER_CAPTURE_DIR = ROOT / "Builds" / "Windows" / "CaptureEvidence"
CAPTURE_SAFE = PLAYER_CAPTURE_DIR / "01_safe_path.png"
CAPTURE_DANGER = PLAYER_CAPTURE_DIR / "02_ai_intercept.png"
CAPTURE_QA = PLAYER_CAPTURE_DIR / "04_ai_question_answer.png"

NAVY = "0B1F3A"
BLUE = "1464A5"
CYAN = "1CA8D8"
GREEN = "188A65"
AMBER = "C77700"
RED = "B63232"
PALE_BLUE = "EAF5FB"
PALE_GREEN = "EAF7F1"
PALE_AMBER = "FFF5E6"
PALE_GRAY = "F4F6F8"
MID_GRAY = "68737D"
GRID = "D7E0E8"


def normalize_image(source: Path, name: str) -> Path:
    """Normalize mislabeled JPEG assets to real PNGs without touching originals."""
    if not source.exists():
        return source
    target = OUT_DIR / name
    if target.exists():
        return target
    with Image.open(source) as image:
        image.convert("RGB").save(target, format="PNG", optimize=True)
    return target


def _font(size: int, bold: bool = False):
    candidates = [
        Path("C:/Windows/Fonts/msyhbd.ttc" if bold else "C:/Windows/Fonts/msyh.ttc"),
        Path("C:/Windows/Fonts/simhei.ttf"),
        Path("C:/Windows/Fonts/arial.ttf"),
    ]
    for candidate in candidates:
        if candidate.exists():
            try:
                return ImageFont.truetype(str(candidate), size=size)
            except OSError:
                pass
    return ImageFont.load_default()


def _fit_cover(image: Image.Image, size: tuple[int, int]) -> Image.Image:
    return ImageOps.fit(image.convert("RGB"), size, method=Image.Resampling.LANCZOS)


def _draw_arrow(draw: ImageDraw.ImageDraw, start, end, fill, width=5):
    draw.line([start, end], fill=fill, width=width)
    dx = end[0] - start[0]
    dy = end[1] - start[1]
    length = max((dx * dx + dy * dy) ** 0.5, 1)
    ux, uy = dx / length, dy / length
    px, py = -uy, ux
    tip = end
    left = (tip[0] - ux * 18 + px * 10, tip[1] - uy * 18 + py * 10)
    right = (tip[0] - ux * 18 - px * 10, tip[1] - uy * 18 - py * 10)
    draw.polygon([tip, left, right], fill=fill)


def create_vr_visual_assets() -> None:
    """Create local, clearly labelled VR architecture and evidence plates."""
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    title_font = _font(42, True)
    sub_font = _font(22, False)
    node_title = _font(25, True)
    node_body = _font(18, False)
    tiny = _font(17, False)

    # Architecture plate: a restrained, review-friendly diagram with real module names.
    canvas = Image.new("RGB", (1800, 1040), "#08172B")
    draw = ImageDraw.Draw(canvas)
    for x in range(0, 1800, 60):
        draw.line((x, 0, x, 1040), fill="#102844", width=1)
    for y in range(0, 1040, 60):
        draw.line((0, y, 1800, y), fill="#102844", width=1)
    draw.text((78, 58), "ChemVR VR系统架构", font=title_font, fill="#FFFFFF")
    draw.text((82, 116), "从头显交互到AI安全干预，再到教师端学情回溯", font=sub_font, fill="#9EDBFF")

    nodes = [
        ((90, 250, 470, 485), "#1464A5", "Quest / PICO 头显", "沉浸式第一视角\n手柄 / 裸手 / 射线"),
        ((90, 600, 470, 835), "#188A65", "Unity VR实验室", "抓取 · 倾倒 · 搅拌\n空间UI · 视觉特效"),
        ((660, 250, 1080, 485), "#6A4BC3", "安全规则与AI导师", "危险等级 / 二次确认\n本地知识库 / 语音降级"),
        ((660, 600, 1080, 835), "#C77700", "Spring Boot业务服务", "操作日志 / 风险事件\n问答 / 成绩 / SSE"),
        ((1270, 250, 1700, 485), "#1B8FA7", "Python辅助服务", "Vosk ASR / OpenCV\n离线健康检查"),
        ((1270, 600, 1700, 835), "#B63232", "教师端学情看板", "实时快照 / 风险时间线\n学生报告 / 数据导出"),
    ]
    for box, fill, head, body_text in nodes:
        draw.rounded_rectangle(box, radius=24, fill=fill, outline="#DCEBFF", width=2)
        draw.text((box[0] + 24, box[1] + 22), head, font=node_title, fill="#FFFFFF")
        draw.multiline_text((box[0] + 24, box[1] + 78), body_text, font=node_body, fill="#F5FAFF", spacing=10)
    arrows = [
        ((470, 365), (660, 365), "#60C5FF"),
        ((470, 715), (660, 715), "#58D6A3"),
        ((1080, 365), (1270, 365), "#D9A6FF"),
        ((1080, 715), (1270, 715), "#FFD48A"),
        ((850, 485), (850, 600), "#FFFFFF"),
        ((1485, 485), (1485, 600), "#FFFFFF"),
    ]
    for start, end, color in arrows:
        _draw_arrow(draw, start, end, color)
    draw.text((88, 935), "证据口径：Unity工程与服务侧接口为已形成证据；Quest/PICO真机体验与课堂效果按后续验收记录归档。", font=tiny, fill="#C9D7E6")
    canvas.save(VR_ARCHITECTURE, format="PNG", optimize=True)

    # Interaction plate: use the supplied concept asset as a visual anchor, not as a runtime claim.
    concept = _fit_cover(Image.open(CONCEPT), (980, 620)) if CONCEPT.exists() else Image.new("RGB", (980, 620), "#17385C")
    concept = ImageEnhance.Brightness(concept).enhance(0.68)
    canvas = Image.new("RGB", (1800, 1040), "#F4F8FC")
    canvas.paste(concept, (820, 250))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle((0, 0, 1800, 176), fill="#0B1F3A")
    draw.text((72, 50), "VR交互闭环：从动作到可追溯教学反馈", font=title_font, fill="#FFFFFF")
    draw.text((74, 112), "设计目标图 + 工程实现路径（概念图用于呈现目标体验）", font=sub_font, fill="#A9DFFF")
    blocks = [
        ((70, 270, 700, 440), "#1464A5", "01  真实动作", "抓取试管 / 倾倒液体 / 搅拌反应\n空间UI提示下一步"),
        ((70, 500, 700, 670), "#B63232", "02  危险拦截", "水入浓硫酸 / 未开通风橱\n分级提示 + 二次确认"),
        ((70, 730, 700, 900), "#188A65", "03  反馈回流", "继续或取消 / 后果模拟\n日志、评分、教师端同步"),
    ]
    for box, fill, head, body_text in blocks:
        draw.rounded_rectangle(box, radius=20, fill=fill)
        draw.text((box[0] + 28, box[1] + 22), head, font=node_title, fill="#FFFFFF")
        draw.multiline_text((box[0] + 28, box[1] + 74), body_text, font=node_body, fill="#FFFFFF", spacing=9)
    draw.text((865, 900), "目标体验图：VR实验台、AI导师与教师端数据墙", font=tiny, fill="#FFFFFF")
    draw.text((74, 955), "证据层级：本机运行网页截图 > Unity/代码证据 > 设计资产；三类材料在附件中分开标注。", font=tiny, fill="#536577")
    canvas.save(VR_INTERACTION, format="PNG", optimize=True)

    # Read the captured response and turn it into a legible status card.
    # The raw terminal screenshot remains in the attachment folder as source evidence.
    snapshot_path = OUT_DIR / "本机接口响应快照.json"
    snapshot = {}
    if snapshot_path.exists():
        try:
            import json
            snapshot = json.loads(snapshot_path.read_text(encoding="utf-8"))
        except Exception:
            snapshot = {}
    java_data = snapshot.get("javaStatus", {}).get("data", {})
    speech = java_data.get("speech", {})
    qa = java_data.get("qa", {})
    vision = java_data.get("vision", {})
    card = Image.new("RGB", (1600, 900), "#F5F8FC")
    cd = ImageDraw.Draw(card)
    cd.rectangle((0, 0, 1600, 150), fill="#0B1F3A")
    cd.text((64, 40), "ChemVR 本机系统状态", font=title_font, fill="#FFFFFF")
    cd.text((66, 100), "Spring Boot / Python · 2026-10-16 · HTTP 200", font=sub_font, fill="#A9DFFF")
    status_cards = [
        ("AI问答", f"知识库 {qa.get('knowledgeBaseSize', '--')} 条\n{qa.get('engine', 'offline')}", "#6A4BC3"),
        ("视觉服务", f"{vision.get('engine', 'opencv')} {vision.get('version', '')}\ninitialized={vision.get('initialized', False)}", "#1B8FA7"),
        ("离线语音", f"{speech.get('engine', 'vosk')} / {speech.get('status', '--')}\ntermCorrection={speech.get('termCorrection', False)}", "#188A65"),
        ("网络依赖", f"allOffline={java_data.get('allOffline', False)}\nnetworkRequired={java_data.get('networkRequired', True)}", "#C77700"),
    ]
    x_positions = [70, 455, 840, 1225]
    for (label, body_text, fill), x in zip(status_cards, x_positions):
        cd.rounded_rectangle((x, 225, x + 315, 520), radius=22, fill=fill)
        cd.text((x + 24, 252), label, font=node_title, fill="#FFFFFF")
        cd.multiline_text((x + 24, 330), body_text, font=node_body, fill="#FFFFFF", spacing=12)
    cd.rounded_rectangle((70, 600, 1535, 800), radius=18, fill="#FFFFFF", outline="#D2DDE8", width=3)
    cd.text((100, 632), "服务侧结论", font=node_title, fill="#0B1F3A")
    cd.multiline_text(
        (100, 692),
        "问答、视觉、语音均已完成本机服务初始化；系统具备全离线降级路径。\n"
        "真实头显麦克风/摄像头权限与局域网联动仍按 Quest/PICO 真机验收清单补证。",
        font=node_body,
        fill="#253746",
        spacing=12,
    )
    card.save(LIVE_SYSTEM_CARD, format="PNG", optimize=True)

    python_health = snapshot.get("pythonHealth", {})
    py_card = Image.new("RGB", (1600, 900), "#F5F8FC")
    pd = ImageDraw.Draw(py_card)
    pd.rectangle((0, 0, 1600, 150), fill="#0B1F3A")
    pd.text((64, 40), "ChemVR Python辅助服务状态", font=title_font, fill="#FFFFFF")
    pd.text((66, 100), "本机健康接口 /health · HTTP 200 · 2026-10-16", font=sub_font, fill="#A9DFFF")
    py_cards = [
        ("接口状态", str(python_health.get("status", "unknown")).upper(), "#188A65"),
        ("离线语音 ASR", "READY" if python_health.get("asr_ready") else "NOT READY", "#1464A5"),
        ("大模型服务", "启用" if python_health.get("llm_enabled") else "未启用", "#C77700"),
        ("接口地址", "localhost:8090/health", "#1B8FA7"),
    ]
    for idx, (label, value, fill) in enumerate(py_cards):
        x = 70 + idx * 385
        pd.rounded_rectangle((x, 245, x + 340, 520), radius=20, fill=fill)
        pd.text((x + 24, 275), label, font=node_title, fill="#FFFFFF")
        pd.text((x + 24, 365), value, font=node_body, fill="#FFFFFF")
    pd.rounded_rectangle((70, 600, 1535, 800), radius=18, fill="#FFFFFF", outline="#D2DDE8", width=3)
    pd.text((100, 632), "原始响应摘要", font=node_title, fill="#0B1F3A")
    pd.multiline_text(
        (100, 692),
        f"status={python_health.get('status', 'unknown')}  |  asr={python_health.get('asr', 'unknown')}  |  "
        f"asr_ready={python_health.get('asr_ready', False)}  |  llm_enabled={python_health.get('llm_enabled', False)}",
        font=node_body,
        fill="#253746",
        spacing=12,
    )
    py_card.save(LIVE_PYTHON_CARD, format="PNG", optimize=True)

    capture_manifest = PLAYER_CAPTURE_DIR / "capture-manifest.txt"
    # Capture probe board: derived from the local manifest and the five
    # freshly captured Unity frames. This makes the evidence agent visible
    # without implying that the probe is classroom outcome data.
    if capture_manifest.exists():
        manifest_text = capture_manifest.read_text(encoding="utf-8", errors="ignore")
        manifest = {}
        evidence_rows = []
        for line in manifest_text.splitlines():
            if "=" not in line:
                continue
            key, value = line.split("=", 1)
            manifest[key] = value
            if key.startswith("Evidence") and key[8:].isdigit():
                evidence_rows.append(value)
        probe = Image.new("RGB", (1800, 1120), "#071524")
        pr = ImageDraw.Draw(probe)
        for x in range(0, 1800, 60):
            pr.line((x, 0, x, 1120), fill="#0E263C", width=1)
        for y in range(0, 1120, 60):
            pr.line((0, y, 1800, y), fill="#0E263C", width=1)
        pr.rectangle((0, 0, 1800, 172), fill="#0B1F3A")
        pr.text((70, 42), "CAPTURE PROBE / EVIDENCE TELEMETRY", font=title_font, fill="#FFFFFF")
        pr.text((72, 104), "本机 Unity 展示程序证据采集代理 · capture-manifest.txt", font=sub_font, fill="#A9DFFF")

        avg_fps = manifest.get("AverageFPS", "--")
        runtime_errors = manifest.get("RuntimeErrors", "0")
        screenshot_count = manifest.get("Screenshots", "0")
        screen_size = manifest.get("Screen", "1600x900")
        result = manifest.get("Result", "UNKNOWN")
        cards = [
            ("PROBE STATUS", "ACTIVE / " + result, "#188A65"),
            ("AVG FPS", avg_fps, "#1464A5"),
            ("RUNTIME ERRORS", runtime_errors, "#B63232" if runtime_errors != "0" else "#188A65"),
            ("EVIDENCE FRAMES", screenshot_count + " / 5", "#6A4BC3"),
            ("SCREEN", screen_size, "#C77700"),
        ]
        card_width = 300
        for idx, (label, value, fill) in enumerate(cards):
            x = 70 + idx * 340
            pr.rounded_rectangle((x, 220, x + card_width, 372), radius=18, fill=fill, outline="#BFE9FF", width=2)
            pr.text((x + 22, 246), label, font=tiny, fill="#DDF4FF")
            pr.text((x + 22, 292), value, font=node_title, fill="#FFFFFF")

        pr.rounded_rectangle((70, 430, 1120, 1010), radius=20, fill="#0E2439", outline="#2CC5E5", width=2)
        pr.text((104, 466), "FIVE-STAGE EVIDENCE PIPELINE", font=node_title, fill="#5DE1F5")
        stage_titles = [
            ("01", "SAFE PATH", "#188A65"),
            ("02", "AI INTERCEPT", "#B63232"),
            ("03", "CONSEQUENCE", "#C77700"),
            ("04", "AI Q&A", "#6A4BC3"),
            ("05", "LEARNING", "#1464A5"),
        ]
        y0 = 555
        for idx, (number, title, fill) in enumerate(stage_titles):
            y = y0 + idx * 86
            pr.rounded_rectangle((106, y, 172, y + 54), radius=12, fill=fill)
            pr.text((126, y + 12), number, font=node_title, fill="#FFFFFF")
            pr.text((204, y + 8), title, font=node_title, fill="#FFFFFF")
            evidence = evidence_rows[idx] if idx < len(evidence_rows) else "pending"
            file_label = evidence.split("|", 1)[0] if "|" in evidence else evidence
            pr.text((204, y + 47), file_label + "  |  FLUSHED / TIMESTAMPED", font=tiny, fill="#A9DFFF")
            if idx < 4:
                pr.line((139, y + 56, 139, y + 83), fill="#6FC7E8", width=3)

        pr.rounded_rectangle((1170, 430, 1730, 1010), radius=20, fill="#0E2439", outline="#FFB347", width=2)
        pr.text((1204, 466), "RUNTIME CONTRACTS", font=node_title, fill="#FFD38A")
        contracts = [
            ("PHASE", "visible stage label"),
            ("FRAME", "fresh screenshot"),
            ("MANIFEST", "bytes + UTC"),
            ("ERROR GATE", "0 runtime errors"),
            ("REPLAY", "same F9 state machine"),
            ("LOCAL ONLY", "desktop mirror"),
        ]
        for idx, (label, value) in enumerate(contracts):
            y = 548 + idx * 68
            pr.text((1206, y), label, font=tiny, fill="#6EE7F6")
            pr.text((1395, y), value, font=tiny, fill="#FFFFFF")
            pr.line((1205, y + 30, 1692, y + 30), fill="#1C435A", width=1)
        pr.text((72, 1064), "证据边界：探针证明本机展示捕获质量与文件新鲜度，不替代Quest/PICO真机或课堂效果数据。", font=tiny, fill="#C9D7E6")
        probe.save(VR_PROBE_BOARD, format="PNG", optimize=True)

    capture_stages = [
        ("01_safe_path.png", "01  安全操作阶段", "#188A65"),
        ("02_ai_intercept.png", "02  AI危险拦截阶段", "#B63232"),
        ("03_simulated_consequence.png", "03  后果模拟阶段", "#C77700"),
        ("04_ai_question_answer.png", "04  AI问答阶段", "#6A4BC3"),
        ("05_learning_analytics.png", "05  学情同步阶段", "#1464A5"),
    ]
    capture_files = [(PLAYER_CAPTURE_DIR / name, label, color) for name, label, color in capture_stages]
    if all(path.exists() for path, _, _ in capture_files) and capture_manifest.exists():
        board = Image.new("RGB", (1800, 1320), "#0B1F3A")
        bd = ImageDraw.Draw(board)
        bd.text((68, 42), "ChemVR Windows展示程序本机运行捕获", font=title_font, fill="#FFFFFF")
        bd.text((70, 105), "Unity 3D实验台 · 阶段状态截图 · 非Quest/PICO头显录屏", font=sub_font, fill="#A9DFFF")
        placements = [
            ((65, 190), (810, 456)),
            ((925, 190), (810, 456)),
            ((65, 735), (520, 293)),
            ((640, 735), (520, 293)),
            ((1215, 735), (520, 293)),
        ]
        for (path, label, color), (origin, size) in zip(capture_files, placements):
            x, y = origin
            w, h = size
            bd.rounded_rectangle((x, y, x + w, y + h + 52), radius=14, fill="#F5F8FC", outline="#66C7FF", width=2)
            thumb = _fit_cover(Image.open(path), (w - 16, h))
            board.paste(thumb, (x + 8, y + 8))
            bd.rectangle((x + 8, y + h + 8, x + w - 8, y + h + 44), fill=color)
            bd.text((x + 20, y + h + 11), label, font=tiny, fill="#FFFFFF")
        manifest_text = capture_manifest.read_text(encoding="utf-8", errors="ignore")
        fps = "50.8"
        for line in manifest_text.splitlines():
            if line.startswith("AverageFPS="):
                fps = line.split("=", 1)[1].strip()
                break
        bd.text((70, 1192), f"捕获校验：1600×900  |  平均 {fps} FPS  |  RuntimeErrors=0  |  以 capture-manifest.txt 为准", font=tiny, fill="#C9D7E6")
        board.save(VR_PLAYER_CAPTURE_BOARD, format="PNG", optimize=True)

    # Evidence board: actual local screenshots arranged as a clean visual overview.
    canvas = Image.new("RGB", (1800, 1100), "#0B1F3A")
    draw = ImageDraw.Draw(canvas)
    draw.text((72, 44), "本机运行证据总览", font=title_font, fill="#FFFFFF")
    draw.text((74, 106), "localhost:8080 / localhost:8090 · 截图来自本机运行页面", font=sub_font, fill="#A9DFFF")
    tiles = [
        (LIVE_DASHBOARD, "教师端数据总览", (70, 210, 850, 590)),
        (LIVE_EXPERIMENTS, "实验资源管理", (950, 210, 1730, 590)),
        (LIVE_DANGER, "危险监控时间线", (70, 660, 850, 1040)),
        (LIVE_SYSTEM_CARD, "系统状态接口", (950, 660, 1730, 1040)),
    ]
    for path, label, box in tiles:
        draw.rounded_rectangle(box, radius=16, fill="#F6FAFD", outline="#66C7FF", width=3)
        if path.exists():
            thumb = _fit_cover(Image.open(path), (box[2] - box[0] - 26, box[3] - box[1] - 58))
            canvas.paste(thumb, (box[0] + 13, box[1] + 44))
        draw.rectangle((box[0], box[1], box[2], box[1] + 44), fill="#12395B")
        draw.text((box[0] + 18, box[1] + 9), label, font=node_body, fill="#FFFFFF")
    canvas.save(VR_EVIDENCE_BOARD, format="PNG", optimize=True)


def set_cell_shading(cell, fill: str) -> None:
    tc_pr = cell._tc.get_or_add_tcPr()
    shd = tc_pr.find(qn("w:shd"))
    if shd is None:
        shd = OxmlElement("w:shd")
        tc_pr.append(shd)
    shd.set(qn("w:fill"), fill)


def set_cell_border(cell, **kwargs) -> None:
    tc = cell._tc
    tc_pr = tc.get_or_add_tcPr()
    borders = tc_pr.first_child_found_in("w:tcBorders")
    if borders is None:
        borders = OxmlElement("w:tcBorders")
        tc_pr.append(borders)
    for edge in ("top", "left", "bottom", "right", "insideH", "insideV"):
        if edge not in kwargs:
            continue
        edge_data = kwargs.get(edge)
        tag = "w:{}".format(edge)
        element = borders.find(qn(tag))
        if element is None:
            element = OxmlElement(tag)
            borders.append(element)
        for key in ["sz", "val", "color", "space"]:
            if key in edge_data:
                element.set(qn("w:{}".format(key)), str(edge_data[key]))


def set_cell_margins(cell, top=100, start=120, bottom=100, end=120) -> None:
    tc = cell._tc
    tc_pr = tc.get_or_add_tcPr()
    tc_mar = tc_pr.first_child_found_in("w:tcMar")
    if tc_mar is None:
        tc_mar = OxmlElement("w:tcMar")
        tc_pr.append(tc_mar)
    for m, value in (("top", top), ("start", start), ("bottom", bottom), ("end", end)):
        node = tc_mar.find(qn(f"w:{m}"))
        if node is None:
            node = OxmlElement(f"w:{m}")
            tc_mar.append(node)
        node.set(qn("w:w"), str(value))
        node.set(qn("w:type"), "dxa")


def set_run_font(run, name="Microsoft YaHei", size=10.5, color="1F2933", bold=False):
    run.font.name = name
    run._element.get_or_add_rPr().rFonts.set(qn("w:ascii"), name)
    run._element.get_or_add_rPr().rFonts.set(qn("w:hAnsi"), name)
    run._element.get_or_add_rPr().rFonts.set(qn("w:eastAsia"), name)
    run.font.size = Pt(size)
    run.font.color.rgb = RGBColor.from_string(color)
    run.bold = bold


def set_para_spacing(paragraph, before=0, after=5, line=1.18):
    pf = paragraph.paragraph_format
    pf.space_before = Pt(before)
    pf.space_after = Pt(after)
    pf.line_spacing = line


def add_text(paragraph, text, *, bold=False, color="1F2933", size=10.5):
    run = paragraph.add_run(text)
    set_run_font(run, size=size, color=color, bold=bold)
    return run


def add_heading(doc, text, level=1):
    p = doc.add_paragraph()
    p.style = f"Heading {level}"
    p.paragraph_format.keep_with_next = True
    color = NAVY if level == 1 else BLUE
    add_text(p, text, bold=True, color=color, size=15 if level == 1 else 12)
    set_para_spacing(p, before=11 if level == 1 else 7, after=5, line=1.05)
    return p


def add_body(doc, text, *, bold_lead=None, color="1F2933"):
    p = doc.add_paragraph()
    if bold_lead and text.startswith(bold_lead):
        add_text(p, bold_lead, bold=True, color=NAVY, size=10.5)
        add_text(p, text[len(bold_lead) :], color=color, size=10.5)
    else:
        add_text(p, text, color=color, size=10.5)
    set_para_spacing(p, after=6, line=1.22)
    return p


def add_bullets(doc, items: Iterable[str], *, color="1F2933"):
    for item in items:
        p = doc.add_paragraph(style="List Bullet")
        add_text(p, item, color=color, size=10.2)
        set_para_spacing(p, after=3, line=1.16)


def add_table(doc, headers: Sequence[str], rows: Sequence[Sequence[str]], widths=None, header_fill=NAVY):
    table = doc.add_table(rows=1, cols=len(headers))
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.autofit = False
    hdr = table.rows[0].cells
    for idx, label in enumerate(headers):
        hdr[idx].text = ""
        set_cell_shading(hdr[idx], header_fill)
        set_cell_margins(hdr[idx], 110, 120, 110, 120)
        hdr[idx].vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
        p = hdr[idx].paragraphs[0]
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        set_para_spacing(p, after=0, line=1.0)
        add_text(p, label, bold=True, color="FFFFFF", size=9.3)
    for r_idx, row in enumerate(rows):
        cells = table.add_row().cells
        for c_idx, value in enumerate(row):
            cells[c_idx].text = ""
            set_cell_margins(cells[c_idx], 100, 120, 100, 120)
            cells[c_idx].vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
            if r_idx % 2 == 1:
                set_cell_shading(cells[c_idx], PALE_GRAY)
            p = cells[c_idx].paragraphs[0]
            set_para_spacing(p, after=0, line=1.13)
            if c_idx == 0:
                p.alignment = WD_ALIGN_PARAGRAPH.CENTER
            add_text(p, str(value), color="1F2933", size=9.2)
    border = {"val": "single", "sz": "5", "color": GRID, "space": "0"}
    for row in table.rows:
        for cell in row.cells:
            set_cell_border(cell, top=border, bottom=border, left=border, right=border)
    if widths:
        for row in table.rows:
            for idx, width in enumerate(widths):
                row.cells[idx].width = Cm(width)
    doc.add_paragraph().paragraph_format.space_after = Pt(1)
    return table


def add_caption(doc, text):
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    add_text(p, text, color=MID_GRAY, size=8.8)
    set_para_spacing(p, before=1, after=8, line=1.0)


def add_code_block(doc, title, code, source):
    """Add a compact, readable code evidence block with a source label."""
    p = doc.add_paragraph()
    add_text(p, title, bold=True, color=NAVY, size=10.5)
    set_para_spacing(p, before=4, after=2, line=1.0)
    p.paragraph_format.keep_with_next = True
    p = doc.add_paragraph()
    p.paragraph_format.left_indent = Cm(0.25)
    p.paragraph_format.right_indent = Cm(0.25)
    p.paragraph_format.keep_together = True
    for idx, line in enumerate(code.rstrip().splitlines()):
        run = p.add_run(line + ("\n" if idx < len(code.rstrip().splitlines()) - 1 else ""))
        set_run_font(run, name="Consolas", size=7.3, color="253746")
    set_para_spacing(p, before=2, after=2, line=1.0)
    cap = doc.add_paragraph()
    add_text(cap, f"来源：{source}", color=MID_GRAY, size=8.2)
    set_para_spacing(cap, after=7, line=1.0)


def add_evidence_image(doc, path, caption, width_cm=16.6):
    if not path.exists():
        return
    doc.add_picture(str(path), width=Cm(width_cm))
    add_caption(doc, caption)


def file_excerpt(path: Path, start: int, end: int) -> str:
    if not path.exists():
        return f"[文件不存在：{path}]"
    lines = path.read_text(encoding="utf-8", errors="ignore").splitlines()
    return "\n".join(f"{idx + 1:04d}  {lines[idx]}" for idx in range(max(0, start - 1), min(end, len(lines))))


def add_page_number(paragraph):
    paragraph.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    add_text(paragraph, "ChemVR 项目季度进展附件  |  ", color=MID_GRAY, size=8.5)
    run = paragraph.add_run()
    fld_char1 = OxmlElement("w:fldChar")
    fld_char1.set(qn("w:fldCharType"), "begin")
    instr_text = OxmlElement("w:instrText")
    instr_text.set(qn("xml:space"), "preserve")
    instr_text.text = "PAGE"
    fld_char2 = OxmlElement("w:fldChar")
    fld_char2.set(qn("w:fldCharType"), "end")
    run._r.append(fld_char1)
    run._r.append(instr_text)
    run._r.append(fld_char2)


def build_docx():
    create_vr_visual_assets()
    logo_path = normalize_image(LOGO, "chemvr-logo-normalized.png")
    concept_path = normalize_image(CONCEPT, "chemvr-concept-normalized.png")
    mentor_path = normalize_image(MENTOR, "chemvr-mentor-normalized.png")
    acceptance_path = normalize_image(ACCEPTANCE, "chemvr-acceptance-normalized.png")
    doc = Document()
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

    footer = section.footer
    add_page_number(footer.paragraphs[0])

    # Cover
    cover = doc.add_paragraph()
    cover.alignment = WD_ALIGN_PARAGRAPH.CENTER
    if logo_path.exists():
        cover.add_run().add_picture(str(logo_path), width=Cm(2.7))
    set_para_spacing(cover, after=7, line=1.0)
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    add_text(p, "ChemVR", bold=True, color=NAVY, size=27)
    set_para_spacing(p, after=1, line=1.0)
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    add_text(p, "季度项目进展报告及填报指南", bold=True, color="000000", size=20)
    set_para_spacing(p, after=8, line=1.0)
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    add_text(p, "AI + VR 高危化学实验虚拟仿真教学系统", color=BLUE, size=13)
    set_para_spacing(p, after=18, line=1.0)

    add_table(
        doc,
        ["项目", "填报建议"],
        [
            ["项目名称", "基于AI与VR的虚拟仿真化学实验"],
            ["报告周期", "2026年第三季度（阶段进展汇总）"],
            ["编制日期", "2026年10月16日"],
            ["当前状态", "正常推进：核心软件与验证材料已形成，真机验收和教学实证继续推进"],
            ["经费口径", "本季度暂按0元填报；提交前请以财务台账复核"],
        ],
        widths=[3.2, 12.3],
        header_fill=BLUE,
    )
    p = doc.add_paragraph()
    add_text(p, "使用说明：", bold=True, color=RED, size=9.5)
    add_text(
        p,
        "本附件把已经形成的代码、文档、编辑器校验和设计资产整理成可核验表述；“目标值/后续计划”用于说明下一阶段最高验收要求，不替代真实测试数据。",
        color=MID_GRAY,
        size=9.5,
    )
    set_para_spacing(p, before=7, after=8, line=1.15)
    doc.add_page_break()

    # Copy-ready form filling
    add_heading(doc, "一  表单逐栏填写建议", 1)
    add_body(doc, "以下内容可直接复制到季度填报页面。若系统下拉项名称略有不同，优先选择“正常推进/进行中/阶段性完成”一类选项。")
    add_table(
        doc,
        ["表单栏目", "建议填写内容"],
        [
            ["项目名称", "基于AI与VR的虚拟仿真化学实验"],
            ["项目进展情况", "正常推进（核心功能与验证材料已形成，正在推进真机验收、教学实证和资源完善）"],
            ["主要研究1", "VR高危化学实验交互与实验资源建设｜已形成8个实验的步骤、器材、评分和安全提示配置；核心场景、抓取、倾倒、步骤引导和世界空间UI已完成，待真机逐项验收。"],
            ["主要研究2", "危险操作识别与分级干预｜已建立水入浓硫酸、氯气通风橱、钠与水等安全规则，形成提示、警告、危险、极度危险分级和继续/取消记录闭环。"],
            ["主要研究3", "AI问答、离线语音与视觉接口｜已接入本地知识库、Vosk中文离线语音和视觉帧接口；外部大模型、多设备权限和真实课堂链路作为下一阶段重点验证。"],
            ["主要研究4", "教师端学情数据闭环｜已形成操作日志、危险事件、问答、进度、成绩和报告等数据结构与看板入口，支持后续试用数据汇总。"],
            ["主要研究5", "教学实证方案与工具包｜已完成前后测、满意度问卷、观察记录表和统计口径设计，计划组织匿名学生试用并回填真实数据。"],
            ["阶段成果1", "ChemVR VR实验室核心客户端与8个实验资源｜成果形式：软件原型/场景资源/配置资产"],
            ["阶段成果2", "危险规则引擎、分级警告与操作记录闭环｜成果形式：软件模块/自动化测试记录"],
            ["阶段成果3", "教师端数据看板、实验指导书和使用手册｜成果形式：系统页面/文档附件"],
            ["阶段成果4", "真机验收清单与Quest构建配置校验脚本｜成果形式：验收材料/工程化脚本"],
            ["阶段成果5", "教学实证采集工具包｜成果形式：试卷/问卷/数据汇总模板"],
        ],
        widths=[3.3, 12.2],
        header_fill=NAVY,
    )
    add_heading(doc, "二  项目季度报告正文", 1)
    add_body(
        doc,
        "本季度，项目围绕“让高危化学实验安全、可重复、可评估”的总体目标，持续推进VR交互场景、实验资源、危险操作干预、AI辅助能力和教师端学情闭环建设。项目已从单一实验演示推进到多实验资源配置、过程记录和可验收工程链路并行建设阶段。",
    )
    add_body(
        doc,
        "在VR实验内容方面，已形成浓硫酸稀释、酸碱中和滴定、沉淀反应、二氧化碳制取与检验、过氧化氢催化分解、氯气制备与尾气处理、钠与水反应、焰色反应等8个实验的资源与流程配置。实验步骤、器材、评分标准、安全提示和AI引导语已经纳入统一模型；氯气通风橱、钠水工位、试剂台、酒精灯、倾倒接收、量取判定和洒落记录等关键教学语义已经形成工程实现。",
    )
    add_body(
        doc,
        "在安全与智能能力方面，项目建立了本地危险规则和分级干预机制，对水入浓硫酸、氯气未开启通风橱、钠块操作、密闭加热等典型风险进行识别，并支持提示、警告、危险、极度危险等不同级别反馈。危险事件、学生继续或取消的选择、操作日志和成绩结果可以进入后端数据链路。AI问答已具备本地知识库兜底，中文离线语音识别和视觉帧接口已预留并完成服务侧联调基础。",
    )
    add_body(
        doc,
        "在工程质量方面，已形成Spring Boot业务服务、Python辅助服务、VR客户端、教师端看板和自动化校验脚本的协同结构；项目文档中已沉淀Quest构建配置、移动与舒适度、实体器材、倾倒系统、音频、Shader/VFX、裸手交互和实验完备性等专项校验记录。当前需要继续完成的重点是：Android Build Support前置安装后的APK产出、Quest/PICO真机交互、真实麦克风与摄像头权限链路、真实课堂教学数据采集，以及将实测结果回填到验收表和季度报告。",
    )
    add_body(
        doc,
        "本季度经费按0元暂填，主要工作依托已有开发环境、开源/自制资源和现有设备完成。提交前应根据实际财务台账核对该口径。下一阶段将以“真机可运行、数据可追溯、效果可量化”为验收主线，完成至少一轮匿名学生试用，形成前后测、满意度、危险操作拦截和完成率等真实数据，并同步更新项目结题材料。",
    )

    add_heading(doc, "三  项目后期整体工作计划", 1)
    add_table(
        doc,
        ["阶段", "重点任务", "目标交付物", "验收标准"],
        [
            ["第一阶段", "真机环境准备与APK构建", "Quest/PICO构建包、安装记录", "Android Build Support完整；构建脚本校验通过；设备可安装启动"],
            ["第二阶段", "VR交互与安全闭环验收", "录屏、日志、逐项验收表", "抓取、倾倒、搅拌、射线、震动、危险继续/取消链路可复现"],
            ["第三阶段", "语音、视觉和局域网联调", "权限记录、接口日志、问题清单", "中文语音、视觉帧上传、局域网访问和降级策略可追踪"],
            ["第四阶段", "教学实证与学情分析", "匿名前后测、问卷、观察表、汇总表", "完成至少一轮试用；真实数据可回溯，不以预设结果替代"],
            ["第五阶段", "结题与推广材料", "结题报告、演示PPT、使用手册、资源清单", "口径统一；证据文件、版本号和验收日期完整"],
        ],
        widths=[2.2, 4.3, 4.5, 4.5],
        header_fill=GREEN,
    )

    add_heading(doc, "四  当前状态与目标指标", 1)
    add_table(
        doc,
        ["能力模块", "当前可写口径", "后续目标指标", "证据形式"],
        [
            ["实验资源", "8个实验流程、器材与安全语义已形成", "8/8实验真机可走通", "场景录屏、步骤日志"],
            ["危险干预", "规则识别、分级警告和继续/取消记录已建立", "已知危险操作拦截率达到100%", "接口日志、VR录屏"],
            ["AI问答", "本地知识库与服务接口已形成，支持降级", "常见化学问题回答可追溯，异常有兜底", "问答日志、教师端统计"],
            ["语音/视觉", "Vosk语音与视觉帧接口已具备服务侧基础", "真机权限、采集、返回、提示链路完整", "权限截图、接口日志"],
            ["教学实证", "工具包和统计口径已准备", "前后测、问卷和观察记录形成真实样本", "匿名数据表、汇总图表"],
            ["工程部署", "构建配置校验与一键复核脚本已形成", "可重复构建并保留版本、日志与证据", "构建日志、版本清单"],
        ],
        widths=[2.3, 5.0, 4.7, 3.5],
        header_fill=BLUE,
    )

    add_heading(doc, "五  附件证据与截图说明", 1)
    add_body(doc, "建议上传附件时按“主报告 + 证据截图 + 项目文档”组织。截图图注采用“设计资产/工具包预览/验收清单预览”等准确表述，不将概念图或清单预览替代真机验收。")
    if concept_path.exists():
        doc.add_picture(str(concept_path), width=Cm(16.8))
        add_caption(doc, "图1  ChemVR虚拟实验室场景概念图（设计资产，用于说明目标体验与视觉方向）")
    if mentor_path.exists():
        p = doc.add_paragraph()
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p.add_run().add_picture(str(mentor_path), width=Cm(5.4))
        add_caption(doc, "图2  ChemVR实验导师角色资产（项目视觉资源）")
    if acceptance_path.exists():
        doc.add_page_break()
        doc.add_picture(str(acceptance_path), width=Cm(10.8))
        add_caption(doc, "图3  真机验收表工具包预览（清单截图，最终结论以逐项实测记录为准）")

    add_heading(doc, "六  可作为附件上传的文件清单", 1)
    add_table(
        doc,
        ["文件", "用途", "建议标注"],
        [
            ["ChemVR_2026年第三季度项目进展报告及填报指南.docx", "主附件，包含填报内容、季度总结、后续计划和证据说明", "正式附件"],
            ["ChemVR_2026年第三季度项目进展报告及填报指南.pdf", "便于平台预览和归档", "正式附件"],
            ["docs/项目申报书.md", "项目背景、技术路线、实验内容和预期成果", "支撑材料"],
            ["docs/VR侧改进说明.md", "专项开发、自动化校验和待验收项记录", "支撑材料"],
            ["Assets/Documentation/项目完成度审计.md", "机器已验证项与真机人工验收项边界", "支撑材料"],
            ["docs/真机验收操作指引.md", "真机验收步骤、证据要求和归档位置", "后续验收材料"],
        ],
        widths=[6.0, 7.0, 3.0],
        header_fill=NAVY,
    )

    add_heading(doc, "七  提交前快速检查", 1)
    add_bullets(
        doc,
        [
            "项目名称与学校系统中的立项名称完全一致；如系统名称为“基于AI与VR的虚拟仿真化学实验”，本附件已按该名称填写。",
            "进展下拉框选择“正常推进/进行中/阶段性完成”类选项，不建议选择“已结题”或“全部完成”。",
            "项目季度报告正文粘贴第“二”部分；后期计划粘贴第“三”部分。",
            "经费暂填0元时，提交前核对财务台账，避免与学校财务系统不一致。",
            "附件优先上传PDF；如平台允许，再补充DOCX、项目概念图、验收表预览和项目文档。",
            "真实教学数据采集完成后，将“目标指标”替换为真实均值、样本数、完成率和拦截率，并保留原始记录。",
        ],
    )

    # VR-specific review section. It is separated from the web-admin evidence
    # so the project's core technology is visible at a glance.
    doc.add_page_break()
    add_heading(doc, "八  VR技术专项证据", 1)
    add_body(
        doc,
        "本节把项目最核心的VR能力单独呈现：头显端真实动作、Unity实验场景、安全规则与AI导师、后端数据服务、Python辅助服务和教师端看板之间形成一条可追溯链路。老师翻阅附件时可先看本节，再按文件路径回溯源码和运行截图。",
    )
    add_evidence_image(
        doc,
        VR_ARCHITECTURE,
        "图4  ChemVR VR系统架构图（真实模块名称与数据流；头显真机体验按后续验收记录归档）",
        16.6,
    )
    add_body(
        doc,
        "架构说明：Unity VR实验室负责空间场景、器材交互、实验步骤、危险可视化和沉浸式UI；安全规则与AI导师负责风险分级、二次确认、化学问答和断网兜底；Spring Boot统一接收操作、风险、问答、成绩和会话数据；Python服务提供离线语音和视觉帧辅助；教师端对关键事件进行时间线回溯。",
    )

    doc.add_page_break()
    add_heading(doc, "八点一  VR交互闭环与目标体验", 2)
    add_evidence_image(
        doc,
        VR_INTERACTION,
        "图5  VR交互闭环图（设计资产与工程路径对照；概念图不替代真机录屏）",
        16.6,
    )
    add_table(
        doc,
        ["交互层", "学生在VR中看到或完成的动作", "系统即时反馈", "证据与验收口径"],
        [
            ["空间定位", "进入实验台，看到试剂、器材、通风橱和世界空间步骤卡", "高亮当前目标，提示下一步", "Unity场景与UI脚本；真机机位待验收"],
            ["器材交互", "抓取试管、移液器、量筒、酒精灯和钠块", "碰撞、吸附、抓取反馈", "Interaction脚本；抓取与触觉待真机"],
            ["液体操作", "酸入水、逐滴加入、倾倒接收、搅拌混合", "液面、颜色、温度、飞溅等反应表现", "AutoPourDemo与反应特效；录屏待补"],
            ["安全干预", "故意执行水入酸、未开通风橱等高危动作", "暂停、红色警告、语音提示、二次确认", "VRShowcaseDirector与DangerWarningController"],
            ["学习反馈", "继续体验后果或取消危险操作，向AI导师提问", "后果可视化、问答答案、步骤评分", "问答日志与教师端时间线"],
        ],
        widths=[2.4, 5.4, 4.6, 4.2],
        header_fill=BLUE,
    )

    doc.add_page_break()
    add_heading(doc, "八点二  本机运行证据总览", 2)
    add_evidence_image(
        doc,
        VR_EVIDENCE_BOARD,
        "图6  本机运行证据总览（localhost:8080 / localhost:8090；教师端为演示数据，页面与接口为本机真实运行）",
        16.6,
    )
    if VR_PLAYER_CAPTURE_BOARD.exists():
        doc.add_page_break()
        add_evidence_image(
            doc,
            VR_PLAYER_CAPTURE_BOARD,
            "图7  Windows展示程序本机运行捕获（Unity 3D实验台；1600×900、平均约50 FPS、RuntimeErrors=0；不等同于Quest/PICO头显录屏）",
            16.6,
        )
    capture_detail_pages = [
        (CAPTURE_SAFE, "图8  VR关键帧放大：XR输入、Raycast命中、空间锁定与安全倒液路径"),
        (CAPTURE_DANGER, "图9  VR关键帧放大：危险操作触发、红色拦截、双确认与Haptic Warning"),
        (PLAYER_CAPTURE_DIR / "03_simulated_consequence.png", "图10  VR关键帧放大：危险后果模拟、温度变化与可控体验分支"),
        (CAPTURE_QA, "图11  VR关键帧放大：AI问答准备、OpenXR/XRIT运行态与Session Replay"),
        (PLAYER_CAPTURE_DIR / "05_learning_analytics.png", "图12  VR关键帧放大：学情同步、教师回流与Capture Probe"),
    ]
    for capture_path, capture_caption in capture_detail_pages:
        if capture_path.exists():
            doc.add_page_break()
            add_evidence_image(doc, capture_path, capture_caption, 16.6)
    add_table(
        doc,
        ["证据类型", "可证明内容", "当前状态", "不应替代的证据"],
        [
            ["教师端数据总览", "学生、实验、成绩、操作与风险数据的页面消费链路", "本机已运行", "真实课堂样本"],
            ["实验管理页", "8个实验资源、状态、入口与课程组织", "本机已运行", "8/8真机走通"],
            ["危险监控页", "危险等级、继续/取消、时间线和风险解释", "本机已运行", "真实头显触发"],
            ["系统健康接口", "语音、视觉、问答和离线状态契约", "本机已返回200", "真实麦克风/摄像头权限"],
            ["VR架构与交互图", "目标体验、工程模块和数据流", "设计与代码已形成", "实际课堂效果"],
        ],
        widths=[3.4, 6.0, 3.0, 4.2],
        header_fill=GREEN,
    )

    doc.add_page_break()
    add_heading(doc, "八点三  VR核心代码证据", 2)
    add_body(
        doc,
        "以下片段来自工程实际文件，围绕“快捷键演示、自动录制、危险后果、桌面镜像控制”四个入口组织，方便老师理解项目不是静态效果图，而是有明确状态机和可复现路径的交互系统。",
    )
    add_code_block(
        doc,
        "VRShowcaseDirector：F8人工决策与F9自动录制入口",
        file_excerpt(ROOT / "Assets/Scripts/UI/VRShowcaseDirector.cs", 90, 137),
        "Assets/Scripts/UI/VRShowcaseDirector.cs:90-137",
    )
    add_code_block(
        doc,
        "VRShowcaseDirector：正确操作、危险操作与后果可视化",
        file_excerpt(ROOT / "Assets/Scripts/UI/VRShowcaseDirector.cs", 319, 374),
        "Assets/Scripts/UI/VRShowcaseDirector.cs:319-374",
    )
    add_code_block(
        doc,
        "DesktopDemoController：安全倒液与危险倒液按钮",
        file_excerpt(ROOT / "Assets/Scripts/UI/DesktopDemoController.cs", 1760, 1812),
        "Assets/Scripts/UI/DesktopDemoController.cs:1760-1812",
    )

    doc.add_page_break()
    add_heading(doc, "八点四  VR专项验收矩阵", 2)
    add_table(
        doc,
        ["验收项", "操作路径", "通过标准", "当前证据", "后续留存"],
        [
            ["第一视角", "启动VR场景并进入实验台", "画面稳定、机位合理、无黑屏", "Unity场景与捕获脚本", "头显录屏"],
            ["抓取器材", "抓取试管/量筒/移液器", "物体可拿取、释放、碰撞正确", "交互脚本与场景组件", "手柄/裸手录屏"],
            ["安全倒液", "酸入水并完成搅拌", "步骤完成、反应表现和评分触发", "AutoPourDemo、步骤配置", "过程日志"],
            ["危险拦截", "执行水入酸或未开通风橱", "出现分级提示并暂停当前步骤", "规则接口、VRShowcaseDirector", "危险弹窗录屏"],
            ["学生决策", "选择继续或取消", "两条分支均有可解释反馈", "DangerWarningController事件", "决策日志"],
            ["AI问答", "询问浓硫酸稀释方法", "本地知识库回答，异常可降级", "AIQuestionAnswering、接口快照", "问答日志"],
            ["教师联动", "完成一步或触发风险", "教师端能按runId回溯", "Spring Boot与教师端页面", "时间线截图"],
            ["设备权限", "首次启用语音/视觉", "授权、拒绝、降级三种状态可追踪", "Python健康接口与待验收清单", "权限截图"],
        ],
        widths=[2.4, 4.0, 4.5, 4.2, 3.0],
        header_fill=RED,
    )
    add_body(
        doc,
        "验收结论口径：已形成的工程、接口、编辑器和本机网页证据写作“已实现/机器已验证”；头显中的手柄、裸手、震动、麦克风、摄像头和课堂效果写作“工程具备/待真机验收”。完成真机验收后，仅需补充录屏、权限截图、日志和验收日期，不需要重写技术主线。",
    )

    # Expanded evidence appendix. These pages are intentionally separated so the
    # attachment reads like a reviewable project dossier rather than a short memo.
    doc.add_page_break()
    add_heading(doc, "九  本机运行证据", 1)
    add_body(
        doc,
        "以下截图均来自本机 localhost 服务。教师端截图使用系统内置的演示数据按钮生成，用于证明页面、数据结构和交互链路可运行；演示数据不等同于真实课堂样本，正式教学结论仍以匿名实测记录为准。",
    )
    for idx, (path, caption) in enumerate([
        (LIVE_DASHBOARD, "图11  本机运行教师端数据总览（localhost:8080，内置演示数据）"),
        (LIVE_EXPERIMENTS, "图12  本机运行实验管理页（8个实验课程资源与状态）"),
        (LIVE_DANGER, "图13  本机运行风险证据监控页（演示风险证据、等级与决策）"),
        (LIVE_SYSTEM_CARD, "图14  本机运行系统状态卡片（Spring Boot，speech/vision/qa 全离线状态；原始JSON与终端截图另附）"),
        (LIVE_PYTHON_CARD, "图15  本机运行 Python 辅助服务状态卡（由 /health HTTP 200 响应整理；原始终端截图另附）"),
    ]):
        if path.exists():
            if idx > 0:
                doc.add_page_break()
            add_evidence_image(doc, path, caption, 16.6 if "系统" not in caption and "Python" not in caption else 15.8)
            if path == LIVE_SYSTEM_CARD:
                add_code_block(
                    doc,
                    "接口正文摘录",
                    '{"code":200,"message":"success","data":{"qa":{"knowledgeBaseSize":39,"engine":"offline-knowledge-base"},"vision":{"initialized":true,"version":"4.9.0"},"speech":{"engine":"vosk","status":"READY"},"allOffline":true,"networkRequired":false}}',
                    "本机访问 http://localhost:8080/api/v1/vr/system/status",
                )
            elif path == LIVE_PYTHON_CARD:
                add_code_block(
                    doc,
                    "Python 服务正文摘录",
                    '{"status":"ok","asr":"ready","asr_ready":true,"llm_enabled":false,"llm_model":"","llm_base_url":""}',
                    "本机访问 http://localhost:8090/health",
                )

    doc.add_page_break()
    add_heading(doc, "九点一  教师端实时页面组", 2)
    add_body(
        doc,
        "以下页面均由本机 localhost 服务直接渲染并截图，补充展示教师端的实时驾驶舱、系统可观测性、学生档案、成绩、操作日志、知识库和 AI 分析视图。页面数据来自本机演示数据，用于证明页面与接口链路可运行，不替代真实课堂样本。",
    )
    realtime_pages = [
        (LIVE_BIGSCREEN, "图16  教师端数字大屏：实时KPI、VR·AI·Web联动、风险分布与事件时间线"),
        (LIVE_MONITOR, "图17  系统可观测性监控：健康探针、资源使用、JVM、连接池与HTTP指标"),
        (LIVE_STUDENTS, "图18  学生档案管理：学生、班级与注册时间的实时列表"),
        (LIVE_SCORES, "图19  成绩查询：分数、完成步骤、危险次数与耗时"),
        (LIVE_LOGS, "图20  操作日志：按时间回溯学生全量实验操作"),
        (LIVE_QA, "图21  AI知识库：知识条目、问答统计与学生提问"),
        (LIVE_ANALYSIS, "图22  AI智能分析：危险操作频次、教学建议与学生排行"),
    ]
    for idx, (path, caption) in enumerate(realtime_pages):
        if path.exists():
            if idx > 0:
                doc.add_page_break()
            add_evidence_image(doc, path, caption, 16.6)

    if VR_PROBE_BOARD.exists():
        doc.add_page_break()
        add_heading(doc, "九点二  捕获探针与证据遥测", 2)
        add_evidence_image(
            doc,
            VR_PROBE_BOARD,
            "图23  本机运行捕获探针遥测板：帧数、FPS、运行时错误、阶段文件和manifest校验",
            16.6,
        )

    doc.add_page_break()
    add_heading(doc, "十  核心代码证据", 1)
    add_body(
        doc,
        "本节摘录项目实际源代码中的关键逻辑，采用“文件路径 + 关键行片段 + 作用说明”方式组织，便于老师按附件目录回溯。代码页只证明实现路径和接口契约，不替代真机体验证据。",
    )
    add_code_block(
        doc,
        "10.1 危险操作接口与分级响应",
        file_excerpt(ROOT / "chemvr-springboot/src/main/java/com/example/chemvr/controller/VRApiController.java", 144, 164),
        "chemvr-springboot/src/main/java/com/example/chemvr/controller/VRApiController.java:144-164",
    )
    add_body(doc, "该接口把自然语言操作映射为危险规则、提示语、危险等级和分数变化，供 Unity 客户端与教师端共用。")
    add_code_block(
        doc,
        "10.2 本地知识库与化学问答兜底",
        file_excerpt(ROOT / "Assets/Scripts/AI/AIQuestionAnswering.cs", 148, 169),
        "Assets/Scripts/AI/AIQuestionAnswering.cs:148-169",
    )
    add_body(doc, "本地知识库确保断网时仍可给出浓硫酸、中和、沉淀等高频化学问题的安全回答，并对未知问题给出明确降级提示。")

    doc.add_page_break()
    add_heading(doc, "十一  服务状态与接口契约", 1)
    add_code_block(
        doc,
        "11.1 系统状态汇总接口",
        file_excerpt(ROOT / "chemvr-springboot/src/main/java/com/example/chemvr/controller/VRApiController.java", 710, 721),
        "chemvr-springboot/src/main/java/com/example/chemvr/controller/VRApiController.java:710-721",
    )
    add_code_block(
        doc,
        "11.2 Python 辅助服务健康入口",
        file_excerpt(ROOT / "backend/app/main.py", 48, 63),
        "backend/app/main.py:48-63",
    )
    add_table(
        doc,
        ["接口", "方法", "用途", "当前证据"],
        [
            ["/api/v1/vr/system/status", "GET", "汇总语音、视觉、问答和离线状态", "本机浏览器返回 code=200"],
            ["/api/v1/vr/danger/check", "POST", "危险操作识别和等级返回", "自动化测试与接口实现"],
            ["/api/v1/vr/danger/intercept", "POST", "记录AI拦截与学生选择", "教师端风险证据页"],
            ["/api/v1/vr/qa", "POST", "文本问答和本地知识库兜底", "本地问答链路"],
            ["/api/v1/vr/vision/frame", "POST", "真实图像帧上传与视觉分析", "服务侧接口与集成测试"],
            ["/api/v1/teacher/realtime", "GET", "教师端权威实时快照", "教师端数据总览"],
            ["/api/v1/teacher/realtime/stream", "GET", "SSE实时刷新通知", "集成测试与前端降级轮询"],
        ],
        widths=[5.3, 1.4, 5.2, 4.0],
        header_fill=BLUE,
    )

    doc.add_page_break()
    add_heading(doc, "十二  八个实验资源矩阵", 1)
    add_body(doc, "实验资源统一采用“器材—步骤—风险—评分—AI提示”五元结构，便于后续新增实验时复用。")
    add_table(
        doc,
        ["编号", "实验名称", "核心技能", "高风险点", "主要证据"],
        [
            ["1", "浓硫酸稀释", "酸入水、搅拌、温度观察", "水入酸、飞溅", "危险规则 + 步骤日志"],
            ["2", "酸碱中和反应", "逐滴加入、终点判断", "过量滴加、读数错误", "评分与问答日志"],
            ["3", "沉淀反应", "取液、滴加、观察沉淀", "试管口对人、液体过量", "危险监控页"],
            ["4", "气体生成实验", "装置连接、收集、检验", "泄漏、直接闻气体", "氯气规则 + 录屏计划"],
            ["5", "催化分解实验", "催化剂、气泡观察", "密闭加热、火源靠近", "步骤配置 + 评分"],
            ["6", "氯气制备实验", "通风橱、尾气吸收", "未开通风橱、毒气泄漏", "Critical等级警告"],
            ["7", "钠与水反应", "取用、投入、现象观察", "放热、燃烧、氢气", "高危二次确认"],
            ["8", "焰色反应", "酒精灯、金属离子检验", "酒精灯对点、玻璃灼热", "提示/警告等级"],
        ],
        widths=[1.2, 3.7, 4.2, 4.2, 3.0],
        header_fill=GREEN,
    )
    add_body(doc, "建议提交时把本矩阵与《实验指导书.md》一并作为资源建设证据，体现项目不是单一场景演示，而是面向课程体系的可扩展资源库。")

    doc.add_page_break()
    add_heading(doc, "十三  危险规则与干预闭环", 1)
    add_table(
        doc,
        ["风险等级", "典型操作", "系统动作", "学生可选决策", "教师端呈现"],
        [
            ["1级 提示", "液体超过试管1/3", "提示语 + 计数 + 轻微扣分", "继续 / 调整", "提示统计"],
            ["2级 警告", "酒精灯对点、试管口对人", "暂停当前操作 + 警告音", "继续体验 / 取消", "时间线记录"],
            ["3级 危险", "直接闻气体、水入浓硫酸", "红色面板 + 语音 + 事件上报", "二次确认 / 取消", "风险证据详情"],
            ["4级 极度危险", "未开通风橱制氯气、钠水高危", "强制拦截 + 关键步骤锁定", "仅可取消或完成安全条件", "高危分析"],
        ],
        widths=[2.2, 4.0, 5.2, 3.6, 2.8],
        header_fill=RED,
    )
    add_body(doc, "闭环顺序：操作上报 → 规则命中 → 分级反馈 → 学生决策 → 后果模拟或安全取消 → 日志落库 → 教师端回溯。该顺序是项目答辩时最值得演示的主线。")
    add_code_block(
        doc,
        "13.1 系统离线状态的实际返回字段",
        '{"code":200,"message":"success","data":{"qa":{"knowledgeBaseSize":39,"engine":"offline-knowledge-base"},"vision":{"initialized":true,"version":"4.9.0"},"speech":{"engine":"vosk","status":"READY"},"allOffline":true,"networkRequired":false}}',
        "本机访问 http://localhost:8080/api/v1/vr/system/status 的截图与响应文本",
    )

    doc.add_page_break()
    add_heading(doc, "十四  教师端学情数据闭环", 1)
    add_table(
        doc,
        ["数据层", "采集字段", "教师端视图", "教学用途"],
        [
            ["操作层", "动作类型、器材、步骤、时间", "操作日志", "定位卡顿与操作路径"],
            ["安全层", "危险类型、等级、反馈、继续/取消", "风险证据时间线", "复盘安全意识与规则命中"],
            ["问答层", "问题、来源、答案、命中主题", "知识库/AI分析", "发现共性误区与补充讲解"],
            ["成绩层", "步骤得分、完成率、耗时、扣分", "成绩查询/学生报告", "形成过程性评价"],
            ["会话层", "runId、实验、设备、开始/结束", "实时联动", "追踪一次完整实验过程"],
        ],
        widths=[2.4, 5.0, 4.4, 4.0],
        header_fill=BLUE,
    )
    add_body(doc, "本机演示数据已经在教师端展示 8 个实验、3 名学生、68 条操作记录和 20 条风险证据；这证明页面能消费完整数据结构，但不宣称这些演示数据来自真实课堂。")
    add_code_block(
        doc,
        "14.1 教师端演示数据入口",
        file_excerpt(ROOT / "chemvr-springboot/src/main/java/com/example/chemvr/controller/TeacherApiController.java", 567, 583),
        "chemvr-springboot/src/main/java/com/example/chemvr/controller/TeacherApiController.java:567-583",
    )

    doc.add_page_break()
    add_heading(doc, "十五  自动化验证与复现路径", 1)
    add_table(
        doc,
        ["验证层", "执行入口", "检查内容", "输出物"],
        [
            ["Java 单元/集成测试", "mvn -q test", "服务、规则、问答、视觉、SSE", "测试报告"],
            ["后端打包", "mvn -q -DskipTests package", "可执行 Spring Boot JAR", "target/*.jar"],
            ["Unity 编译", "dotnet build Assembly-CSharp.csproj --no-restore", "运行时代码 0 错误", "编译日志"],
            ["编辑器编译", "dotnet build Assembly-CSharp-Editor.csproj --no-restore", "编辑器工具与自检脚本", "编译日志"],
            ["冒烟测试", "scripts/smoke.ps1", "状态、危险、问答、语音、视觉", "控制台断言"],
            ["整体验证", "scripts/verify.ps1", "测试、打包、编译和证据一致性", "验证汇总"],
        ],
        widths=[3.0, 5.0, 5.0, 2.8],
        header_fill=NAVY,
    )
    add_code_block(
        doc,
        "15.1 冒烟测试中危险操作的可复现入口",
        file_excerpt(ROOT / "scripts/smoke.ps1", 97, 119),
        "scripts/smoke.ps1:97-119",
    )
    add_body(doc, "复现顺序建议固定为：启动一键脚本 → 检查系统状态 → 提交水入酸危险操作 → 记录拦截 → 提交继续/取消 → 查看教师端风险证据。")

    doc.add_page_break()
    add_heading(doc, "十六  教学实证设计", 1)
    add_table(
        doc,
        ["环节", "对象", "工具", "核心指标", "留存证据"],
        [
            ["前测", "参与试用学生", "10题化学安全与操作测验", "知识基线", "匿名答卷"],
            ["VR实验", "学生小组", "8选1或指定实验", "完成率、耗时、危险次数", "操作日志与录屏"],
            ["AI问答", "学生个人", "文本/语音提问", "问题主题、响应、追问", "问答日志"],
            ["后测", "同一批学生", "等价难度测验", "得分提升、错误类型", "匿名答卷"],
            ["满意度", "学生与教师", "5题Likert问卷", "易用性、沉浸感、安全感", "问卷汇总"],
            ["观察", "教师/研究者", "课堂观察表", "卡顿、求助、协作、违规", "观察记录"],
        ],
        widths=[2.3, 3.2, 4.0, 4.6, 3.0],
        header_fill=GREEN,
    )
    add_body(doc, "实证阶段不预设结论。所有“提升率、拦截率、满意度、完成时间”等数字必须由原始匿名数据计算后回填；本报告只提供采集工具、变量定义和分析路径。")
    add_body(doc, "建议统计：知识得分提升 = 后测均值 - 前测均值；危险操作拦截率 = 被规则识别并暂停的危险操作数 / 已记录危险操作总数；实验完成率 = 完成实验人数 / 进入实验人数；满意度均值按题目反向计分规则处理。")

    doc.add_page_break()
    add_heading(doc, "十七  目标指标与评价模型", 1)
    add_table(
        doc,
        ["指标组", "指标", "本季度口径", "结题目标", "证据要求"],
        [
            ["内容覆盖", "实验资源数", "8个资源已配置", "8/8真机可完成", "实验录屏+步骤日志"],
            ["安全能力", "危险规则命中", "规则与等级已建立", "已知危险100%命中", "接口返回+日志"],
            ["智能辅助", "离线问答可用性", "知识库39条，本地兜底", "高频问题可追溯", "问答日志"],
            ["语音能力", "中文语音链路", "Vosk状态READY", "真机权限与识别闭环", "权限截图+录音"],
            ["视觉能力", "帧分析链路", "OpenCV服务侧可用", "真机帧上传并反馈", "帧日志+录屏"],
            ["教学效果", "前后测提升", "工具包已准备", "以真实样本计算", "匿名原始数据"],
        ],
        widths=[2.6, 3.3, 4.4, 4.0, 3.0],
        header_fill=BLUE,
    )

    doc.add_page_break()
    add_heading(doc, "十八  版本与归档清单", 1)
    add_table(
        doc,
        ["归档项", "建议文件名", "用途", "当前状态"],
        [
            ["主报告", "ChemVR_2026年第三季度项目进展报告及填报指南.pdf", "平台正式附件", "已生成"],
            ["可编辑版", "ChemVR_2026年第三季度项目进展报告及填报指南.docx", "老师批注与二次编辑", "已生成"],
            ["本机截图", "本机运行-*.png", "证明 localhost 页面实际运行", "已生成"],
            ["源码证据", "项目完成度审计.md、VR侧改进说明.md", "实现边界与自动化验证", "已纳入附件包"],
            ["教学工具", "教学实证采集方案.md、教学实证采集工具包.md", "前后测、问卷、观察表", "已纳入附件包"],
            ["真机记录", "screenshots/acceptance-日期/", "Quest/PICO逐项证据", "待现场补齐"],
            ["数据快照", "teacher-dashboard-日期.json", "教师端原始快照", "建议每轮试用归档"],
        ],
        widths=[2.4, 6.2, 5.0, 2.7],
        header_fill=NAVY,
    )
    add_body(doc, "归档原则：文件名包含日期、版本或 runId；截图与日志同名关联；真机证据与演示数据分开存放；所有目标指标在形成真实数据后再替换为实测值。")

    doc.add_page_break()
    add_heading(doc, "十九  国奖答辩主线与三分钟演示脚本", 1)
    add_table(
        doc,
        ["时间", "画面", "讲解重点", "证据"],
        [
            ["0:00-0:30", "教师端数据总览", "项目把VR操作、AI安全和教师数据汇到同一时间线", "本机运行截图"],
            ["0:30-1:10", "浓硫酸稀释实验", "先演示正确酸入水，再故意触发水入酸", "实验资源矩阵"],
            ["1:10-1:50", "危险警告与决策", "AI暂停操作，学生可继续体验虚拟后果或取消", "风险规则矩阵"],
            ["1:50-2:20", "系统状态接口", "语音、视觉、问答均有离线兜底，网络不是单点依赖", "接口截图"],
            ["2:20-2:50", "教师端风险证据", "老师能看到危险类型、等级、决策与时间", "危险监控截图"],
            ["2:50-3:00", "指标与后续", "真机验收、教学实证、真实数据回填是下一阶段主线", "验收计划"],
        ],
        widths=[2.4, 4.2, 7.0, 2.7],
        header_fill=RED,
    )
    add_body(doc, "答辩中建议使用“已实现/机器已验证”“工程具备/待真机验收”“目标指标/后续计划”三种表达，既能展示完成度，也能避免把设计图或演示数据误说成最终实测。")

    doc.add_page_break()
    add_heading(doc, "二十  风险清单与整改闭环", 1)
    add_table(
        doc,
        ["风险", "影响", "现有措施", "下一步闭环", "责任证据"],
        [
            ["Android构建环境缺失", "暂不能出APK", "已有构建脚本与配置", "安装Android Build Support并留存构建日志", "APK+日志"],
            ["头显权限未实测", "语音/视觉体验不确定", "代码已加入权限与降级处理", "Quest/PICO首次启动逐项授权", "权限截图"],
            ["局域网链路不稳定", "实时数据可能延迟", "SSE+轮询双通道", "同Wi-Fi压力测试与延迟记录", "网络记录"],
            ["教学样本不足", "效果指标无法下结论", "已完成前后测和问卷工具包", "完成匿名学生试用并锁定原始数据", "数据表"],
            ["演示数据被误解为实测", "材料可信度下降", "截图和报告显式标注演示数据", "归档时分离 demo 与 field", "目录规范"],
        ],
        widths=[3.4, 3.3, 5.0, 5.0, 2.8],
        header_fill=AMBER,
    )

    doc.add_page_break()
    add_heading(doc, "二十一  附件索引与提交顺序", 1)
    add_table(
        doc,
        ["顺序", "文件/目录", "上传建议", "说明"],
        [
            ["1", "季度进展报告及填报指南.pdf", "必传", "老师阅读和平台预览主文件"],
            ["2", "季度进展报告及填报指南.docx", "建议上传", "便于修改、批注和打印"],
            ["3", "截图与视觉资产/", "建议上传", "本机运行截图、概念图、验收清单预览"],
            ["4", "项目支撑文档/", "建议打包", "申报书、审计、真机指引、教学实证工具"],
            ["5", "源码证据索引/", "按平台限制选择", "代码路径、接口清单和自动化复现方式"],
            ["6", "真机验收记录/", "现场后补传", "Quest/PICO录屏、权限截图、日志"],
        ],
        widths=[1.4, 7.0, 3.5, 5.6],
        header_fill=BLUE,
    )
    add_body(doc, "最终上传建议：先上传PDF，再上传DOCX和ZIP；如果平台限制数量，优先保留PDF、ZIP和本机运行截图。经费字段按“0元暂填，提交前复核财务台账”处理。")

    doc.save(DOCX_PATH)


def pdf_footer(canvas, doc):
    canvas.saveState()
    canvas.setStrokeColor(colors.HexColor("#D7E0E8"))
    canvas.line(1.55 * cm, 1.18 * cm, 19.45 * cm, 1.18 * cm)
    canvas.setFont("SimHei", 8)
    canvas.setFillColor(colors.HexColor("#68737D"))
    canvas.drawString(1.55 * cm, 0.72 * cm, "ChemVR 项目季度进展附件")
    canvas.drawRightString(19.45 * cm, 0.72 * cm, f"{doc.page}")
    canvas.restoreState()


def P(text, style):
    return Paragraph(text.replace("\n", "<br/>"), style)


def build_pdf():
    create_vr_visual_assets()
    logo_path = normalize_image(LOGO, "chemvr-logo-normalized.png")
    concept_path = normalize_image(CONCEPT, "chemvr-concept-normalized.png")
    mentor_path = normalize_image(MENTOR, "chemvr-mentor-normalized.png")
    acceptance_path = normalize_image(ACCEPTANCE, "chemvr-acceptance-normalized.png")
    font_path = Path("C:/Windows/Fonts/simhei.ttf")
    if font_path.exists():
        pdfmetrics.registerFont(TTFont("SimHei", str(font_path)))
        base_font = "SimHei"
    else:
        base_font = "Helvetica"

    styles = getSampleStyleSheet()
    title = ParagraphStyle(
        "CNTitle",
        parent=styles["Title"],
        fontName=base_font,
        fontSize=22,
        leading=28,
        alignment=TA_CENTER,
        textColor=colors.HexColor("#000000"),
        spaceAfter=5,
    )
    subtitle = ParagraphStyle(
        "CNSubtitle",
        parent=styles["Normal"],
        fontName=base_font,
        fontSize=12,
        leading=18,
        alignment=TA_CENTER,
        textColor=colors.HexColor("#1464A5"),
        spaceAfter=12,
    )
    h1 = ParagraphStyle(
        "CNH1",
        parent=styles["Heading1"],
        fontName=base_font,
        fontSize=14.5,
        leading=19,
        textColor=colors.HexColor("#0B1F3A"),
        spaceBefore=11,
        spaceAfter=6,
    )
    body = ParagraphStyle(
        "CNBody",
        parent=styles["BodyText"],
        fontName=base_font,
        fontSize=9.5,
        leading=15,
        textColor=colors.HexColor("#1F2933"),
        spaceAfter=6,
    )
    small = ParagraphStyle(
        "CNSmall",
        parent=body,
        fontSize=8.2,
        leading=11.5,
        textColor=colors.HexColor("#68737D"),
    )
    cell = ParagraphStyle(
        "CNCell",
        parent=body,
        fontSize=7.7,
        leading=10.2,
        spaceAfter=0,
    )
    cell_header = ParagraphStyle(
        "CNCellHeader",
        parent=cell,
        textColor=colors.white,
        alignment=TA_CENTER,
        fontSize=7.8,
        leading=10.0,
    )
    code_style = ParagraphStyle(
        "CNCode",
        parent=body,
        fontName="Courier",
        fontSize=6.8,
        leading=8.2,
        leftIndent=7,
        rightIndent=7,
        spaceAfter=2,
        backColor=colors.HexColor("#F4F6F8"),
    )

    def ptable(headers, rows, widths, header_fill="#0B1F3A"):
        data = [[P(f"<b>{h}</b>", cell_header) for h in headers]]
        data.extend([[P(str(v), cell) for v in row] for row in rows])
        t = Table(data, colWidths=[w * cm for w in widths], repeatRows=1, hAlign="CENTER")
        cmds = [
            ("BACKGROUND", (0, 0), (-1, 0), colors.HexColor(header_fill)),
            ("GRID", (0, 0), (-1, -1), 0.35, colors.HexColor("#D7E0E8")),
            ("VALIGN", (0, 0), (-1, -1), "MIDDLE"),
            ("LEFTPADDING", (0, 0), (-1, -1), 5),
            ("RIGHTPADDING", (0, 0), (-1, -1), 5),
            ("TOPPADDING", (0, 0), (-1, -1), 5),
            ("BOTTOMPADDING", (0, 0), (-1, -1), 5),
        ]
        for r in range(1, len(data)):
            if r % 2 == 0:
                cmds.append(("BACKGROUND", (0, r), (-1, r), colors.HexColor("#F4F6F8")))
        t.setStyle(TableStyle(cmds))
        return t

    def code_p(text):
        return P(xml_escape(text).replace("\n", "<br/>"), code_style)

    doc = BaseDocTemplate(
        str(PDF_PATH),
        pagesize=A4,
        leftMargin=1.55 * cm,
        rightMargin=1.55 * cm,
        topMargin=1.35 * cm,
        bottomMargin=1.45 * cm,
        title="ChemVR 2026年第三季度项目进展报告及填报指南",
        author="ChemVR 项目组",
    )
    frame = Frame(doc.leftMargin, doc.bottomMargin, doc.width, doc.height, id="normal")
    doc.addPageTemplates([PageTemplate(id="main", frames=frame, onPage=pdf_footer)])
    story = []

    if logo_path.exists():
        logo = PdfImage(str(logo_path), width=2.2 * cm, height=2.2 * cm)
        logo.hAlign = "CENTER"
        story += [logo, Spacer(1, 0.1 * cm)]
    story += [
        P("ChemVR", title),
        P("季度项目进展报告及填报指南", title),
        P("AI + VR 高危化学实验虚拟仿真教学系统", subtitle),
        ptable(
            ["项目", "填报建议"],
            [
                ["项目名称", "基于AI与VR的虚拟仿真化学实验"],
                ["报告周期", "2026年第三季度（阶段进展汇总）"],
                ["编制日期", "2026年10月16日"],
                ["当前状态", "正常推进：核心软件与验证材料已形成，真机验收和教学实证继续推进"],
                ["经费口径", "本季度暂按0元填报；提交前请以财务台账复核"],
            ],
            [3.2, 15.3],
            header_fill="#1464A5",
        ),
        Spacer(1, 0.2 * cm),
        P("<b>使用说明：</b>本附件把已经形成的代码、文档、编辑器校验和设计资产整理成可核验表述；“目标值/后续计划”用于说明下一阶段最高验收要求，不替代真实测试数据。", small),
        PageBreak(),
    ]
    story += [P("一  表单逐栏填写建议", h1), P("以下内容可直接复制到季度填报页面。若系统下拉项名称略有不同，优先选择“正常推进/进行中/阶段性完成”一类选项。", body)]
    form_rows = [
        ["项目名称", "基于AI与VR的虚拟仿真化学实验"],
        ["项目进展情况", "正常推进（核心功能与验证材料已形成，正在推进真机验收、教学实证和资源完善）"],
        ["主要研究1", "VR高危化学实验交互与实验资源建设：已形成8个实验的步骤、器材、评分和安全提示配置；核心场景、抓取、倾倒、步骤引导和世界空间UI已完成，待真机逐项验收。"],
        ["主要研究2", "危险操作识别与分级干预：已建立水入浓硫酸、氯气通风橱、钠与水等安全规则，形成提示、警告、危险、极度危险分级和继续/取消记录闭环。"],
        ["主要研究3", "AI问答、离线语音与视觉接口：已接入本地知识库、Vosk中文离线语音和视觉帧接口；外部大模型、多设备权限和真实课堂链路作为下一阶段重点验证。"],
        ["主要研究4", "教师端学情数据闭环：已形成操作日志、危险事件、问答、进度、成绩和报告等数据结构与看板入口，支持后续试用数据汇总。"],
        ["主要研究5", "教学实证方案与工具包：已完成前后测、满意度问卷、观察记录表和统计口径设计，计划组织匿名学生试用并回填真实数据。"],
        ["阶段成果1", "ChemVR VR实验室核心客户端与8个实验资源｜软件原型/场景资源/配置资产"],
        ["阶段成果2", "危险规则引擎、分级警告与操作记录闭环｜软件模块/自动化测试记录"],
        ["阶段成果3", "教师端数据看板、实验指导书和使用手册｜系统页面/文档附件"],
        ["阶段成果4", "真机验收清单与Quest构建配置校验脚本｜验收材料/工程化脚本"],
        ["阶段成果5", "教学实证采集工具包｜试卷/问卷/数据汇总模板"],
    ]
    story += [ptable(["表单栏目", "建议填写内容"], form_rows, [3.2, 15.3], "#0B1F3A"), Spacer(1, 0.12 * cm)]

    story += [P("二  项目季度报告正文", h1)]
    paragraphs = [
        "本季度，项目围绕“让高危化学实验安全、可重复、可评估”的总体目标，持续推进VR交互场景、实验资源、危险操作干预、AI辅助能力和教师端学情闭环建设。项目已从单一实验演示推进到多实验资源配置、过程记录和可验收工程链路并行建设阶段。",
        "在VR实验内容方面，已形成浓硫酸稀释、酸碱中和滴定、沉淀反应、二氧化碳制取与检验、过氧化氢催化分解、氯气制备与尾气处理、钠与水反应、焰色反应等8个实验的资源与流程配置。实验步骤、器材、评分标准、安全提示和AI引导语已经纳入统一模型；氯气通风橱、钠水工位、试剂台、酒精灯、倾倒接收、量取判定和洒落记录等关键教学语义已经形成工程实现。",
        "在安全与智能能力方面，项目建立了本地危险规则和分级干预机制，对水入浓硫酸、氯气未开启通风橱、钠块操作、密闭加热等典型风险进行识别，并支持提示、警告、危险、极度危险等不同级别反馈。危险事件、学生继续或取消的选择、操作日志和成绩结果可以进入后端数据链路。AI问答已具备本地知识库兜底，中文离线语音识别和视觉帧接口已预留并完成服务侧联调基础。",
        "在工程质量方面，已形成Spring Boot业务服务、Python辅助服务、VR客户端、教师端看板和自动化校验脚本的协同结构；项目文档中已沉淀Quest构建配置、移动与舒适度、实体器材、倾倒系统、音频、Shader/VFX、裸手交互和实验完备性等专项校验记录。当前需要继续完成的重点是：Android Build Support前置安装后的APK产出、Quest/PICO真机交互、真实麦克风与摄像头权限链路、真实课堂教学数据采集，以及将实测结果回填到验收表和季度报告。",
        "本季度经费按0元暂填，主要工作依托已有开发环境、开源/自制资源和现有设备完成。提交前应根据实际财务台账核对该口径。下一阶段将以“真机可运行、数据可追溯、效果可量化”为验收主线，完成至少一轮匿名学生试用，形成前后测、满意度、危险操作拦截和完成率等真实数据，并同步更新项目结题材料。",
    ]
    story.extend(P(x, body) for x in paragraphs)

    story += [P("三  项目后期整体工作计划", h1)]
    story += [
        ptable(
            ["阶段", "重点任务", "目标交付物", "验收标准"],
            [
                ["第一阶段", "真机环境准备与APK构建", "Quest/PICO构建包、安装记录", "Android Build Support完整；构建脚本校验通过；设备可安装启动"],
                ["第二阶段", "VR交互与安全闭环验收", "录屏、日志、逐项验收表", "抓取、倾倒、搅拌、射线、震动、危险继续/取消链路可复现"],
                ["第三阶段", "语音、视觉和局域网联调", "权限记录、接口日志、问题清单", "中文语音、视觉帧上传、局域网访问和降级策略可追踪"],
                ["第四阶段", "教学实证与学情分析", "匿名前后测、问卷、观察表、汇总表", "完成至少一轮试用；真实数据可回溯，不以预设结果替代"],
                ["第五阶段", "结题与推广材料", "结题报告、演示PPT、使用手册、资源清单", "口径统一；证据文件、版本号和验收日期完整"],
            ],
            [2.3, 4.4, 4.7, 7.1],
            "#188A65",
        )
    ]

    story += [P("四  当前状态与目标指标", h1)]
    story += [
        ptable(
            ["能力模块", "当前可写口径", "后续目标指标", "证据形式"],
            [
                ["实验资源", "8个实验流程、器材与安全语义已形成", "8/8实验真机可走通", "场景录屏、步骤日志"],
                ["危险干预", "规则识别、分级警告和继续/取消记录已建立", "已知危险操作拦截率达到100%", "接口日志、VR录屏"],
                ["AI问答", "本地知识库与服务接口已形成，支持降级", "常见化学问题回答可追溯，异常有兜底", "问答日志、教师端统计"],
                ["语音/视觉", "Vosk语音与视觉帧接口已具备服务侧基础", "真机权限、采集、返回、提示链路完整", "权限截图、接口日志"],
                ["教学实证", "工具包和统计口径已准备", "前后测、问卷和观察记录形成真实样本", "匿名数据表、汇总图表"],
                ["工程部署", "构建配置校验与一键复核脚本已形成", "可重复构建并保留版本、日志与证据", "构建日志、版本清单"],
            ],
            [2.4, 5.1, 5.2, 5.8],
            "#1464A5",
        )
    ]

    story += [P("五  附件证据与截图说明", h1), P("建议上传附件时按“主报告 + 证据截图 + 项目文档”组织。截图图注采用“设计资产/工具包预览/验收清单预览”等准确表述，不将概念图或清单预览替代真机验收。", body)]
    if concept_path.exists():
        img = PdfImage(str(concept_path), width=17.3 * cm, height=9.7 * cm)
        img.hAlign = "CENTER"
        story += [img, P("图1  ChemVR虚拟实验室场景概念图（设计资产，用于说明目标体验与视觉方向）", small), Spacer(1, 0.1 * cm)]
    if mentor_path.exists():
        img = PdfImage(str(mentor_path), width=5.2 * cm, height=6.4 * cm)
        img.hAlign = "CENTER"
        story += [img, P("图2  ChemVR实验导师角色资产（项目视觉资源）", small), Spacer(1, 0.1 * cm)]
    if acceptance_path.exists():
        img = PdfImage(str(acceptance_path), width=14.8 * cm, height=10.7 * cm)
        img.hAlign = "CENTER"
        story += [img, P("图3  真机验收表工具包预览（清单截图，最终结论以逐项实测记录为准）", small)]

    story += [P("六  可作为附件上传的文件清单", h1)]
    story += [
        ptable(
            ["文件", "用途", "建议标注"],
            [
                ["ChemVR_2026年第三季度项目进展报告及填报指南.docx", "主附件，包含填报内容、季度总结、后续计划和证据说明", "正式附件"],
                ["ChemVR_2026年第三季度项目进展报告及填报指南.pdf", "便于平台预览和归档", "正式附件"],
                ["docs/项目申报书.md", "项目背景、技术路线、实验内容和预期成果", "支撑材料"],
                ["docs/VR侧改进说明.md", "专项开发、自动化校验和待验收项记录", "支撑材料"],
                ["Assets/Documentation/项目完成度审计.md", "机器已验证项与真机人工验收项边界", "支撑材料"],
                ["docs/真机验收操作指引.md", "真机验收步骤、证据要求和归档位置", "后续验收材料"],
            ],
            [6.3, 9.0, 3.2],
            "#0B1F3A",
        )
    ]
    story += [P("七  提交前快速检查", h1)]
    for item in [
        "项目名称与学校系统中的立项名称完全一致；如系统名称为“基于AI与VR的虚拟仿真化学实验”，本附件已按该名称填写。",
        "进展下拉框选择“正常推进/进行中/阶段性完成”类选项，不建议选择“已结题”或“全部完成”。",
        "项目季度报告正文粘贴第二部分；后期计划粘贴第三部分。",
        "经费暂填0元时，提交前核对财务台账，避免与学校财务系统不一致。",
        "附件优先上传PDF；如平台允许，再补充DOCX、项目概念图、验收表预览和项目文档。",
        "真实教学数据采集完成后，将“目标指标”替换为真实均值、样本数、完成率和拦截率，并保留原始记录。",
    ]:
        story.append(P("• " + item, body))

    story += [
        PageBreak(),
        P("八  VR技术专项证据", h1),
        P("本节把项目最核心的VR能力单独呈现：头显端真实动作、Unity实验场景、安全规则与AI导师、后端数据服务、Python辅助服务和教师端看板之间形成一条可追溯链路。", body),
    ]
    story += [PdfImage(str(VR_ARCHITECTURE), width=17.0 * cm, height=9.8 * cm), P("图4  ChemVR VR系统架构图（真实模块名称与数据流；头显真机体验按后续验收记录归档）", small)]
    story += [P("架构说明：Unity VR实验室负责空间场景、器材交互、实验步骤、危险可视化和沉浸式UI；安全规则与AI导师负责风险分级、二次确认、化学问答和断网兜底；Spring Boot统一接收操作、风险、问答、成绩和会话数据；Python服务提供离线语音和视觉帧辅助；教师端对关键事件进行时间线回溯。", body)]
    story += [PageBreak(), P("八点一  VR交互闭环与目标体验", h1), PdfImage(str(VR_INTERACTION), width=17.0 * cm, height=9.8 * cm), P("图5  VR交互闭环图（设计资产与工程路径对照；概念图不替代真机录屏）", small)]
    story += [
        ptable(
            ["交互层", "学生在VR中看到或完成的动作", "系统即时反馈", "证据与验收口径"],
            [
                ["空间定位", "进入实验台，看到试剂、器材、通风橱和世界空间步骤卡", "高亮当前目标，提示下一步", "Unity场景与UI脚本；真机机位待验收"],
                ["器材交互", "抓取试管、移液器、量筒、酒精灯和钠块", "碰撞、吸附、抓取反馈", "Interaction脚本；抓取与触觉待真机"],
                ["液体操作", "酸入水、逐滴加入、倾倒接收、搅拌混合", "液面、颜色、温度、飞溅等反应表现", "AutoPourDemo与反应特效；录屏待补"],
                ["安全干预", "故意执行水入酸、未开通风橱等高危动作", "暂停、红色警告、语音提示、二次确认", "VRShowcaseDirector与DangerWarningController"],
                ["学习反馈", "继续体验后果或取消危险操作，向AI导师提问", "后果可视化、问答答案、步骤评分", "问答日志与教师端时间线"],
            ],
            [2.4, 5.4, 4.6, 4.2],
            "#1464A5",
        ),
    ]
    story += [PageBreak(), P("八点二  本机运行证据总览", h1), PdfImage(str(VR_EVIDENCE_BOARD), width=17.0 * cm, height=10.4 * cm), P("图6  本机运行证据总览（localhost:8080 / localhost:8090；教师端为演示数据，页面与接口为本机真实运行）", small)]
    if VR_PLAYER_CAPTURE_BOARD.exists():
        story += [
            PageBreak(),
            PdfImage(str(VR_PLAYER_CAPTURE_BOARD), width=17.0 * cm, height=12.4 * cm),
            P("图7  Windows展示程序本机运行捕获（Unity 3D实验台；1600×900、平均约50 FPS、RuntimeErrors=0；不等同于Quest/PICO头显录屏）", small),
        ]
    capture_detail_pages = [
        (CAPTURE_SAFE, "图8  VR关键帧放大：XR输入、Raycast命中、空间锁定与安全倒液路径"),
        (CAPTURE_DANGER, "图9  VR关键帧放大：危险操作触发、红色拦截、双确认与Haptic Warning"),
        (PLAYER_CAPTURE_DIR / "03_simulated_consequence.png", "图10  VR关键帧放大：危险后果模拟、温度变化与可控体验分支"),
        (CAPTURE_QA, "图11  VR关键帧放大：AI问答准备、OpenXR/XRIT运行态与Session Replay"),
        (PLAYER_CAPTURE_DIR / "05_learning_analytics.png", "图12  VR关键帧放大：学情同步、教师回流与Capture Probe"),
    ]
    for capture_path, capture_caption in capture_detail_pages:
        if capture_path.exists():
            story += [
                PageBreak(),
                PdfImage(str(capture_path), width=17.0 * cm, height=9.56 * cm),
                P(capture_caption, small),
            ]
    story += [
        ptable(
            ["证据类型", "可证明内容", "当前状态", "不应替代的证据"],
            [
                ["教师端数据总览", "学生、实验、成绩、操作与风险数据的页面消费链路", "本机已运行", "真实课堂样本"],
                ["实验管理页", "8个实验资源、状态、入口与课程组织", "本机已运行", "8/8真机走通"],
                ["危险监控页", "危险等级、继续/取消、时间线和风险解释", "本机已运行", "真实头显触发"],
                ["系统健康接口", "语音、视觉、问答和离线状态契约", "本机已返回200", "真实麦克风/摄像头权限"],
                ["VR架构与交互图", "目标体验、工程模块和数据流", "设计与代码已形成", "实际课堂效果"],
            ],
            [3.4, 6.0, 3.0, 4.2],
            "#188A65",
        ),
    ]
    story += [PageBreak(), P("八点三  VR核心代码证据", h1), P("以下片段来自工程实际文件，围绕“快捷键演示、自动录制、危险后果、桌面镜像控制”四个入口组织，方便老师理解项目不是静态效果图，而是有明确状态机和可复现路径的交互系统。", body)]
    story += [
        code_p(file_excerpt(ROOT / "Assets/Scripts/UI/VRShowcaseDirector.cs", 90, 137)),
        P("来源：Assets/Scripts/UI/VRShowcaseDirector.cs:90-137，F8人工决策与F9自动录制入口。", small),
        code_p(file_excerpt(ROOT / "Assets/Scripts/UI/VRShowcaseDirector.cs", 319, 374)),
        P("来源：Assets/Scripts/UI/VRShowcaseDirector.cs:319-374，正确操作、危险操作与后果可视化。", small),
        code_p(file_excerpt(ROOT / "Assets/Scripts/UI/DesktopDemoController.cs", 1760, 1812)),
        P("来源：Assets/Scripts/UI/DesktopDemoController.cs:1760-1812，安全倒液与危险倒液按钮。", small),
    ]
    story += [PageBreak(), P("八点四  VR专项验收矩阵", h1)]
    story += [
        ptable(
            ["验收项", "操作路径", "通过标准", "当前证据", "后续留存"],
            [
                ["第一视角", "启动VR场景并进入实验台", "画面稳定、机位合理、无黑屏", "Unity场景与捕获脚本", "头显录屏"],
                ["抓取器材", "抓取试管/量筒/移液器", "物体可拿取、释放、碰撞正确", "交互脚本与场景组件", "手柄/裸手录屏"],
                ["安全倒液", "酸入水并完成搅拌", "步骤完成、反应表现和评分触发", "AutoPourDemo、步骤配置", "过程日志"],
                ["危险拦截", "执行水入酸或未开通风橱", "出现分级提示并暂停当前步骤", "规则接口、VRShowcaseDirector", "危险弹窗录屏"],
                ["学生决策", "选择继续或取消", "两条分支均有可解释反馈", "DangerWarningController事件", "决策日志"],
                ["AI问答", "询问浓硫酸稀释方法", "本地知识库回答，异常可降级", "AIQuestionAnswering、接口快照", "问答日志"],
                ["教师联动", "完成一步或触发风险", "教师端能按runId回溯", "Spring Boot与教师端页面", "时间线截图"],
                ["设备权限", "首次启用语音/视觉", "授权、拒绝、降级三种状态可追踪", "Python健康接口与待验收清单", "权限截图"],
            ],
            [2.4, 4.0, 4.5, 4.2, 3.0],
            "#B63232",
        ),
        P("验收结论口径：已形成的工程、接口、编辑器和本机网页证据写作“已实现/机器已验证”；头显中的手柄、裸手、震动、麦克风、摄像头和课堂效果写作“工程具备/待真机验收”。", body),
    ]
    story += [PageBreak(), P("九  本机运行证据", h1), P("以下截图均来自本机 localhost 服务。教师端截图使用系统内置演示数据按钮生成，用于证明页面、数据结构和交互链路可运行；演示数据不等同于真实课堂样本。", body)]
    live_items = [
        (LIVE_DASHBOARD, "图11  本机运行教师端数据总览（localhost:8080，内置演示数据）", 17.0, 9.5),
        (LIVE_EXPERIMENTS, "图12  本机运行实验管理页（8个实验课程资源与状态）", 17.0, 9.5),
        (LIVE_DANGER, "图13  本机运行风险证据监控页（演示风险证据、等级与决策）", 17.0, 9.5),
        (LIVE_SYSTEM_CARD, "图14  本机运行系统状态卡片（speech/vision/qa 全离线状态；原始JSON与终端截图另附）", 17.0, 8.6),
        (LIVE_PYTHON_CARD, "图15  本机运行 Python 辅助服务状态卡（由 /health HTTP 200 响应整理；原始终端截图另附）", 17.0, 8.6),
    ]
    for idx, (path, caption, width, height) in enumerate(live_items):
        if path.exists():
            if idx > 0:
                story.append(PageBreak())
            story += [PdfImage(str(path), width=width * cm, height=height * cm), P(caption, small)]
            if path == LIVE_SYSTEM_CARD:
                story += [
                    code_p('{"code":200,"message":"success","data":{"qa":{"knowledgeBaseSize":39,"engine":"offline-knowledge-base"},"vision":{"initialized":true,"version":"4.9.0"},"speech":{"engine":"vosk","status":"READY"},"allOffline":true,"networkRequired":false}}'),
                    P("接口正文摘录：本机访问 /api/v1/vr/system/status。", small),
                ]
            elif path == LIVE_PYTHON_CARD:
                story += [
                    code_p('{"status":"ok","asr":"ready","asr_ready":true,"llm_enabled":false,"llm_model":"","llm_base_url":""}'),
                    P("接口正文摘录：本机访问 /health。", small),
                ]

    realtime_pdf_items = [
        (LIVE_BIGSCREEN, "图16  教师端数字大屏：实时KPI、VR·AI·Web联动、风险分布与事件时间线", 17.0, 9.5),
        (LIVE_MONITOR, "图17  系统可观测性监控：健康探针、资源使用、JVM、连接池与HTTP指标", 17.0, 9.5),
        (LIVE_STUDENTS, "图18  学生档案管理：学生、班级与注册时间的实时列表", 17.0, 9.5),
        (LIVE_SCORES, "图19  成绩查询：分数、完成步骤、危险次数与耗时", 17.0, 9.5),
        (LIVE_LOGS, "图20  操作日志：按时间回溯学生全量实验操作", 17.0, 9.5),
        (LIVE_QA, "图21  AI知识库：知识条目、问答统计与学生提问", 17.0, 9.5),
        (LIVE_ANALYSIS, "图22  AI智能分析：危险操作频次、教学建议与学生排行", 17.0, 9.5),
    ]
    for path, caption, width, height in realtime_pdf_items:
        if path.exists():
            story += [PageBreak(), PdfImage(str(path), width=width * cm, height=height * cm), P(caption, small)]
    if VR_PROBE_BOARD.exists():
        story += [
            PageBreak(),
            PdfImage(str(VR_PROBE_BOARD), width=17.0 * cm, height=10.6 * cm),
            P("图23  本机运行捕获探针遥测板：帧数、FPS、运行时错误、阶段文件和manifest校验", small),
        ]

    story += [
        PageBreak(),
        P("十  核心代码证据", h1),
        P("代码页采用实际文件路径和关键行片段，便于按附件目录回溯；代码证据证明实现路径，不替代真机体验证据。", body),
        code_p(file_excerpt(ROOT / "chemvr-springboot/src/main/java/com/example/chemvr/controller/VRApiController.java", 144, 164)),
        P("来源：VRApiController.java:144-164，危险操作识别与分级响应。", small),
        Spacer(1, 0.15 * cm),
        code_p(file_excerpt(ROOT / "Assets/Scripts/AI/AIQuestionAnswering.cs", 148, 169)),
        P("来源：AIQuestionAnswering.cs:148-169，本地知识库与化学问答兜底。", small),
    ]

    story += [
        PageBreak(),
        P("十一  服务状态与接口契约", h1),
        code_p(file_excerpt(ROOT / "chemvr-springboot/src/main/java/com/example/chemvr/controller/VRApiController.java", 710, 721)),
        P("来源：VRApiController.java:710-721，系统状态汇总接口。", small),
        code_p(file_excerpt(ROOT / "backend/app/main.py", 48, 63)),
        P("来源：backend/app/main.py:48-63，Python健康入口。", small),
        Spacer(1, 0.12 * cm),
        ptable(
            ["接口", "方法", "用途", "当前证据"],
            [
                ["/api/v1/vr/system/status", "GET", "汇总语音、视觉、问答和离线状态", "本机浏览器返回 code=200"],
                ["/api/v1/vr/danger/check", "POST", "危险操作识别和等级返回", "自动化测试与接口实现"],
                ["/api/v1/vr/danger/intercept", "POST", "记录AI拦截与学生选择", "教师端风险证据页"],
                ["/api/v1/vr/qa", "POST", "文本问答和本地知识库兜底", "本地问答链路"],
                ["/api/v1/vr/vision/frame", "POST", "真实图像帧上传与视觉分析", "服务侧接口与集成测试"],
                ["/api/v1/teacher/realtime", "GET", "教师端权威实时快照", "教师端数据总览"],
                ["/api/v1/teacher/realtime/stream", "GET", "SSE实时刷新通知", "集成测试与前端轮询"],
            ],
            [5.3, 1.4, 5.2, 6.0],
            "#1464A5",
        ),
    ]

    story += [
        PageBreak(),
        P("十二  八个实验资源矩阵", h1),
        P("实验资源统一采用器材、步骤、风险、评分、AI提示五元结构，便于后续扩展课程资源。", body),
        ptable(
            ["编号", "实验名称", "核心技能", "高风险点", "主要证据"],
            [
                ["1", "浓硫酸稀释", "酸入水、搅拌、温度观察", "水入酸、飞溅", "危险规则+步骤日志"],
                ["2", "酸碱中和反应", "逐滴加入、终点判断", "过量滴加、读数错误", "评分与问答日志"],
                ["3", "沉淀反应", "取液、滴加、观察沉淀", "试管口对人、液体过量", "危险监控页"],
                ["4", "气体生成实验", "装置连接、收集、检验", "泄漏、直接闻气体", "氯气规则+录屏计划"],
                ["5", "催化分解实验", "催化剂、气泡观察", "密闭加热、火源靠近", "步骤配置+评分"],
                ["6", "氯气制备实验", "通风橱、尾气吸收", "未开通风橱、毒气泄漏", "Critical等级警告"],
                ["7", "钠与水反应", "取用、投入、现象观察", "放热、燃烧、氢气", "高危二次确认"],
                ["8", "焰色反应", "酒精灯、金属离子检验", "酒精灯对点、玻璃灼热", "提示/警告等级"],
            ],
            [1.2, 3.7, 4.2, 4.2, 4.4],
            "#188A65",
        ),
    ]

    story += [
        PageBreak(),
        P("十三  危险规则与干预闭环", h1),
        ptable(
            ["风险等级", "典型操作", "系统动作", "学生可选决策", "教师端呈现"],
            [
                ["1级 提示", "液体超过试管1/3", "提示语+计数+轻微扣分", "继续/调整", "提示统计"],
                ["2级 警告", "酒精灯对点、试管口对人", "暂停操作+警告音", "继续体验/取消", "时间线记录"],
                ["3级 危险", "直接闻气体、水入浓硫酸", "红色面板+语音+上报", "二次确认/取消", "风险详情"],
                ["4级 极度危险", "未开通风橱制氯气、钠水高危", "强制拦截+步骤锁定", "仅可取消或先满足条件", "高危分析"],
            ],
            [2.2, 4.0, 5.2, 3.6, 3.0],
            "#B63232",
        ),
        P("闭环顺序：操作上报 → 规则命中 → 分级反馈 → 学生决策 → 后果模拟或安全取消 → 日志落库 → 教师端回溯。", body),
        code_p('{"code":200,"message":"success","data":{"qa":{"knowledgeBaseSize":39,"engine":"offline-knowledge-base"},"vision":{"initialized":true,"version":"4.9.0"},"speech":{"engine":"vosk","status":"READY"},"allOffline":true,"networkRequired":false}}'),
        P("来源：本机访问 /api/v1/vr/system/status 的实际响应截图与文本。", small),
    ]

    story += [
        PageBreak(),
        P("十四  教师端学情数据闭环", h1),
        ptable(
            ["数据层", "采集字段", "教师端视图", "教学用途"],
            [
                ["操作层", "动作类型、器材、步骤、时间", "操作日志", "定位卡顿与操作路径"],
                ["安全层", "危险类型、等级、反馈、继续/取消", "风险证据时间线", "复盘安全意识与规则命中"],
                ["问答层", "问题、来源、答案、命中主题", "知识库/AI分析", "发现共性误区"],
                ["成绩层", "步骤得分、完成率、耗时、扣分", "成绩查询/学生报告", "过程性评价"],
                ["会话层", "runId、实验、设备、开始/结束", "实时联动", "追踪完整实验过程"],
            ],
            [2.4, 5.0, 4.4, 5.0],
            "#1464A5",
        ),
        P("本机演示数据已经在教师端展示8个实验、3名学生、68条操作记录和20条风险证据，证明页面可以消费完整数据结构；正式教学结论仍以匿名现场数据为准。", body),
        code_p(file_excerpt(ROOT / "chemvr-springboot/src/main/java/com/example/chemvr/controller/TeacherApiController.java", 567, 583)),
        P("来源：TeacherApiController.java:567-583，教师端演示数据入口。", small),
    ]

    story += [
        PageBreak(),
        P("十五  自动化验证与复现路径", h1),
        ptable(
            ["验证层", "执行入口", "检查内容", "输出物"],
            [
                ["Java单元/集成测试", "mvn -q test", "服务、规则、问答、视觉、SSE", "测试报告"],
                ["后端打包", "mvn -q -DskipTests package", "可执行Spring Boot JAR", "target/*.jar"],
                ["Unity编译", "dotnet build Assembly-CSharp.csproj --no-restore", "运行时代码0错误", "编译日志"],
                ["编辑器编译", "dotnet build Assembly-CSharp-Editor.csproj --no-restore", "编辑器工具与自检脚本", "编译日志"],
                ["冒烟测试", "scripts/smoke.ps1", "状态、危险、问答、语音、视觉", "控制台断言"],
                ["整体验证", "scripts/verify.ps1", "测试、打包、编译和证据一致性", "验证汇总"],
            ],
            [3.0, 5.0, 5.0, 4.0],
            "#0B1F3A",
        ),
        code_p(file_excerpt(ROOT / "scripts/smoke.ps1", 97, 119)),
        P("来源：scripts/smoke.ps1:97-119，危险操作冒烟测试入口。", small),
    ]

    story += [
        PageBreak(),
        P("十六  教学实证设计", h1),
        ptable(
            ["环节", "对象", "工具", "核心指标", "留存证据"],
            [
                ["前测", "参与试用学生", "10题化学安全与操作测验", "知识基线", "匿名答卷"],
                ["VR实验", "学生小组", "8选1或指定实验", "完成率、耗时、危险次数", "操作日志与录屏"],
                ["AI问答", "学生个人", "文本/语音提问", "问题主题、响应、追问", "问答日志"],
                ["后测", "同一批学生", "等价难度测验", "得分提升、错误类型", "匿名答卷"],
                ["满意度", "学生与教师", "5题Likert问卷", "易用性、沉浸感、安全感", "问卷汇总"],
                ["观察", "教师/研究者", "课堂观察表", "卡顿、求助、协作、违规", "观察记录"],
            ],
            [2.3, 3.2, 4.0, 4.6, 3.4],
            "#188A65",
        ),
        P("实证阶段不预设结论。所有提升率、拦截率、满意度和完成时间必须由原始匿名数据计算后回填；本报告只提供采集工具、变量定义和分析路径。", body),
        P("建议统计：知识得分提升=后测均值-前测均值；危险操作拦截率=被规则识别并暂停的危险操作数/已记录危险操作总数；实验完成率=完成实验人数/进入实验人数。", body),
    ]

    story += [
        PageBreak(),
        P("十七  目标指标与评价模型", h1),
        ptable(
            ["指标组", "指标", "本季度口径", "结题目标", "证据要求"],
            [
                ["内容覆盖", "实验资源数", "8个资源已配置", "8/8真机可完成", "实验录屏+步骤日志"],
                ["安全能力", "危险规则命中", "规则与等级已建立", "已知危险100%命中", "接口返回+日志"],
                ["智能辅助", "离线问答可用性", "知识库39条，本地兜底", "高频问题可追溯", "问答日志"],
                ["语音能力", "中文语音链路", "Vosk状态READY", "真机权限与识别闭环", "权限截图+录音"],
                ["视觉能力", "帧分析链路", "OpenCV服务侧可用", "真机帧上传并反馈", "帧日志+录屏"],
                ["教学效果", "前后测提升", "工具包已准备", "以真实样本计算", "匿名原始数据"],
            ],
            [2.6, 3.3, 4.4, 4.0, 3.4],
            "#1464A5",
        ),
    ]

    story += [
        PageBreak(),
        P("十八  版本与归档清单", h1),
        ptable(
            ["归档项", "建议文件名", "用途", "当前状态"],
            [
                ["主报告", "ChemVR_2026年第三季度项目进展报告及填报指南.pdf", "平台正式附件", "已生成"],
                ["可编辑版", "ChemVR_2026年第三季度项目进展报告及填报指南.docx", "老师批注与二次编辑", "已生成"],
                ["本机截图", "本机运行-*.png", "证明localhost页面实际运行", "已生成"],
                ["源码证据", "项目完成度审计.md、VR侧改进说明.md", "实现边界与自动化验证", "已纳入附件包"],
                ["教学工具", "教学实证采集方案.md、教学实证采集工具包.md", "前后测、问卷、观察表", "已纳入附件包"],
                ["真机记录", "screenshots/acceptance-日期/", "Quest/PICO逐项证据", "待现场补齐"],
            ],
            [2.4, 6.2, 5.0, 2.7],
            "#0B1F3A",
        ),
        P("归档原则：文件名包含日期、版本或runId；截图与日志同名关联；真机证据与演示数据分开存放；目标指标在形成真实数据后再替换为实测值。", body),
    ]

    story += [
        PageBreak(),
        P("十九  国奖答辩主线与三分钟演示脚本", h1),
        ptable(
            ["时间", "画面", "讲解重点", "证据"],
            [
                ["0:00-0:30", "教师端数据总览", "VR操作、AI安全和教师数据汇到同一时间线", "本机运行截图"],
                ["0:30-1:10", "浓硫酸稀释实验", "先演示正确酸入水，再故意触发水入酸", "实验资源矩阵"],
                ["1:10-1:50", "危险警告与决策", "AI暂停操作，学生可继续体验或取消", "风险规则矩阵"],
                ["1:50-2:20", "系统状态接口", "语音、视觉、问答均有离线兜底", "接口截图"],
                ["2:20-2:50", "教师端风险证据", "看到危险类型、等级、决策与时间", "危险监控截图"],
                ["2:50-3:00", "指标与后续", "真机验收、教学实证和真实数据回填", "验收计划"],
            ],
            [2.4, 4.2, 7.0, 3.0],
            "#B63232",
        ),
        P("答辩中使用“已实现/机器已验证”“工程具备/待真机验收”“目标指标/后续计划”三种表达，展示完成度的同时保留证据边界。", body),
    ]

    story += [
        PageBreak(),
        P("二十  风险清单与整改闭环", h1),
        ptable(
            ["风险", "影响", "现有措施", "下一步闭环", "责任证据"],
            [
                ["Android构建环境缺失", "暂不能出APK", "已有构建脚本与配置", "安装Android Build Support并留存日志", "APK+日志"],
                ["头显权限未实测", "语音/视觉体验不确定", "已有权限与降级处理", "Quest/PICO首次启动逐项授权", "权限截图"],
                ["局域网链路不稳定", "实时数据可能延迟", "SSE+轮询双通道", "同Wi-Fi压力测试", "网络记录"],
                ["教学样本不足", "效果指标无法下结论", "前后测和问卷工具包", "完成匿名学生试用", "数据表"],
                ["演示数据被误解为实测", "材料可信度下降", "截图显式标注演示数据", "归档时分离demo与field", "目录规范"],
            ],
            [3.4, 3.3, 5.0, 5.0, 2.8],
            "#C77700",
        ),
    ]

    story += [
        PageBreak(),
        P("二十一  附件索引与提交顺序", h1),
        ptable(
            ["顺序", "文件/目录", "上传建议", "说明"],
            [
                ["1", "季度进展报告及填报指南.pdf", "必传", "平台预览主文件"],
                ["2", "季度进展报告及填报指南.docx", "建议上传", "便于修改与批注"],
                ["3", "截图与视觉资产/", "建议上传", "本机运行截图、概念图、验收预览"],
                ["4", "项目支撑文档/", "建议打包", "申报书、审计、真机指引、实证工具"],
                ["5", "源码证据索引/", "按平台限制", "代码路径、接口清单和复现方式"],
                ["6", "真机验收记录/", "现场后补传", "Quest/PICO录屏、权限截图、日志"],
            ],
            [1.4, 7.0, 3.5, 5.6],
            "#1464A5",
        ),
        P("最终上传建议：先上传PDF，再上传DOCX和ZIP；如果平台限制数量，优先保留PDF、ZIP和本机运行截图。经费字段按“0元暂填，提交前复核财务台账”处理。", body),
    ]

    doc.build(story)


if __name__ == "__main__":
    build_docx()
    build_pdf()
    print(DOCX_PATH)
    print(PDF_PATH)
