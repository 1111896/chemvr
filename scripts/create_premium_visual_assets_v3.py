from __future__ import annotations

"""Generate a high-clarity v3 visual set for the ChemVR quarterly dossier.

The v3 assets are deliberately report-friendly: light research-paper canvas,
strong hierarchy, short labels, real local screenshots where evidence matters,
and an explicit boundary between design intent, local verification, engineering
readiness, and field acceptance.

This script never writes over the v2 assets.
"""

from pathlib import Path
from typing import Iterable, Sequence

from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "outputs" / "quarterly_report_2026_q3" / "visual_v3_candidates"
Q3 = ROOT / "outputs" / "quarterly_report_2026_q3"
SOURCE_CONCEPT = ROOT / "docs" / "VR实验室概念图.png"

NAVY = "#0B1F3A"
INK = "#172B43"
MUTED = "#5D7085"
PAPER = "#F5F8FC"
WHITE = "#FFFFFF"
LINE = "#D6E0EA"
CYAN = "#0C9EC7"
BLUE = "#2C72B8"
TEAL = "#15967E"
GREEN = "#18825D"
AMBER = "#C97800"
RED = "#B64C45"
PURPLE = "#6D55B8"
PALE_BLUE = "#EAF5FB"
PALE_TEAL = "#E8F7F2"
PALE_AMBER = "#FFF4DC"
PALE_RED = "#FDEDEC"
PALE_PURPLE = "#F1EDFB"


def _font(size: int, bold: bool = False):
    candidates = [
        Path("C:/Windows/Fonts/msyhbd.ttc" if bold else "C:/Windows/Fonts/msyh.ttc"),
        Path("C:/Windows/Fonts/simhei.ttf"),
        Path("C:/Windows/Fonts/arial.ttf"),
    ]
    for candidate in candidates:
        if candidate.exists():
            try:
                return ImageFont.truetype(str(candidate), size)
            except OSError:
                continue
    return ImageFont.load_default()


def _font_for(text: str, max_width: int, size: int, bold: bool = False):
    current = size
    while current >= 14:
        f = _font(current, bold)
        bbox = f.getbbox(text)
        if bbox[2] - bbox[0] <= max_width:
            return f
        current -= 1
    return _font(14, bold)


def _text(draw: ImageDraw.ImageDraw, xy, value: str, size: int, fill=INK, bold=False, anchor=None):
    draw.text(xy, value, font=_font(size, bold), fill=fill, anchor=anchor)


def _fit_text(draw: ImageDraw.ImageDraw, xy, value: str, max_width: int, size: int, fill=INK, bold=False):
    draw.text(xy, value, font=_font_for(value, max_width, size, bold), fill=fill)


def _rounded(draw: ImageDraw.ImageDraw, box, fill, outline=None, radius=18, width=2):
    draw.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def _shadow_box(image: Image.Image, box, fill=WHITE, outline=LINE, radius=22, shadow="#C7D3DF"):
    x1, y1, x2, y2 = box
    shadow_layer = Image.new("RGBA", image.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow_layer)
    sd.rounded_rectangle((x1 + 0, y1 + 9, x2 + 0, y2 + 9), radius=radius, fill=shadow + "44")
    shadow_layer = shadow_layer.filter(ImageFilter.GaussianBlur(10))
    image.alpha_composite(shadow_layer)
    draw = ImageDraw.Draw(image)
    _rounded(draw, box, fill, outline, radius, 2)


def _image_fit(path: Path, size: tuple[int, int], brightness=1.0):
    if not path.exists():
        return Image.new("RGB", size, "#DFE8F0")
    with Image.open(path) as source:
        image = ImageOps.fit(source.convert("RGB"), size, method=Image.Resampling.LANCZOS)
    if brightness != 1.0:
        from PIL import ImageEnhance

        image = ImageEnhance.Brightness(image).enhance(brightness)
    return image


