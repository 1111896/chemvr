"""Compose Blender renders into one review board for the full experiment."""

from PIL import Image, ImageDraw, ImageFont
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "AcidDilutionBlender"))
PREVIEWS = os.path.join(ROOT, "Previews")
OUTPUT = os.path.join(PREVIEWS, "AcidDilution_ReviewBoard.png")
SIZE = (1920, 1270)
canvas = Image.new("RGB", SIZE, (21, 30, 31))
draw = ImageDraw.Draw(canvas)
font_path = r"C:\Windows\Fonts\msyh.ttc"
title = ImageFont.truetype(font_path, 42)
section = ImageFont.truetype(font_path, 28)
caption = ImageFont.truetype(font_path, 23)
small = ImageFont.truetype(font_path, 19)
white, muted, teal = (239, 246, 243), (177, 198, 193), (82, 190, 171)


def fit(path, size, xy, bg=(28, 40, 41)):
    img = Image.open(path).convert("RGB")
    img.thumbnail(size, Image.Resampling.LANCZOS)
    panel = Image.new("RGB", size, bg)
    panel.paste(img, ((size[0] - img.width) // 2, (size[1] - img.height) // 2))
    canvas.paste(panel, xy)


draw.text((42, 24), "酸稀释与中和实验 · Blender 全流程视觉改造", font=title, fill=white)
draw.text((44, 82), "同尺寸视角对照 / Blender 制作的器材 / Blender 烘焙反应动画", font=small, fill=muted)

panel_w, panel_h = 900, 500
draw.text((55, 132), "改造前 · 两块基础方体", font=section, fill=muted)
draw.text((1005, 132), "改造后 · 完整器材与操作台", font=section, fill=teal)
fit(os.path.join(PREVIEWS, "AcidDilution_Before.png"), (panel_w, panel_h), (35, 178))
fit(os.path.join(PREVIEWS, "AcidDilution_FullSetup.png"), (panel_w, panel_h), (985, 178))
draw.text((55, 688), "原 Platform + DeskTop 几何", font=small, fill=muted)
draw.text((1005, 688), "台柜 / 烧杯 / 量筒 / 试剂瓶 / 搅拌棒 / 温度计", font=small, fill=white)

draw.text((42, 718), "反应表现关键帧", font=section, fill=white)
tile_y, tile_w, tile_h, gap = 762, 600, 320, 30
tiles = [
    ("AcidIntoWater_Frame.png", "酸入水 · 缓慢热流与温和混合", teal),
    ("WaterIntoAcidSplash_Frame.png", "水入酸 · 飞溅风险提示动画", (255, 127, 98)),
    ("NeutralizationBlend_Frame.png", "中和 · 液体混合与温度变化", teal),
]
for i, (filename, label, color) in enumerate(tiles):
    x = 35 + i * (tile_w + gap)
    fit(os.path.join(PREVIEWS, filename), (tile_w, tile_h), (x, tile_y))
    draw.text((x + 18, tile_y + tile_h + 10), label, font=caption, fill=color)

draw.text((42, 1210), "说明：反应动画为 Blender FBX 关键帧；液体体积、温度、危险确认和评分仍由 Unity 实验逻辑驱动。", font=small, fill=muted)
canvas.save(OUTPUT, optimize=True)
print(OUTPUT)
