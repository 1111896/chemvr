from __future__ import annotations

import os
from pathlib import Path
from typing import Iterable, Sequence

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_CELL_VERTICAL_ALIGNMENT, WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK, WD_LINE_SPACING
from docx.enum.style import WD_STYLE_TYPE
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Cm, Inches, Pt, RGBColor


ROOT = Path(r"C:\Users\臣臣\Desktop\My project (1)")
OUT = ROOT / "outputs" / "ChemVR项目面试准备与技术基础手册.docx"
OUT_MEMORIZE = ROOT / "outputs" / "ChemVR项目面试逐题背诵版.docx"
ASSET = ROOT / "outputs" / "quarterly_report_2026_q3" / "visual_v4_candidates"
ASSET2 = ROOT / "outputs" / "quarterly_report_2026_q3"

NAVY = "123B5D"
TEAL = "2F7E8D"
BLUE = "2E6F95"
LIGHT = "EAF2F6"
LIGHT2 = "F5F8FA"
MID = "D6E3EA"
TEXT = "1F2933"
MUTED = "5E6B75"
WHITE = "FFFFFF"


def set_cell_shading(cell, fill: str) -> None:
    tc_pr = cell._tc.get_or_add_tcPr()
    shd = tc_pr.find(qn("w:shd"))
    if shd is None:
        shd = OxmlElement("w:shd")
        tc_pr.append(shd)
    shd.set(qn("w:fill"), fill)


def set_cell_border(cell, color="D9D9D9", size="6") -> None:
    tc = cell._tc
    tc_pr = tc.get_or_add_tcPr()
    borders = tc_pr.first_child_found_in("w:tcBorders")
    if borders is None:
        borders = OxmlElement("w:tcBorders")
        tc_pr.append(borders)
    for edge in ("top", "left", "bottom", "right", "insideH", "insideV"):
        tag = "w:" + edge
        element = borders.find(qn(tag))
        if element is None:
            element = OxmlElement(tag)
            borders.append(element)
        element.set(qn("w:val"), "single")
        element.set(qn("w:sz"), size)
        element.set(qn("w:space"), "0")
        element.set(qn("w:color"), color)


def set_cell_margins(cell, top=90, start=110, bottom=90, end=110) -> None:
    tc = cell._tc
    tc_pr = tc.get_or_add_tcPr()
    tc_mar = tc_pr.first_child_found_in("w:tcMar")
    if tc_mar is None:
        tc_mar = OxmlElement("w:tcMar")
        tc_pr.append(tc_mar)
    for m, v in (("top", top), ("start", start), ("bottom", bottom), ("end", end)):
        node = tc_mar.find(qn(f"w:{m}"))
        if node is None:
            node = OxmlElement(f"w:{m}")
            tc_mar.append(node)
        node.set(qn("w:w"), str(v))
        node.set(qn("w:type"), "dxa")


def set_repeat_table_header(row) -> None:
    tr_pr = row._tr.get_or_add_trPr()
    tbl_header = OxmlElement("w:tblHeader")
    tbl_header.set(qn("w:val"), "true")
    tr_pr.append(tbl_header)


def set_keep_with_next(paragraph, value=True) -> None:
    p_pr = paragraph._p.get_or_add_pPr()
    node = p_pr.find(qn("w:keepNext"))
    if node is None:
        node = OxmlElement("w:keepNext")
        p_pr.append(node)
    node.set(qn("w:val"), "1" if value else "0")


def clear_paragraph_borders(paragraph) -> None:
    p_pr = paragraph._p.get_or_add_pPr()
    p_bdr = p_pr.find(qn("w:pBdr"))
    if p_bdr is not None:
        p_pr.remove(p_bdr)


def set_font(run, name="Microsoft YaHei", size=None, bold=None, color=None, italic=None) -> None:
    run.font.name = name
    run._element.get_or_add_rPr().rFonts.set(qn("w:ascii"), name)
    run._element.get_or_add_rPr().rFonts.set(qn("w:hAnsi"), name)
    run._element.get_or_add_rPr().rFonts.set(qn("w:eastAsia"), name)
    if size is not None:
        run.font.size = Pt(size)
    if bold is not None:
        run.bold = bold
    if italic is not None:
        run.italic = italic
    if color is not None:
        run.font.color.rgb = RGBColor.from_string(color)


def set_paragraph_spacing(p, before=0, after=6, line=1.18) -> None:
    fmt = p.paragraph_format
    fmt.space_before = Pt(before)
    fmt.space_after = Pt(after)
    fmt.line_spacing = line


def add_page_number(paragraph) -> None:
    run = paragraph.add_run()
    fld_char1 = OxmlElement("w:fldChar")
    fld_char1.set(qn("w:fldCharType"), "begin")
    instr_text = OxmlElement("w:instrText")
    instr_text.set(qn("xml:space"), "preserve")
    instr_text.text = " PAGE "
    fld_char2 = OxmlElement("w:fldChar")
    fld_char2.set(qn("w:fldCharType"), "end")
    run._r.append(fld_char1)
    run._r.append(instr_text)
    run._r.append(fld_char2)
    set_font(run, size=9, color=MUTED)


def add_run_text(p, text, bold=False, color=TEXT, size=10.5, font="Microsoft YaHei", italic=False):
    r = p.add_run(text)
    set_font(r, font, size=size, bold=bold, color=color, italic=italic)
    return r


def add_body(doc, text="", bold_lead=None, after=6, first_indent=True):
    p = doc.add_paragraph()
    if first_indent:
        p.paragraph_format.first_line_indent = Cm(0.74)
    set_paragraph_spacing(p, after=after, line=1.18)
    if bold_lead:
        add_run_text(p, bold_lead, bold=True, color=NAVY)
        add_run_text(p, text)
    else:
        add_run_text(p, text)
    return p


def add_small(doc, text, color=MUTED, after=4, italic=False):
    p = doc.add_paragraph()
    set_paragraph_spacing(p, after=after, line=1.08)
    add_run_text(p, text, color=color, size=9.2, italic=italic)
    return p


def add_bullet(doc, text, level=0, after=3):
    p = doc.add_paragraph(style="List Bullet" if level == 0 else "List Bullet 2")
    p.paragraph_format.left_indent = Cm(0.55 + level * 0.45)
    p.paragraph_format.first_line_indent = Cm(-0.25)
    set_paragraph_spacing(p, after=after, line=1.12)
    add_run_text(p, text, size=10.2)
    return p


def add_number(doc, text, number=None, after=3):
    p = doc.add_paragraph()
    p.paragraph_format.left_indent = Cm(0.55)
    p.paragraph_format.first_line_indent = Cm(-0.25)
    set_paragraph_spacing(p, after=after, line=1.12)
    if number is not None:
        add_run_text(p, f"{number}. ", size=10.2)
    add_run_text(p, text, size=10.2)
    return p


def add_heading(doc, text, level=1):
    p = doc.add_paragraph(style=f"Heading {level}")
    set_keep_with_next(p)
    set_paragraph_spacing(p, before=12 if level == 1 else 8, after=5, line=1.0)
    run = p.add_run(text)
    set_font(run, size=15 if level == 1 else 12.5 if level == 2 else 11.2, bold=True, color=TEXT)
    return p


def add_label_paragraph(doc, label, text, color=NAVY, after=5):
    p = doc.add_paragraph()
    set_paragraph_spacing(p, after=after, line=1.15)
    add_run_text(p, label, bold=True, color=color, size=10.4)
    add_run_text(p, text, size=10.4)
    return p


def add_table(doc, headers: Sequence[str], rows: Sequence[Sequence[str]], widths=None, font_size=9.1):
    table = doc.add_table(rows=1, cols=len(headers))
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.autofit = True
    hdr = table.rows[0]
    set_repeat_table_header(hdr)
    for i, h in enumerate(headers):
        c = hdr.cells[i]
        set_cell_shading(c, NAVY)
        set_cell_border(c)
        set_cell_margins(c)
        c.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
        p = c.paragraphs[0]
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        set_paragraph_spacing(p, after=0, line=1.0)
        add_run_text(p, h, bold=True, color=WHITE, size=font_size)
    for ridx, row in enumerate(rows):
        cells = table.add_row().cells
        for i, value in enumerate(row):
            c = cells[i]
            set_cell_border(c)
            set_cell_margins(c)
            set_cell_shading(c, "FFFFFF" if ridx % 2 == 0 else LIGHT2)
            c.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
            p = c.paragraphs[0]
            p.alignment = WD_ALIGN_PARAGRAPH.LEFT
            set_paragraph_spacing(p, after=0, line=1.08)
            add_run_text(p, str(value), size=font_size)
    if widths:
        for row in table.rows:
            for i, width in enumerate(widths):
                row.cells[i].width = Inches(width)
    doc.add_paragraph().paragraph_format.space_after = Pt(2)
    return table


def add_code(doc, code: str, caption=None):
    if caption:
        add_small(doc, caption, color=TEAL, after=2)
    table = doc.add_table(rows=1, cols=1)
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    cell = table.cell(0, 0)
    set_cell_shading(cell, "F1F4F6")
    set_cell_border(cell, "C9D5DC")
    set_cell_margins(cell, top=120, start=140, bottom=120, end=140)
    p = cell.paragraphs[0]
    set_paragraph_spacing(p, after=0, line=1.0)
    for idx, line in enumerate(code.strip("\n").splitlines()):
        if idx:
            p.add_run().add_break()
        add_run_text(p, line, size=8.5, font="Consolas", color="263238")
    doc.add_paragraph().paragraph_format.space_after = Pt(2)


def add_image(doc, path: Path, caption: str, width=6.4):
    if not path.exists():
        return
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_paragraph_spacing(p, before=3, after=2, line=1.0)
    run = p.add_run()
    run.add_picture(str(path), width=Inches(width))
    cap = doc.add_paragraph()
    cap.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_paragraph_spacing(cap, after=7, line=1.0)
    add_run_text(cap, caption, color=MUTED, size=8.8, italic=True)


def page_break(doc):
    p = doc.add_paragraph()
    p.add_run().add_break(WD_BREAK.PAGE)


def setup_doc(doc: Document):
    sec = doc.sections[0]
    sec.page_width = Cm(21.0)
    sec.page_height = Cm(29.7)
    sec.top_margin = Cm(1.65)
    sec.bottom_margin = Cm(1.55)
    sec.left_margin = Cm(2.05)
    sec.right_margin = Cm(1.8)
    sec.header_distance = Cm(0.75)
    sec.footer_distance = Cm(0.7)

    styles = doc.styles
    normal = styles["Normal"]
    normal.font.name = "Microsoft YaHei"
    normal._element.rPr.rFonts.set(qn("w:eastAsia"), "Microsoft YaHei")
    normal.font.size = Pt(10.5)
    normal.font.color.rgb = RGBColor.from_string(TEXT)
    normal.paragraph_format.line_spacing = 1.18
    normal.paragraph_format.space_after = Pt(6)

    title_style = styles["Title"]
    title_ppr = title_style._element.pPr
    if title_ppr is not None:
        title_border = title_ppr.find(qn("w:pBdr"))
        if title_border is not None:
            title_ppr.remove(title_border)

    for n, size, color in (("Heading 1", 15, TEXT), ("Heading 2", 12.5, TEXT), ("Heading 3", 11.2, NAVY)):
        st = styles[n]
        st.font.name = "Microsoft YaHei"
        st._element.rPr.rFonts.set(qn("w:eastAsia"), "Microsoft YaHei")
        st.font.size = Pt(size)
        st.font.bold = True
        st.font.color.rgb = RGBColor.from_string(color)
        st.paragraph_format.keep_with_next = True
        st.paragraph_format.space_before = Pt(10 if n == "Heading 1" else 7)
        st.paragraph_format.space_after = Pt(4)

    # Header and footer.
    header = sec.header
    hp = header.paragraphs[0]
    hp.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    set_paragraph_spacing(hp, after=0, line=1.0)
    add_run_text(hp, "ChemVR  项目面试准备与技术基础手册", color=MUTED, size=8.5)
    footer = sec.footer
    fp = footer.paragraphs[0]
    fp.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_paragraph_spacing(fp, after=0, line=1.0)
    add_run_text(fp, "中国石油大学（华东）  ·  ChemVR", color=MUTED, size=8.5)
    add_run_text(fp, "    |    第 ", color=MUTED, size=8.5)
    add_page_number(fp)
    add_run_text(fp, " 页", color=MUTED, size=8.5)


def title_page(doc: Document):
    p = doc.add_paragraph()
    p.style = doc.styles["Title"]
    clear_paragraph_borders(p)
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.space_before = Cm(2.0)
    p.paragraph_format.space_after = Cm(0.55)
    r = p.add_run("ChemVR")
    set_font(r, size=31, bold=True, color=NAVY)
    p2 = doc.add_paragraph()
    p2.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_paragraph_spacing(p2, after=7, line=1.0)
    r = p2.add_run("项目面试准备与技术基础手册")
    set_font(r, size=22, bold=True, color=TEXT)
    p3 = doc.add_paragraph()
    p3.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_paragraph_spacing(p3, after=20, line=1.0)
    add_run_text(p3, "从项目讲解到基础八股的可背诵复习版", color=TEAL, size=12)

    add_image(doc, ASSET / "VR技术架构图-v4.png", "图 1  ChemVR 三层技术架构与数据流", width=6.15)
    add_small(doc, "使用方式：先看每章开头的“30 秒回答”，再看原理和追问。不会的内容先记住短答，再回到代码位置理解。", color=MUTED, after=4)
    add_small(doc, "事实口径：文档区分“机器已验证”“工程具备、待真机验收”和“目标指标”，面试中只对自己真正掌握的部分作答。", color=MUTED, after=4)
    p4 = doc.add_paragraph()
    p4.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p4.paragraph_format.space_before = Cm(1.6)
    add_run_text(p4, "2026 年 10 月整理版", color=MUTED, size=9)
    page_break(doc)


