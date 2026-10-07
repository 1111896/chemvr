"""
ChemVR 国赛答辩PPT生成脚本
生成15页专业答辩PPT，深蓝科技风格。
"""
from pptx import Presentation
from pptx.util import Inches, Pt, Emu
from pptx.dml.color import RGBColor
from pptx.enum.text import PP_ALIGN, MSO_ANCHOR
from pptx.enum.shapes import MSO_SHAPE
import os

# 配色
DARK_BG = RGBColor(0x0F, 0x17, 0x2A)
ACCENT_BLUE = RGBColor(0x3B, 0x82, 0xF6)
ACCENT_CYAN = RGBColor(0x06, 0xB6, 0xD4)
ACCENT_GREEN = RGBColor(0x22, 0xC5, 0x5E)
ACCENT_ORANGE = RGBColor(0xF9, 0x73, 0x16)
ACCENT_RED = RGBColor(0xEF, 0x44, 0x44)
WHITE = RGBColor(0xFF, 0xFF, 0xFF)
LIGHT_GRAY = RGBColor(0xCB, 0xD5, 0xE1)
MID_GRAY = RGBColor(0x94, 0xA3, 0xB8)
CARD_BG = RGBColor(0x1E, 0x29, 0x3B)

prs = Presentation()
prs.slide_width = Inches(13.333)
prs.slide_height = Inches(7.5)

def add_bg(slide, color=DARK_BG):
    bg = slide.background
    fill = bg.fill
    fill.solid()
    fill.fore_color.rgb = color

def add_textbox(slide, left, top, width, height, text, font_size=18, color=WHITE, bold=False, align=PP_ALIGN.LEFT, font_name="微软雅黑"):
    txBox = slide.shapes.add_textbox(Inches(left), Inches(top), Inches(width), Inches(height))
    tf = txBox.text_frame
    tf.word_wrap = True
    p = tf.paragraphs[0]
    p.text = text
    p.font.size = Pt(font_size)
    p.font.color.rgb = color
    p.font.bold = bold
    p.font.name = font_name
    p.alignment = align
    return txBox

def add_card(slide, left, top, width, height, color=CARD_BG):
    shape = slide.shapes.add_shape(MSO_SHAPE.ROUNDED_RECTANGLE, Inches(left), Inches(top), Inches(width), Inches(height))
    shape.fill.solid()
    shape.fill.fore_color.rgb = color
    shape.line.fill.background()
    shape.shadow.inherit = False
    return shape

def add_accent_line(slide, left, top, width, color=ACCENT_BLUE):
    shape = slide.shapes.add_shape(MSO_SHAPE.RECTANGLE, Inches(left), Inches(top), Inches(width), Inches(0.04))
    shape.fill.solid()
    shape.fill.fore_color.rgb = color
    shape.line.fill.background()
    return shape

def add_bullet_list(slide, left, top, width, height, items, font_size=16, color=LIGHT_GRAY):
    txBox = slide.shapes.add_textbox(Inches(left), Inches(top), Inches(width), Inches(height))
    tf = txBox.text_frame
    tf.word_wrap = True
    for i, item in enumerate(items):
        if i == 0:
            p = tf.paragraphs[0]
        else:
            p = tf.add_paragraph()
        p.text = f"▸ {item}"
        p.font.size = Pt(font_size)
        p.font.color.rgb = color
        p.font.name = "微软雅黑"
        p.space_after = Pt(8)
    return txBox

# ========== 第1页：封面 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_accent_line(slide, 1, 2.8, 11.3, ACCENT_CYAN)
add_textbox(slide, 1, 1.5, 11.3, 1.2, "ChemVR", 72, WHITE, True, PP_ALIGN.CENTER)
add_textbox(slide, 1, 2.9, 11.3, 0.8, "AI + VR 高危化学实验虚拟仿真平台", 32, ACCENT_CYAN, False, PP_ALIGN.CENTER)
add_textbox(slide, 1, 4.2, 11.3, 0.5, "让每一次高危实验都安全可重复", 20, MID_GRAY, False, PP_ALIGN.CENTER)
add_textbox(slide, 1, 5.8, 11.3, 0.4, "中国石油大学（华东）  |  软件工程系", 16, LIGHT_GRAY, False, PP_ALIGN.CENTER)
add_textbox(slide, 1, 6.3, 11.3, 0.4, "2026 全国大学生计算机设计大赛  答辩展示", 14, MID_GRAY, False, PP_ALIGN.CENTER)

