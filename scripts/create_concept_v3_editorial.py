from __future__ import annotations

from pathlib import Path

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont, ImageOps


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "docs" / "VR实验室概念图.png"
OUT = ROOT / "outputs" / "quarterly_report_2026_q3" / "visual_v3_candidates"
OUT.mkdir(parents=True, exist_ok=True)
TARGET = OUT / "chemvr-concept-v3-editorial.png"


FONT = Path("C:/Windows/Fonts/Noto Sans SC (TrueType).otf")
FONT_BOLD = Path("C:/Windows/Fonts/Noto Sans SC Bold (TrueType).otf")


def f(size: int, bold: bool = False):
    path = FONT_BOLD if bold else FONT
    return ImageFont.truetype(str(path), size)


def rounded(draw, box, radius, fill, outline=None, width=1):
    draw.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def main():
    if not SOURCE.exists():
        raise FileNotFoundError(SOURCE)

    # Use the laboratory portion of the supplied concept scene and keep the
    # character out of the formal report visual; the image remains explicitly
    # labeled as a target-experience design asset.
    with Image.open(SOURCE) as src:
        source = src.convert("RGB")
    crop = source.crop((0, 0, 1600, source.height))
    crop = ImageOps.fit(crop, (1920, 1080), method=Image.Resampling.LANCZOS)
    crop = ImageEnhance.Color(crop).enhance(0.82)
    crop = ImageEnhance.Contrast(crop).enhance(1.04)
    crop = ImageEnhance.Sharpness(crop).enhance(1.12)

    canvas = crop.convert("RGBA")
    # Deep blue editorial overlay preserves the lab detail while creating
    # stable contrast for report-grade title text.
    overlay = Image.new("RGBA", canvas.size, (5, 18, 39, 0))
    od = ImageDraw.Draw(overlay)
    for x in range(canvas.width):
        t = max(0.0, min(1.0, (x - 780) / 1140))
        alpha = int(18 + 190 * t)
        od.line((x, 0, x, canvas.height), fill=(4, 18, 38, alpha))
    od.rectangle((0, 0, canvas.width, 115), fill=(4, 15, 32, 150))
    od.rectangle((0, 948, canvas.width, canvas.height), fill=(4, 15, 32, 205))
    canvas = Image.alpha_composite(canvas, overlay)

    # Fine grid on the information panel keeps the visual language connected
    # to the architecture and evidence boards without covering the scene.
    grid = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(grid)
    for x in range(960, canvas.width, 54):
        gd.line((x, 115, x, 948), fill=(99, 185, 219, 34), width=1)
    for y in range(145, 948, 54):
        gd.line((960, y, canvas.width, y), fill=(99, 185, 219, 30), width=1)
    canvas = Image.alpha_composite(canvas, grid)

    d = ImageDraw.Draw(canvas)
    white = (246, 251, 255, 255)
    cyan = (130, 226, 242, 255)
    amber = (255, 201, 112, 255)
    muted = (206, 223, 236, 240)
    teal = (83, 224, 203, 255)

    d.text((82, 45), "ChemVR  |  沉浸式化学实验教学空间", font=f(46, True), fill=white)
    d.text((84, 101), "目标体验概念图  ·  实验室场景语境  ·  可追溯学习证据", font=f(24), fill=cyan)
    rounded(d, (82, 170, 300, 216), 10, fill=(7, 28, 48, 210), outline=amber, width=2)
    d.text((98, 182), "CONCEPT / 概念资产", font=f(17, True), fill=amber)

    # Right-side information rail.
    rounded(d, (1110, 164, 1835, 872), 24, fill=(5, 24, 43, 224), outline=(117, 215, 237, 170), width=2)
    d.text((1170, 230), "TARGET EXPERIENCE", font=f(25, True), fill=white)
    d.text((1170, 273), "目标体验框架", font=f(24, True), fill=cyan)
    d.line((1170, 325, 1775, 325), fill=(114, 191, 220, 120), width=2)

    sections = [
        ("01", "沉浸式操作", "器材定位 · 抓取 · 倾倒 · 观察", (66, 172, 229, 255)),
        ("02", "AI安全干预", "危险分级 · 原因解释 · 后果模拟", teal),
        ("03", "教师端回流", "风险时间线 · 成绩 · 过程评价", amber),
    ]
    y = 365
    for num, title, body, color in sections:
        d.ellipse((1170, y, 1222, y + 52), fill=color)
        d.text((1196, y + 26), num, font=f(16, True), fill=(5, 20, 35, 255), anchor="mm")
        d.text((1250, y + 2), title, font=f(24, True), fill=white)
        d.text((1250, y + 38), body, font=f(18), fill=muted)
        y += 118

    d.line((1170, 705, 1775, 705), fill=(114, 191, 220, 120), width=2)
    d.text((1170, 718), "设计资产用途", font=f(20, True), fill=white)
    d.multiline_text(
        (1170, 755),
        "用于封面、章节页和答辩背景。\n不替代本机运行截图、接口快照、\nUnity捕获帧或Quest/PICO真机验收。",
        font=f(18),
        fill=muted,
        spacing=10,
    )

    d.text((84, 981), "ChemVR 2026 Q3  ·  视觉资产候选  ·  本图用于说明目标体验，不代表已完成真机验收", font=f(18), fill=muted)
    canvas.convert("RGB").save(TARGET, format="PNG", optimize=True)
    print(TARGET)


if __name__ == "__main__":
    main()