def quick_start(doc: Document):
    add_heading(doc, "使用说明", 1)
    add_body(doc, "这不是百科全书，而是一份围绕 ChemVR 项目准备的面试手册。每个技术点都按“先回答、再解释、再落到项目”的顺序编排，适合每天 20 到 40 分钟循环复习。")
    add_table(doc, ["复习层级", "你要达到的状态", "建议方法"], [
        ["第 1 层：能说", "能用 30 秒讲清楚项目、技术栈和一个核心功能", "背每章的短答，不追求一次讲得很深"],
        ["第 2 层：能解释", "能解释为什么这样选型、请求怎么流转、异常怎么处理", "看“原理”和“追问方向”，配合代码位置"],
        ["第 3 层：能追问", "面对老师质疑时能承认边界，并给出下一步验证方案", "练“证据口径”和“不确定时回答”"],
    ], widths=[1.25, 3.0, 2.1])
    add_heading(doc, "全书导航", 2)
    nav = [
        "1. 项目总览：一分钟和三分钟介绍",
        "2. 系统架构：VR、Java、Python、数据库和实时链路",
        "3. 核心功能：危险操作、AI 问答、语音视觉和教师大屏",
        "4. 工程实践：测试、部署、监控、安全和故障降级",
        "5. 项目面试：高频问题、追问、项目难点与个人贡献",
        "6. 技术八股：Java、Spring Boot、Python、数据库、网络、AI、Unity、操作系统",
        "7. 基础补齐：从 HTTP、JSON、线程、SQL 到 Git 的入门解释",
        "8. 复习执行：七天计划、速记卡和临场回答模板",
    ]
    for item in nav:
        add_bullet(doc, item, after=2)
    add_heading(doc, "先记住三条原则", 2)
    add_bullet(doc, "先说结论，再补实现；面试官问“怎么做”，不要一上来从定义讲起。")
    add_bullet(doc, "技术选型必须能说出取舍：为什么用 Spring Boot、为什么用 Vosk、为什么需要本地知识库兜底。")
    add_bullet(doc, "实测数据、演示数据、目标指标分开表达；被追问时，诚实边界比夸大结果更稳。")
def project_overview(doc: Document):
    add_heading(doc, "第一章 项目总览与自我介绍", 1)
    add_heading(doc, "1.1 一分钟项目介绍", 2)
    add_label_paragraph(doc, "背诵版：", "我做的是 ChemVR，一个 AI 加 VR 的高危化学实验虚拟仿真平台。学生在 VR 中完成浓硫酸稀释、氯气制备、钠与水等实验，系统通过规则引擎识别危险操作并及时拦截，同时支持文本、离线语音和大模型问答。后端使用 Spring Boot 管理实验、成绩和日志，Python FastAPI 提供语音、视觉和 AI 能力，教师端通过 WebSocket、SSE 或轮询查看实时进度和风险。")
    add_label_paragraph(doc, "一句话价值：", "让高危实验可以安全重复练习，让老师能看到每一步操作，而不是只看到最后一个分数。")
    add_heading(doc, "1.2 三分钟项目介绍", 2)
    add_body(doc, "项目要解决的是高危化学实验“不敢做、成本高、难重复、难评估”的问题。平台把实验拆成可交互的步骤：抓取、倾倒、搅拌、量取和固体取用等动作会产生操作事件，事件进入安全判定和学习记录链路。")
    add_body(doc, "系统分为三层。第一层是团结引擎/C# 的 VR 客户端，负责渲染场景、XR 交互、语音入口、危险后果模拟和本地离线体验。第二层是 Spring Boot/Java 业务服务，负责实验管理、学生运行记录、成绩、危险日志、教师端接口和实时通知。第三层是 Python FastAPI AI 服务，负责 Vosk 离线语音识别、OpenCV 视觉分析、可切换的 OpenAI 兼容模型和 TTS。PostgreSQL 保存业务数据，Redis 用于缓存或短期状态，Docker Compose 负责部署。")
    add_body(doc, "一个完整闭环是：VR 端上报“把水倒入浓硫酸”→ Java 规则服务先判断等级 4 → VR 端显示警告并暂停操作 → 学生选择取消或继续体验 → 选择和后果模拟写入日志 → 教师端实时收到刷新通知并更新风险时间线。AI 服务异常时，Java 端仍能使用本地知识库和规则引擎，保证主实验流程不被问答服务拖垮。")
    add_heading(doc, "1.3 项目基本信息速记", 2)
    add_table(doc, ["问题", "你可以直接回答"], [
        ["项目名称", "ChemVR：AI+VR 高危化学实验虚拟仿真平台"],
        ["项目定位", "面向高中、大学和安全培训的可交互实验教学系统"],
        ["核心技术", "团结引擎/C#、Spring Boot/Java、FastAPI/Python、PostgreSQL、Redis、OpenXR"],
        ["核心亮点", "危险操作拦截、AI 智能答疑、语音与视觉能力、教师端实时数据闭环"],
        ["当前证据", "本机程序、接口、代码和自动化测试已验证；头显真机和真实课堂仍需现场验收"],
    ], widths=[1.45, 4.85])
    add_heading(doc, "1.4 面试时不要这样说", 2)
    add_bullet(doc, "不要把演示数据说成真实课堂样本。可以说“用于验证页面和数据结构的演示数据”。")
    add_bullet(doc, "不要把目标指标直接说成实测指标。可以说“设计目标是 P95 500ms 以内，当前已有接口和测试链路，完整压测需单独验收”。")
    add_bullet(doc, "不要把 Quest/PICO 真机体验说成已完成。可以说“客户端和权限逻辑已准备，真机安装、手柄和摄像头仍需现场验收”。")
def architecture(doc: Document):
    add_heading(doc, "第二章 系统架构与数据流", 1)
    add_heading(doc, "2.1 总体架构怎么讲", 2)
    add_body(doc, "架构采用“客户端体验层 + 业务服务层 + AI 能力层”的分层结构。分层的核心目的不是把系统拆得复杂，而是让 VR 主流程、业务数据和 AI 能力互相解耦：AI 失败时实验还能继续，教师端不需要直接理解 Unity 场景对象，VR 端也不需要直接操作数据库。")
    add_image(doc, ASSET / "VR交互闭环图-v4.png", "图 2  危险操作从交互到教学记录的闭环", width=6.2)
    add_table(doc, ["层级", "主要职责", "关键接口或组件", "面试关键词"], [
        ["VR 体验层", "场景、交互、提示、后果模拟、性能监控", "C#、XR Interaction Toolkit、OpenXR、ChemVRApi", "事件驱动、状态机、离线体验"],
        ["业务服务层", "鉴权、实验、日志、评分、教师端、实时通知", "Spring Boot、JPA、PostgreSQL、WebSocket/SSE", "事务、幂等、审计、降级"],
        ["AI 能力层", "问答、语音、视觉、TTS", "FastAPI、Vosk、OpenCV、LLM、Edge-TTS", "异步、超时、兜底、输入校验"],
    ], widths=[1.1, 2.25, 2.15, 1.0], font_size=8.8)
    add_heading(doc, "2.2 一个操作事件如何流转", 2)
    for idx, item in enumerate([
        "VR 交互脚本产生操作事件，例如 operation=pour、liquidA=water、liquidB=concentrated_sulfuric_acid。",
        "客户端把 studentId、experimentId、runId 和操作参数序列化成 JSON，通过 HTTP POST 发送。",
        "Java Controller 接收请求，Service 层调用危险规则、生成日志并保存数据库。",
        "如果事件改变了实时状态，RealtimeEventService 通过 WebSocket/SSE 推送一个“刷新通知”，教师端再拉取权威快照。",
        "如果需要 AI，Java 通过 PythonAiClient 调用 Python；失败时进入本地知识库、离线语音或友好提示。",
        "VR 端根据返回结果更新 UI、震动、暂停状态和后果模拟，同时把学生选择再次上报。",
    ], 1):
        add_number(doc, item, number=idx)
    add_heading(doc, "2.3 为什么实时通知不直接推整份数据", 2)
    add_label_paragraph(doc, "推荐回答：", "我们把 WebSocket/SSE 当作“刷新通知”，把 REST 接口当作权威快照。这样可以避免多个通道同时维护复杂状态，也能在断线重连后通过重新拉取快照恢复一致性。通知只需要包含事件类型和 runId，教师端收到通知后调用 /api/teacher/realtime 获取最新状态。")
    add_label_paragraph(doc, "基础解释：", "推送通知像门铃，只告诉你“有变化”；快照像打开门查看完整房间。门铃漏响一次，仍然可以主动查看房间，不会因为一条消息丢失就把页面状态弄乱。")
    add_heading(doc, "2.4 代码定位", 2)
    add_code(doc, """// 教师端优先使用 WebSocket，断开后降级为 SSE，再降级为轮询
connectWebSocket();
onclose = () => connectStream();
onerror = () => startPolling();

// 服务端只发刷新通知，客户端重新拉取权威数据
sendRealtimeEvent("danger", runId);""", "面试时可指向：chemvr-springboot/src/main/resources/static/bigscreen.html")
def core_features(doc: Document):
    add_heading(doc, "第三章 核心功能如何实现", 1)
    add_heading(doc, "3.1 危险操作识别与拦截", 2)
    add_label_paragraph(doc, "30 秒回答：", "危险判定采用规则引擎优先、AI 辅助的方式。已知的化学安全规则必须走确定性判断，例如水倒入浓硫酸直接判为最高等级；复杂语义再交给 AI。判定结果包含 danger、level、dangerType 和 feedback，VR 端根据等级决定提示、暂停、二次确认或后果模拟。")
    add_body(doc, "规则引擎先做输入归一化，再按危险等级从高到低匹配。归一化会去除空格和常见标点，别名表把“向浓硫酸中加水”“水入酸”等表达映射到统一危险类型。这样同一个危险不会因为用户说法略有变化而漏判。")
    add_table(doc, ["等级", "行为", "教学目的"], [
        ["Level 1 提示", "轻量提示，不阻塞流程", "纠正规范细节，减少打扰"],
        ["Level 2 警告", "弹窗、声音或触觉反馈", "让学生意识到存在隐患"],
        ["Level 3 危险", "暂停实验并解释原因", "阻止继续操作，形成安全认知"],
        ["Level 4 极度危险", "强拦截、二次确认、后果模拟", "在安全环境中理解事故后果"],
    ], widths=[1.25, 2.5, 2.55])
    add_code(doc, """// 规则引擎：明确的“水入酸”必须优先命中
if ((waterA && concentratedAcidB) || waterIntoAcidText) {
    return DangerVerdict(true, 4, "chemical_reaction",
        "严禁将水倒入浓硫酸，应将酸缓慢倒入水中并搅拌");
}""", "面试时可指向：backend/app/services/danger_rules.py")
    add_heading(doc, "3.2 学生为什么还能选择继续", 2)
    add_body(doc, "在教学演示模式中，Level 3/4 会先拦截，然后允许学生选择“取消”或“继续体验危险后果”。这里的继续不是直接执行真实危险，而是进入安全的后果模拟。系统将 studentProceeded 或 studentCancelled 与原始危险事件关联，教师端可以看到“拦截 -> 选择 -> 结果”的完整链路。")
    add_label_paragraph(doc, "追问：如何避免重复记录？", "客户端分别上报 interception 和 choice，后端按 studentId、experimentId、runId、危险类型和时间窗口做关联；测试中验证了危险上报和拦截记录能够合并为一个 AI 事件，而不是重复计数。")
    add_heading(doc, "3.3 AI 问答链路", 2)
    add_label_paragraph(doc, "30 秒回答：", "问答入口有文本、离线和语音三种。Java 端优先调用 Python AI 服务，Python 可调用 OpenAI 兼容模型；如果模型不可用，Java 的 SmartQAService 使用本地知识库进行关键词匹配和安全回答。服务上使用超时、重试和熔断，问答失败不影响实验主流程。")
    add_body(doc, "本地知识库不是为了替代大模型，而是为了保证“至少能回答安全底线”。例如浓硫酸稀释、中和反应、氯气制备、酸碱指示剂等高频主题都可以离线回答。输出里会带来源、相关主题和公式，教师端可以查看问答日志。")
    add_heading(doc, "3.4 语音识别与 TTS", 2)
    add_body(doc, "语音识别采用 Vosk，优先走后端模型，Windows 展示程序在后端不可用时可以使用本地 DictationRecognizer 作为回退。VR 端把录音状态建模成 Idle、Recording、Recognizing、Answering、Speaking 和 Failed，避免“按钮已松开但请求还没结束”的状态混乱。语音命令和自然语言问题分开解析：确认、取消、下一步属于命令；其他内容进入问答链路。")
    add_table(doc, ["阶段", "输入", "输出", "失败时"], [
        ["录音", "麦克风音频", "AudioClip/WAV", "提示权限或设备不可用"],
        ["识别", "WAV/流式 chunk", "文字与置信度", "切换本地识别或文字输入"],
        ["理解", "命令/问题", "CommandType 或 QARequest", "提示重新提问"],
        ["回答", "模型或知识库", "文本答案", "返回离线知识库答案"],
        ["播报", "文本", "TTS 音频", "保留文字显示，不阻塞实验"],
    ], widths=[1.0, 1.7, 2.25, 1.35], font_size=8.8)