def _paste_round(canvas: Image.Image, path: Path, box, radius=24, outline=WHITE, brightness=1.0):
    x1, y1, x2, y2 = box
    size = (x2 - x1, y2 - y1)
    thumb = _image_fit(path, size, brightness)
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size[0] - 1, size[1] - 1), radius=radius, fill=255)
    canvas.paste(thumb, (x1, y1), mask)
    ImageDraw.Draw(canvas).rounded_rectangle(box, radius=radius, outline=outline, width=3)


def _header(image: Image.Image, title: str, subtitle: str, tag: str):
    draw = ImageDraw.Draw(image)
    draw.rectangle((0, 0, image.width, 188), fill=NAVY)
    _text(draw, (92, 48), title, 54, WHITE, True)
    _text(draw, (95, 120), subtitle, 25, "#B5D7EA", False)
    _rounded(draw, (image.width - 440, 55, image.width - 92, 112), "#173759", "#5ABFD7", 14, 2)
    _fit_text(draw, (image.width - 415, 72), tag, 300, 21, "#D6F6FF", True)
    return draw


def _footer(draw: ImageDraw.ImageDraw, text: str, y: int, color=MUTED):
    draw.line((92, y - 22, 2308, y - 22), fill=LINE, width=2)
    _text(draw, (92, y), text, 21, color)


def _chip(draw: ImageDraw.ImageDraw, xy, label: str, fill, text_fill=WHITE, outline=None, width=2):
    x, y = xy
    f = _font(18, True)
    bbox = f.getbbox(label)
    w = bbox[2] - bbox[0] + 28
    h = bbox[3] - bbox[1] + 18
    _rounded(draw, (x, y, x + w, y + h), fill, outline or fill, 12, width)
    draw.text((x + 14, y + 9), label, font=f, fill=text_fill)
    return x + w


def _arrow(draw: ImageDraw.ImageDraw, start, end, fill=CYAN, width=5):
    draw.line([start, end], fill=fill, width=width)
    dx = end[0] - start[0]
    dy = end[1] - start[1]
    length = max((dx * dx + dy * dy) ** 0.5, 1.0)
    ux, uy = dx / length, dy / length
    px, py = -uy, ux
    tip = end
    left = (tip[0] - ux * 18 + px * 10, tip[1] - uy * 18 + py * 10)
    right = (tip[0] - ux * 18 - px * 10, tip[1] - uy * 18 - py * 10)
    draw.polygon([tip, left, right], fill=fill)


def _dot(draw: ImageDraw.ImageDraw, xy, fill, radius=8, outline=WHITE):
    x, y = xy
    draw.ellipse((x - radius, y - radius, x + radius, y + radius), fill=fill, outline=outline, width=2)


