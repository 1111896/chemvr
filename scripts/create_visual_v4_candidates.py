from __future__ import annotations

"""Generate a report-grade visual candidate set without touching the formal report.

The v4 set is intentionally independent from the v3 assets.  It uses a light
research-paper canvas, larger type for A4 placement, fewer words per card and a
consistent evidence vocabulary:

    设计资产 / 本机已验证 / 工程可复核 / 待现场验收

The generated images are candidates only.  The formal report and packaging
scripts continue to point at v3 until a human review selects replacements.
"""

from pathlib import Path
from typing import Iterable, Sequence

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont, ImageOps


ROOT = Path(__file__).resolve().parents[1]
Q3 = ROOT / "outputs" / "quarterly_report_2026_q3"
OUT = Q3 / "visual_v4_candidates"
SOURCE_CONCEPT = ROOT / "docs" / "VR实验室概念图.png"

NAVY = "#102A43"
INK = "#1B2B3A"
MUTED = "#5E7182"
PAPER = "#F6F9FC"
WHITE = "#FFFFFF"
LINE = "#D8E2EB"
BLUE = "#2D74B9"
TEAL = "#148E7B"
AMBER = "#D08300"
RED = "#B9534B"
PURPLE = "#6E58B9"
CYAN = "#0B98BC"

PALE_BLUE = "#EAF4FB"
PALE_TEAL = "#E8F6F1"
PALE_AMBER = "#FFF3D9"
PALE_RED = "#FCECEB"
PALE_PURPLE = "#F0ECFA"
PALE_CYAN = "#E6F7FB"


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


def _font_for(value: str, max_width: int, size: int, bold: bool = False):
    current = size
    while current >= 16:
        font = _font(current, bold)
        box = font.getbbox(value)
        if box[2] - box[0] <= max_width:
            return font
        current -= 1
    return _font(16, bold)


def _text(draw: ImageDraw.ImageDraw, xy, value: str, size: int, fill=INK, bold=False, anchor=None):
    draw.text(xy, value, font=_font(size, bold), fill=fill, anchor=anchor)


def _fit_text(draw: ImageDraw.ImageDraw, xy, value: str, max_width: int, size: int, fill=INK, bold=False):
    draw.text(xy, value, font=_font_for(value, max_width, size, bold), fill=fill)


def _rounded(draw: ImageDraw.ImageDraw, box, fill, outline=None, radius=18, width=2):
    draw.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def _shadow_box(image: Image.Image, box, fill=WHITE, outline=LINE, radius=22, shadow="#B9C8D5"):
    x1, y1, x2, y2 = box
    layer = Image.new("RGBA", image.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(layer)
    sd.rounded_rectangle((x1, y1 + 12, x2, y2 + 12), radius=radius, fill=shadow + "48")
    image.alpha_composite(layer.filter(ImageFilter.GaussianBlur(12)))
    _rounded(ImageDraw.Draw(image), box, fill, outline, radius, 2)


def _image_fit(path: Path, size: tuple[int, int], brightness=1.0, contrast=1.0):
    if not path.exists():
        return Image.new("RGB", size, "#DDE7EF")
    with Image.open(path) as source:
        image = ImageOps.fit(source.convert("RGB"), size, method=Image.Resampling.LANCZOS)
    if brightness != 1.0:
        image = ImageEnhance.Brightness(image).enhance(brightness)
    if contrast != 1.0:
        image = ImageEnhance.Contrast(image).enhance(contrast)
    return image


def _paste_round(canvas: Image.Image, path: Path, box, radius=22, outline=WHITE, brightness=1.0, contrast=1.0):
    x1, y1, x2, y2 = box
    size = (x2 - x1, y2 - y1)
    thumb = _image_fit(path, size, brightness, contrast)
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size[0] - 1, size[1] - 1), radius=radius, fill=255)
    canvas.paste(thumb, (x1, y1), mask)
    ImageDraw.Draw(canvas).rounded_rectangle(box, radius=radius, outline=outline, width=3)


