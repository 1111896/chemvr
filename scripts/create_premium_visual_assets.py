from __future__ import annotations

from pathlib import Path
from typing import Iterable

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont, ImageOps


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "outputs" / "quarterly_report_2026_q3"
SOURCE_CONCEPT = ROOT / "docs" / "VR实验室概念图.png"

NAVY = "#0B1F3A"
INK = "#11253D"
CYAN = "#18A9D6"
BLUE = "#1D6FAE"
TEAL = "#168B78"
AMBER = "#D8890B"
RED = "#C53C3C"
PURPLE = "#6A52C5"
PAPER = "#F5F8FC"
MUTED = "#6C7B89"
LINE = "#D7E1EA"


def font(size: int, bold: bool = False):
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
                pass
    return ImageFont.load_default()


def rounded(draw: ImageDraw.ImageDraw, box, fill, outline=None, radius=22, width=2):
    draw.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def arrow(draw: ImageDraw.ImageDraw, start, end, fill, width=5):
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


def fit(path: Path, size):
    if not path.exists():
        return Image.new("RGB", size, NAVY)
    with Image.open(path) as image:
        return ImageOps.fit(image.convert("RGB"), size, method=Image.Resampling.LANCZOS)


def create_architecture():
    width, height = 2400, 1400
    image = Image.new("RGB", (width, height), NAVY)
    draw = ImageDraw.Draw(image)
    for x in range(0, width, 80):
        draw.line((x, 0, x, height), fill="#173250", width=1)
    for y in range(0, height, 80):
        draw.line((0, y, width, y), fill="#173250", width=1)

    draw.text((110, 82), "ChemVR  SYSTEM ARCHITECTURE", font=font(62, True), fill="#FFFFFF")
    draw.text((116, 164), "把一次实验拆成可交互、可干预、可回放、可验收的工程链路", font=font(29), fill="#A7DFFF")
    draw.text((1840, 92), "DESIGN ASSET", font=font(22, True), fill="#FFD68C")
    draw.text((1840, 128), "目标架构示意", font=font(22), fill="#C7D7E7")

    # Main flow lane
    lane_y = 340
    nodes = [
        (110, 280, 515, 610, BLUE, "01 体验入口", "Quest / PICO\nUnity XR实验室\n抓取 · 倾倒 · 传送"),
        (610, 280, 1015, 610, TEAL, "02 交互与状态", "XR Interaction Toolkit\n步骤状态机\n空间提示 / VFX"),
        (1110, 280, 1515, 610, PURPLE, "03 AI安全层", "危险分级\n原因解释 / 二次确认\n本地知识库 / 降级"),
        (1610, 280, 2015, 610, AMBER, "04 业务与事件", "Spring Boot REST / SSE\nrunId / 操作日志\n风险 / 成绩 / 问答"),
        (2110, 280, 2290, 610, RED, "05 教师回流", "实时大屏\n风险时间线\n学生报告"),
    ]
    for x1, y1, x2, y2, fill, title, body in nodes:
        rounded(draw, (x1, y1, x2, y2), fill, "#FFFFFF", 26, 2)
        draw.text((x1 + 28, y1 + 26), title, font=font(28, True), fill="#FFFFFF")
        draw.multiline_text((x1 + 28, y1 + 100), body, font=font(22), fill="#F7FBFF", spacing=14)
    for idx in range(len(nodes) - 1):
        arrow(draw, (nodes[idx][2] + 12, lane_y + 115), (nodes[idx + 1][0] - 16, lane_y + 115), "#8DE5FF", 6)
    draw.text((110, 665), "EVENT BUS / 实验事件总线", font=font(24, True), fill="#A7DFFF")
    draw.line((110, 710, 2290, 710), fill="#5B7C99", width=3)
    for x in [250, 720, 1220, 1720, 2150]:
        draw.ellipse((x - 10, 700, x + 10, 720), fill="#FFFFFF")

    # Service and observability band
    band_y = 790
    draw.text((110, band_y), "支撑服务与证据闭环", font=font(28, True), fill="#FFFFFF")
    support = [
        (110, band_y + 70, 720, band_y + 335, "#173F5F", "Python辅助服务", "Vosk ASR / OpenCV / 健康检查", CYAN),
        (770, band_y + 70, 1380, band_y + 335, "#194D4B", "数据与降级", "离线知识库 / 本地缓存 / 全离线路径", "#7CE0BF"),
        (1430, band_y + 70, 2040, band_y + 335, "#5A4013", "Capture Probe", "阶段文件 / FPS / RuntimeErrors / manifest", "#FFD68C"),
        (2090, band_y + 70, 2290, band_y + 335, "#5A2525", "归档", "PNG / MP4 / JSON", "#FFB0A8"),
    ]
    for x1, y1, x2, y2, fill, title, body, accent in support:
        rounded(draw, (x1, y1, x2, y2), fill, accent, 20, 2)
        draw.text((x1 + 22, y1 + 22), title, font=font(25, True), fill="#FFFFFF")
        draw.multiline_text((x1 + 22, y1 + 88), body, font=font(20), fill="#EAF3F8", spacing=11)

    # Evidence boundary footer
    draw.line((110, 1230, 2290, 1230), fill="#36506B", width=2)
    draw.text(
        (110, 1262),
        "证据边界：Unity/服务侧本机证据已形成；Quest/PICO真机体验、权限与课堂样本按现场验收归档。",
        font=font(22),
        fill="#C9D7E6",
    )
    image.save(OUT / "VR技术架构图-v2.png", format="PNG", optimize=True)