def create_concept():
    width, height = 2400, 1350
    image = Image.new("RGBA", (width, height), PAPER)
    draw = _header(
        image,
        "ChemVR · 目标体验主视觉",
        "AI + VR 高危化学实验虚拟仿真教学系统",
        "CONCEPT / 概念设计 · v3",
    )

    _chip(draw, (94, 216), "设计资产", AMBER, WHITE)
    _chip(draw, (230, 216), "不替代运行证据", NAVY, WHITE)

    # Main concept image with a restrained academic caption panel.
    _shadow_box(image, (92, 300, 1432, 1115), WHITE, "#BBD4E4", 26)
    _paste_round(image, SOURCE_CONCEPT, (116, 324, 1408, 965), 20, "#D3E5EF", 0.94)
    _rounded(draw, (116, 884, 1408, 965), NAVY, NAVY, 0, 0)
    _text(draw, (150, 898), "IMMERSIVE LAB / 场景概念图", 24, WHITE, True)
    _text(draw, (150, 934), "用于说明目标视觉、空间层级与交互氛围", 18, "#B5D7EA")

    # Right-side experience pillars.
    _text(draw, (1510, 306), "三条体验支柱", 34, NAVY, True)
    _text(draw, (1512, 360), "把“沉浸感”落到可观察、可记录、可复盘的教学证据上", 21, MUTED)
    pillars = [
        (1510, 438, 2308, 608, PALE_BLUE, BLUE, "01  沉浸式实验台", "空间定位 · 器材语义 · 步骤引导"),
        (1510, 650, 2308, 820, PALE_TEAL, TEAL, "02  AI 安全导师", "风险分级 · 原因解释 · 后果模拟"),
        (1510, 862, 2308, 1032, PALE_AMBER, AMBER, "03  教师端证据", "事件日志 · 实时大屏 · 过程评价"),
    ]
    for x1, y1, x2, y2, fill, accent, title, body in pillars:
        _shadow_box(image, (x1, y1, x2, y2), fill, accent + "99", 18, shadow="#B7C4D2")
        _dot(draw, (x1 + 38, y1 + 48), accent, 12)
        _text(draw, (x1 + 70, y1 + 27), title, 27, NAVY, True)
        _text(draw, (x1 + 70, y1 + 88), body, 23, INK)
        draw.line((x1 + 70, y1 + 130, x2 - 36, y1 + 130), fill=accent + "88", width=2)

    # Evidence progression rail.
    _text(draw, (1510, 1080), "从体验到证据", 28, NAVY, True)
    rail = [
        ("沉浸操作", BLUE),
        ("风险理解", RED),
        ("自主决策", AMBER),
        ("教师复盘", TEAL),
    ]
    x = 1510
    for i, (label, color) in enumerate(rail):
        x2 = _chip(draw, (x, 1140), label, color)
        if i < len(rail) - 1:
            _arrow(draw, (x2 + 14, 1163), (x2 + 55, 1163), "#7DA3B8", 3)
        x = x2 + 66

    _footer(
        draw,
        "证据边界：本图为目标体验设计资产；本机运行以 Unity Windows / localhost 截图、接口快照、manifest 与视频为准。",
        1288,
        MUTED,
    )
    image.convert("RGB").save(OUT / "ChemVR_概念主视觉-v3.png", format="PNG", optimize=True)