def _header(image: Image.Image, title: str, subtitle: str, tag: str):
    draw = ImageDraw.Draw(image)
    draw.rectangle((0, 0, image.width, 236), fill=NAVY)
    _text(draw, (112, 54), title, 66, WHITE, True)
    _text(draw, (116, 144), subtitle, 30, "#B8D3E5")
    _rounded(draw, (image.width - 555, 65, image.width - 112, 135), "#173C5F", "#55BDD6", 15, 2)
    _fit_text(draw, (image.width - 522, 86), tag, 370, 24, "#D9F8FF", True)
    return draw


def _footer(draw: ImageDraw.ImageDraw, text: str, y: int):
    draw.line((112, y - 26, 2888, y - 26), fill=LINE, width=2)
    _fit_text(draw, (112, y), text, 2700, 23, MUTED)


def _chip(draw: ImageDraw.ImageDraw, xy, label: str, fill, text_fill=WHITE, outline=None, size=22, pad_x=28):
    x, y = xy
    font = _font(size, True)
    box = font.getbbox(label)
    w = box[2] - box[0] + pad_x * 2
    h = box[3] - box[1] + 22
    _rounded(draw, (x, y, x + w, y + h), fill, outline or fill, 13, 2)
    draw.text((x + pad_x, y + 11), label, font=font, fill=text_fill)
    return x + w


def _arrow(draw: ImageDraw.ImageDraw, start, end, fill=CYAN, width=7):
    draw.line([start, end], fill=fill, width=width)
    dx = end[0] - start[0]
    dy = end[1] - start[1]
    length = max((dx * dx + dy * dy) ** 0.5, 1.0)
    ux, uy = dx / length, dy / length
    px, py = -uy, ux
    tip = end
    left = (tip[0] - ux * 24 + px * 13, tip[1] - uy * 24 + py * 13)
    right = (tip[0] - ux * 24 - px * 13, tip[1] - uy * 24 - py * 13)
    draw.polygon([tip, left, right], fill=fill)


def _dot(draw: ImageDraw.ImageDraw, xy, fill, radius=10, outline=WHITE):
    x, y = xy
    draw.ellipse((x - radius, y - radius, x + radius, y + radius), fill=fill, outline=outline, width=2)


def create_concept_light():
    """A white-page cover candidate with a calm, editorial evidence rail."""
    width, height = 3000, 1688
    image = Image.new("RGBA", (width, height), PAPER)
    draw = _header(
        image,
        "ChemVR · 沉浸式化学实验教学空间",
        "目标体验主视觉 / 场景概念与证据边界",
        "CONCEPT / 设计资产 · v4",
    )
    _chip(draw, (112, 270), "设计资产", AMBER)
    _chip(draw, (304, 270), "不替代运行证据", NAVY)

    # Keep the generated scene as a visual cue, but crop out the character and
    # avoid implying that it is a captured classroom or headset scene.
    _shadow_box(image, (112, 362, 1785, 1404), WHITE, "#C4D7E4", 28)
    scene = _image_fit(SOURCE_CONCEPT, (1620, 850), brightness=0.96, contrast=1.04)
    # The source has the person on the far right; a left-weighted crop keeps
    # apparatus and displays while removing the character from the formal cover.
    with Image.open(SOURCE_CONCEPT) as source:
        left_crop = source.convert("RGB").crop((0, 0, 1530, source.height))
    scene = ImageOps.fit(left_crop, (1620, 850), method=Image.Resampling.LANCZOS, centering=(0.44, 0.5))
    scene = ImageEnhance.Color(scene).enhance(0.78)
    scene = ImageEnhance.Contrast(scene).enhance(1.05)
    scene = ImageEnhance.Sharpness(scene).enhance(1.08)
    mask = Image.new("L", scene.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, scene.width - 1, scene.height - 1), radius=22, fill=255)
    image.paste(scene, (148, 406), mask)
    ImageDraw.Draw(image).rounded_rectangle((148, 406, 1768, 1256), radius=22, outline="#C4D7E4", width=3)
    _rounded(draw, (148, 1177, 1768, 1278), NAVY, NAVY, 0, 0)
    _text(draw, (190, 1196), "IMMERSIVE LAB / 场景概念图", 27, WHITE, True)
    _text(draw, (190, 1236), "空间氛围、器材陈列与交互目标的视觉方向", 22, "#B8D3E5")
    _chip(draw, (184, 1320), "目标体验框架", BLUE, size=22)
    _text(draw, (184, 1380), "器材空间 · 操作语义 · 可追溯证据", 27, NAVY, True)

    # Clean white evidence rail, deliberately more like a research brief than
    # a promotional poster.
    _shadow_box(image, (1860, 362, 2888, 1404), WHITE, "#C6D8E4", 28)
    _text(draw, (1940, 438), "目标体验框架", 40, NAVY, True)
    _text(draw, (1940, 505), "把沉浸感落到可观察、可记录、可复盘", 25, MUTED)
    draw.line((1940, 570, 2808, 570), fill="#B7CBD8", width=3)
    pillars = [
        ("01", "沉浸式操作", "器材定位 · 抓取 · 倾倒 · 观察", BLUE),
        ("02", "AI安全干预", "危险分级 · 原因解释 · 后果模拟", TEAL),
        ("03", "教师端回流", "风险时间线 · 成绩 · 过程评价", AMBER),
    ]
    y = 645
    for num, title, body, accent in pillars:
        _dot(draw, (1988, y + 32), accent, 28)
        _text(draw, (1988, y + 32), num, 20, WHITE, True, "mm")
        _text(draw, (2050, y), title, 31, NAVY, True)
        _fit_text(draw, (2050, y + 52), body, 720, 23, INK)
        y += 164
    draw.line((1940, 1138, 2808, 1138), fill="#B7CBD8", width=3)
    _text(draw, (1940, 1184), "使用口径", 29, NAVY, True)
    _text(draw, (1940, 1245), "用于封面、章节页和答辩背景。", 23, INK)
    _text(draw, (1940, 1292), "不替代本机运行截图、接口快照、", 23, MUTED)
    _text(draw, (1940, 1334), "Unity捕获帧或Quest/PICO真机验收。", 23, MUTED)

    _footer(draw, "ChemVR 2026 Q3 · 视觉资产候选 · 本图为目标体验设计资产，不代表已完成真机验收或真实课堂实测", 1618)
    image.convert("RGB").save(OUT / "ChemVR_概念主视觉-v4-light.png", format="PNG", optimize=True)