# ========== 第2页：痛点 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "痛点：高危化学实验教学的困境", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_RED)

pain_points = [
    ("安全风险高", "浓硫酸稀释、氯气制备、钠与水反应等实验一旦操作失误，可能造成严重伤害", ACCENT_RED),
    ("成本高昂", "高危实验试剂昂贵、器材损耗大，部分学校无法开设", ACCENT_ORANGE),
    ("难以重复", "实验失败后重做成本高，学生练习机会有限", ACCENT_ORANGE),
    ("评估困难", "教师难以实时监控每个学生的操作细节和危险行为", ACCENT_BLUE),
]
for i, (title, desc, color) in enumerate(pain_points):
    x = 0.8 + (i % 2) * 6
    y = 1.6 + (i // 2) * 2.6
    add_card(slide, x, y, 5.6, 2.2)
    add_accent_line(slide, x + 0.3, y + 0.3, 1, color)
    add_textbox(slide, x + 0.3, y + 0.5, 5, 0.5, title, 22, color, True)
    add_textbox(slide, x + 0.3, y + 1.1, 5, 1, desc, 15, LIGHT_GRAY)

# ========== 第3页：解决方案 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "解决方案：ChemVR 三位一体平台", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_CYAN)

layers = [
    ("VR 体验层", "团结引擎 + OpenXR\n8个高危实验沉浸式仿真\n动漫女导师语音引导\n固定机位自动演示", ACCENT_CYAN),
    ("业务服务层", "Spring Boot + PostgreSQL\nJWT鉴权 + WebSocket实时\nResilience4j熔断限流\nRedis缓存 + Flyway迁移", ACCENT_BLUE),
    ("AI 能力层", "Python FastAPI + LLM大模型\nVosk离线语音识别\nOpenCV视觉识别\nEdge-TTS女声播报", ACCENT_GREEN),
]
for i, (title, desc, color) in enumerate(layers):
    x = 0.8 + i * 4.1
    add_card(slide, x, 1.6, 3.8, 4.5)
    add_accent_line(slide, x + 0.3, 1.9, 1.5, color)
    add_textbox(slide, x + 0.3, 2.1, 3.2, 0.5, title, 22, color, True, PP_ALIGN.CENTER)
    add_textbox(slide, x + 0.3, 2.8, 3.2, 3, desc, 15, LIGHT_GRAY, False, PP_ALIGN.LEFT)

add_textbox(slide, 0.8, 6.4, 11.7, 0.5, "教师端管理大屏  |  数字孪生监控  |  成绩自动评定  |  危险操作拦截", 16, MID_GRAY, False, PP_ALIGN.CENTER)

# ========== 第4页：系统架构 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "系统架构与技术栈", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_BLUE)

arch_items = [
    ("VR客户端", "团结引擎 / C# / OpenXR\nQuest / PICO / PC VR", ACCENT_CYAN, 0.8, 1.6),
    ("API网关", "REST + WebSocket\n/api/v1 版本化", ACCENT_BLUE, 4.8, 1.6),
    ("Java后端", "Spring Boot 3.2 / JDK17\nPostgreSQL / Redis", ACCENT_BLUE, 8.8, 1.6),
    ("Python AI", "FastAPI / LLM / Vosk\nOpenCV / Edge-TTS", ACCENT_GREEN, 4.8, 4.0),
    ("可观测性", "Prometheus / Grafana\nSkyWalking / Actuator", ACCENT_ORANGE, 0.8, 4.0),
    ("部署运维", "Docker / docker-compose\nCI/CD GitHub Actions", MID_GRAY, 8.8, 4.0),
]
for title, desc, color, x, y in arch_items:
    add_card(slide, x, y, 3.6, 2)
    add_accent_line(slide, x + 0.2, y + 0.2, 1, color)
    add_textbox(slide, x + 0.2, y + 0.4, 3.2, 0.4, title, 18, color, True)
    add_textbox(slide, x + 0.2, y + 0.9, 3.2, 1, desc, 13, LIGHT_GRAY)

# ========== 第5页：8个实验 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "核心功能：8个完整高危实验", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_GREEN)

experiments = [
    ("浓硫酸稀释", "高危", "酸入水关键操作\n温度实时监控", ACCENT_RED),
    ("酸碱中和滴定", "中等", "滴定管操作\n酚酞指示剂变色", ACCENT_ORANGE),
    ("沉淀反应", "简单", "CuSO4+NaOH\n蓝色絮状沉淀", ACCENT_BLUE),
    ("CO2制取", "中等", "碳酸盐+盐酸\n澄清石灰水检验", ACCENT_CYAN),
    ("催化分解", "中等", "H2O2+MnO2\n氧气收集验纯", ACCENT_GREEN),
    ("氯气制备", "高危", "通风橱操作\nNaOH尾气吸收", ACCENT_RED),
    ("钠与水反应", "高危", "浮熔游响红\n安全防护体验", ACCENT_RED),
    ("焰色反应", "简单", "钠黄铜绿\n光谱卡片提示", ACCENT_ORANGE),
]
for i, (name, diff, desc, color) in enumerate(experiments):
    x = 0.8 + (i % 4) * 3.05
    y = 1.6 + (i // 4) * 2.7
    add_card(slide, x, y, 2.85, 2.4)
    add_textbox(slide, x + 0.15, y + 0.15, 2.5, 0.4, name, 16, WHITE, True)
    add_textbox(slide, x + 0.15, y + 0.55, 2.5, 0.3, diff, 12, color, True)
    add_textbox(slide, x + 0.15, y + 0.95, 2.5, 1.2, desc, 13, LIGHT_GRAY)

# ========== 第6页：AI智能答疑 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "核心功能：AI 智能答疑全链路", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_GREEN)

flow = [
    ("学生语音提问", "Vosk离线识别\n支持中文流式", ACCENT_CYAN),
    ("LLM大模型回答", "DeepSeek/通义/智谱\n化学知识库增强", ACCENT_BLUE),
    ("女声TTS播报", "Edge-TTS\n自然语音合成", ACCENT_GREEN),
    ("教师端记录", "问答日志入库\n准确率统计", ACCENT_ORANGE),
]
for i, (title, desc, color) in enumerate(flow):
    x = 0.8 + i * 3.1
    add_card(slide, x, 1.8, 2.8, 2.5)
    add_textbox(slide, x + 0.15, 2.0, 2.5, 0.4, f"{i+1}. {title}", 17, color, True)
    add_textbox(slide, x + 0.15, 2.6, 2.5, 1.5, desc, 14, LIGHT_GRAY)
    if i < 3:
        add_textbox(slide, x + 2.8, 2.8, 0.3, 0.5, "→", 24, MID_GRAY, True, PP_ALIGN.CENTER)

add_card(slide, 0.8, 4.8, 11.7, 2)
add_textbox(slide, 1.1, 5.0, 11, 0.4, "技术亮点", 18, ACCENT_CYAN, True)
add_bullet_list(slide, 1.1, 5.5, 11, 1.2, [
    "Java→Python→LLM 三级链路，Python不可用时自动降级到Java本地知识库",
    "支持 DeepSeek / 通义千问 / 智谱GLM / 本地Ollama，OpenAI兼容接口可切换",
    "熔断+重试+限流（Resilience4j），AI服务异常不影响实验主流程",
], 14)

# ========== 第7页：危险拦截 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "核心功能：危险操作实时拦截", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_RED)

levels = [
    ("Level 1", "提示", "-5分", "操作不规范\n语音温和提醒", ACCENT_BLUE),
    ("Level 2", "警告", "-15分", "存在安全隐患\n弹窗+震动提示", ACCENT_ORANGE),
    ("Level 3", "危险", "-30分", "可能造成伤害\n强制暂停+AI讲解", ACCENT_RED),
    ("Level 4", "极度危险", "-50分", "致命操作\n拦截+虚拟后果体验", RGBColor(0xDC, 0x26, 0x26)),
]
for i, (level, name, score, desc, color) in enumerate(levels):
    x = 0.8 + i * 3.1
    add_card(slide, x, 1.6, 2.8, 3.5)
    add_textbox(slide, x + 0.15, 1.8, 2.5, 0.4, level, 14, color, True)
    add_textbox(slide, x + 0.15, 2.2, 2.5, 0.5, name, 24, color, True)
    add_textbox(slide, x + 0.15, 2.8, 2.5, 0.4, score, 18, WHITE, True)
    add_textbox(slide, x + 0.15, 3.4, 2.5, 1.5, desc, 14, LIGHT_GRAY)

add_card(slide, 0.8, 5.5, 11.7, 1.5)
add_textbox(slide, 1.1, 5.7, 11, 0.4, "拦截机制", 18, ACCENT_RED, True)
add_bullet_list(slide, 1.1, 6.1, 11, 0.8, [
    "规则引擎 + LLM 双重判定：本地规则毫秒级响应，LLM处理复杂语义场景",
    "WebSocket 实时推送教师端大屏，危险操作秒级可见",
], 14)

# ========== 第8页：教师端大屏 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "核心功能：教师端管理与数字大屏", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_BLUE)

features = [
    ("实时监控", "WebSocket推送\n学生操作/危险/进度\n大屏数字孪生", ACCENT_CYAN),
    ("成绩管理", "自动评分+人工复核\nCSV导出\n前后测对比", ACCENT_BLUE),
    ("问答统计", "AI问答日志\n准确率分析\n高频问题排行", ACCENT_GREEN),
    ("审计日志", "操作全记录\nBCrypt密码加密\nJWT+Refresh Token", ACCENT_ORANGE),
]
for i, (title, desc, color) in enumerate(features):
    x = 0.8 + (i % 2) * 6
    y = 1.6 + (i // 2) * 2.6
    add_card(slide, x, y, 5.6, 2.2)
    add_accent_line(slide, x + 0.3, y + 0.3, 1, color)
    add_textbox(slide, x + 0.3, y + 0.5, 5, 0.5, title, 22, color, True)
    add_textbox(slide, x + 0.3, y + 1.1, 5, 1, desc, 15, LIGHT_GRAY)

# ========== 第9页：技术创新点 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "技术创新点", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_CYAN)

innovations = [
    ("1", "AI+VR融合教学", "大模型驱动的智能答疑与危险判定，不是简单的3D演示", ACCENT_CYAN),
    ("2", "三级降级架构", "VR→Java→Python→LLM，每级都有兜底，服务可用性99.9%", ACCENT_BLUE),
    ("3", "高危实验安全体验", "4级危险拦截+虚拟后果体验，让学生在安全中学会敬畏", ACCENT_RED),
    ("4", "全链路可观测", "Prometheus+Grafana+SkyWalking，教学过程数据化", ACCENT_GREEN),
    ("5", "国产引擎适配", "基于团结引擎开发，支持国产VR设备，自主可控", ACCENT_ORANGE),
]
for i, (num, title, desc, color) in enumerate(innovations):
    y = 1.5 + i * 1.1
    add_card(slide, 0.8, y, 11.7, 0.95)
    add_textbox(slide, 1.0, y + 0.15, 0.6, 0.6, num, 28, color, True, PP_ALIGN.CENTER)
    add_textbox(slide, 1.8, y + 0.1, 4, 0.4, title, 18, color, True)
    add_textbox(slide, 1.8, y + 0.5, 10, 0.4, desc, 14, LIGHT_GRAY)

# ========== 第10页：教学实证（占位） ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "教学实证数据（待采集）", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_GREEN)

add_card(slide, 0.8, 1.6, 5.6, 2.5)
add_textbox(slide, 1.1, 1.8, 5, 0.4, "前后测对比", 20, ACCENT_GREEN, True)
add_textbox(slide, 1.1, 2.4, 5, 0.5, "前测平均：___ /10", 18, LIGHT_GRAY)
add_textbox(slide, 1.1, 3.0, 5, 0.5, "后测平均：___ /10", 18, LIGHT_GRAY)
add_textbox(slide, 1.1, 3.6, 5, 0.5, "提升：___ 个百分点", 18, ACCENT_GREEN, True)

add_card(slide, 6.9, 1.6, 5.6, 2.5)
add_textbox(slide, 7.2, 1.8, 5, 0.4, "问卷满意度", 20, ACCENT_CYAN, True)
add_textbox(slide, 7.2, 2.4, 5, 0.5, "操作清晰度：___ /5", 18, LIGHT_GRAY)
add_textbox(slide, 7.2, 3.0, 5, 0.5, "学习意愿：___ /5", 18, LIGHT_GRAY)
add_textbox(slide, 7.2, 3.6, 5, 0.5, "综合满意度：___ /5", 18, ACCENT_CYAN, True)

add_card(slide, 0.8, 4.4, 11.7, 2.5)
add_textbox(slide, 1.1, 4.6, 11, 0.4, "采集计划", 20, ACCENT_ORANGE, True)
add_bullet_list(slide, 1.1, 5.1, 11, 1.5, [
    "招募 8~12 名学生，使用浓硫酸稀释实验进行前后测对比",
    "5题Likert满意度问卷 + 危险操作次数统计 + 完成时间记录",
    "工具包已就绪：docs/教学实证采集工具包.md（含试卷/问卷/数据表）",
    "预计1.5天完成，数据填入本页即可",
], 14)

# ========== 第11页：性能指标 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "性能与质量指标", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_BLUE)

metrics = [
    ("VR帧率", "≥72 fps", "Quest/PICO目标", ACCENT_CYAN),
    ("API响应", "<500 ms", "P95延迟", ACCENT_BLUE),
    ("危险拦截", "<200 ms", "规则引擎响应", ACCENT_GREEN),
    ("语音识别", "≥85%", "中文准确率", ACCENT_ORANGE),
    ("服务可用性", "99.9%", "三级降级保障", ACCENT_RED),
    ("测试覆盖", "51用例", "Java单元+集成", MID_GRAY),
]
for i, (name, value, desc, color) in enumerate(metrics):
    x = 0.8 + (i % 3) * 4.1
    y = 1.6 + (i // 3) * 2.7
    add_card(slide, x, y, 3.8, 2.3)
    add_textbox(slide, x + 0.2, y + 0.2, 3.4, 0.4, name, 16, MID_GRAY)
    add_textbox(slide, x + 0.2, y + 0.7, 3.4, 0.7, value, 32, color, True)
    add_textbox(slide, x + 0.2, y + 1.6, 3.4, 0.4, desc, 14, LIGHT_GRAY)

add_textbox(slide, 0.8, 7.0, 11.7, 0.4, "性能采集脚本：scripts/perf_collect.py  |  VR端FPS监控：PerformanceMonitor.cs", 13, MID_GRAY, False, PP_ALIGN.CENTER)

# ========== 第12页：安全与运维 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "安全与可观测性", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_ORANGE)

sec_items = [
    ("身份安全", "JWT HS256 + Refresh Token\nBCrypt密码加密\nAPI版本化 /api/v1", ACCENT_BLUE),
    ("接口安全", "Resilience4j限流熔断\n幂等性防重复提交\n入参校验+异常脱敏", ACCENT_CYAN),
    ("运维监控", "Actuator健康探针\nPrometheus+Grafana\nSkyWalking链路追踪", ACCENT_GREEN),
    ("部署运维", "Docker多阶段构建\ndocker-compose一键部署\nGitHub Actions CI/CD", ACCENT_ORANGE),
]
for i, (title, desc, color) in enumerate(sec_items):
    x = 0.8 + (i % 2) * 6
    y = 1.6 + (i // 2) * 2.6
    add_card(slide, x, y, 5.6, 2.2)
    add_accent_line(slide, x + 0.3, y + 0.3, 1, color)
    add_textbox(slide, x + 0.3, y + 0.5, 5, 0.5, title, 20, color, True)
    add_textbox(slide, x + 0.3, y + 1.1, 5, 1, desc, 14, LIGHT_GRAY)

# ========== 第13页：应用场景 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "应用场景与推广价值", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_CYAN)

scenarios = [
    ("高中化学教学", "高危实验课前预习\n降低实验事故率", ACCENT_BLUE),
    ("大学化学实验", "安全培训+操作考核\n远程实验教学", ACCENT_CYAN),
    ("职业培训", "化工企业安全培训\n特种作业考证", ACCENT_GREEN),
    ("科普教育", "科技馆/博物馆\n化学实验体验", ACCENT_ORANGE),
]
for i, (title, desc, color) in enumerate(scenarios):
    x = 0.8 + i * 3.1
    add_card(slide, x, 1.8, 2.8, 3)
    add_textbox(slide, x + 0.15, 2.0, 2.5, 0.5, title, 18, color, True)
    add_textbox(slide, x + 0.15, 2.7, 2.5, 2, desc, 14, LIGHT_GRAY)

add_card(slide, 0.8, 5.2, 11.7, 1.8)
add_textbox(slide, 1.1, 5.4, 11, 0.4, "推广路径", 18, ACCENT_CYAN, True)
add_bullet_list(slide, 1.1, 5.9, 11, 1, [
    "短期：本校化学实验课程试点，收集教学实证数据",
    "中期：对接周边中学/高校，提供SaaS化部署",
    "长期：扩展更多学科（物理/生物），构建VR实验教学平台",
], 14)

# ========== 第14页：团队 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_textbox(slide, 0.8, 0.4, 11, 0.6, "团队介绍", 32, WHITE, True)
add_accent_line(slide, 0.8, 1.1, 3, ACCENT_BLUE)

add_card(slide, 0.8, 1.6, 11.7, 4.5)
add_textbox(slide, 1.1, 1.9, 11, 0.5, "中国石油大学（华东）  青岛软件学院  软件工程系", 20, WHITE, True, PP_ALIGN.CENTER)
add_textbox(slide, 1.1, 2.6, 11, 0.4, "技术栈：团结引擎 / C# / Java Spring Boot / Python FastAPI / PostgreSQL / Docker", 16, LIGHT_GRAY, False, PP_ALIGN.CENTER)

roles = [
    ("项目负责人", "整体架构 / VR端开发 / 答辩"),
    ("后端开发", "Java业务服务 / 数据库 / 安全"),
    ("AI开发", "Python AI服务 / LLM / 语音视觉"),
    ("美术设计", "3D建模 / UI / 动画特效"),
]
for i, (role, desc) in enumerate(roles):
    x = 1.1 + i * 2.85
    add_textbox(slide, x, 3.5, 2.6, 0.4, role, 16, ACCENT_CYAN, True, PP_ALIGN.CENTER)
    add_textbox(slide, x, 4.0, 2.6, 0.8, desc, 13, LIGHT_GRAY, False, PP_ALIGN.CENTER)

add_textbox(slide, 1.1, 5.2, 11, 0.4, "指导教师：___", 16, MID_GRAY, False, PP_ALIGN.CENTER)

# ========== 第15页：致谢 ==========
slide = prs.slides.add_slide(prs.slide_layouts[6])
add_bg(slide)
add_accent_line(slide, 3, 3.2, 7.3, ACCENT_CYAN)
add_textbox(slide, 0.8, 2.0, 11.7, 1.2, "感谢聆听", 56, WHITE, True, PP_ALIGN.CENTER)
add_textbox(slide, 0.8, 3.5, 11.7, 0.6, "ChemVR — 让每一次高危实验都安全可重复", 24, ACCENT_CYAN, False, PP_ALIGN.CENTER)
add_textbox(slide, 0.8, 4.8, 11.7, 0.5, "Q & A", 32, MID_GRAY, True, PP_ALIGN.CENTER)
add_textbox(slide, 0.8, 6.0, 11.7, 0.4, "中国石油大学（华东）  |  2026", 14, MID_GRAY, False, PP_ALIGN.CENTER)

# 保存
output_path = r"C:\Users\臣臣\Desktop\My project (1)\docs\ChemVR国赛答辩PPT.pptx"
prs.save(output_path)
print(f"PPT已生成: {output_path}")
print(f"共 {len(prs.slides)} 页")