def create_architecture():
    width, height = 2400, 1350
    image = Image.new("RGBA", (width, height), PAPER)
    draw = _header(
        image,
        "ChemVR · 可追溯系统架构",
        "从动作事件到 AI 安全干预，再到教师端学习证据",
        "ARCHITECTURE / 架构设计 · v3",
    )
    _chip(draw, (94, 216), "设计资产", AMBER, WHITE)
    _chip(draw, (230, 216), "链路可复核", TEAL, WHITE)

    columns = [
        (92, 340, 508, 738, PALE_BLUE, BLUE, "01 体验层", ["Quest / PICO", "Unity XR实验室", "抓取 · 倾倒 · 搅拌"], "现场设备待验收"),
        (552, 340, 968, 738, PALE_TEAL, TEAL, "02 交互层", ["状态机与步骤", "空间UI / 反馈特效", "动作事件与回放"], "工程链路已形成"),
        (1012, 340, 1428, 738, PALE_PURPLE, PURPLE, "03 智能安全层", ["危险等级与原因", "二次确认 / 降级", "本地知识库问答"], "规则与接口已形成"),
        (1472, 340, 1888, 738, PALE_AMBER, AMBER, "04 业务证据层", ["REST / SSE / runId", "风险、成绩、日志", "Capture Probe归档"], "localhost已验证"),
        (1932, 340, 2308, 738, PALE_RED, RED, "05 教师端", ["实时大屏", "风险时间线", "学生报告与复盘"], "页面本机已验证"),
    ]
    # Arrows first so cards stay crisp.
    for idx in range(len(columns) - 1):
        x1 = columns[idx][2] + 16
        x2 = columns[idx + 1][0] - 16
        _arrow(draw, (x1, 540), (x2, 540), CYAN if idx < 2 else AMBER, 6)
    for x1, y1, x2, y2, fill, accent, title, rows, status in columns:
        _shadow_box(image, (x1, y1, x2, y2), fill, accent + "BB", 22, shadow="#C7D3DF")
        _text(draw, (x1 + 28, y1 + 28), title, 27, NAVY, True)
        draw.line((x1 + 28, y1 + 88, x2 - 28, y1 + 88), fill=accent + "77", width=2)
        yy = y1 + 118
        for row in rows:
            _dot(draw, (x1 + 39, yy + 10), accent, 6, outline=accent)
            _fit_text(draw, (x1 + 60, yy), row, x2 - x1 - 90, 22, INK)
            yy += 64
        _chip(draw, (x1 + 28, y2 - 62), status, accent, WHITE)

    # Event bus and data contract.
    _rounded(draw, (92, 790, 2308, 920), NAVY, NAVY, 18, 0)
    _text(draw, (128, 820), "EVENT BUS / 结构化实验事件", 25, "#B5D7EA", True)
    labels = ["action", "risk", "decision", "qa", "score", "snapshot"]
    x = 605
    for i, label in enumerate(labels):
        _chip(draw, (x, 818), label, "#183D5C", "#D9F6FF", "#4FB6D0")
        x += 170
    _text(draw, (128, 872), "同一 runId 串起学生动作、风险解释、选择、问答、成绩与教师端快照。", 21, WHITE)

    # Status matrix.
    _text(draw, (92, 985), "状态口径", 30, NAVY, True)
    statuses = [
        (92, 1040, 790, 1190, PALE_TEAL, GREEN, "本机已验证", "Unity Windows · localhost · API · Capture Probe", "可复现输出"),
        (820, 1040, 1518, 1190, PALE_BLUE, BLUE, "工程已具备", "XRI脚本 · REST/SSE · 离线知识库 · 降级分支", "需目标环境联调"),
        (1548, 1040, 2308, 1190, PALE_RED, RED, "待现场验收", "Quest/PICO · 权限 · 局域网 · 真实课堂样本", "不由概念图替代"),
    ]
    for x1, y1, x2, y2, fill, accent, title, body, tail in statuses:
        _shadow_box(image, (x1, y1, x2, y2), fill, accent + "88", 18, shadow="#C7D3DF")
        _text(draw, (x1 + 26, y1 + 22), title, 25, accent, True)
        _fit_text(draw, (x1 + 26, y1 + 70), body, x2 - x1 - 52, 20, INK)
        _text(draw, (x1 + 26, y2 - 34), tail, 18, MUTED)

    _footer(draw, "图例：彩色卡片表示模块边界；状态口径用于防止把设计目标误读为本机或真机实测。", 1288)
    image.convert("RGB").save(OUT / "VR技术架构图-v3.png", format="PNG", optimize=True)


def _arc_arrow(draw: ImageDraw.ImageDraw, bbox, start: float, end: float, fill, width=7):
    draw.arc(bbox, start=start, end=end, fill=fill, width=width)
    import math

    angle = math.radians(end)
    cx = (bbox[0] + bbox[2]) / 2
    cy = (bbox[1] + bbox[3]) / 2
    rx = (bbox[2] - bbox[0]) / 2
    ry = (bbox[3] - bbox[1]) / 2
    tip = (cx + rx * math.cos(angle), cy + ry * math.sin(angle))
    tangent = (-math.sin(angle), math.cos(angle))
    px, py = -tangent[1], tangent[0]
    left = (tip[0] - tangent[0] * 22 + px * 12, tip[1] - tangent[1] * 22 + py * 12)
    right = (tip[0] - tangent[0] * 22 - px * 12, tip[1] - tangent[1] * 22 - py * 12)
    draw.polygon([tip, left, right], fill=fill)