def create_concept_dark():
    """A restrained dark alternative for a title page or presentation cover."""
    width, height = 3000, 1688
    with Image.open(SOURCE_CONCEPT) as source:
        source = source.convert("RGB")
        left_crop = source.crop((0, 0, 1530, source.height))
    scene = ImageOps.fit(left_crop, (3000, 1688), method=Image.Resampling.LANCZOS, centering=(0.38, 0.5))
    scene = ImageEnhance.Color(scene).enhance(0.70)
    scene = ImageEnhance.Contrast(scene).enhance(1.08)
    canvas = scene.convert("RGBA")
    overlay = Image.new("RGBA", canvas.size, (8, 25, 44, 0))
    od = ImageDraw.Draw(overlay)
    for x in range(width):
        alpha = int(22 + 180 * max(0.0, min(1.0, (x - 1200) / 1800)))
        od.line((x, 0, x, height), fill=(7, 22, 40, alpha), width=1)
    od.rectangle((0, 0, width, 250), fill=(6, 20, 37, 170))
    od.rectangle((0, 1450, width, height), fill=(6, 20, 37, 205))
    canvas = Image.alpha_composite(canvas, overlay)
    draw = ImageDraw.Draw(canvas)
    _text(draw, (136, 80), "ChemVR  |  沉浸式化学实验教学空间", 66, WHITE, True)
    _text(draw, (140, 164), "目标体验概念图 · 实验室场景语境 · 可追溯学习证据", 30, "#B7E6F4")
    _chip(draw, (140, 310), "CONCEPT / 设计资产", "#082B45", "#FFD078", "#FFD078", 24)
    _rounded(draw, (1860, 330, 2860, 1275), "#061D33D9", "#78D4E7", 30, 3)
    _text(draw, (1960, 430), "TARGET EXPERIENCE", 31, WHITE, True)
    _text(draw, (1960, 490), "目标体验框架", 31, "#6DE2EF", True)
    draw.line((1960, 560, 2760, 560), fill="#79D3E5", width=3)
    for i, (title, body, color) in enumerate(
        [
            ("沉浸式操作", "器材定位 · 抓取 · 倾倒 · 观察", "#42A7E4"),
            ("AI安全干预", "危险分级 · 原因解释 · 后果模拟", "#56D5C0"),
            ("教师端回流", "风险时间线 · 成绩 · 过程评价", "#FFD078"),
        ]
    ):
        y = 640 + i * 178
        _dot(draw, (1996, y + 26), color, 26, outline=color)
        _text(draw, (1996, y + 26), f"0{i + 1}", 18, "#082139", True, "mm")
        _text(draw, (2060, y), title, 31, WHITE, True)
        _fit_text(draw, (2060, y + 54), body, 700, 23, "#C8DCE9")
    draw.line((1960, 1160, 2760, 1160), fill="#79D3E5", width=3)
    _text(draw, (1960, 1208), "设计资产用途", 27, WHITE, True)
    _text(draw, (1960, 1256), "用于封面、章节页和答辩背景。", 22, "#C8DCE9")
    _text(draw, (1960, 1296), "不替代运行截图、接口快照或真机验收。", 22, "#C8DCE9")
    _text(draw, (140, 1530), "ChemVR 2026 Q3  ·  视觉资产候选  ·  本图用于说明目标体验，不代表已完成真机验收", 23, "#D1E1EB")
    canvas.convert("RGB").save(OUT / "ChemVR_概念主视觉-v4-dark.png", format="PNG", optimize=True)