def evidence_and_ui(doc: Document):
    add_heading(doc, "第四章 教师端、数据模型与本机证据", 1)
    add_heading(doc, "4.1 教师端看什么", 2)
    add_body(doc, "教师端围绕“现在发生了什么、谁需要干预、课后如何复盘”组织页面。实时大屏展示在线学生、当前实验、风险事件和进度；实验管理查看资源和完成情况；操作日志保留每一步；AI 分析聚合问答主题和风险分布；成绩管理支持复核与导出。")
    add_image(doc, ASSET2 / "本机运行-数字大屏-实时.png", "图 3  本机运行的教师端实时大屏（演示数据用于验证页面与数据结构）", width=6.1)
    add_image(doc, ASSET2 / "本机运行-捕获探针遥测.png", "图 4  本机运行探针记录阶段、FPS、截图和运行时错误", width=6.15)
    add_heading(doc, "4.2 关键数据模型", 2)
    add_table(doc, ["对象", "核心字段", "用途"], [
        ["Student", "studentId、name、className", "识别学生与汇总学习记录"],
        ["Experiment", "experimentId、title、steps、riskLevel", "定义实验资源与步骤"],
        ["ExperimentRun", "runId、studentId、startedAt、status", "区分一次完整实验过程"],
        ["ExperimentLog", "operation、danger、dangerLevel、timestamp", "记录操作与风险"],
        ["QARecord", "question、answer、source、processingTimeMs", "分析问答质量和高频问题"],
        ["Score", "score、maxScore、mistakes、submittedAt", "自动评分与教师复核"],
    ], widths=[1.25, 3.15, 2.1], font_size=8.8)
    add_heading(doc, "4.3 为什么一定要有 runId", 2)
    add_label_paragraph(doc, "推荐回答：", "studentId 只能说明是谁，experimentId 只能说明做的是什么实验，runId 才能标识“这一次实验过程”。同一个学生重复练习同一个实验时，如果没有 runId，操作、问答和成绩会串在一起，教师端无法回放一次完整过程。")
    add_heading(doc, "4.4 本机证据怎么解释", 2)
    add_body(doc, "当前可以展示的证据包括：Windows 展示程序本机运行、localhost 教师端、系统健康接口、探针遥测、危险规则接口、文本和离线问答、真实 JPEG 视觉帧分析、Vosk 状态、成绩提交和 SSE 实时事件流。Quest/PICO 安装、真实手柄、麦克风和摄像头权限、局域网连接以及真实课堂教学效果，必须表述为待真机验收或后续采集。")
    add_label_paragraph(doc, "面试口径：", "我能证明代码、接口和本机闭环已经跑通；对于头显真机和课堂效果，我会把它们作为现场验收项，不把概念图或演示数据说成真实课堂数据。")
def engineering(doc: Document):
    add_heading(doc, "第五章 工程化实践与常见项目追问", 1)
    add_heading(doc, "5.1 测试怎么做", 2)
    add_label_paragraph(doc, "推荐回答：", "测试分三层。第一层是 Java 服务的单元测试，验证危险规则、问答服务、日志合并和控制器行为；第二层是 Python 的 pytest，验证请求模型和离线规则；第三层是 smoke.ps1 和集成测试，启动服务后调用关键接口，验证危险上报、学生选择、成绩提交、SSE 和视觉帧链路。")
    add_table(doc, ["测试类型", "测试对象", "本项目例子"], [
        ["单元测试", "一个类或一个规则", "DangerMonitorServiceTest、SmartQAServiceTest"],
        ["集成测试", "多个 Bean 或接口协同", "ChemVRWorkflowIntegrationTest"],
        ["冒烟测试", "部署后核心路径", "scripts/smoke.ps1"],
        ["编译检查", "客户端和后端可构建", "dotnet build、mvn test/package"],
    ], widths=[1.25, 2.15, 3.1], font_size=8.8)
    add_heading(doc, "5.2 如何处理服务异常", 2)
    add_body(doc, "服务异常处理遵循“主流程不依赖 AI”的原则。Python 调用设置超时，失败后由 Resilience4j 做有限重试和熔断；Java 端回退本地知识库；VR 端保留文字提示和离线模式。实时连接按 WebSocket、SSE、轮询三级降级，浏览器断线不会导致教师端永久停在旧数据。")
    add_heading(doc, "5.3 幂等性怎么理解", 2)
    add_label_paragraph(doc, "基础回答：", "幂等是同一个请求重复执行，最终结果仍然一致。网络重试、移动端超时和用户重复点击都会造成重复请求，所以成绩提交、危险选择和事件上报需要带 runId、事件标识或时间窗口，服务端不能简单地每收到一次就新增一条。")
    add_heading(doc, "5.4 安全怎么做", 2)
    add_bullet(doc, "认证：JWT 与 Refresh Token，密码使用 BCrypt，不在日志中输出明文密码。")
    add_bullet(doc, "接口：请求体使用 DTO/Schema 校验，限制长度、数值范围和枚举，避免异常输入拖垮服务。")
    add_bullet(doc, "部署：Docker 统一环境，配置通过环境变量注入，生产环境不把密钥写死在代码中。")
    add_bullet(doc, "审计：教师操作和学生危险选择入库，便于课后追溯。")
    add_heading(doc, "5.5 你遇到过的一个真实难点", 2)
    add_label_paragraph(doc, "推荐回答：", "我遇到的难点是危险事件“发现”和“学生选择”容易重复计数。最开始如果把两个动作都当成独立危险记录，教师端统计会偏大。后来把它拆成 interception 和 choice 两类事件，用 runId、危险类型和时间窗口做关联，既保留了过程，又避免重复计数。这个问题让我认识到，实时系统不仅要能显示，还要先定义清楚事件模型。")
    add_heading(doc, "5.6 如果问你“个人贡献是什么”", 2)
    add_label_paragraph(doc, "可替换模板：", "我主要负责项目的整体技术串联和核心闭环，包括 VR 端与后端接口对接、危险操作拦截、AI 问答入口、教师端实时数据和自动化验收材料。团队成员分别负责后端、AI 或美术时，我会把接口契约、字段和测试场景先对齐，再把各模块联调起来。")
def project_qa(doc: Document):
    add_heading(doc, "第六章 高频项目面试问题", 1)
    questions = [
        ("为什么不用普通网页，而要做 VR？",
         "普通网页适合展示知识，VR 更适合训练“动作顺序、空间位置和危险后果”。我们的差异不是 3D 外观，而是学生要自己抓取、倾倒和搅拌，系统还会记录错误动作并在安全环境中模拟后果。",
         "追问会落到交互真实性和教学效果。可以补充：当前已完成本机展示程序和交互脚本验证，真机手柄和课堂效果还要现场验收。"),
        ("为什么选择 Spring Boot？",
         "团队需要稳定的业务服务、成熟的数据库生态、统一的鉴权和测试工具。Spring Boot 可以快速组织 Controller、Service、Repository，适合把实验、成绩、日志和教师端 API 做成清晰的业务模块。",
         "不要只说“因为大家都会”。要说出生态、事务、测试和工程维护的取舍。"),
        ("为什么 AI 服务用 Python FastAPI？",
         "语音、视觉和模型 SDK 在 Python 生态里更丰富，FastAPI 又能用类型模型快速定义接口。Java 负责业务一致性，Python 负责 AI 能力，这样两边边界比较清楚。",
         "追问可能是为什么不全部用 Python。回答：业务事务、权限和已有 Java 代码放在 Java；AI 依赖则独立部署。"),
        ("大模型答错怎么办？",
         "安全规则不交给大模型单独决定。危险操作先经过确定性的规则引擎；问答优先使用本地安全知识库和上下文，模型输出还要经过超时、来源记录和教师端可追溯。模型不可用时回退离线答案。",
         "可以承认：当前不是完整 RAG 评测系统，后续会补充知识库召回评估、答案审核和化学题集测试。"),
        ("你们的危险判定准确率是多少？",
         "对已经编码的明确危险模式，规则引擎是确定性匹配，不用“猜”。但这不等于对所有自然语言和所有真机动作都达到了某个统一准确率。当前证据是规则、接口和自动化测试已经通过，复杂视觉场景和真机体验仍需单独验收。",
         "这类问题不要直接背一个没有测量来源的百分比。"),
        ("如果 Java 服务挂了，VR 还能不能用？",
         "核心实验可以保留本地步骤和安全提示，联网能力如成绩同步、教师端实时数据会暂时不可用。重新连接后通过 runId 和本地缓存补传。AI 相关功能也会退回文字提示或离线知识库。",
         "如果当前实现还没有完整离线补传，就说“架构上预留，当前重点验证的是 AI 和实时服务降级”。"),
        ("教师端实时数据是怎么来的？",
         "VR 上报操作和进度，Java 保存并产生实时事件。教师端优先 WebSocket，断开后 SSE，再断开就轮询。通知只触发刷新，真正展示的数据通过快照接口拉取。",
         "追问可以问为什么不用一直轮询，回答是降低延迟和无效请求，同时保留轮询作为可靠兜底。"),
        ("项目中最体现工程能力的地方是什么？",
         "不是页面数量，而是闭环：同一个 runId 把操作、危险拦截、学生选择、问答、成绩和教师端视图串起来；同时有测试、探针和降级，出问题能定位而不是只看最终界面。",
         "把工程能力落到数据链路和失败处理，不要只说“代码量大”。"),
        ("这个项目最大的不足是什么？",
         "目前最大不足是真机和课堂实证数据还没有完全闭环。代码、接口、本机演示和自动化验收已经具备，但 Quest/PICO 的安装、真实手柄、麦克风/摄像头权限和学生前后测需要现场完成。下一步会按验收表逐项补齐。",
         "能主动说不足，通常比被老师指出后再承认更可信。"),
    ]
    for q, a, f in questions:
        add_heading(doc, q, 2)
        add_label_paragraph(doc, "推荐回答：", a)
        add_label_paragraph(doc, "追问方向：", f, color=TEAL)
def java_spring(doc: Document):
    add_heading(doc, "第七章 Java 与 Spring Boot 八股", 1)
    add_body(doc, "这一章不要死背定义。面试官通常会从项目里的 Controller、Service、Repository、事务、异常处理和并发继续追问。建议先背每个问题的第一句，再根据追问补充。")
    qas = [
        ("Java 中 == 和 equals 有什么区别？", "== 比较基本类型的值，比较对象时比较引用地址；equals 用来比较对象逻辑上的内容，但是否真正按内容比较取决于类有没有重写它。", "项目里的 DTO、实体和日志对象如果要放进 Set 或作为 Map key，还需要同时正确重写 hashCode。"),
        ("HashMap 的基本原理是什么？", "HashMap 根据 key 的 hash 定位桶，发生冲突时在桶内继续比较 key。平均查找接近 O(1)，但要注意 key 的 hashCode 和 equals 必须一致。", "不要只背“数组加链表”。Java 8 之后桶内元素过多可能树化，具体阈值属于实现细节。"),
        ("ArrayList 和 LinkedList 怎么选？", "ArrayList 连续存储，按下标访问快，适合读取；LinkedList 插入删除在已定位节点时方便，但随机访问慢。业务列表和查询结果通常优先 ArrayList。", "本项目危险规则列表和知识库遍历以读取为主，ArrayList/LinkedHashMap 更自然。"),
        ("什么是异常？checked 和 unchecked 怎么区别？", "异常是程序运行过程中出现的非正常情况。checked 异常要求编译期处理，unchecked 通常继承 RuntimeException，更多用于参数错误、状态错误等。", "接口层要统一异常响应，不能把堆栈和敏感信息直接返回前端。"),
        ("Spring IOC 和 DI 是什么？", "IOC 是对象创建和依赖管理交给容器；DI 是容器把依赖注入到对象中。好处是降低耦合、方便测试和替换实现。", "本项目的 Service、Client、Repository 都由 Spring 管理，测试时可以用 MockBean 替换 Python AI 客户端。"),
        ("Spring AOP 能做什么？", "AOP 把日志、事务、鉴权、监控等横切逻辑从业务代码中抽离，通过代理在方法执行前后织入。", "Resilience4j 的 @CircuitBreaker、@Retry 就是围绕调用方法提供统一的故障治理。"),
        ("Spring Boot 自动配置是什么？", "Spring Boot 根据 classpath、配置和条件注解自动创建常用 Bean，减少样板配置；但真正生效的条件仍然可以通过日志和 Actuator 查看。", "不要把自动配置理解成“什么都不用配”。数据库、端口、跨域、JWT 和外部服务地址仍然要显式配置。"),
        ("事务的四个特性是什么？", "ACID：原子性、一致性、隔离性、持久性。比如成绩提交和实验运行状态更新需要保证不会只成功一半。", "如果一个请求同时写日志和统计，事务边界应放在业务服务层，而不是控制器层。"),
        ("Spring 事务为什么会失效？", "常见原因是同类内部自调用绕过代理、方法不是 public、异常被吞掉、事务管理器没有生效或使用了错误的传播行为。", "回答时说明“事务依赖代理”比只说注解更深入。"),
        ("JWT 为什么不需要服务端保存 Session？", "JWT 把用户身份和过期时间签名后放在令牌中，服务端验证签名即可；代价是令牌撤销和过期前更新更复杂，所以通常配合 Refresh Token 和较短的 Access Token。", "面试可提到后端接口要校验角色、过期时间和签名算法，不能只 decode 不 verify。"),
    ]
    for q, a, p in qas:
        add_heading(doc, q, 2)
        add_label_paragraph(doc, "短答：", a)
        add_label_paragraph(doc, "结合项目：", p, color=TEAL)
