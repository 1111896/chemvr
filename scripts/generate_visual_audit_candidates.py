from __future__ import annotations

import math
from pathlib import Path
from typing import Iterable

from PIL import Image, ImageDraw, ImageFont, ImageFilter


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "outputs" / "quarterly_report_2026_q3" / "visual_audit_candidates"
OUT.mkdir(parents=True, exist_ok=True)

FONT_REG = "C:\\Windows\\Fonts\\Noto Sans SC (TrueType).otf"
FONT_BOLD = "C:\\Windows\\Fonts\\Noto Sans SC Bold (TrueType).otf"


def font(size: int, bold: bool = False) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(FONT_BOLD if bold else FONT_REG, size)


def rounded(draw: ImageDraw.ImageDraw, box, radius, fill, outline=None, width=1):
    draw.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def text(draw, xy, value, size, fill=(240, 247, 255), bold=False, anchor=None):
    draw.text(xy, value, font=font(size, bold), fill=fill, anchor=anchor)


def multiline(draw, xy, lines: Iterable[str], size, fill=(190, 215, 235), spacing=8, bold=False):
    draw.multiline_text(xy, "\n".join(lines), font=font(size, bold), fill=fill, spacing=spacing)


def glow_line(base: Image.Image, points, fill, width=3, glow=16):
    layer = Image.new("RGBA", base.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.line(points, fill=fill + (90,), width=width + 10, joint="curve")
    layer = layer.filter(ImageFilter.GaussianBlur(glow))
    base.alpha_composite(layer)
    d = ImageDraw.Draw(base)
    d.line(points, fill=fill + (255,), width=width, joint="curve")


def grid_background(size, top=(5, 18, 39), bottom=(8, 35, 59), step=48):
    w, h = size
    im = Image.new("RGBA", size, top + (255,))
    px = im.load()
    for y in range(h):
        t = y / max(1, h - 1)
        c = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(3))
        for x in range(w):
            px[x, y] = c + (255,)
    d = ImageDraw.Draw(im)
    for x in range(0, w, step):
        d.line((x, 0, x, h), fill=(84, 142, 180, 25), width=1)
    for y in range(0, h, step):
        d.line((0, y, w, y), fill=(84, 142, 180, 25), width=1)
    return im


def badge(draw, box, label, color=(56, 211, 209), dark=(9, 27, 49)):
    rounded(draw, box, 10, fill=dark, outline=color, width=2)
    text(draw, (box[0] + 12, box[1] + 8), label, 18, fill=color, bold=True)