def create_architecture():
    width, height = 3000, 1688
    image = Image.new("RGBA", (width, height), PAPER)
    draw = _header(
        image,
        "ChemVR · 可追溯系统架构",
        "从动作事件到 AI 安全干预，再到教师端学习证据",
        "ARCHITECTURE / 架构设计 · v4",
    )
    _chip(draw, (112, 270), "设计资产", AMBER)
    _chip(draw, (315, 270), "链路可复核", TEAL)

    columns = [
        (112, 410, 628, 960, PALE_BLUE, BLUE, "01 体验层", ["Quest / PICO", "Unity XR实验室", "抓取 · 倾倒 · 搅拌"], "现场设备待验收"),
        (672, 410, 1188, 960, PALE_TEAL, TEAL, "02 交互层", ["状态机与步骤", "空间UI / 反馈特效", "动作事件与回放"], "工程链路已形成"),
        (1232, 410, 1748, 960, PALE_PURPLE, PURPLE, "03 智能安全层", ["危险等级与原因", "二次确认 / 降级", "本地知识库问答"], "规则与接口已形成"),
        (1792, 410, 2308, 960, PALE_AMBER, AMBER, "04 业务证据层", ["REST / SSE / runId", "风险、成绩、日志", "Capture Probe归档"], "localhost已验证"),
        (2352, 410, 2888, 960, PALE_RED, RED, "05 教师端", ["实时大屏", "风险时间线", "学生报告与复盘"], "页面本机已验证"),
    ]
    for idx in range(len(columns) - 1):
        _arrow(draw, (columns[idx][2] + 16, 675), (columns[idx + 1][0] - 16, 675), CYAN if idx < 2 else AMBER, 8)
    for x1, y1, x2, y2, fill, accent, title, rows, status in columns:
        _shadow_box(image, (x1, y1, x2, y2), fill, accent + "AA", 24)
        _text(draw, (x1 + 34, y1 + 36), title, 31, NAVY, True)
        draw.line((x1 + 34, y1 + 112, x2 - 34, y1 + 112), fill=accent + "88", width=3)
        yy = y1 + 164
        for row in rows:
            _dot(draw, (x1 + 48, yy + 16), accent, 8, outline=accent)
            _fit_text(draw, (x1 + 78, yy), row, x2 - x1 - 108, 25, INK)
            yy += 92
        _chip(draw, (x1 + 34, y2 - 78), status, accent, WHITE, size=21, pad_x=23)

    _rounded(draw, (112, 1040, 2888, 1196), NAVY, NAVY, 20, 0)
    _text(draw, (160, 1075), "EVENT BUS / 结构化实验事件", 30, "#B9D9EA", True)
    labels = ["action", "risk", "decision", "qa", "score", "snapshot"]
    x = 920
    for label in labels:
        _chip(draw, (x, 1070), label, "#173E5F", "#D9F6FF", "#51BDD5", 21, 22)
        x += 265
    _text(draw, (160, 1135), "同一 runId 串起学生动作、风险解释、选择、问答、成绩与教师端快照。", 25, WHITE)

    _text(draw, (112, 1263), "状态口径", 32, NAVY, True)
    statuses = [
        (112, 1322, 1010, 1482, PALE_TEAL, TEAL, "本机已验证", "Unity Windows · localhost · API · Capture Probe", "可复现输出"),
        (1050, 1322, 1948, 1482, PALE_BLUE, BLUE, "工程可复核", "XRI脚本 · REST/SSE · 离线知识库 · 降级分支", "需目标环境联调"),
        (1988, 1322, 2888, 1482, PALE_RED, RED, "待现场验收", "Quest/PICO · 权限 · 局域网 · 真实课堂样本", "不由概念图替代"),
    ]
    for x1, y1, x2, y2, fill, accent, title, body, tail in statuses:
        _shadow_box(image, (x1, y1, x2, y2), fill, accent + "99", 18)
        _text(draw, (x1 + 28, y1 + 25), title, 27, accent, True)
        _fit_text(draw, (x1 + 28, y1 + 74), body, x2 - x1 - 56, 22, INK)
        _text(draw, (x1 + 28, y2 - 38), tail, 20, MUTED)

    _footer(draw, "图例：彩色卡片表示模块边界；状态口径用于防止把设计目标误读为本机或真机实测。", 1618)
    image.convert("RGB").save(OUT / "VR技术架构图-v4.png", format="PNG", optimize=True)