def python_ai(doc: Document):
    add_heading(doc, "第八章 Python FastAPI 与 AI 基础", 1)
    qas = [
        ("FastAPI 为什么适合做 AI 服务？", "FastAPI 基于 ASGI，支持异步请求和自动生成 OpenAPI 文档；配合 Pydantic 可以在入口处完成字段、长度和范围校验。", "本项目的 QARequest、OperationPayload、VisionAnalyzePayload 就是这一层的契约。"),
        ("同步和异步有什么区别？", "同步调用会等待当前任务结束；异步可以在等待网络或模型响应时让出执行权，提高并发处理效率。异步不等于多线程，也不代表 CPU 密集任务自动变快。", "模型调用、语音上传和流式请求适合异步；复杂图像计算仍要关注 CPU 占用。"),
        ("Pydantic 校验解决什么问题？", "它把外部 JSON 转成有约束的 Python 对象，提前拦截过长字符串、非法温度和超范围分数，减少脏数据进入业务逻辑。", "例如温度限制在 -50 到 500，score 限制在合理范围。"),
        ("Vosk 和在线语音识别有什么区别？", "Vosk 可以本地离线运行，隐私和稳定性好，不依赖外网；在线服务通常模型更大、效果可能更好，但受网络、成本和服务可用性影响。", "项目用 Vosk 做安全兜底，外部大模型是可切换能力，不让核心实验依赖外网。"),
        ("OpenCV 在项目中做什么？", "OpenCV 负责对上传的图像帧做基础视觉分析，例如颜色、液位、倾角和距离等特征；它更适合明确、可解释的规则，不是万能的三维理解模型。", "当前视觉接口和真实 JPEG 帧分析已经可以在本机验证，复杂真机摄像头闭环仍需要现场验收。"),
        ("什么是 RAG？", "RAG 是先从知识库检索相关内容，再把检索结果作为上下文交给大模型生成答案。它能降低模型胡说，但效果取决于知识库质量、切分、召回和答案评测。", "当前项目已经有本地知识库兜底，完整向量检索和系统化评测可作为后续增强。"),
        ("如何减少大模型幻觉？", "缩小问题范围、加入可信知识库、要求引用依据、设置拒答条件、对高风险结论使用规则校验，并对答案做离线题集评测。", "危险化学规则必须规则优先，不能让模型自由决定是否放行。"),
        ("为什么 AI 接口要设置超时和熔断？", "模型服务可能慢、失败或被限流。如果一直等待，会占满线程和连接；熔断可以快速失败，降级到本地答案，恢复后再尝试。", "SmartQAService 上使用 @CircuitBreaker 和 @Retry，体现了调用方治理。"),
        ("语音命令和问答怎么区分？", "先做轻量关键词解析，确认、取消、下一步、重置等命中命令；命令没有命中时，才把文本送入问答。危险状态下，确认/取消的优先级要高于普通的“继续实验”。", "本项目曾专门测试“有危险时继续必须进入确认逻辑”，避免语音优先级错误。"),
    ]
    for q, a, p in qas:
        add_heading(doc, q, 2)
        add_label_paragraph(doc, "短答：", a)
        add_label_paragraph(doc, "结合项目：", p, color=TEAL)
    add_code(doc, """class OperationPayload(BaseModel):
    studentId: str = Field(default="", max_length=64)
    operation: str = Field(default="", max_length=300)
    temperature: float = Field(default=0.0, ge=-50.0, le=500.0)""", "面试时可指向：backend/app/schemas.py")
def db_network(doc: Document):
    add_heading(doc, "第九章 数据库、Redis 与网络八股", 1)
    add_heading(doc, "9.1 数据库基础", 2)
    qas = [
        ("为什么选择 PostgreSQL？", "PostgreSQL 事务、约束、JSON 能力和查询能力完整，适合保存实验运行、操作日志、问答和成绩等结构化数据。", "演示阶段可以使用本地配置或容器，生产部署用 Docker Compose 固定版本。"),
        ("什么是主键、外键和索引？", "主键唯一标识一行；外键表达表之间的引用关系；索引是为了加快查询，但会增加写入和存储成本。", "runId、studentId、experimentId 和 timestamp 是教师端查询常用条件，需要根据实际查询建立组合索引。"),
        ("为什么日志不能只存一段 JSON？", "纯 JSON 灵活但不利于约束、统计和索引。结构化字段便于查风险等级、学生、实验和时间；对于变化大的附加信息，再考虑 JSON 字段。", "项目的危险、问答、成绩和运行记录都需要被教师端聚合，所以核心字段要结构化。"),
        ("什么是数据库隔离级别？", "隔离级别控制并发事务之间互相可见的程度，从低到高通常是读未提交、读已提交、可重复读、串行化。隔离越强，锁和性能成本通常越高。", "一般业务使用数据库默认隔离级别，再针对冲突场景做约束和幂等，而不是一味提高到串行化。"),
        ("Redis 在项目中适合放什么？", "Redis 适合缓存热点数据、短期会话、限流计数、幂等键和实时连接状态；不适合替代 PostgreSQL 作为长期业务事实库。", "教师端实时通知可以使用短期状态或计数，但最终成绩和日志仍要落 PostgreSQL。"),
        ("HTTP 常见方法和状态码？", "GET 查询、POST 创建或触发动作、PUT/PATCH 更新、DELETE 删除；200 表示成功、201 创建成功、400 请求错误、401 未认证、403 无权限、404 不存在、500 服务异常。", "接口设计时要让状态码和业务错误体保持一致，便于 Unity、教师端和脚本统一处理。"),
        ("SSE 和 WebSocket 区别？", "SSE 是服务端到客户端的单向事件流，基于 HTTP，浏览器接入简单；WebSocket 是双向长连接，适合需要互动或低延迟双向通信的场景。", "教师端主要接收实时刷新，WebSocket 首选，SSE 做降级，轮询做最终兜底。"),
        ("什么是 CORS？", "CORS 是浏览器跨域资源共享机制，服务端通过响应头声明哪些来源、方法和请求头可以访问。VR 原生客户端不受浏览器 CORS 约束，但教师端页面会受影响。", "局域网部署时要把平板来源加入白名单，而不是无条件允许所有来源。"),
    ]
    for q, a, p in qas:
        add_heading(doc, q, 2)
        add_label_paragraph(doc, "短答：", a)
        add_label_paragraph(doc, "结合项目：", p, color=TEAL)
    add_heading(doc, "9.2 SQL 练习题", 2)
    add_code(doc, """-- 查询某次实验中风险等级最高的 5 条记录
SELECT operation, danger_type, danger_level, timestamp
FROM experiment_log
WHERE run_id = :runId AND is_danger = true
ORDER BY danger_level DESC, timestamp DESC
LIMIT 5;""", "先看懂 where、order by、limit，再尝试自己改成按学生统计。")
def unity_vr(doc: Document):
    add_heading(doc, "第十章 Unity 团结引擎与 VR 基础", 1)
    qas = [
        ("XR Interaction Toolkit 解决什么问题？", "它提供 XR 抓取、射线交互、交互器和交互对象等通用组件，让开发者不用从头处理手柄输入、抓取状态和交互事件。", "项目里的抓取、倾倒和按钮射线都在此基础上扩展安全逻辑。"),
        ("为什么 VR 交互要用状态机？", "一个危险动作不是瞬间完成的，通常经历检测、提示、等待选择、执行或取消、记录和恢复。状态机能把这些阶段明确分开，避免多个按钮和协程互相覆盖。", "DangerResponseState 包含 NoDanger、AwaitingConfirmation、DangerPlaying 等状态。"),
        ("VR 眩晕怎么降低？", "减少不必要的连续移动，优先固定机位或瞬移，保持稳定地平线，控制帧率和延迟，给用户暂停与重新定位入口。", "实验室场景以操作为主，不需要高速移动；性能监控器记录 FPS，真机体验仍需现场测。"),
        ("为什么关注 72 FPS？", "VR 头显对帧率和延迟更敏感，低帧率会造成拖影和眩晕。72 FPS 是常见的体验目标，但最终还要结合设备、分辨率和场景复杂度实测。", "项目已有性能监控和捕获探针，目标指标与实际测量要分开。"),
        ("Unity 中协程是什么？", "协程可以把一个跨多帧的流程写成顺序代码，例如等待网络请求、播放危险后果或延迟隐藏提示。它不是新线程，重 CPU 任务仍会阻塞主线程。", "语音请求、危险模拟和 UI 动画中都使用了协程。"),
        ("如何防止对象池或事件监听造成内存问题？", "在 OnEnable/OnDisable 或 Start/OnDestroy 中成对订阅和取消事件；长生命周期单例要谨慎保存对象引用；重复进入场景时清理协程和旧状态。", "DangerWarningController 提供 ResetForReplay，确保录制重播不会把上一次危险状态带到下一次。"),
        ("C# 中 async/await 与协程怎么选？", "Unity UI 和逐帧动画适合协程；纯网络或文件任务可以使用 async/await，但要注意回到主线程更新 Unity 对象。选择依据是任务生命周期和线程模型，不是哪个更高级。", "现有项目大量使用 UnityWebRequest + 协程，便于和场景生命周期结合。"),
    ]
    for q, a, p in qas:
        add_heading(doc, q, 2)
        add_label_paragraph(doc, "短答：", a)
        add_label_paragraph(doc, "结合项目：", p, color=TEAL)
def os_concurrency_git(doc: Document):
    add_heading(doc, "第十一章 操作系统、并发与 Git 基础", 1)
    qas = [
        ("进程和线程有什么区别？", "进程是资源分配的基本单位，线程是 CPU 调度的基本单位。同一进程的线程共享内存，因此通信快但需要同步；不同进程隔离更强但通信成本更高。", "Java 服务、Python 服务和 VR 客户端是不同进程；同一服务内部还会有线程池处理请求。"),
        ("什么是竞态条件？", "多个线程或请求同时读写共享数据，结果依赖执行顺序，就可能产生竞态。解决思路是锁、原子操作、数据库约束、队列或让操作幂等。", "危险选择重复提交、实时计数和成绩更新都要考虑并发。"),
        ("线程池为什么比每次创建线程好？", "线程池复用线程、限制并发数量、降低创建销毁开销，并能统一排队和拒绝策略。线程池过大也会造成上下文切换和资源争抢。", "模型请求、数据库连接和 Web 请求都应使用受控资源池。"),
        ("死锁的四个必要条件？", "互斥、占有且等待、不可剥夺、循环等待。破坏其中任意一个条件都可以避免死锁，工程上常用固定加锁顺序和超时。", "面试不必展开太多，重点是能说出预防方法。"),
        ("Git 中 merge 和 rebase 怎么区别？", "merge 保留分支合并历史，rebase 把提交重新放到目标分支顶部，历史更线性。公共分支上的历史不要随意 rebase，避免改写别人已经拉取的提交。", "提交信息要围绕功能和修复，不要把大文件和临时截图无脑提交。"),
        ("一次完整的 Git 提交流程？", "查看状态、确认差异、只暂存相关文件、提交、运行测试、再推送。不要先 git add . 再忽略自己没看过的改动。", "当前工作区有大量附件和运行产物，面试时可以强调通过 .gitignore 和输出目录隔离工程文件。"),
    ]
    for q, a, p in qas:
        add_heading(doc, q, 2)
        add_label_paragraph(doc, "短答：", a)
        add_label_paragraph(doc, "结合项目：", p, color=TEAL)
