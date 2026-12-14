from __future__ import annotations

import shutil
import subprocess
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, ImageOps


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "outputs" / "quarterly_report_2026_q3"
FRAME_DIR = OUT / "evidence_reel_frames"
VIDEO = OUT / "ChemVR_本机展示证据串联.mp4"
FFMPEG = Path("C:/Program Files/EVCapture/ffmpeg.exe")


def font(size: int, bold: bool = False):
    candidates = [
        Path("C:/Windows/Fonts/msyhbd.ttc" if bold else "C:/Windows/Fonts/msyh.ttc"),
        Path("C:/Windows/Fonts/simhei.ttf"),
        Path("C:/Windows/Fonts/arial.ttf"),
    ]
    for path in candidates:
        if path.exists():
            try:
                return ImageFont.truetype(str(path), size)
            except OSError:
                continue
    return ImageFont.load_default()


def fit_cover(path: Path, size=(1280, 720)):
    with Image.open(path) as source:
        return ImageOps.fit(source.convert("RGB"), size, method=Image.Resampling.LANCZOS)


def card(
    image: Image.Image,
    title: str,
    subtitle: str,
    accent: str,
    index: int,
    total: int,
    zoom: float,
    intro: bool = False,
):
    canvas = Image.new("RGB", (1280, 720), "#071524")
    draw = ImageDraw.Draw(canvas)
    if intro:
        draw.rectangle((0, 0, 1280, 720), fill="#071524")
        for y in range(0, 720, 48):
            draw.line((0, y, 1280, y), fill="#0D263C", width=1)
        for x in range(0, 1280, 64):
            draw.line((x, 0, x, 720), fill="#0D263C", width=1)
        draw.rounded_rectangle((90, 116, 1190, 594), radius=28, fill="#0D2438", outline="#2BC4E6", width=2)
        draw.text((142, 174), title, font=font(54, True), fill="#FFFFFF")
        draw.text((147, 258), subtitle, font=font(26), fill="#A9DFFF")
        draw.text((147, 345), "Unity桌面展示程序 · localhost教师端 · Capture Probe", font=font(22), fill="#5DE1F5")
        draw.text((147, 420), "证据串联预览 · 非 Quest/PICO 头显现场录屏", font=font(24, True), fill="#FFD38A")
        draw.text((147, 520), "ChemVR 2026 Q3 · 本机运行材料", font=font(20), fill="#CBD7E3")
        return canvas

    # Slightly zoom the source image to make the reel feel like a recorded
    # presentation instead of a static contact sheet.
    w = int(image.width * zoom)
    h = int(image.height * zoom)
    scaled = image.resize((w, h), Image.Resampling.LANCZOS)
    left = max((w - 1280) // 2, 0)
    top = max((h - 640) // 2, 0)
    crop = scaled.crop((left, top, left + 1280, top + 640))
    canvas.paste(crop, (0, 64))
    draw.rectangle((0, 0, 1280, 64), fill="#081B2F")
    draw.rectangle((0, 64, 1280, 69), fill=accent)
    draw.rectangle((0, 680, 1280, 720), fill="#081B2F")
    draw.text((32, 16), title, font=font(26, True), fill="#FFFFFF")
    draw.text((32, 690), subtitle, font=font(15), fill="#B9D3E7")
    draw.text((1120, 690), f"{index:02d} / {total:02d}", font=font(16, True), fill=accent)
    draw.rectangle((32, 674, 1088, 678), fill="#203B52")
    draw.rectangle((32, 674, int(1056 * index / total) + 32, 678), fill=accent)
    return canvas


def main():
    FRAME_DIR.mkdir(parents=True, exist_ok=True)
    for old in FRAME_DIR.glob("*.png"):
        old.unlink()

    items = [
        ("Builds/Windows/CaptureEvidence/01_safe_path.png", "01 安全操作路径", "酸入水 · 目标锁定 · 步骤状态", "#27C59B"),
        ("Builds/Windows/CaptureEvidence/02_ai_intercept.png", "02 AI危险拦截", "CRITICAL等级 · 二次确认 · 原因解释", "#FF4B4B"),
        ("Builds/Windows/CaptureEvidence/03_simulated_consequence.png", "03 后果模拟", "可控后果分支 · 温度变化 · 复盘入口", "#F4A315"),
        ("Builds/Windows/CaptureEvidence/04_ai_question_answer.png", "04 AI问答", "实验上下文 · 本地知识库 · 回答展示", "#8B6BE8"),
        ("Builds/Windows/CaptureEvidence/05_learning_analytics.png", "05 学情同步", "教师回流 · 证据计数 · 学习分析", "#2A8FE0"),
        ("outputs/quarterly_report_2026_q3/本机运行-数字大屏-实时.png", "06 教师端实时大屏", "VR · AI · Web 三层联动 · 演示数据快照", "#22C4E6"),
        ("outputs/quarterly_report_2026_q3/本机运行-捕获探针遥测.png", "07 Capture Probe遥测", "5/5阶段 · 50.3 FPS · 运行时错误 0", "#F4A315"),
        ("outputs/quarterly_report_2026_q3/本机运行-系统健康卡片.png", "08 系统健康状态", "问答 · 视觉 · 语音 · 全离线降级", "#27C59B"),
        ("outputs/quarterly_report_2026_q3/chemvr-concept-v2.png", "09 目标体验概念图", "视觉资产 · 沉浸式操作 · AI安全干预 · 教师端可追溯", "#2BC4E6"),
        ("outputs/quarterly_report_2026_q3/VR技术架构图-v2.png", "10 VR技术架构设计资产", "头显交互 · AI安全 · Spring Boot · Capture Probe", "#8B6BE8"),
        ("outputs/quarterly_report_2026_q3/VR交互闭环图-v2.png", "11 VR交互闭环设计资产", "动作 · 风险 · 反馈 · 学情证据", "#F4A315"),
        ("outputs/quarterly_report_2026_q3/VR本机运行证据总览-v2.png", "12 证据边界地图", "概念目标 · 本机运行 · 证据输出 · 待现场验收", "#FFD38A"),
    ]
    images = [(fit_cover(ROOT / relative), title, subtitle, accent) for relative, title, subtitle, accent in items]

    sequence = []
    first = card(Image.new("RGB", (1280, 640)), "ChemVR 本机展示证据串联", "AI + VR 高危化学实验虚拟仿真教学系统", "#2BC4E6", 0, len(images), 1.0, True)
    sequence.extend([first] * 60)
    for idx, (image, title, subtitle, accent) in enumerate(images, start=1):
        # 2.4 seconds per scene with a gentle push-in.
        for frame_index in range(72):
            zoom = 1.0 + 0.035 * (frame_index / 71)
            sequence.append(card(image, title, subtitle, accent, idx, len(images), zoom))

    # Add a closing card that repeats the evidence boundary in the same visual
    # language as the opening.
    closing = card(
        Image.new("RGB", (1280, 640)),
        "证据边界",
        "本机展示帧串联预览 · 真机录屏待Quest/PICO验收后归档",
        "#FFD38A",
        len(images),
        len(images),
        1.0,
        True,
    )
    sequence.extend([closing] * 60)

    for idx, frame in enumerate(sequence):
        frame.save(FRAME_DIR / f"frame_{idx:05d}.png", format="PNG", optimize=True)

    if not FFMPEG.exists():
        raise FileNotFoundError(f"ffmpeg not found: {FFMPEG}")
    if VIDEO.exists():
        VIDEO.unlink()
    cmd = [
        str(FFMPEG),
        "-y",
        "-framerate",
        "30",
        "-i",
        str(FRAME_DIR / "frame_%05d.png"),
        "-vf",
        "format=yuv420p",
        "-r",
        "30",
        "-movflags",
        "+faststart",
        "-metadata",
        "title=ChemVR 本机展示证据串联",
        "-metadata",
        "comment=本机运行证据帧串联预览，不等同于 Quest/PICO 真机录屏",
        str(VIDEO),
    ]
    subprocess.run(cmd, check=True, cwd=ROOT)
    print(VIDEO)
    print(VIDEO.stat().st_size)


if __name__ == "__main__":
    main()