def _arc_arrow(draw: ImageDraw.ImageDraw, bbox, start: float, end: float, fill, width=10):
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
    left = (tip[0] - tangent[0] * 28 + px * 15, tip[1] - tangent[1] * 28 + py * 15)
    right = (tip[0] - tangent[0] * 28 - px * 15, tip[1] - tangent[1] * 28 - py * 15)
    draw.polygon([tip, left, right], fill=fill)


def create_interaction():
    width, height = 3000, 1688
    image = Image.new("RGBA", (width, height), PAPER)
    draw = _header(
        image,
        "ChemVR · VR 交互闭环",
        "动作、风险、反馈和学习证据形成可回放回路",
        "INTERACTION / 目标体验 · v4",
    )
    _chip(draw, (112, 270), "目标体验", BLUE)
    _chip(draw, (318, 270), "结构化事件", TEAL)

    _shadow_box(image, (1150, 655, 1850, 1065), NAVY, CYAN, 38)
    _text(draw, (1500, 760), "可追溯", 50, "#63E2E9", True, "mm")
    _text(draw, (1500, 835), "学习证据", 52, WHITE, True, "mm")
    _text(draw, (1500, 920), "runId · risk · decision", 25, "#B8D3E5", False, "mm")
    _text(draw, (1500, 968), "score · qa · snapshot", 25, "#B8D3E5", False, "mm")

    cards = [
        (1000, 390, 1350, 600, BLUE, PALE_BLUE, "01 真实动作", "抓取 · 倾倒 · 搅拌", "输入"),
        (1650, 390, 2000, 600, TEAL, PALE_TEAL, "02 状态识别", "步骤 · 器材 · 危险", "感知"),
        (2170, 650, 2520, 860, PURPLE, PALE_PURPLE, "03 AI干预", "提示 · 二次确认 · 降级", "智能"),
        (2170, 980, 2520, 1190, RED, PALE_RED, "04 学生决策", "取消 · 修正 · 观察", "选择"),
        (1000, 1260, 1350, 1470, AMBER, PALE_AMBER, "05 后果与问答", "VFX · 温度 · AI", "反馈"),
        (480, 980, 830, 1190, CYAN, PALE_CYAN, "06 教师复盘", "日志 · 成绩 · 时间线", "输出"),
    ]
    ring = (790, 300, 2210, 1540)
    for start, end, accent in [
        (218, 268, BLUE),
        (268, 320, TEAL),
        (320, 375, PURPLE),
        (375, 430, RED),
        (430, 490, AMBER),
        (490, 542, CYAN),
    ]:
        _arc_arrow(draw, ring, start, end, accent, 10)
    for x1, y1, x2, y2, accent, fill, title, body, tag in cards:
        _shadow_box(image, (x1, y1, x2, y2), fill, accent + "AA", 22)
        _text(draw, (x1 + 30, y1 + 30), title, 29, accent, True)
        _fit_text(draw, (x1 + 30, y1 + 104), body, x2 - x1 - 60, 24, INK)
        _chip(draw, (x1 + 30, y2 - 70), tag, accent, WHITE, size=21, pad_x=22)

    _shadow_box(image, (112, 390, 392, 1280), WHITE, LINE, 18)
    _text(draw, (152, 438), "事件字段", 30, NAVY, True)
    fields = ["action", "riskLevel", "reason", "decision", "qaTopic", "score", "timestamp"]
    yy = 530
    for field in fields:
        _chip(draw, (152, yy), field, "#EFF5F9", NAVY, "#C6D6E2", 21, 23)
        yy += 92
    _text(draw, (152, 1195), "每个阶段都可写入日志", 22, MUTED)

    _footer(draw, "证据边界：本图表达目标交互逻辑；阶段截图、接口响应和 manifest 才是当前工程状态的复核依据。", 1618)
    image.convert("RGB").save(OUT / "VR交互闭环图-v4.png", format="PNG", optimize=True)