def fundamentals(doc: Document):
    add_heading(doc, "第十二章 给基础不牢同学的入门补齐", 1)
    add_body(doc, "这一章只讲面试最常用的底层概念。你不需要一次掌握所有细节，但要能把一个请求从浏览器或 VR 端讲到数据库，再讲回页面。")
    add_heading(doc, "12.1 一次 HTTP 请求到底发生了什么", 2)
    for idx, item in enumerate([
        "客户端根据 URL 找到服务器地址，建立 TCP 连接；HTTPS 还会进行 TLS 握手。",
        "客户端发送请求行、请求头和请求体。JSON 通常放在请求体里，Content-Type 表示格式。",
        "服务器根据路径和方法找到 Controller，解析参数并做权限与校验。",
        "Service 执行业务逻辑，可能查询数据库、调用 Redis 或请求 Python AI 服务。",
        "服务器返回状态码、响应头和 JSON 结果。客户端根据结果更新界面或显示错误。",
    ], 1):
        add_number(doc, item, number=idx)
    add_heading(doc, "12.2 JSON 看起来是什么", 2)
    add_code(doc, """{
  "studentId": "demo-001",
  "experimentId": "sulfuric-acid-dilution",
  "runId": "run-20261018-001",
  "operation": "水倒入浓硫酸",
  "temperature": 25.0
}""", "读法：大括号是对象，冒号左边是字段名，右边是字段值；数组用方括号。")
    add_heading(doc, "12.3 Controller、Service、Repository 怎么分", 2)
    add_table(doc, ["层", "做什么", "不要做什么"], [
        ["Controller", "接收请求、调用服务、返回响应", "不要堆完整业务和 SQL"],
        ["Service", "组织业务规则、事务、调用多个组件", "不要依赖 HTTP 页面细节"],
        ["Repository/DAO", "访问数据库", "不要决定业务是否危险"],
        ["DTO/Schema", "定义输入输出契约", "不要直接暴露所有数据库字段"],
    ], widths=[1.3, 2.9, 2.3])
    add_heading(doc, "12.4 什么是接口契约", 2)
    add_body(doc, "接口契约就是双方约定的路径、方法、字段、类型、状态码和错误格式。VR 端和 Java 后端如果一个字段叫 runId、另一个叫 runID，或者一个返回数组、另一个返回对象，功能就会在联调时失败。项目中把字段、默认值、长度限制和统一响应体当成契约管理。")
    add_heading(doc, "12.5 SQL 最基本的四个动作", 2)
    add_table(doc, ["动作", "关键词", "例子"], [
        ["查", "SELECT", "SELECT * FROM experiment_log"],
        ["增", "INSERT", "INSERT INTO score (...) VALUES (...)"],
        ["改", "UPDATE", "UPDATE run SET status='DONE'"],
        ["删", "DELETE", "DELETE FROM qa_record WHERE id=?"],
    ], widths=[1.0, 1.1, 4.4])
    add_heading(doc, "12.6 你现在最该先补什么", 2)
    add_bullet(doc, "先补 HTTP、JSON、SQL、异常和 Git；这些是所有后端和全栈项目都会问的共同语言。")
    add_bullet(doc, "再补 Java 集合、Spring IOC、事务、JWT 和 Redis；它们直接对应项目代码。")
    add_bullet(doc, "最后补 AI、VR 和性能细节；先能讲清主链路，再讲优化。")
def learning_and_reflection(doc: Document):
    add_heading(doc, "第十三章 我在这个项目中学到了什么", 1)
    add_body(doc, "面试官问“你从项目中学到了什么”，不要回答“学会了很多技术”。更好的回答是把学习写成从问题到能力的变化。")
    add_table(doc, ["原来只会", "通过项目学会", "可以怎么说"], [
        ["只会写页面或单个脚本", "理解客户端、后端、AI 和数据库如何协作", "我开始用接口和事件思考，而不是只盯一个页面"],
        ["只关注功能成功", "开始考虑超时、重试、幂等和降级", "我意识到失败路径和正常路径同样重要"],
        ["把数据存在一个列表里", "理解 runId、日志模型和查询需求", "我学会先设计数据关系，再写页面"],
        ["只会手动点按钮", "会用测试和脚本复核核心闭环", "我能把一次演示变成可重复的验收流程"],
        ["不敢面对追问", "能区分已验证、待验收和目标", "我会用证据边界回答，而不是用术语掩盖不确定"],
    ], widths=[1.45, 2.45, 2.65], font_size=8.7)
    add_heading(doc, "13.1 可直接背的回答", 2)
    add_label_paragraph(doc, "推荐回答：", "这个项目让我最大的变化，是从“把功能做出来”转向“把系统做成可以验证、可以失败、可以追溯的闭环”。我学会了用接口契约连接 VR、Java 和 Python，用 runId 管理一次完整实验，用规则引擎保证安全底线，再用 AI 做问答和辅助分析。与此同时，我也认识到本机跑通不等于真机和课堂完成，所以现在会主动区分证据边界，并为下一步验收准备测试表。")
    add_heading(doc, "13.2 项目中可以继续深入的方向", 2)
    add_bullet(doc, "把当前本地知识库升级为带来源引用的 RAG，并建立化学安全题集做离线评测。")
    add_bullet(doc, "在 Quest/PICO 真机完成手柄、裸手、权限、局域网和帧率验收。")
    add_bullet(doc, "采集匿名化的前后测、危险操作次数、完成时间和满意度，验证教学效果。")
    add_bullet(doc, "补充端到端压测和链路追踪，把目标性能指标变成可复现报告。")
def interview_process(doc: Document):
    add_heading(doc, "第十四章 面试流程与临场回答", 1)
    add_heading(doc, "14.1 面试官通常怎么问", 2)
    add_table(doc, ["阶段", "常见问题", "你的目标"], [
        ["自我介绍", "项目是什么、你负责什么", "先讲价值，再讲技术栈"],
        ["项目深挖", "一个功能怎么实现", "按数据流讲，不要散点罗列"],
        ["技术八股", "Spring、数据库、网络、并发", "先定义，再绑定项目"],
        ["反问和质疑", "哪里没做完、为什么这么选", "承认证据边界，给改进方案"],
    ], widths=[1.2, 2.9, 2.4])
    add_heading(doc, "14.2 不会的问题怎么回答", 2)
    add_label_paragraph(doc, "模板 A：知道方向但细节不确定：", "我理解它解决的是……，在这个项目里对应……。具体到某个底层实现，我不想凭印象乱说；我会先看官方文档和最小复现，再用测试确认。")
    add_label_paragraph(doc, "模板 B：项目还没做完：", "这一项目前不是已实测结果。我们已经完成了……，剩下的是……的现场验收。我的下一步会用……指标和……证据补齐。")
    add_label_paragraph(doc, "模板 C：被问到个人贡献：", "我负责的是……，具体落在……文件、接口或测试上。团队协作时我通过……和……把模块联调起来。")
    add_heading(doc, "14.3 反问面试官的三个好问题", 2)
    add_bullet(doc, "这个岗位更看重业务落地、工程质量还是算法研究？我可以按侧重点准备一个更完整的案例。")
    add_bullet(doc, "团队现在的服务拆分、测试和发布流程大概是什么样？")
    add_bullet(doc, "如果我入职，前三个月最希望我解决的一个问题是什么？")
    add_heading(doc, "14.4 项目讲解的黄金顺序", 2)
    for idx, item in enumerate(["业务痛点", "用户和场景", "整体架构", "一个核心闭环", "异常与降级", "测试证据", "个人贡献", "不足和计划"], 1):
        add_number(doc, item, number=idx)
def seven_day_plan(doc: Document):
    add_heading(doc, "第十五章 面试前七天复习计划", 1)
    add_table(doc, ["天数", "主题", "完成标准"], [
        ["第 1 天", "项目总览、1 分钟介绍、技术栈", "不看稿讲完项目和个人职责"],
        ["第 2 天", "危险操作闭环、runId、日志模型", "画出事件流并解释取消/继续"],
        ["第 3 天", "AI、Vosk、FastAPI、降级", "解释模型不可用时系统怎么活"],
        ["第 4 天", "Spring Boot、事务、JWT、测试", "回答 10 个 Java/Spring 八股"],
        ["第 5 天", "SQL、Redis、HTTP、SSE/WebSocket", "手写一条查询并解释实时链路"],
        ["第 6 天", "Unity/VR、性能、边界", "说清真机已验收与待验收项"],
        ["第 7 天", "模拟面试和复盘", "录音 20 分钟，修正口头禅和过度承诺"],
    ], widths=[1.0, 2.55, 3.0], font_size=9)
    add_heading(doc, "每天的 30 分钟循环", 2)
    for idx, item in enumerate([
        "5 分钟：快速看目录和速记卡。",
        "10 分钟：脱稿讲一个模块，不看正文。",
        "10 分钟：回答三个追问，特别练“为什么”和“如果失败怎么办”。",
        "5 分钟：把今天卡住的术语记成一句自己的话。",
    ], 1):
        add_number(doc, item, number=idx)
    add_heading(doc, "最后检查清单", 2)
    for item in [
        "我能说清项目解决什么问题，而不是只报技术名词。",
        "我能画出 VR -> Java -> Python -> 数据库的主链路。",
        "我能解释一个危险操作如何被发现、拦截、选择和记录。",
        "我能区分本机已验证、真机待验收和目标指标。",
        "我能在不确定时诚实回答，并给出验证方法。",
    ]:
        add_bullet(doc, item)