def create_interaction():
    width, height = 2400, 1400
    image = Image.new("RGB", (width, height), PAPER)
    draw = ImageDraw.Draw(image)
    draw.rectangle((0, 0, width, 220), fill=NAVY)
    draw.text((100, 66), "VR INTERACTION LOOP", font=font(62, True), fill="#FFFFFF")
    draw.text((104, 148), "从动作发生到教学反馈回流，五个阶段形成可解释闭环", font=font(29), fill="#A7DFFF")

    # Scene thumbnail
    scene = fit(SOURCE_CONCEPT, (920, 680))
    scene = ImageEnhance.Brightness(scene).enhance(0.78)
    scene = ImageEnhance.Contrast(scene).enhance(1.06)
    image.paste(scene, (1330, 330))
    draw.rectangle((1330, 330, 2250, 1010), outline="#FFFFFF", width=4)
    draw.rectangle((1330, 930, 2250, 1010), fill="#0C2845")
    draw.text((1370, 957), "目标体验概念图 / DESIGN ASSET", font=font(24, True), fill="#FFD68C")

    # Vertical stage rail
    stages = [
        (320, BLUE, "01", "动作输入", "抓取器材\n倾倒 / 搅拌 / 观察", "XR姿态、器材、步骤"),
        (530, RED, "02", "风险识别", "水入酸 / 未开通风橱\n危险等级与原因", "规则命中、原因解释"),
        (740, AMBER, "03", "安全决策", "取消、修正或继续观察\n保留学生选择", "decision / 二次确认"),
        (950, TEAL, "04", "后果与问答", "温度、VFX、AI回答\n把错误变成学习材料", "后果状态、qa事件"),
        (1160, PURPLE, "05", "教师回流", "日志、评分、风险时间线\n实时同步到教师端", "runId / score / SSE"),
    ]
    x1, x2 = 120, 1150
    draw.line((250, 370, 250, 1250), fill="#B9C9D5", width=7)
    for y, fill, num, title, body, fields in stages:
        draw.ellipse((205, y + 18, 295, y + 108), fill=fill, outline="#FFFFFF", width=3)
        draw.text((228, y + 37), num, font=font(26, True), fill="#FFFFFF")
        rounded(draw, (340, y, 1110, y + 145), "#FFFFFF", fill, 22, 3)
        draw.text((375, y + 22), title, font=font(29, True), fill=fill)
        draw.multiline_text((375, y + 70), body, font=font(22), fill=INK, spacing=8)
        draw.text((820, y + 26), fields, font=font(18, True), fill=MUTED)
        if y < stages[-1][0]:
            draw.line((250, y + 108, 250, y + 210), fill="#B9C9D5", width=7)
    draw.text((135, 1285), "每一步都产生结构化事件，支持复盘、评分和教师端追踪。", font=font(22), fill=MUTED)
    image.save(OUT / "VR交互闭环图-v2.png", format="PNG", optimize=True)


def create_concept_board():
    width, height = 2400, 1350
    image = Image.new("RGB", (width, height), NAVY)
    draw = ImageDraw.Draw(image)
    for x in range(0, width, 100):
        draw.line((x, 0, x, height), fill="#16314D", width=1)
    for y in range(0, height, 100):
        draw.line((0, y, width, y), fill="#16314D", width=1)
    draw.text((110, 85), "ChemVR / TARGET EXPERIENCE", font=font(57, True), fill="#FFFFFF")
    draw.text((114, 165), "面向高危化学实验的沉浸式、可解释、可追溯教学空间", font=font(30), fill="#A7DFFF")
    draw.text((1920, 95), "CONCEPT BOARD", font=font(22, True), fill="#FFD68C")

    scene = fit(SOURCE_CONCEPT, (1420, 880))
    scene = ImageEnhance.Contrast(scene).enhance(1.08)
    scene = ImageEnhance.Color(scene).enhance(0.9)
    image.paste(scene, (870, 300))
    draw.rectangle((870, 300, 2290, 1180), outline="#7CD8EE", width=4)

    rounded(draw, (110, 315, 780, 585), "#102D4B", "#35C4E5", 28, 3)
    draw.text((155, 365), "沉浸式实验台", font=font(32, True), fill="#FFFFFF")
    draw.multiline_text((155, 440), "空间定位器材\n可视化反应状态\n逐步提示下一动作", font=font(25), fill="#D8F6FF", spacing=16)
    rounded(draw, (110, 650, 780, 920), "#173D36", "#7CE0BF", 28, 3)
    draw.text((155, 700), "AI安全导师", font=font(32, True), fill="#FFFFFF")
    draw.multiline_text((155, 775), "危险分级与原因解释\n拦截、确认、后果模拟\n离线知识库兜底", font=font(25), fill="#E3FFF4", spacing=16)
    rounded(draw, (110, 985, 780, 1200), "#4B3214", "#FFD68C", 28, 3)
    draw.text((155, 1035), "教师端数据回流", font=font(32, True), fill="#FFFFFF")
    draw.multiline_text((155, 1110), "实时大屏 · 风险时间线 · 过程评价", font=font(24), fill="#FFF0C9", spacing=12)
    draw.line((780, 465, 870, 465), fill="#35C4E5", width=5)
    draw.line((780, 785, 870, 785), fill="#7CE0BF", width=5)
    draw.line((780, 1090, 870, 1090), fill="#FFD68C", width=5)
    draw.text((110, 1265), "设计资产：用于说明目标体验与视觉方向，不替代本机运行截图、代码证据或真机验收材料。", font=font(22), fill="#C9D7E6")
    image.save(OUT / "chemvr-concept-v2.png", format="PNG", optimize=True)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    create_architecture()
    create_interaction()
    create_concept_board()
    print("generated")


if __name__ == "__main__":
    main()