def create_evidence_map():
    width, height = 3000, 1688
    image = Image.new("RGBA", (width, height), PAPER)
    draw = _header(
        image,
        "ChemVR · 证据边界地图",
        "把概念目标、本机运行输出与现场验收边界放在同一张图上",
        "EVIDENCE MAP / 证据口径 · v4",
    )
    _chip(draw, (112, 270), "本机证据优先", TEAL)
    _chip(draw, (330, 270), "现场边界清晰", RED)

    cols = [
        (112, 410, 790, "A 设计目标", BLUE, PALE_BLUE),
        (830, 410, 1508, "B 本机已验证", TEAL, PALE_TEAL),
        (1548, 410, 2226, "C 工程可复核", PURPLE, PALE_PURPLE),
        (2266, 410, 2888, "D 待现场验收", RED, PALE_RED),
    ]
    for x1, y1, x2, title, accent, fill in cols:
        _shadow_box(image, (x1, y1, x2, 1370), WHITE, LINE, 22)
        draw.rectangle((x1, y1, x2, y1 + 95), fill=accent)
        _text(draw, (x1 + 30, y1 + 28), title, 31, WHITE, True)
        _chip(draw, (x1 + 30, y1 + 122), "STATUS", fill, accent, accent + "99", 21, 22)

    _paste_round(image, SOURCE_CONCEPT, (142, 650, 760, 1000), 16, "#D6E6EE", 0.90, 1.03)
    _text(draw, (142, 1037), "场景概念图", 28, NAVY, True)
    _text(draw, (142, 1088), "空间氛围、器材陈列、", 23, INK)
    _text(draw, (142, 1127), "交互目标与视觉方向", 23, INK)
    _chip(draw, (142, 1200), "设计资产", AMBER, size=21, pad_x=22)

    local_images = [
        (Q3 / "本机运行-数字大屏-实时.png", "教师端数字大屏"),
        (Q3 / "本机运行-教师端数据总览-实时.png", "localhost 数据总览"),
    ]
    for i, (path, label) in enumerate(local_images):
        y1 = 650 + i * 300
        _paste_round(image, path, (868, y1, 1470, y1 + 220), 14, "#B9DCCF", 0.94, 1.01)
        _text(draw, (868, y1 + 246), label, 25, INK, True)
    _chip(draw, (868, 1200), "本机截图 / 可复现", TEAL, size=21, pad_x=22)

    _paste_round(image, Q3 / "本机运行-系统健康卡片.png", (1586, 650, 2188, 890), 14, "#D1C9ED", 0.96, 1.02)
    _text(draw, (1586, 928), "系统健康与离线状态", 25, INK, True)
    c_items = ["接口响应 / HTTP 200", "Capture Probe / manifest", "Unity阶段 PNG / MP4", "源码片段 / 自动校验"]
    yy = 1010
    for item in c_items:
        _dot(draw, (1606, yy + 13), PURPLE, 8, outline=PURPLE)
        _fit_text(draw, (1633, yy), item, 500, 23, INK)
        yy += 64
    _chip(draw, (1586, 1274), "代码 + 接口 + 清单", PURPLE, size=21, pad_x=22)

    _rounded(draw, (2300, 650, 2856, 1000), "#FFF7F6", "#E2B3B0", 18, 2)
    _text(draw, (2340, 692), "需补齐的现场证据", 29, RED, True)
    pending = ["Quest / PICO 真机安装", "手柄、裸手、传送与触觉", "麦克风 / 摄像头权限", "局域网与真实课堂样本"]
    yy = 790
    for item in pending:
        _dot(draw, (2350, yy + 13), RED, 8, outline=RED)
        _fit_text(draw, (2380, yy), item, 440, 21, INK)
        yy += 56
    _chip(draw, (2300, 1050), "待现场验收", RED, size=21, pad_x=22)
    _text(draw, (2300, 1160), "不以概念图或演示数据替代", 22, MUTED)
    _text(draw, (2300, 1204), "需以设备记录、权限截图、", 22, MUTED)
    _text(draw, (2300, 1248), "录屏和匿名原始数据闭环", 22, MUTED)

    _text(draw, (112, 1455), "材料阅读顺序", 25, NAVY, True)
    steps = [("看目标", BLUE), ("查本机", TEAL), ("核工程", PURPLE), ("做验收", RED)]
    x = 360
    for idx, (label, accent) in enumerate(steps):
        x2 = _chip(draw, (x, 1443), label, accent, WHITE, size=21, pad_x=24)
        if idx < len(steps) - 1:
            _arrow(draw, (x2 + 20, 1475), (x2 + 84, 1475), "#8DA5B7", 4)
        x = x2 + 96

    _footer(draw, "口径说明：彩色状态标签对应报告中的设计资产、本机证据、工程证据和现场验收四类材料。", 1618)
    image.convert("RGB").save(OUT / "VR本机运行证据总览-v4.png", format="PNG", optimize=True)