def detailed_walkthroughs(doc: Document):
    add_heading(doc, "第十六章 从零走通一条完整请求", 1)
    add_body(doc, "如果你现在只记得“VR、Java、Python、数据库”几个名词，面试时还是容易乱。最重要的是把一个具体动作从头到尾讲清楚。本节用“学生把水倒入浓硫酸”这个例子，把每一层都拆开。")
    add_heading(doc, "16.1 先看人话版", 2)
    add_body(doc, "学生在 VR 里拿起装水的烧杯，向装有浓硫酸的烧杯倾斜。Unity 发现发生了倾倒动作，于是组装一条操作消息；Java 收到后调用安全规则，判断这是最高等级危险；Java 把判定结果返回给 Unity；Unity 暂停操作、弹出警告并发出触觉反馈；学生点击取消或继续体验；这个选择再次被记录，教师端收到刷新通知后更新风险时间线。")
    add_heading(doc, "16.2 第一步：客户端产生什么数据", 2)
    add_body(doc, "VR 端不应该把“场景里某个物体的 Transform 坐标”直接交给后端。后端真正关心的是可理解的业务事件，例如谁、在什么实验、哪次运行中、做了什么动作、涉及什么物质。这样后端不需要知道 Unity 场景层级，也方便以后换成网页或其他客户端。")
    add_code(doc, """{
  "studentId": "demo-001",
  "experimentId": "sulfuric-acid-dilution",
  "runId": "run-20261018-001",
  "operation": "pour",
  "operationType": "liquid_transfer",
  "liquidA": "water",
  "liquidB": "concentrated_sulfuric_acid",
  "temperature": 25.0,
  "volume": 20.0
}""", "读法：客户端上报的是业务事实，不是 Unity 内部对象。")
    add_heading(doc, "16.3 第二步：后端为什么先校验再判断", 2)
    add_body(doc, "外部请求都不能直接相信。请求可能缺字段、字段过长、温度异常，甚至有人故意发送大量数据。FastAPI 的 Pydantic 模型会先做长度和范围校验；Java 端也要做 DTO 校验。校验通过以后，业务规则才开始运行。")
    add_table(doc, ["检查", "例子", "失败时的结果"], [
        ["字段长度", "operation 不超过 300 个字符", "返回 400，不进入规则"],
        ["数值范围", "temperature 在 -50 到 500 之间", "返回参数错误"],
        ["身份字段", "studentId、runId 不为空", "拒绝无法追踪的事件"],
        ["业务关系", "runId 属于该学生和实验", "避免串写其他实验"],
    ], widths=[1.35, 3.05, 2.15], font_size=8.8)
    add_heading(doc, "16.4 第三步：规则引擎如何做决定", 2)
    add_body(doc, "规则引擎的核心思想是“先做最确定、最危险的判断”。它先识别液体和动作，再检查是否命中“水进入浓硫酸”。命中后直接返回等级 4，不再等待大模型。因为安全底线不能依赖网络和概率输出。")
    add_code(doc, """DangerVerdict {
  danger: true,
  level: 4,
  danger_type: "chemical_reaction",
  feedback: "严禁将水倒入浓硫酸，应将酸缓慢倒入水中并搅拌"
}""", "DangerVerdict 是规则层和上层 UI 之间的稳定数据结构。")
    add_heading(doc, "16.5 第四步：Unity 收到结果后做什么", 2)
    for idx, item in enumerate([
        "把返回结果解析成 C# 对象。",
        "根据 level 选择提示、警告或极度危险面板。",
        "暂停继续倾倒的动作，避免学生在弹窗出现时仍然改变液体状态。",
        "播放对应的声音和触觉反馈，让学生知道系统确实拦截到了动作。",
        "等待学生做出取消或继续体验的选择。",
        "把选择和原危险事件关联上报，最后进入后果模拟或安全退出。",
    ], 1):
        add_number(doc, item, number=idx)
    add_heading(doc, "16.6 第五步：教师端为什么能看到它", 2)
    add_body(doc, "Java 保存事件以后会通知实时连接。教师端收到的可能只是“danger changed”这样的刷新信号，然后重新请求权威快照。这样做的好处是：即使某一次推送丢失，页面也可以通过下一次轮询或重新拉取恢复，不会永久显示旧状态。")
    add_heading(doc, "16.7 面试时的完整回答", 2)
    add_label_paragraph(doc, "直接回答：", "以水入酸为例，VR 端把动作转换为带 studentId、experimentId 和 runId 的 JSON 事件，Java 端先校验参数，再用确定性危险规则判断等级 4。结果返回 VR 后，客户端暂停倾倒、显示警告、给出触觉反馈并等待学生选择；选择和后果模拟再次入库，教师端通过 WebSocket/SSE 收到刷新通知，再拉取快照显示风险时间线。")

    add_heading(doc, "第十七章 危险拦截不是一个弹窗", 1)
    add_body(doc, "很多初学者会把危险拦截理解成 if 命中就弹窗。真正完整的系统至少要处理“发现、阻断、选择、记录、恢复”五个阶段。少了任何一个阶段，都会出现记录不完整、重复计数或状态卡死。")
    add_heading(doc, "17.1 五个阶段分别做什么", 2)
    add_table(doc, ["阶段", "系统动作", "如果没做好会怎样"], [
        ["发现", "规则或视觉服务识别危险候选", "危险动作漏掉"],
        ["阻断", "暂停交互、冻结液体合成或停止下一步", "弹窗出现但危险仍执行"],
        ["选择", "学生取消或继续体验后果", "无法区分学生是否理解并主动选择"],
        ["记录", "保存 interception 和 choice", "教师端只看到结果，看不到过程"],
        ["恢复", "关闭面板、清理协程、恢复安全状态", "下一次实验继承上一次旧状态"],
    ], widths=[1.1, 3.0, 2.45], font_size=8.8)
    add_heading(doc, "17.2 为什么要拆 interception 和 choice", 2)
    add_body(doc, "“系统发现危险”与“学生选择继续”是两个不同事实。前者证明系统拦截发生了，后者说明学生如何响应。如果只存最终结果，就无法知道学生是主动取消，还是系统根本没有检测到。项目中分别上报这两个事件，再用 runId、危险类型和时间窗口关联。")
    add_heading(doc, "17.3 状态机怎么读", 2)
    add_code(doc, """NoDanger
   -> WarningShown
   -> AwaitingConfirmation
      -> ConfirmedCancel -> NoDanger
      -> DangerPlaying -> DangerCompleted -> NoDanger""", "把状态机想成交通灯：每个状态只允许少数合法的下一步。")
    add_heading(doc, "17.4 常见 bug 和排查顺序", 2)
    add_table(doc, ["现象", "优先检查", "常见原因"], [
        ["弹窗出现但液体仍混合", "拦截调用点和物理脚本", "只改了 UI，没有冻结实际交互"],
        ["一次危险显示两条记录", "interception/choice 关联", "两个接口都被当作独立危险事件统计"],
        ["取消后下一次还显示旧弹窗", "ResetForReplay、协程清理", "旧 Coroutine 或旧 event 没有清掉"],
        ["语音“继续”绕过确认", "命令优先级", "NextStep 在 ConfirmDanger 之前执行"],
    ], widths=[2.05, 2.2, 2.3], font_size=8.6)
    add_heading(doc, "17.5 你可以这样解释个人理解", 2)
    add_label_paragraph(doc, "容易理解的说法：", "我后来发现，安全功能不是把危险文字显示出来就结束了。真正重要的是让动作停下来、让学生做选择、把选择记录下来，并且让系统能干净地回到下一次实验。")

    add_heading(doc, "第十八章 AI 问答从输入到回答", 1)
    add_body(doc, "AI 问答也可以按一条流水线理解。不要把它说成“调用大模型返回文字”，而要说清楚输入、上下文、模型选择、兜底和记录。")
    add_heading(doc, "18.1 四层问答链路", 2)
    add_table(doc, ["层", "通俗解释", "项目实现"], [
        ["入口层", "学生用文字或语音提出问题", "QARequest、Vosk 识别结果"],
        ["安全层", "先判断是不是危险命令或安全底线问题", "确认/取消优先，规则引擎先判"],
        ["回答层", "优先用模型，模型失败则查本地知识", "PythonAiClient、SmartQAService"],
        ["记录层", "把问题、答案、来源和耗时保存", "QARecord、教师端问答统计"],
    ], widths=[1.1, 2.9, 2.4], font_size=8.8)
    add_heading(doc, "18.2 一个问题的实际处理", 2)
    for idx, item in enumerate([
        "学生说：“浓硫酸怎么稀释？”",
        "Vosk 把音频转成文字，并返回置信度。",
        "客户端先判断这句话是不是“确认、取消、下一步”等控制命令；不是，就进入问答。",
        "Java 把问题、学生、实验和运行上下文传给 Python AI 服务。",
        "Python 如果启用模型，就请求 OpenAI 兼容接口；如果不可用，Java 使用本地知识库。",
        "回答返回文本、来源、相关主题和公式，客户端显示并可通过 TTS 播报。",
        "问答记录写入数据库，教师端可以统计高频问题和回答来源。",
    ], 1):
        add_number(doc, item, number=idx)
    add_heading(doc, "18.3 为什么要保留本地知识库", 2)
    add_body(doc, "大模型回答能力强，但网络、密钥、限流和模型服务都可能出问题。浓硫酸稀释这种高频安全问题，其实可以用经过审核的本地答案稳定回答。这样系统在没有网络时仍然能给出正确的安全底线，而不是直接显示“服务异常”。")
    add_heading(doc, "18.4 为什么不能让大模型直接决定危险放行", 2)
    add_body(doc, "大模型是概率系统，同一个问题不一定每次生成完全相同的内容；危险拦截则需要确定性和可追溯。正确做法是：规则引擎决定是否拦截，大模型负责解释原因、回答知识问题和处理规则没有覆盖的自然语言。")
    add_heading(doc, "18.5 AI 服务失败时的降级顺序", 2)
    add_code(doc, """优先：Python LLM -> Java 本地知识库 -> 文字提示
语音：Java Vosk -> Python Vosk -> Windows 本地识别 -> 文字输入
实时：WebSocket -> SSE -> 轮询""", "记忆方法：每条链路都要有“主路径 + 可用兜底 + 最终提示”。")
    add_heading(doc, "18.6 面试时的完整回答", 2)
    add_label_paragraph(doc, "直接回答：", "我们的 AI 不是单点调用模型，而是有入口、规则、安全、模型、知识库和记录的完整链路。危险动作先由规则引擎确定性处理；普通问题优先走 Python 模型，失败时回到 Java 本地知识库；问答结果带来源和耗时入库，教师端可以追溯。")


def beginner_foundations(doc: Document):
    add_heading(doc, "第十九章 Java 和 Spring 从零理解", 1)
    add_body(doc, "如果你基础不牢，先不要背一堆注解。把 Spring 想象成一个“对象管家”：它负责创建对象、保存对象、把对象需要的其他对象交给它。你只需要告诉它每个对象负责什么。")
    add_heading(doc, "19.1 类、对象、方法是什么", 2)
    add_table(doc, ["概念", "简单理解", "项目例子"], [
        ["类 Class", "一张设计图，描述对象有哪些数据和行为", "DangerMonitorService 类"],
        ["对象 Object", "根据设计图创建出来的一个实际东西", "运行中的 dangerMonitorService"],
        ["字段 Field", "对象保存的数据", "dangerList、aliasIndex"],
        ["方法 Method", "对象能够执行的动作", "detectDanger、getWarning"],
    ], widths=[1.2, 3.0, 2.25], font_size=8.8)
    add_code(doc, """class DangerMonitorService {
    private final List<DangerOperation> dangerList;

    public DangerOperation detectDanger(String operation) {
        // 根据输入找到等级最高的危险
    }
}""", "看法：类是容器，字段保存状态，方法完成行为。")
    add_heading(doc, "19.2 接口是什么", 2)
    add_body(doc, "接口可以理解成“插座标准”。只要一个对象遵守这个标准，调用方就不用关心它内部怎么实现。比如 Python AI 客户端可以被 Mock 的测试对象替换，只要它仍然提供 askQuestion 方法，SmartQAService 就不需要修改。")
    add_heading(doc, "19.3 注解到底在做什么", 2)
    add_table(doc, ["注解", "通俗解释", "项目中的意义"], [
        ["@Service", "告诉 Spring：这是业务对象，请帮我创建", "DangerMonitorService、SmartQAService"],
        ["@RestController", "告诉 Spring：这是 HTTP 接口入口", "VR 和教师端 Controller"],
        ["@Autowired", "告诉 Spring：把依赖对象放进来", "PythonAiClient 等依赖"],
        ["@Transactional", "告诉 Spring：这一段数据库操作要一起成功或失败", "成绩、日志等业务写入"],
        ["@CircuitBreaker", "下游连续失败时先停止调用，避免拖垮自己", "AI 问答调用保护"],
    ], widths=[1.35, 3.15, 1.95], font_size=8.6)
    add_heading(doc, "19.4 Controller、Service、Repository 为什么分层", 2)
    add_body(doc, "把餐厅想象成一个系统：Controller 像前台，负责听懂顾客点什么；Service 像厨师长，负责组织完整业务步骤；Repository 像仓库管理员，负责拿取或保存食材。前台不应该自己跑仓库，仓库管理员也不应该决定菜谱。分层之后，每层更容易测试和替换。")
    add_heading(doc, "19.5 调试一个接口的固定顺序", 2)
    for idx, item in enumerate([
        "先确认 URL、HTTP 方法和端口是否正确。",
        "再看请求 JSON 字段名、大小写和类型。",
        "在 Controller 入口打印或断点确认请求是否进来。",
        "进入 Service 看业务分支是否命中。",
        "检查数据库是否写入，返回体是否符合契约。",
        "最后看 Unity 或教师端是否正确解析返回体。",
    ], 1):
        add_number(doc, item, number=idx)
    add_heading(doc, "19.6 面试一句话", 2)
    add_label_paragraph(doc, "记忆版：", "Spring 的核心不是注解越多越厉害，而是把对象创建、依赖关系、事务和横切能力交给容器管理，让业务代码更容易替换、测试和维护。")

    add_heading(doc, "第二十章 数据库和网络从零理解", 1)
    add_heading(doc, "20.1 数据库可以先想成几张表", 2)
    add_body(doc, "数据库不是一个神秘黑盒，本质上就是结构化保存数据的地方。Student 表保存学生，Experiment 表保存实验，ExperimentRun 表保存一次练习，ExperimentLog 表保存过程中的每一步。表之间通过 studentId、experimentId 和 runId 关联。")
    add_table(doc, ["表", "一行代表什么", "为什么需要它"], [
        ["student", "一个学生", "保存稳定的身份信息"],
        ["experiment", "一个实验资源", "保存实验步骤和风险信息"],
        ["experiment_run", "一次实验过程", "区分重复练习"],
        ["experiment_log", "一次操作或危险事件", "支持回放、统计和追溯"],
        ["qa_record", "一次问答", "分析学生困惑和 AI 来源"],
    ], widths=[1.55, 2.5, 2.6], font_size=8.8)
    add_heading(doc, "20.2 为什么要有索引", 2)
    add_body(doc, "没有索引时，数据库像一本没有目录的书，每次查询都要从第一页翻到最后一页。索引相当于目录，可以快速定位 runId 或 studentId，但索引也会占空间，并让写入变慢，所以要根据查询场景建立，而不是所有字段都加。")
    add_heading(doc, "20.3 事务用生活例子理解", 2)
    add_body(doc, "成绩提交可能包含“写入分数”和“更新实验状态”两步。如果第一步成功、第二步失败，就会出现数据库不一致。事务要求这两步要么一起成功，要么一起回滚。")
    add_heading(doc, "20.4 HTTP 请求四件套", 2)
    add_table(doc, ["部分", "像什么", "项目例子"], [
        ["URL", "地址", "http://localhost:8080/api/vr/qa"],
        ["Method", "动作", "POST 表示提交问题"],
        ["Headers", "说明信封内容", "Content-Type: application/json"],
        ["Body", "真正的数据", "question、studentId、runId"],
    ], widths=[1.1, 2.4, 3.15], font_size=8.8)
    add_heading(doc, "20.5 状态码先记这几个", 2)
    add_table(doc, ["状态码", "你要理解成"], [
        ["200", "请求成功，正常返回"],
        ["201", "创建成功，例如新建一条记录"],
        ["400", "你传的数据不对"],
        ["401", "你还没有通过身份认证"],
        ["403", "你登录了，但没有权限"],
        ["404", "地址或资源不存在"],
        ["500", "服务器内部出现异常"],
    ], widths=[1.2, 5.45], font_size=9)
    add_heading(doc, "20.6 面试一句话", 2)
    add_label_paragraph(doc, "记忆版：", "接口是客户端和服务端之间的约定，数据库是长期事实记录，缓存和实时通道只是加速或通知；真正重要的数据最终要有可靠的持久化来源。")

    add_heading(doc, "第二十一章 每个技术名词都要回答三个问题", 1)
    add_body(doc, "你看到任何八股名词，都可以用下面三问把它讲明白。这样不会背成散乱的定义。")
    add_table(doc, ["问题", "你要回答什么", "以 Redis 为例"], [
        ["它是什么", "一句通俗定义", "一个高性能的内存键值存储"],
        ["为什么用", "它解决了什么痛点", "减少热点查询对数据库的压力"],
        ["项目怎么用", "放在你的系统哪一处", "缓存短期状态、限流计数或幂等键，不替代 PostgreSQL"],
    ], widths=[1.25, 3.05, 2.35], font_size=8.8)
    for term, definition, use in [
        ("JWT", "带签名的身份令牌", "让服务端验证用户身份并减少 Session 依赖"),
        ("SSE", "服务端到客户端的单向事件流", "教师端接收刷新通知"),
        ("熔断", "下游持续失败时暂时停止调用", "保护 Java 不被 AI 服务拖垮"),
        ("RAG", "检索知识后再生成回答", "让模型回答更贴近项目知识库"),
        ("协程", "跨多帧执行的一段流程", "等待网络、播放后果动画和延迟隐藏提示"),
    ]:
        add_heading(doc, f"{term} 怎么讲", 2)
        add_label_paragraph(doc, "是什么：", definition)
        add_label_paragraph(doc, "项目里：", use, color=TEAL)