def create_interaction():
    width, height = 2400, 1350
    image = Image.new("RGBA", (width, height), PAPER)
    draw = _header(
        image,
        "ChemVR · VR 交互闭环",
        "动作、风险、反馈和学习证据形成可回放回路",
        "INTERACTION / 目标体验 · v3",
    )
    _chip(draw, (94, 216), "目标体验", BLUE, WHITE)
    _chip(draw, (230, 216), "结构化事件", TEAL, WHITE)

    # Central traceability hub.
    center = (1200, 760)
    _shadow_box(image, (930, 590, 1470, 930), NAVY, CYAN, 34, shadow="#C6D3DF")
    _text(draw, (1200, 665), "可追溯", 36, "#5DE0E6", True, "mm")
    _text(draw, (1200, 724), "学习证据", 38, WHITE, True, "mm")
    _text(draw, (1200, 800), "runId · risk · decision", 20, "#B5D7EA", False, "mm")
    _text(draw, (1200, 838), "score · qa · snapshot", 20, "#B5D7EA", False, "mm")

    # Six stage cards around the hub.
    cards = [
        (850, 320, 1150, 500, BLUE, "01 真实动作", "抓取 · 倾倒 · 搅拌", "输入"),
        (1250, 320, 1550, 500, TEAL, "02 状态识别", "步骤 · 器材 · 危险", "感知"),
        (1665, 560, 1965, 740, PURPLE, "03 AI干预", "提示 · 二次确认 · 降级", "智能"),
        (1665, 860, 1965, 1040, RED, "04 学生决策", "取消 · 修正 · 观察", "选择"),
        (850, 1080, 1150, 1260, AMBER, "05 后果与问答", "VFX · 温度 · AI", "反馈"),
        (435, 860, 735, 1040, CYAN, "06 教师复盘", "日志 · 成绩 · 时间线", "输出"),
    ]
    # Ring first, then cards.
    ring = (650, 260, 1750, 1240)
    _arc_arrow(draw, ring, 222, 268, BLUE, 8)
    _arc_arrow(draw, ring, 268, 320, TEAL, 8)
    _arc_arrow(draw, ring, 320, 375, PURPLE, 8)
    _arc_arrow(draw, ring, 375, 430, RED, 8)
    _arc_arrow(draw, ring, 430, 490, AMBER, 8)
    _arc_arrow(draw, ring, 490, 542, CYAN, 8)
    for x1, y1, x2, y2, accent, title, body, tag in cards:
        fill = {
            BLUE: PALE_BLUE,
            TEAL: PALE_TEAL,
            PURPLE: PALE_PURPLE,
            RED: PALE_RED,
            AMBER: PALE_AMBER,
            CYAN: "#E6F7FB",
        }[accent]
        _shadow_box(image, (x1, y1, x2, y2), fill, accent + "AA", 20, shadow="#C7D3DF")
        _text(draw, (x1 + 24, y1 + 22), title, 25, accent, True)
        _text(draw, (x1 + 24, y1 + 84), body, 21, INK)
        _chip(draw, (x1 + 24, y2 - 52), tag, accent, WHITE)

    # Evidence labels, visually separated from the loop.
    _rounded(draw, (92, 325, 352, 1080), WHITE, LINE, 18, 2)
    _text(draw, (126, 365), "事件字段", 25, NAVY, True)
    fields = ["action", "riskLevel", "reason", "decision", "qaTopic", "score", "timestamp"]
    yy = 440
    for field in fields:
        _chip(draw, (126, yy), field, "#EFF5F9", NAVY, "#C6D6E2")
        yy += 74
    _text(draw, (126, 1015), "每个阶段都可写入日志", 18, MUTED)

    _footer(draw, "证据边界：本图表达目标交互逻辑；阶段截图、接口响应和 manifest 才是当前工程状态的复核依据。", 1288)
    image.convert("RGB").save(OUT / "VR交互闭环图-v3.png", format="PNG", optimize=True)