def write_audit():
    audit = """# ChemVR v4 视觉候选审查说明

## 这轮优化解决的问题

1. **A4 可读性**：全部候选统一到 3000×1688，正文卡片字号上调，减少每张图的长句与拥挤字段；按正式报告 17 cm 宽放置时，标题、状态标签和主体文字仍有足够像素余量。
2. **申报材料质感**：架构图、交互图和证据地图统一为纸张底、深蓝标题带、细边框、轻阴影和少量高辨识色标，避免“深色科技海报”压过正文。
3. **概念图边界**：概念主视觉保留场景氛围，但明确使用 `设计资产`、`目标体验` 和“不替代运行证据”口径；不把人物、头显、课堂效果或真机状态写成已完成。
4. **证据口径一致**：所有图使用相同四类状态：`设计资产`、`本机已验证`、`工程可复核`、`待现场验收`。
5. **快速扫读**：每张图顶部先给“这张图是什么”，中段只保留三至六个高价值节点，底部用一条边界说明收束。

## 推荐顺序

| 位置 | 推荐资产 | 理由 |
|---|---|---|
| 正式报告封面 / 导航页 | `ChemVR_概念主视觉-v4-light.png` | 白底、研究档案风格，正文衔接自然；不把概念场景误读成运行截图 |
| 答辩封面 / 深色章节页 | `ChemVR_概念主视觉-v4-dark.png` | 保留沉浸感，但信息轨明确，适合作为备用封面 |
| 概念 + 本机证据串联页 | `ChemVR_概念主视觉-v4-evidence-linked.png` | 同屏呈现目标体验、Unity五阶段、localhost和Capture Probe；适合导航页，不建议替代正文概念图 |
| 正文架构页 | `VR技术架构图-v4.png` | 五层链路和状态口径清楚，正文文字更大 |
| 正文交互页 | `VR交互闭环图-v4.png` | 六阶段闭环与事件字段分离，循环方向更易读 |
| 导航 / 证据口径页 | `VR本机运行证据总览-v4.png` | 真实本机缩略图与现场验收边界同屏，可信度高 |

## 使用边界

这些文件是独立的 v4 候选，不会自动改变正式报告或提交包。概念图仍属于设计资产；本机截图可证明当前 Windows/localhost 输出，但不能替代 Quest/PICO 真机、权限、局域网或真实课堂验收。
"""
    (OUT / "VISUAL_AUDIT_v4.md").write_text(audit, encoding="utf-8")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    create_concept_light()
    create_concept_dark()
    create_architecture()
    create_interaction()
    create_evidence_map()
    write_audit()
    print(f"generated {OUT}")


if __name__ == "__main__":
    main()