def practice_questions(doc: Document):
    add_heading(doc, "第二十二章 看完后自测", 1)
    add_body(doc, "不要只读。读完一个章节后，合上文档，尝试用自己的话回答下面的问题。能说清“为什么”，才算真正理解。")
    questions = [
        ("为什么危险规则不能完全交给大模型？", "因为安全底线需要确定性、低延迟和可追溯；大模型适合解释和补充，不适合单独做放行决定。"),
        ("为什么要有 runId？", "因为同一个学生可以重复做同一个实验，runId 用来区分每一次完整过程。"),
        ("为什么 WebSocket 断了还要有 SSE 和轮询？", "因为实时连接可能失败，降级链路可以保证教师端最终还能拿到数据。"),
        ("如果 Python AI 服务挂了怎么办？", "Java 端先超时和熔断，再回退本地知识库；VR 端保留文字提示，不阻塞主实验。"),
        ("为什么 Controller 不能直接写 SQL？", "因为会把接口、业务和数据访问耦合在一起，难测试、难替换，也容易让控制器变得臃肿。"),
        ("一次请求怎么证明自己真的成功？", "看客户端是否收到正确状态码和响应体，再看服务端日志、数据库记录和教师端展示是否一致。"),
        ("本机运行和真机验收有什么区别？", "本机能证明代码和接口闭环，真机还要验证设备输入、权限、帧率、局域网和课堂环境。"),
        ("项目最值得继续改进的地方是什么？", "补齐真机和课堂实证，再对 AI 答案、性能和教学效果做可重复测量。"),
    ]
    for idx, (q, a) in enumerate(questions, 1):
        add_heading(doc, f"自测 {idx}  {q}", 2)
        add_label_paragraph(doc, "参考答案：", a)
        add_label_paragraph(doc, "自己再补一句：", "这个问题在 ChemVR 中对应的是……", color=TEAL)
    add_heading(doc, "第二十三章 一页式复盘模板", 1)
    add_table(doc, ["问题", "你自己填写"], [
        ["我负责的三个具体模块", "1. __________  2. __________  3. __________"],
        ["我最熟悉的一条接口", "路径：__________  输入：__________  输出：__________"],
        ["我解决过的一个 bug", "现象：__________  原因：__________  修复：__________"],
        ["我能拿出的证据", "代码：__________  测试：__________  截图/日志：__________"],
        ["当前还没完成的部分", "__________"],
        ["下一步怎么验收", "指标：__________  方法：__________  证据：__________"],
    ], widths=[2.0, 4.65], font_size=9)
    add_body(doc, "复盘时不要写“我参与了项目”这种空话。尽量写成“我改了哪个模块、输入是什么、输出是什么、遇到什么问题、怎么验证”。这几句话就是面试官最想听的项目经验。")


def zero_foundation_teaching(doc: Document):
    add_heading(doc, "第二十五章 零基础继续教学", 1)
    add_body(doc, "如果你看到代码会紧张，先记住一件事：面试不是让你背完整本计算机教材，而是让你能解释一个小系统怎么工作。本章把常见概念压缩成可以理解、可以复述的几步。")
    add_heading(doc, "25.1 先把项目想成一间实验室", 2)
    add_table(doc, ["项目里的东西", "生活化理解", "ChemVR 对应"], [
        ["客户端", "学生操作的实验台", "VR 场景、按钮、抓取和语音入口"],
        ["接口", "实验台和后厨之间的传菜口", "HTTP URL、方法和 JSON"],
        ["后端服务", "实验室管理员", "校验请求、判断危险、保存记录"],
        ["数据库", "长期保存的实验档案柜", "学生、运行、日志、问答和成绩"],
        ["AI 服务", "会讲解的助教", "模型问答、语音、视觉和 TTS"],
        ["教师端", "老师的监控台", "实时大屏、风险时间线和成绩"],
    ], widths=[1.45, 2.6, 2.6], font_size=8.8)
    add_heading(doc, "25.2 代码最基础的五个词", 2)
    add_table(doc, ["词", "你先这样理解", "在项目里看到的例子"], [
        ["变量", "给数据起一个名字", "studentId、runId、score"],
        ["函数/方法", "一段可以重复调用的动作", "detectDanger()、answer()"],
        ["条件", "如果满足某件事，就走某条路", "if (dangerLevel == 4)"],
        ["循环", "把同一件事对多个对象重复做", "遍历危险规则列表"],
        ["对象", "把相关数据和动作装在一起", "DangerOperation、QARequest"],
    ], widths=[1.25, 3.05, 2.35], font_size=8.8)
    add_heading(doc, "25.3 变量和函数怎么读", 2)
    add_code(doc, """String studentId = "demo-001";
int score = 95;

DangerOperation danger = detectDanger(operation);

if (danger != null) {
    showWarning(danger);
}""", "读法：先保存数据，再调用动作；如果结果不是空，就进入危险处理。")
    add_body(doc, "你不需要一开始就理解每个符号。先问三件事：这个变量保存什么？这个方法输入什么？这个方法输出什么？例如 detectDanger 输入 operation，输出 DangerOperation；showWarning 输入 danger，输出是界面变化。")
    add_heading(doc, "25.4 接口调用按四步理解", 2)
    for idx, item in enumerate([
        "客户端准备地址：例如 /api/vr/uploadOperation。",
        "客户端准备方法：GET 是查询，POST 是提交。",
        "客户端把数据放进 JSON 请求体。",
        "服务端处理后返回状态码和 JSON，客户端根据结果更新界面。",
    ], 1):
        add_number(doc, item, number=idx)
    add_code(doc, """POST /api/vr/uploadOperation
Content-Type: application/json

{ "runId": "run-001", "operation": "水倒入浓硫酸" }""", "看到接口时，先找地址、方法、输入和输出。")
    add_heading(doc, "25.5 SQL 先学会看懂，不急着写复杂查询", 2)
    add_code(doc, """SELECT operation, danger_level
FROM experiment_log
WHERE run_id = 'run-001'
ORDER BY danger_level DESC;""", "翻译：从实验日志表里，找出某次运行的操作和危险等级，并按危险等级从高到低排列。")
    add_table(doc, ["SQL 词", "中文意思", "记忆方法"], [
        ["SELECT", "我要看哪些列", "选列"],
        ["FROM", "从哪张表看", "来源"],
        ["WHERE", "筛选哪些行", "条件"],
        ["ORDER BY", "按什么顺序排列", "排序"],
        ["LIMIT", "最多取多少条", "截断"],
    ], widths=[1.35, 2.05, 3.25], font_size=8.8)
    add_heading(doc, "25.6 Git 先记安全流程", 2)
    add_body(doc, "Git 可以理解成代码的存档系统。每次提交都像给当前版本拍一张照片。你平时只要先看改了什么，再提交自己确认过的文件，最后运行测试。不要把“能提交”误解成“代码一定正确”。")
    for idx, item in enumerate([
        "git status：查看哪些文件变了。",
        "git diff：查看具体改了什么。",
        "git add 文件名：只暂存确认过的文件。",
        "git commit -m \"说明这次改了什么\"：保存一个版本。",
        "运行测试，再推送到远程仓库。",
    ], 1):
        add_number(doc, item, number=idx)
    add_heading(doc, "25.7 基础薄弱时的学习顺序", 2)
    add_table(doc, ["阶段", "先学什么", "学会的标志"], [
        ["第 1 步", "变量、函数、条件、循环", "能看懂一段简单代码的输入和输出"],
        ["第 2 步", "JSON、HTTP、接口", "能解释一次请求怎么发出去和回来"],
        ["第 3 步", "SQL、表、主键、索引", "能写查询并解释查到的是什么"],
        ["第 4 步", "Spring 分层和依赖注入", "能说清 Controller、Service、Repository"],
        ["第 5 步", "测试、日志、异常、Git", "能定位问题并证明修复有效"],
    ], widths=[1.05, 2.7, 2.9], font_size=8.7)
    add_heading(doc, "25.8 每天真正有效的练习", 2)
    add_body(doc, "每天选一个项目接口，手写一遍“输入 JSON、处理步骤、输出 JSON”。然后用自己的话解释：如果参数错了怎么办？如果数据库挂了怎么办？如果 AI 挂了怎么办？这比只看八股文章更接近面试。")
    add_heading(doc, "25.9 你可以直接背的基础回答", 2)
    add_label_paragraph(doc, "如果老师问“你基础怎么样”：", "我的基础正在系统补齐，目前已经能围绕项目讲清 HTTP、JSON、Java 分层、数据库记录和服务降级。遇到不熟的底层细节，我会先说明已理解的边界，再通过官方文档、最小复现和测试确认，不会凭印象乱答。")


def memorization_title_page(doc: Document):
    p = doc.add_paragraph()
    p.style = doc.styles["Title"]
    clear_paragraph_borders(p)
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.space_before = Cm(2.0)
    p.paragraph_format.space_after = Cm(0.55)
    add_run_text(p, "ChemVR", bold=True, color=NAVY, size=31)
    p2 = doc.add_paragraph()
    p2.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_paragraph_spacing(p2, after=8, line=1.0)
    add_run_text(p2, "项目面试逐题背诵版", bold=True, color=TEXT, size=23)
    p3 = doc.add_paragraph()
    p3.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_paragraph_spacing(p3, after=18, line=1.0)
    add_run_text(p3, "每题 20 到 60 秒  先背短答  再练追问", color=TEAL, size=12)
    add_image(doc, ASSET / "VR本机运行证据总览-v4.png", "项目证据提示：本机运行、接口和代码证据可以直接讲；真机验收项要按实际情况表述。", width=5.9)
    add_small(doc, "使用方法：第一遍只背“标准回答”；第二遍补“追问”；第三遍闭上文档，用自己的话讲一遍。", color=MUTED, after=4)
    add_small(doc, "每道题都刻意保留了边界表达，避免被追问时把目标指标说成实测结果。", color=MUTED, after=4)
    page_break(doc)