def create_evidence_map():
    width, height = 2400, 1350
    image = Image.new("RGBA", (width, height), PAPER)
    draw = _header(
        image,
        "ChemVR · 证据边界地图",
        "把概念目标、本机运行输出与现场验收边界放在同一张图上",
        "EVIDENCE MAP / 证据口径 · v3",
    )
    _chip(draw, (94, 216), "本机证据优先", TEAL, WHITE)
    _chip(draw, (260, 216), "现场边界清晰", RED, WHITE)

    # Column headers.
    cols = [
        (92, 350, 642, "A 设计目标", BLUE, PALE_BLUE),
        (680, 350, 1230, "B 本机已验证", GREEN, PALE_TEAL),
        (1268, 350, 1818, "C 工程可复核", PURPLE, PALE_PURPLE),
        (1856, 350, 2308, "D 待现场验收", RED, PALE_RED),
    ]
    for x1, y1, x2, title, accent, fill in cols:
        _shadow_box(image, (x1, y1, x2, 1090), WHITE, LINE, 22, shadow="#C7D3DF")
        draw.rectangle((x1, y1, x2, y1 + 82), fill=accent)
        _text(draw, (x1 + 24, y1 + 24), title, 28, WHITE, True)
        _chip(draw, (x1 + 24, y1 + 105), "STATUS", fill, accent, accent + "99")

    # A: concept image.
    _paste_round(image, SOURCE_CONCEPT, (116, 500, 618, 790), 16, "#D6E6EE", 0.90)
    _text(draw, (116, 824), "场景概念图", 24, NAVY, True)
    _text(draw, (116, 870), "空间氛围、器材陈列、", 20, INK)
    _text(draw, (116, 902), "交互目标与视觉方向", 20, INK)
    _chip(draw, (116, 972), "设计资产", AMBER, WHITE)

    # B: actual local screenshots.
    local_images = [
        (Q3 / "本机运行-数字大屏-实时.png", "教师端数字大屏"),
        (Q3 / "本机运行-教师端数据总览-实时.png", "localhost 数据总览"),
    ]
    for i, (path, label) in enumerate(local_images):
        y1 = 500 + i * 240
        _paste_round(image, path, (704, y1, 1206, y1 + 185), 14, "#B9DCCF", 0.94)
        _text(draw, (704, y1 + 198), label, 20, INK, True)
    _chip(draw, (704, 1000), "本机截图 / 可复现", GREEN, WHITE)

    # C: engineering evidence with screenshot and a compact evidence list.
    _paste_round(image, Q3 / "本机运行-系统健康卡片.png", (1292, 500, 1794, 700), 14, "#D1C9ED", 0.95)
    _text(draw, (1292, 720), "系统健康与离线状态", 20, INK, True)
    c_items = [
        "接口响应 / HTTP 200",
        "Capture Probe / manifest",
        "Unity阶段 PNG / MP4",
        "源码片段 / 自动校验",
    ]
    yy = 786
    for item in c_items:
        _dot(draw, (1310, yy + 10), PURPLE, 6, outline=PURPLE)
        _text(draw, (1332, yy), item, 20, INK)
        yy += 51
    _chip(draw, (1292, 1000), "代码 + 接口 + 清单", PURPLE, WHITE)

    # D: field acceptance boundary, intentionally not a fake screenshot.
    _rounded(draw, (1880, 500, 2284, 790), "#FFF7F6", "#E2B3B0", 16, 2)
    _text(draw, (1910, 530), "需补齐的现场证据", 24, RED, True)
    pending = [
        "Quest / PICO 真机安装",
        "手柄、裸手、传送与触觉",
        "麦克风 / 摄像头权限",
        "局域网与真实课堂样本",
    ]
    yy = 610
    for item in pending:
        _dot(draw, (1918, yy + 10), RED, 6, outline=RED)
        _fit_text(draw, (1940, yy), item, 315, 18, INK)
        yy += 45
    _chip(draw, (1880, 835), "待现场验收", RED, WHITE)
    _text(draw, (1880, 930), "不以概念图或演示数据替代", 19, MUTED)
    _text(draw, (1880, 965), "需以设备记录、权限截图、", 19, MUTED)
    _text(draw, (1880, 995), "录屏和匿名原始数据闭环", 19, MUTED)

    # Flow connector across columns.
    y = 1130
    _text(draw, (92, y), "材料阅读顺序", 22, NAVY, True)
    steps = [("看目标", BLUE), ("查本机", GREEN), ("核工程", PURPLE), ("做验收", RED)]
    x = 330
    for idx, (label, accent) in enumerate(steps):
        x2 = _chip(draw, (x, y - 10), label, accent, WHITE)
        if idx < len(steps) - 1:
            _arrow(draw, (x2 + 14, y + 15), (x2 + 66, y + 15), "#8DA5B7", 3)
        x = x2 + 72
    _footer(draw, "口径说明：彩色状态标签对应报告中的设计资产、本机证据、工程证据和现场验收四类材料。", 1288)
    image.convert("RGB").save(OUT / "VR本机运行证据总览-v3.png", format="PNG", optimize=True)