def flask(draw, center, scale=1.0, liquid=(47, 207, 223, 230), outline=(145, 226, 245, 220)):
    cx, cy = center
    neck_w = int(54 * scale)
    neck_h = int(145 * scale)
    body_w = int(220 * scale)
    body_h = int(190 * scale)
    x0 = cx - body_w // 2
    y0 = cy - body_h // 2
    y1 = cy + body_h // 2
    neck_x0 = cx - neck_w // 2
    neck_y0 = y0 - neck_h
    poly = [
        (neck_x0, neck_y0),
        (neck_x0 + neck_w, neck_y0),
        (neck_x0 + neck_w, y0 - int(10 * scale)),
        (cx + int(28 * scale), y0 + int(20 * scale)),
        (cx + body_w // 2, y0 + int(70 * scale)),
        (cx + body_w // 2 - int(8 * scale), y1),
        (cx - body_w // 2 + int(8 * scale), y1),
        (cx - body_w // 2, y0 + int(70 * scale)),
        (cx - int(28 * scale), y0 + int(20 * scale)),
        (neck_x0, y0 - int(10 * scale)),
    ]
    draw.polygon(poly, fill=(8, 55, 88, 130), outline=outline)
    liquid_y = y0 + int(body_h * 0.55)
    draw.polygon(
        [
            (cx - body_w // 2 + int(14 * scale), liquid_y),
            (cx + body_w // 2 - int(14 * scale), liquid_y),
            (cx + body_w // 2 - int(8 * scale), y1 - int(10 * scale)),
            (cx - body_w // 2 + int(8 * scale), y1 - int(10 * scale)),
        ],
        fill=liquid,
    )
    draw.arc((cx - body_w // 2 + int(20 * scale), liquid_y - int(8 * scale), cx + body_w // 2 - int(20 * scale), liquid_y + int(15 * scale)), 0, 180, fill=(195, 255, 255, 200), width=max(1, int(3 * scale)))
    draw.rounded_rectangle((neck_x0, neck_y0, neck_x0 + neck_w, neck_y0 + int(13 * scale)), radius=int(6 * scale), fill=(21, 96, 134, 190), outline=outline, width=max(1, int(3 * scale)))


def make_hero():
    w, h = 1920, 1080
    im = grid_background((w, h))
    d = ImageDraw.Draw(im)
    # horizon and floor grid
    d.rectangle((0, 620, w, h), fill=(5, 19, 34, 180))
    for i in range(9):
        y = 650 + i * 48
        d.line((0, y, w, y), fill=(78, 159, 194, 32), width=2)
    for x in range(-1000, 3000, 120):
        d.line((w // 2, 620, x, h), fill=(78, 159, 194, 25), width=2)
    # glass lab station
    rounded(d, (90, 420, 1110, 900), 28, fill=(10, 39, 64, 220), outline=(57, 183, 214, 150), width=3)
    rounded(d, (160, 475, 1040, 800), 18, fill=(11, 26, 43, 220), outline=(79, 178, 212, 80), width=2)
    # monitors
    for bx in (215, 625):
        rounded(d, (bx, 515, bx + 300, 690), 14, fill=(3, 18, 34, 255), outline=(50, 182, 225, 190), width=3)
        d.line((bx + 35, 625, bx + 150, 570, bx + 235, 610, bx + 275, 565), fill=(59, 220, 218, 210), width=4)
        for yy in (545, 570, 595):
            d.line((bx + 24, yy, bx + 90, yy), fill=(80, 144, 190, 100), width=3)
    # flasks
    flask(d, (340, 825), 0.78, liquid=(27, 183, 235, 235))
    flask(d, (565, 820), 0.60, liquid=(36, 220, 169, 230))
    flask(d, (800, 810), 0.68, liquid=(241, 166, 49, 230))
    # headset silhouette
    rounded(d, (1210, 290, 1640, 580), 88, fill=(9, 22, 39, 255), outline=(114, 222, 236, 255), width=8)
    rounded(d, (1270, 340, 1580, 520), 55, fill=(14, 62, 86, 220), outline=(57, 178, 216, 180), width=4)
    d.arc((1330, 380, 1520, 510), 180, 360, fill=(191, 249, 255, 255), width=8)
    d.rectangle((1165, 375, 1225, 495), fill=(11, 54, 85, 255), outline=(95, 214, 233, 255), width=4)
    d.rectangle((1625, 375, 1685, 495), fill=(11, 54, 85, 255), outline=(95, 214, 233, 255), width=4)
    # instructor display
    rounded(d, (1190, 680, 1790, 910), 20, fill=(8, 23, 39, 240), outline=(89, 175, 221, 180), width=3)
    d.rectangle((1230, 730, 1750, 830), fill=(12, 37, 58, 255), outline=(50, 141, 185, 150), width=2)
    for i, color in enumerate(((56, 211, 209), (104, 164, 255), (255, 178, 79))):
        d.line((1260, 800 - i * 14, 1360 + i * 100, 758 - i * 10), fill=color, width=4)
    for i in range(4):
        rounded(d, (1240 + i * 126, 850, 1338 + i * 126, 878), 8, fill=(15, 66, 90, 240), outline=(52, 182, 207, 150), width=1)
    # data connection
    glow_line(im, [(1120, 740), (1030, 640), (960, 570)], (63, 215, 217), 4, 18)
    glow_line(im, [(1660, 585), (1715, 635), (1715, 680)], (116, 177, 255), 4, 18)
    # title
    text(d, (92, 82), "ChemVR · 可信化学虚拟实验空间", 48, fill=(241, 248, 255), bold=True)
    text(d, (96, 145), "沉浸式操作 · AI安全干预 · 教师端可追溯", 26, fill=(156, 220, 240), bold=True)
    badge(d, (96, 220, 250, 266), "CONCEPT / 概念图", color=(255, 183, 78))
    badge(d, (265, 220, 488, 266), "EVIDENCE-LINKED", color=(75, 224, 203))
    text(d, (94, 985), "视觉资产候选：用于报告封面、章节页和答辩背景；不替代本机运行证据。", 22, fill=(171, 203, 221))
    im.convert("RGB").save(OUT / "chemvr-concept-v2.png", quality=95)


def make_architecture():
    w, h = 1920, 1080
    im = grid_background((w, h), top=(6, 17, 34), bottom=(11, 40, 63), step=56)
    d = ImageDraw.Draw(im)
    text(d, (86, 62), "ChemVR · 可信闭环架构", 48, fill=(244, 249, 255), bold=True)
    text(d, (90, 126), "从头显操作到 AI 安全干预，再到教师端学习证据", 25, fill=(159, 219, 240))
    badge(d, (90, 184, 290, 232), "CONCEPT ARCHITECTURE", color=(255, 183, 78))

    nodes = [
        ((90, 350, 430, 565), "01  沉浸式实验层", ["Quest / PICO", "手柄 · 裸手 · 射线", "抓取 · 倾倒 · 搅拌"], (21, 112, 177)),
        ((535, 350, 875, 565), "02  Unity交互层", ["场景状态机", "空间UI · 反馈特效", "任务进度与回放"], (20, 148, 130)),
        ((980, 350, 1320, 565), "03  AI安全层", ["危险等级判定", "二次确认 · 降级处理", "本地知识库问答"], (111, 74, 190)),
        ((1425, 350, 1765, 565), "04  教师端证据层", ["风险时间线", "成绩 · 操作日志", "数据导出与复盘"], (176, 73, 70)),
    ]
    for box, title, lines, color in nodes:
        rounded(d, box, 20, fill=color + (235,), outline=(228, 246, 255, 210), width=2)
        text(d, (box[0] + 24, box[1] + 26), title, 25, fill=(255, 255, 255), bold=True)
        multiline(d, (box[0] + 24, box[1] + 82), lines, 20, fill=(239, 248, 255), spacing=12)
    # arrows
    for a, b, c in [
        ((430, 458), (535, 458), (104, 212, 235)),
        ((875, 458), (980, 458), (104, 212, 235)),
        ((1320, 458), (1425, 458), (255, 178, 85)),
    ]:
        glow_line(im, [a, b], c, 5, 14)
        d.polygon([b, (b[0] - 18, b[1] - 11), (b[0] - 18, b[1] + 11)], fill=c + (255,))
    # support services row
    rounded(d, (220, 700, 1690, 900), 20, fill=(7, 24, 42, 235), outline=(72, 155, 190, 160), width=2)
    text(d, (265, 735), "支撑服务与证据出口", 25, fill=(244, 249, 255), bold=True)
    services = [
        ("Python辅助服务", "Vosk / OpenCV / 健康检查"),
        ("Spring Boot服务", "问答 / 成绩 / SSE / 日志"),
        ("Capture Probe", "场景阶段 / 事件 / 帧证据"),
        ("证据目录", "manifest / 截图 / 视频 / 报告"),
    ]
    for i, (title, body) in enumerate(services):
        x = 265 + i * 340
        rounded(d, (x, 790, x + 280, 870), 12, fill=(16, 53, 79, 240), outline=(70, 177, 203, 170), width=2)
        text(d, (x + 18, 806), title, 19, fill=(77, 224, 221), bold=True)
        text(d, (x + 18, 840), body, 15, fill=(206, 222, 234))
    text(d, (90, 985), "证据边界：本图为概念架构；真实运行证据以本机截图、接口快照、Unity捕获帧和视频为准。", 21, fill=(170, 202, 220))
    im.convert("RGB").save(OUT / "VR技术架构图-v2.png", quality=95)


def make_loop():
    w, h = 1920, 1080
    im = grid_background((w, h), top=(7, 19, 37), bottom=(15, 42, 57), step=64)
    d = ImageDraw.Draw(im)
    text(d, (88, 65), "ChemVR · VR交互闭环", 48, fill=(245, 250, 255), bold=True)
    text(d, (92, 128), "动作、风险、反馈和学习证据形成可追踪回路", 25, fill=(163, 220, 239))
    badge(d, (92, 184, 282, 232), "CONCEPT FLOW", color=(255, 183, 78))
    cx, cy = 960, 570
    radius = 325
    ring = [(cx + math.cos(math.radians(a)) * radius, cy + math.sin(math.radians(a)) * radius) for a in (210, 270, 330, 30, 90, 150)]
    items = [
        ("01", "真实动作", "抓取 · 倾倒 · 搅拌", (32, 113, 184)),
        ("02", "状态识别", "危险等级 · 物态变化", (45, 150, 133)),
        ("03", "AI干预", "提示 · 二次确认 · 降级", (115, 77, 190)),
        ("04", "后果模拟", "继续 / 取消 / 风险演示", (183, 79, 74)),
        ("05", "学情沉淀", "成绩 · 日志 · 时间线", (212, 137, 37)),
        ("06", "教师复盘", "报告 · 导出 · 追踪", (52, 136, 180)),
    ]
    for idx, ((x, y), (num, title, body, color)) in enumerate(zip(ring, items)):
        box = (int(x - 160), int(y - 72), int(x + 160), int(y + 72))
        rounded(d, box, 18, fill=color + (230,), outline=(229, 246, 255, 215), width=2)
        text(d, (box[0] + 18, box[1] + 16), num, 18, fill=(255, 229, 155), bold=True)
        text(d, (box[0] + 58, box[1] + 14), title, 24, fill=(255, 255, 255), bold=True)
        text(d, (box[0] + 20, box[1] + 54), body, 17, fill=(242, 249, 255))
    # central lens
    rounded(d, (cx - 162, cy - 92, cx + 162, cy + 92), 34, fill=(8, 29, 49, 245), outline=(95, 224, 224, 220), width=3)
    text(d, (cx, cy - 45), "可追踪", 30, fill=(90, 237, 224), bold=True, anchor="mm")
    text(d, (cx, cy + 4), "学习证据", 30, fill=(244, 250, 255), bold=True, anchor="mm")
    text(d, (cx, cy + 48), "traceable learning", 18, fill=(166, 207, 226), anchor="mm")
    # circular arrows
    for i in range(6):
        p0 = ring[i]
        p1 = ring[(i + 1) % 6]
        mid = ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2)
        glow_line(im, [p0, mid, p1], (78, 205, 224), 4, 12)
    text(d, (88, 986), "概念图用于表达目标闭环；运行状态、截图和指标以本机证据附件为准。", 21, fill=(171, 204, 221))
    im.convert("RGB").save(OUT / "VR交互闭环图-v2.png", quality=95)


def make_evidence_cover():
    w, h = 1920, 1080
    im = grid_background((w, h), top=(6, 18, 35), bottom=(14, 40, 61), step=48)
    d = ImageDraw.Draw(im)
    text(d, (86, 68), "ChemVR · 本机证据地图", 48, fill=(247, 251, 255), bold=True)
    text(d, (90, 131), "把概念目标、运行页面与验收边界放在同一张图上", 25, fill=(164, 221, 239))
    badge(d, (90, 185, 290, 232), "EVIDENCE MAP", color=(75, 224, 203))
    cards = [
        (90, 330, 520, 810, "概念目标", "视觉资产 / 架构 / 交互闭环", (37, 112, 165)),
        (585, 330, 1015, 810, "本机运行", "localhost / Unity Windows / API", (34, 146, 133)),
        (1080, 330, 1510, 810, "证据输出", "截图 / 日志 / 探针 / 视频", (112, 83, 176)),
        (1575, 330, 1830, 810, "验收边界", "真机与课堂数据\n后续现场确认", (179, 83, 71)),
    ]
    for x0, y0, x1, y1, title, body, color in cards:
        rounded(d, (x0, y0, x1, y1), 22, fill=color + (225,), outline=(235, 247, 255, 205), width=2)
        text(d, (x0 + 24, y0 + 28), title, 26, fill=(255, 255, 255), bold=True)
        multiline(d, (x0 + 24, y0 + 112), body.split("\n"), 20, fill=(242, 249, 255), spacing=16)
        d.line((x0 + 24, y1 - 85, x1 - 24, y1 - 85), fill=(219, 239, 250, 100), width=2)
        text(d, (x0 + 24, y1 - 57), "CONCEPT / EVIDENCE", 15, fill=(255, 218, 132), bold=True)
    for x0, x1 in ((520, 585), (1015, 1080), (1510, 1575)):
        glow_line(im, [(x0, 570), (x1, 570)], (83, 209, 218), 5, 14)
    text(d, (88, 984), "说明：本图是视觉总览，不能替代原始截图、接口快照或真机验收记录。", 21, fill=(170, 203, 220))
    im.convert("RGB").save(OUT / "VR本机运行证据总览-v2.png", quality=95)


def make_contact_sheet():
    names = [
        ("chemvr-concept-v2.png", "主视觉候选"),
        ("VR技术架构图-v2.png", "架构图候选"),
        ("VR交互闭环图-v2.png", "交互闭环候选"),
        ("VR本机运行证据总览-v2.png", "证据总览候选"),
    ]
    thumb_w, thumb_h = 960, 540
    sheet = Image.new("RGB", (thumb_w * 2, (thumb_h + 78) * 2), (7, 19, 37))
    d = ImageDraw.Draw(sheet)
    for i, (name, label) in enumerate(names):
        x = (i % 2) * thumb_w
        y = (i // 2) * (thumb_h + 78)
        im = Image.open(OUT / name).convert("RGB")
        im.thumbnail((thumb_w - 28, thumb_h - 28), Image.Resampling.LANCZOS)
        px = x + (thumb_w - im.width) // 2
        py = y + 10
        sheet.paste(im, (px, py))
        rounded(d, (x + 18, y + thumb_h + 14, x + 350, y + thumb_h + 58), 10, fill=(11, 38, 60), outline=(75, 224, 203), width=2)
        text(d, (x + 34, y + thumb_h + 25), label, 19, fill=(242, 249, 255), bold=True)
    sheet.save(OUT / "visual_audit_contact_sheet.png", quality=95)


if __name__ == "__main__":
    make_hero()
    make_architecture()
    make_loop()
    make_evidence_cover()
    make_contact_sheet()
    print(f"Generated candidates in {OUT}")
