"""Compose the matched Blender renders into a labeled review image."""

from PIL import Image, ImageDraw, ImageFont
import os


ROOT = os.path.dirname(os.path.abspath(__file__))
TEMP = r"D:\Tools\Blender\comparison-temp"
OUTPUT = os.path.join(ROOT, "Workbench_BeforeAfter.png")
before = Image.open(os.path.join(TEMP, "workbench_before.png")).convert("RGB")
after = Image.open(os.path.join(TEMP, "workbench_after.png")).convert("RGB")
panel_w, panel_h = before.size
header_h, footer_h = 150, 150
canvas = Image.new("RGB", (panel_w * 2, panel_h + header_h + footer_h), (25, 33, 34))
canvas.paste(before, (0, header_h))
canvas.paste(after, (panel_w, header_h))
draw = ImageDraw.Draw(canvas)
font_path = r"C:\Windows\Fonts\msyh.ttc"
title_font = ImageFont.truetype(font_path, 36)
label_font = ImageFont.truetype(font_path, 27)
body_font = ImageFont.truetype(font_path, 22)
small_font = ImageFont.truetype(font_path, 18)
muted = (184, 202, 198)
white = (238, 245, 241)
teal = (76, 183, 167)

draw.text((42, 18), "酸稀释实验台：改造前后同视角对比", font=title_font, fill=white)
draw.text((44, 72), "按 ChemVRMain 原有 Platform / DeskTop 变换还原 · 同视角、同灯光", font=small_font, fill=muted)
draw.text((panel_w // 2, 112), "改造前 · Unity 基础几何", font=label_font, fill=muted, anchor="mm")
draw.text((panel_w + panel_w // 2, 112), "改造后 · Blender 模型", font=label_font, fill=teal, anchor="mm")
draw.line((panel_w, header_h, panel_w, header_h + panel_h), fill=(83, 105, 103), width=2)

draw.rounded_rectangle((30, header_h + panel_h + 18, panel_w - 30, header_h + panel_h + footer_h - 16), radius=16, fill=(37, 48, 49))
draw.rounded_rectangle((panel_w + 30, header_h + panel_h + 18, panel_w * 2 - 30, header_h + panel_h + footer_h - 16), radius=16, fill=(37, 48, 49))
draw.text((56, header_h + panel_h + 34), "两块方体：平台 + 台面", font=label_font, fill=white)
draw.text((56, header_h + panel_h + 78), "没有柜门分缝、拉手或后挡水沿", font=body_font, fill=muted)
draw.text((panel_w + 56, header_h + panel_h + 34), "柜门 / 抽屉 · 金属拉手 · 踢脚", font=label_font, fill=white)
draw.text((panel_w + 56, header_h + panel_h + 78), "圆角陶瓷台面 · 青绿线条 · 后挡水沿", font=body_font, fill=teal)

canvas.save(OUTPUT, optimize=True)
print(f"Saved comparison: {OUTPUT}")