def create_audit():
    OUT.mkdir(parents=True, exist_ok=True)
    audit = """# ChemVR v2 视觉资产审查与 v3 候选说明

## 审查结论

现有 v2 资产信息完整、配色统一，适合做章节插图和答辩背景，但距离“正式项目材料 / 国奖式工程档案”的观感仍有四个可优化点：

1. **版面适配**：深色网格背景在白底 DOCX/PDF 中视觉重量偏大，图注与正文之间的留白不足，长时间阅读容易疲劳。
2. **信息层级**：标题、模块卡片和说明文字都使用较强对比，视觉重点不够集中，老师快速扫读时需要二次解释。
3. **证据边界**：v2 已有“CONCEPT / DESIGN ASSET”等标签，但概念图、架构图、运行证据图的标签体系不完全一致。
4. **可复核性**：v2 的证据图以抽象卡片为主，缺少真实 localhost / Unity 截图缩略图，无法在一眼内建立“这不是纯概念稿”的信任感。

## v3 处理

- 采用浅色研究报告底，减少深色网格的视觉噪声；
- 使用固定的四类状态口径：**设计目标、 本机已验证、 工程可复核、 待现场验收**；
- 在证据地图中嵌入真实本机页面缩略图；
- 将架构、交互闭环改为更少文字、更强方向性的图形层级；
- 所有图底部都保留证据边界声明，不把目标体验写成头显或课堂实测；
- 所有 v3 文件独立存放，不覆盖任何 v2 文件。

## 推荐替换

| 原 v2 文件 | v3 候选 | 推荐 |
|---|---|---|
| `chemvr-concept-v2.png` | `ChemVR_概念主视觉-v3.png` | **推荐替换**：更适合封面、导航页和章节开场 |
| `VR技术架构图-v2.png` | `VR技术架构图-v3.png` | **推荐替换**：状态矩阵和事件总线更利于工程复核 |
| `VR交互闭环图-v2.png` | `VR交互闭环图-v3.png` | **推荐替换**：闭环方向清楚，字段可追溯 |
| `VR本机运行证据总览-v2.png` | `VR本机运行证据总览-v3.png` | **强烈推荐替换**：真实本机缩略图和现场边界更可信 |

建议在正式报告中优先替换**概念主视觉**和**证据边界地图**；架构图、交互闭环图可根据页边距和图注字号选择 v3。v2 保留在版本归档中，便于回退和对照。
"""
    (OUT / "VISUAL_AUDIT_v3.md").write_text(audit, encoding="utf-8")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    create_concept()
    create_architecture()
    create_interaction()
    create_evidence_map()
    create_audit()
    print(f"generated {OUT}")


if __name__ == "__main__":
    main()
