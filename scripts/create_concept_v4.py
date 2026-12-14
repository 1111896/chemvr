from __future__ import annotations

"""Create a report-grade ChemVR concept board candidate.

The image is a design asset, not a runtime claim. It deliberately combines a
restrained laboratory scene with small, labeled runtime thumbnails so a reader
can understand the relationship between target experience and current
engineering evidence without confusing the two.
"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont, ImageOps


ROOT = Path(__file__).resolve().parents[1]
Q3 = ROOT / "outputs" / "quarterly_report_2026_q3"
OUT = Q3 / "visual_v4_candidates"
OUT.mkdir(parents=True, exist_ok=True)

SOURCE = ROOT / "docs" / "VR实验室概念图.png"
UNITY = Q3 / "VR展示程序本机运行截图.png"
DASHBOARD = Q3 / "本机运行-教师端数据总览-实时.png"
PROBE = Q3 / "本机运行-捕获探针遥测.png"
TARGET = OUT / "ChemVR_概念主视觉-v4-evidence-linked.png"

FONT = Path("C:/Windows/Fonts/Noto Sans SC (TrueType).otf")
FONT_BOLD = Path("C:/Windows/Fonts/Noto Sans SC Bold (TrueType).otf")

NAVY = (10, 31, 58, 255)
INK = (20, 43, 67, 255)
MUTED = (86, 108, 130, 255)
PAPER = (246, 249, 252, 255)
WHITE = (255, 255, 255, 255)
CYAN = (18, 155, 196, 255)
TEAL = (17, 148, 126, 255)
AMBER = (198, 119, 0, 255)
RED = (178, 71, 68, 255)
LINE = (211, 223, 234, 255)


def font(size: int, bold: bool = False):
    path = FONT_BOLD if bold else FONT
    return ImageFont.truetype(str(path), size)


def rounded(draw: ImageDraw.ImageDraw, box, radius, fill, outline=None, width=1):
    draw.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def fit_text(draw: ImageDraw.ImageDraw, xy, text: str, max_width: int, size: int, fill, bold=False):
    current = size
    while current >= 14:
        f = font(current, bold)
        if f.getbbox(text)[2] - f.getbbox(text)[0] <= max_width:
            draw.text(xy, text, font=f, fill=fill)
            return
        current -= 1
    draw.text(xy, text, font=font(14, bold), fill=fill)


def shadow_card(image: Image.Image, box, fill=WHITE, outline=LINE, radius=22):
    shadow = Image.new("RGBA", image.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    x1, y1, x2, y2 = box
    sd.rounded_rectangle((x1, y1 + 10, x2, y2 + 10), radius=radius, fill=(18, 41, 64, 42))
    shadow = shadow.filter(ImageFilter.GaussianBlur(12))
    image.alpha_composite(shadow)
    ImageDraw.Draw(image).rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=2)


def fit_image(path: Path, size: tuple[int, int], brightness=1.0, contrast=1.0):
    if not path.exists():
        return Image.new("RGB", size, "#D9E4EC")
    with Image.open(path) as src:
        result = ImageOps.fit(src.convert("RGB"), size, method=Image.Resampling.LANCZOS)
    result = ImageEnhance.Brightness(result).enhance(brightness)
    result = ImageEnhance.Contrast(result).enhance(contrast)
    return result


def fit_concept_scene(size: tuple[int, int]):
    """Use the laboratory portion only; keep the character-free crop formal."""
    with Image.open(SOURCE) as src:
        source = src.convert("RGB")
    crop_width = min(1600, source.width)
    crop = source.crop((0, 0, crop_width, source.height))
    result = ImageOps.fit(crop, size, method=Image.Resampling.LANCZOS)
    result = ImageEnhance.Brightness(result).enhance(0.92)
    result = ImageEnhance.Contrast(result).enhance(1.02)
    return result


def paste_round(canvas: Image.Image, path: Path, box, radius=18):
    x1, y1, x2, y2 = box
    size = (x2 - x1, y2 - y1)
    image = fit_image(path, size, 0.98, 1.03)
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size[0] - 1, size[1] - 1), radius=radius, fill=255)
    canvas.paste(image, (x1, y1), mask)
    ImageDraw.Draw(canvas).rounded_rectangle(box, radius=radius, outline=WHITE, width=2)


def chip(draw: ImageDraw.ImageDraw, x: int, y: int, label: str, fill, text_fill=WHITE):
    f = font(18, True)
    bbox = f.getbbox(label)
    width = bbox[2] - bbox[0] + 30
    height = bbox[3] - bbox[1] + 18
    rounded(draw, (x, y, x + width, y + height), 12, fill, fill, 1)
    draw.text((x + 15, y + 9), label, font=f, fill=text_fill)
    return x + width


def arrow(draw: ImageDraw.ImageDraw, x1, y1, x2, y2, color=CYAN):
    draw.line((x1, y1, x2, y2), fill=color, width=4)
    draw.polygon([(x2, y2), (x2 - 15, y2 - 8), (x2 - 15, y2 + 8)], fill=color)


def main():
    width, height = 2400, 1350
    canvas = Image.new("RGBA", (width, height), PAPER)
    draw = ImageDraw.Draw(canvas)

    # Header band.
    draw.rectangle((0, 0, width, 164), fill=NAVY)
    draw.text((88, 38), "ChemVR  ·  沉浸式化学实验教学空间", font=font(52, True), fill=WHITE)
    draw.text((92, 106), "目标体验设计资产  ·  本机证据链可追溯  ·  待现场验收项单独标注", font=font(23), fill=(184, 216, 233, 255))
    rounded(draw, (1935, 50, 2308, 108), 14, (23, 57, 89, 255), (89, 198, 220, 255), 2)
    fit_text(draw, (1970, 68), "CONCEPT BOARD / v4", 300, 21, (218, 247, 255, 255), True)

    # Main scene: use the no-character crop so the document reads as an
    # institutional technology concept rather than a character poster.
    shadow_card(canvas, (88, 224, 1395, 1006), WHITE, (188, 211, 226, 255), 26)
    scene = fit_concept_scene((1265, 722))
    scene = ImageEnhance.Color(scene).enhance(0.86)
    scene_layer = scene.convert("RGBA")
    overlay = Image.new("RGBA", scene_layer.size, (4, 20, 40, 0))
    od = ImageDraw.Draw(overlay)
    for x in range(scene_layer.width):
        alpha = int(14 + 105 * max(0, min(1, x / scene_layer.width)))
        od.line((x, 0, x, scene_layer.height), fill=(4, 20, 40, alpha))
    scene_layer = Image.alpha_composite(scene_layer, overlay)
    canvas.paste(scene_layer, (112, 250))
    draw.rounded_rectangle((112, 250, 1377, 972), radius=20, outline=(220, 236, 244, 255), width=2)
    draw.rectangle((112, 882, 1377, 972), fill=NAVY)
    draw.text((148, 900), "IMMERSIVE LAB / 场景概念图", font=font(26, True), fill=WHITE)
    draw.text((148, 938), "用于说明目标空间、器材语义和交互氛围，不替代运行截图", font=font(19), fill=(181, 214, 231, 255))
    chip(draw, 128, 266, "设计资产", AMBER)
    chip(draw, 260, 266, "目标体验", NAVY)

    # Right-hand experience and maturity rail.
    draw.text((1480, 238), "目标体验框架", font=font(36, True), fill=NAVY)
    draw.text((1482, 294), "把沉浸感转化为可观察、可记录、可复盘的教学证据", font=font(21), fill=MUTED)
    pillars = [
        (1480, 366, 2308, 510, (235, 246, 252, 255), CYAN, "01  沉浸式实验台", "空间定位 · 器材语义 · 步骤引导"),
        (1480, 532, 2308, 676, (231, 248, 244, 255), TEAL, "02  AI 安全导师", "风险分级 · 原因解释 · 后果模拟"),
        (1480, 698, 2308, 842, (255, 246, 226, 255), AMBER, "03  教师端证据", "事件日志 · 实时大屏 · 过程评价"),
    ]
    for x1, y1, x2, y2, fill, accent, title, body in pillars:
        shadow_card(canvas, (x1, y1, x2, y2), fill, (*accent[:3], 140), 18)
        draw.ellipse((x1 + 28, y1 + 28, x1 + 58, y1 + 58), fill=accent)
        draw.text((x1 + 82, y1 + 22), title, font=font(26, True), fill=NAVY)
        draw.text((x1 + 82, y1 + 76), body, font=font(21), fill=INK)
        draw.line((x1 + 82, y1 + 116, x2 - 30, y1 + 116), fill=(*accent[:3], 130), width=2)

    draw.text((1480, 896), "证据成熟度边界", font=font(27, True), fill=NAVY)
    maturity = [
        ("目标体验", AMBER, "设计资产"),
        ("本机已验证", TEAL, "截图 / 页面"),
        ("工程可复核", CYAN, "代码 / manifest"),
        ("待现场验收", RED, "Quest / PICO"),
    ]
    x = 1480
    for index, (label, color, status) in enumerate(maturity):
        rounded(draw, (x, 944, x + 182, 1012), 12, WHITE, (*color[:3], 180), 2)
        draw.ellipse((x + 18, 968, x + 34, 984), fill=color)
        fit_text(draw, (x + 48, 954), label, 120, 17, INK, True)
        fit_text(draw, (x + 48, 980), status, 120, 15, MUTED, False)
        if index < len(maturity) - 1:
            arrow(draw, x + 190, 978, x + 220, 978, (143, 169, 185, 255))
        x += 236

    # Evidence thumbnails. These are intentionally small and labeled as
    # runtime evidence, so they add credibility without being mistaken for
    # the conceptual scene itself.
    draw.text((88, 1054), "本机证据链缩略图", font=font(27, True), fill=NAVY)
    draw.text((88, 1098), "设计目标  →  本机运行  →  教师端回流  →  探针遥测", font=font(18), fill=MUTED)
    thumbs = [
        (UNITY, "Unity Windows / 五阶段", CYAN),
        (DASHBOARD, "教师端大屏 / localhost", TEAL),
        (PROBE, "Capture Probe / 运行遥测", AMBER),
    ]
    x = 690
    for path, label, accent in thumbs:
        paste_round(canvas, path, (x, 1052, x + 470, 1264), 14)
        draw.rectangle((x, 1216, x + 470, 1264), fill=NAVY)
        fit_text(draw, (x + 18, 1228), label, 420, 17, WHITE, True)
        x += 530

    draw.line((88, 1298, 2308, 1298), fill=LINE, width=2)
    draw.text(
        (88, 1310),
        "证据边界：本图为目标体验设计资产；缩略图为本机运行证据；真机权限、课堂效果与实证数据以现场验收归档为准。",
        font=font(17),
        fill=MUTED,
    )
    canvas.convert("RGB").save(TARGET, format="PNG", optimize=True)
    print(TARGET)


if __name__ == "__main__":
    main()