def build_memorization_doc():
    doc = Document()
    setup_doc(doc)
    memorization_title_page(doc)
    add_heading(doc, "使用规则", 1)
    add_body(doc, "背诵版不是让你机械念稿。标准回答用于建立主干，追问用于防止只会第一句。每题尽量控制在 20 到 60 秒，超过一分钟就先停下来，等面试官继续追问。")
    add_table(doc, ["标签", "你要做什么"], [
        ["标准回答", "先说结论和项目做法"],
        ["追问", "准备面试官下一层可能问什么"],
        ["关键词", "卡住时用来把答案拉回来"],
    ], widths=[1.35, 5.3])
    memorization_groups = [
        ("项目总览", [
            ("请你介绍一下 ChemVR 项目", "ChemVR 是一个 AI 加 VR 的高危化学实验虚拟仿真平台。学生在 VR 中完成实验操作，系统通过规则引擎识别危险动作，通过 AI 提供问答和语音能力，教师端实时查看进度、风险和成绩。", "为什么做 VR？", "安全、重复练习、实时评估"),
            ("这个项目解决了什么问题", "真实高危实验存在安全风险、试剂和设备成本高、练习次数少、老师难以同时观察所有学生的问题。ChemVR 把实验变成可重复的虚拟操作，并把过程数据记录下来。", "和普通 3D 演示有什么区别？", "可交互、可评分、可追溯"),
            ("你在项目中主要负责什么", "我主要负责 VR、后端和 AI 能力之间的技术串联，重点是危险操作拦截、接口联调、AI 问答入口、教师端实时数据和自动化验收。我的工作不只是写页面，而是把一次实验过程串成完整闭环。", "能说具体文件或接口吗？", "接口契约、runId、测试"),
            ("项目技术栈是什么", "VR 客户端使用团结引擎/C#、XR Interaction Toolkit 和 OpenXR；业务后端使用 Spring Boot/Java；AI 服务使用 Python FastAPI，包含 Vosk、OpenCV、LLM 和 TTS；数据使用 PostgreSQL，缓存或短期状态可使用 Redis，部署采用 Docker。", "为什么拆成 Java 和 Python？", "分层、生态、解耦"),
            ("项目目前完成到什么程度", "代码、接口、本机展示程序、教师端和自动化测试已经形成闭环。Quest/PICO 真机安装、真实手柄、麦克风和摄像头权限、局域网课堂体验和教学实证数据仍需要按验收表现场补齐。", "为什么没有直接说全部完成？", "证据边界、真实验收"),
        ]),
        ("架构与接口", [
            ("系统整体架构怎么设计", "系统分为 VR 体验层、Java 业务层和 Python AI 层。VR 负责交互和展示，Java 负责鉴权、实验、日志、成绩和实时通知，Python 负责语音、视觉和模型能力。数据库保存长期业务事实，实时通道只负责通知刷新。", "为什么不全部写在一个服务里？", "职责分离、可替换、可测试"),
            ("一个操作事件怎么流转", "VR 把操作转成带 studentId、experimentId 和 runId 的 JSON，通过 HTTP 发送给 Java；Java 校验参数并执行危险规则，保存日志后返回结果；VR 根据等级更新界面和状态；教师端收到刷新通知后拉取最新快照。", "runId 为什么重要？", "事件、快照、追溯"),
            ("为什么 WebSocket 还要 SSE 和轮询", "WebSocket 适合低延迟实时连接，但连接可能因为网络、代理或浏览器环境失败。系统因此采用 WebSocket、SSE、轮询三级降级，保证教师端最终仍然可以拿到数据。", "为什么通知不直接带完整数据？", "通知、权威快照、一致性"),
            ("什么是接口契约", "接口契约是双方约定的路径、方法、字段、类型、状态码和错误格式。VR 和 Java 只要字段名或返回结构不一致，功能就会在联调时失败，所以项目中把字段和校验当成固定契约管理。", "如何减少联调问题？", "JSON、Schema、Swagger"),
            ("为什么 Controller、Service、Repository 要分层", "Controller 负责接收请求，Service 负责组织业务，Repository 负责访问数据库。分层可以减少耦合，让每层更容易单测、替换和定位问题。", "Controller 直接写 SQL 有什么问题？", "职责、耦合、测试"),
        ]),
        ("危险拦截", [
            ("危险操作怎么判断", "已知危险优先使用确定性规则引擎，例如水倒入浓硫酸直接判为最高等级。规则先做输入归一化和别名匹配，复杂语义再由 AI 辅助解释，但安全放行不交给大模型单独决定。", "为什么规则优先？", "确定性、低延迟、可追溯"),
            ("四级危险分别怎么处理", "Level 1 是提示，Level 2 是警告，Level 3 会暂停并解释，Level 4 会强拦截并要求确认，之后进入安全的危险后果模拟。等级越高，系统越不能让动作继续执行。", "Level 4 为什么还允许继续？", "教学模式、模拟后果"),
            ("为什么拆成 interception 和 choice", "系统发现危险和学生选择继续是两个不同事实。前者证明系统拦截发生，后者记录学生如何响应。分开记录后，教师可以看到完整的拦截到选择过程，也能避免统计重复。", "如何关联两条记录？", "runId、危险类型、时间窗口"),
            ("危险弹窗出现但动作仍执行，怎么排查", "先检查危险判定是否真的返回，再检查拦截调用点有没有冻结物理交互，最后检查状态机和协程。只改 UI 不够，必须阻止实际倾倒、混合或下一步操作。", "你遇到过类似问题吗？", "UI、物理、状态机"),
            ("如何防止上一次危险状态影响下一次实验", "在退出或重播时清理旧事件、旧协程、确认状态和临时面板，恢复到 NoDanger。项目中的 ResetForReplay 就是为了避免旧状态泄漏到下一次演示。", "为什么状态机适合这里？", "生命周期、恢复"),
        ]),
        ("AI 与语音视觉", [
            ("AI 问答完整链路是什么", "学生输入文字或语音后，客户端先区分控制命令和普通问题；Java 记录上下文并调用 Python AI；Python 优先请求模型，失败时回到 Java 本地知识库；回答带来源和耗时入库，最后显示或通过 TTS 播报。", "模型失败怎么办？", "入口、模型、知识库、记录"),
            ("为什么不能让大模型直接判断危险", "大模型是概率系统，回答可能受上下文和服务状态影响；危险拦截需要确定性、低延迟和可追溯。因此规则引擎决定是否拦截，模型负责解释、答疑和处理规则没有覆盖的语言。", "怎么减少幻觉？", "规则、知识库、拒答、评测"),
            ("为什么保留本地知识库", "浓硫酸稀释、中和反应等高频安全问题可以用审核过的本地答案稳定回答。模型或网络不可用时，系统仍然能给出安全底线，不会让主实验因为 AI 挂掉而停止。", "本地知识库和 RAG 一样吗？", "离线兜底、检索增强"),
            ("Vosk 在项目中做什么", "Vosk 是可离线运行的语音识别引擎，把学生的中文语音转换成文字。它不依赖外网，适合作为 VR 教学场景的稳定语音入口和故障兜底。", "识别失败怎么办？", "置信度、回退、文字输入"),
            ("OpenCV 在项目中做什么", "OpenCV 对上传图像帧做基础视觉分析，例如颜色、液位、倾角和距离等可解释特征。它适合明确规则，不代表已经完成所有真机摄像头和复杂三维理解。", "当前能证明什么？", "真实 JPEG、接口、真机边界"),
        ]),
        ("Java Spring", [
            ("什么是 IOC 和 DI", "IOC 是对象创建和依赖管理交给 Spring 容器；DI 是容器把对象需要的依赖注入进去。这样业务代码不用自己 new 所有对象，测试时也可以替换成 Mock。", "项目里哪里体现？", "Service、Client、MockBean"),
            ("什么是事务", "事务把一组数据库操作当成一个整体，要么全部成功，要么全部失败。成绩提交、运行状态和日志如果必须保持一致，就应该设计清晰的事务边界。", "事务为什么会失效？", "代理、自调用、异常"),
            ("什么是 AOP", "AOP 把日志、事务、鉴权、监控、重试和熔断等横切逻辑从核心业务中抽出来，通过代理在方法前后织入。这样同一类治理逻辑不用复制到每个方法。", "项目中的例子？", "Resilience4j、事务"),
            ("JWT 是什么", "JWT 是带签名的身份令牌，服务端验证签名、过期时间和角色后，就能确认请求是谁发的。它减少了对 Session 的依赖，但要配合 Refresh Token 和失效策略。", "JWT 只 decode 可以吗？", "签名、过期、角色"),
            ("Java 异常怎么处理", "异常表示程序出现了非正常情况。接口层要把异常转换为稳定的错误响应，日志里保留定位信息，但不能把堆栈、密钥和敏感数据直接返回给前端。", "项目里怎么避免主流程被 AI 异常拖垮？", "超时、熔断、降级"),
        ]),
        ("数据库与网络", [
            ("为什么用 PostgreSQL", "PostgreSQL 的事务、约束、查询、索引和 JSON 能力完整，适合保存实验运行、操作日志、问答和成绩等结构化业务事实。", "Redis 能替代它吗？", "持久化、约束、查询"),
            ("索引是什么", "索引像书的目录，可以快速定位 runId、studentId 等常用查询条件。索引会占空间并增加写入成本，所以要根据真实查询设计，不能所有字段都加。", "怎么判断是否该建索引？", "查询条件、组合索引"),
            ("Redis 适合放什么", "Redis 适合缓存热点数据、限流计数、短期状态和幂等键；长期成绩、操作日志和问答记录仍然应该放在 PostgreSQL。", "为什么不能全放 Redis？", "内存、持久化、事实库"),
            ("HTTP 状态码怎么记", "200 是成功，201 是创建成功，400 是参数错误，401 是未认证，403 是无权限，404 是资源不存在，500 是服务端异常。", "接口为什么要正确返回状态码？", "客户端处理、监控、排错"),
            ("SSE 和 WebSocket 的区别", "SSE 是服务端到客户端的单向事件流，接入简单；WebSocket 是双向长连接。教师端主要接收实时刷新，所以 WebSocket 首选，SSE 和轮询做降级。", "为什么不只用轮询？", "延迟、请求量、可靠性"),
        ]),
        ("测试与项目反思", [
            ("你们怎么测试", "Java 用单元和集成测试验证规则、问答、日志和控制器；Python 用 pytest 验证请求模型和离线规则；smoke.ps1 验证服务启动后的危险、成绩、问答、视觉和实时链路；同时做 Java、Python 和 C# 编译检查。", "冒烟测试和单测区别？", "分层验证、可重复"),
            ("你遇到过什么难点", "一个难点是危险发现和学生选择容易重复计数。后来把 interception 和 choice 拆成两个事件，用 runId、危险类型和时间窗口关联，既保留过程，又避免教师端统计偏大。", "你从中学到了什么？", "事件模型、幂等"),
            ("项目最大的不足是什么", "最大不足是头显真机和课堂实证还没有完全闭环。当前代码、接口、本机程序和自动化验收已经具备，真机权限、手柄、局域网和教学数据需要现场补齐。", "下一步怎么补？", "验收表、前后测、真实数据"),
            ("你从项目中学到了什么", "我从只关注功能成功，转向关注接口契约、失败路径、幂等、降级、测试和证据边界。我学会用 runId 串起一次实验，也学会把不确定的内容拆成可验证的验收项。", "最重要的能力是什么？", "闭环、验证、复盘"),
            ("不会的问题怎么回答", "我先说明自己理解的目标和项目对应关系；如果底层细节不确定，我不凭印象乱说，会通过官方文档、最小复现和测试确认。", "为什么这样回答更好？", "诚实边界、验证方法"),
        ]),
    ]
    qnum = 1
    for group_name, items in memorization_groups:
        add_heading(doc, group_name, 1)
        for question, answer, follow, keys in items:
            add_heading(doc, f"{qnum}. {question}", 2)
            add_label_paragraph(doc, "标准回答：", answer)
            add_label_paragraph(doc, "可能追问：", follow, color=TEAL)
            add_label_paragraph(doc, "关键词：", keys, color=MUTED)
            qnum += 1
    add_heading(doc, "最后的背诵方法", 1)
    for idx, item in enumerate([
        "第一遍：只背每题“标准回答”的第一句。",
        "第二遍：补上项目里的实现和一个关键词。",
        "第三遍：随机抽题，脱稿说 30 秒。",
        "第四遍：给每题补一个真实代码、接口或测试证据。",
        "第五遍：主动说出边界，练习“已验证、待验收、目标指标”的区别。",
    ], 1):
        add_number(doc, item, number=idx)
    add_body(doc, "真正熟练的标志不是一字不差，而是换一种问法你仍然能说出同一个技术事实。")
    doc.core_properties.title = "ChemVR 项目面试逐题背诵版"
    doc.core_properties.subject = "项目面试问题标准回答与追问"
    doc.core_properties.author = "ChemVR 项目组"
    doc.save(OUT_MEMORIZE)
    return OUT_MEMORIZE


def cheat_sheet(doc: Document):
    add_heading(doc, "第二十四章 速记卡", 1)
    add_heading(doc, "项目八句话", 2)
    for item in [
        "ChemVR 是 AI+VR 高危化学实验虚拟仿真平台。",
        "价值是安全、可重复、可评估，而不是单纯 3D 展示。",
        "VR 负责交互和体验，Java 负责业务和数据，Python 负责 AI。",
        "危险操作规则优先，明确危险必须确定性拦截。",
        "AI 问答有本地知识库兜底，服务异常不阻塞主流程。",
        "runId 串起一次实验的操作、问答、危险和成绩。",
        "实时通知只触发刷新，REST 快照保持数据权威。",
        "本机证据已跑通，真机和课堂效果按验收表继续补齐。",
    ]:
        add_bullet(doc, item, after=4)
    add_heading(doc, "高频术语一页表", 2)
    add_table(doc, ["术语", "最短解释"], [
        ["REST", "用 HTTP 资源和方法组织接口"],
        ["JWT", "带签名的身份令牌"],
        ["SSE", "服务端向客户端的单向事件流"],
        ["WebSocket", "双向长连接通信"],
        ["幂等", "同一请求重复执行结果一致"],
        ["事务", "一组操作要么全成功，要么全失败"],
        ["熔断", "下游持续失败时快速失败并降级"],
        ["RAG", "检索知识后再让模型生成答案"],
        ["OpenXR", "跨设备 XR 标准接口"],
        ["Vosk", "可离线运行的语音识别引擎"],
    ], widths=[1.45, 4.9], font_size=9)
    add_heading(doc, "面试结束前的自我提醒", 2)
    add_body(doc, "不要为了显得厉害而把没有验收的内容说成已完成。真正稳定的项目表达，是能讲清楚做了什么、怎么证明、哪里还差一步，以及你准备如何补齐。")
    add_small(doc, "本手册对应的项目证据文件：docs\\项目申报书.md、docs\\使用手册.md、ChemVR_季度填报附件包_提交版\\项目支撑文档\\项目完成度审计.md、ChemVR_季度填报附件包_提交版\\项目支撑文档\\VR专项证据索引.md。", color=MUTED, after=3)


def main():
    OUT.parent.mkdir(parents=True, exist_ok=True)
    doc = Document()
    setup_doc(doc)
    title_page(doc)
    quick_start(doc)
    project_overview(doc)
    architecture(doc)
    core_features(doc)
    evidence_and_ui(doc)
    engineering(doc)
    project_qa(doc)
    java_spring(doc)
    python_ai(doc)
    db_network(doc)
    unity_vr(doc)
    os_concurrency_git(doc)
    fundamentals(doc)
    learning_and_reflection(doc)
    interview_process(doc)
    seven_day_plan(doc)
    detailed_walkthroughs(doc)
    beginner_foundations(doc)
    practice_questions(doc)
    zero_foundation_teaching(doc)
    cheat_sheet(doc)
    # Core properties are kept neutral for a clean deliverable.
    doc.core_properties.title = "ChemVR 项目面试准备与技术基础手册"
    doc.core_properties.subject = "项目面试、技术基础与复习指南"
    doc.core_properties.author = "ChemVR 项目组"
    doc.core_properties.comments = ""
    doc.save(OUT)
    build_memorization_doc()
    print(OUT)


if __name__ == "__main__":
    main()
