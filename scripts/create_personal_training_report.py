from __future__ import annotations

from pathlib import Path

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_CELL_VERTICAL_ALIGNMENT, WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Cm, Inches, Pt, RGBColor


ROOT = Path(r"C:\Users\臣臣\Desktop\My project (1)")
OUT = ROOT / "outputs" / "姓名+学号+班级_个人实训报告.docx"
RENDER_DIR = ROOT / "outputs" / "personal_training_report_render"

NAVY = "1F4E79"
TEAL = "2F7E8D"
LIGHT_BLUE = "EAF2F6"
LIGHT_GRAY = "F5F7F8"
GRID = "D9E1E8"
TEXT = "202B33"
MUTED = "5E6B75"
WHITE = "FFFFFF"


def set_font(run, name="Microsoft YaHei", size=10.5, bold=None, color=TEXT, italic=None):
    run.font.name = name
    rpr = run._element.get_or_add_rPr()
    rfonts = rpr.rFonts
    if rfonts is None:
        rfonts = OxmlElement("w:rFonts")
        rpr.append(rfonts)
    rfonts.set(qn("w:ascii"), name)
    rfonts.set(qn("w:hAnsi"), name)
    rfonts.set(qn("w:eastAsia"), name)
    run.font.size = Pt(size)
    if bold is not None:
        run.bold = bold
    if italic is not None:
        run.italic = italic
    if color:
        run.font.color.rgb = RGBColor.from_string(color)


def set_para(p, before=0, after=6, line=1.18, first_indent=False):
    fmt = p.paragraph_format
    fmt.space_before = Pt(before)
    fmt.space_after = Pt(after)
    fmt.line_spacing = line
    if first_indent:
        fmt.first_line_indent = Cm(0.74)


def shade(cell, fill):
    tc_pr = cell._tc.get_or_add_tcPr()
    shd = tc_pr.find(qn("w:shd"))
    if shd is None:
        shd = OxmlElement("w:shd")
        tc_pr.append(shd)
    shd.set(qn("w:fill"), fill)


def borders(cell, color=GRID, size="6"):
    tc_pr = cell._tc.get_or_add_tcPr()
    bdr = tc_pr.first_child_found_in("w:tcBorders")
    if bdr is None:
        bdr = OxmlElement("w:tcBorders")
        tc_pr.append(bdr)
    for edge in ("top", "left", "bottom", "right", "insideH", "insideV"):
        tag = f"w:{edge}"
        node = bdr.find(qn(tag))
        if node is None:
            node = OxmlElement(tag)
            bdr.append(node)
        node.set(qn("w:val"), "single")
        node.set(qn("w:sz"), size)
        node.set(qn("w:space"), "0")
        node.set(qn("w:color"), color)


def margins(cell, top=95, start=120, bottom=95, end=120):
    tc_pr = cell._tc.get_or_add_tcPr()
    tc_mar = tc_pr.first_child_found_in("w:tcMar")
    if tc_mar is None:
        tc_mar = OxmlElement("w:tcMar")
        tc_pr.append(tc_mar)
    for key, value in (("top", top), ("start", start), ("bottom", bottom), ("end", end)):
        node = tc_mar.find(qn(f"w:{key}"))
        if node is None:
            node = OxmlElement(f"w:{key}")
            tc_mar.append(node)
        node.set(qn("w:w"), str(value))
        node.set(qn("w:type"), "dxa")


def set_repeat_header(row):
    tr_pr = row._tr.get_or_add_trPr()
    node = OxmlElement("w:tblHeader")
    node.set(qn("w:val"), "true")
    tr_pr.append(node)


def set_keep_next(p, value=True):
    p_pr = p._p.get_or_add_pPr()
    node = p_pr.find(qn("w:keepNext"))
    if node is None:
        node = OxmlElement("w:keepNext")
        p_pr.append(node)
    node.set(qn("w:val"), "1" if value else "0")


def add_page_number(p):
    run = p.add_run()
    fld_begin = OxmlElement("w:fldChar")
    fld_begin.set(qn("w:fldCharType"), "begin")
    instr = OxmlElement("w:instrText")
    instr.set(qn("xml:space"), "preserve")
    instr.text = " PAGE "
    fld_end = OxmlElement("w:fldChar")
    fld_end.set(qn("w:fldCharType"), "end")
    run._r.append(fld_begin)
    run._r.append(instr)
    run._r.append(fld_end)
    set_font(run, size=9, color=MUTED)


def add_text(p, text, size=10.5, bold=False, color=TEXT, italic=False):
    r = p.add_run(text)
    set_font(r, size=size, bold=bold, color=color, italic=italic)
    return r


def add_body(doc, text, first_indent=True, after=7):
    p = doc.add_paragraph()
    set_para(p, after=after, line=1.22, first_indent=first_indent)
    add_text(p, text)
    return p


def add_small(doc, text, color=MUTED, after=4, italic=False):
    p = doc.add_paragraph()
    set_para(p, after=after, line=1.08)
    add_text(p, text, size=9.1, color=color, italic=italic)
    return p


def add_heading(doc, text, level=1):
    p = doc.add_paragraph(style=f"Heading {level}")
    set_keep_next(p)
    set_para(p, before=12 if level == 1 else 8, after=5, line=1.0)
    add_text(p, text, size=15 if level == 1 else 12.5, bold=True, color="000000")
    return p


def add_bullet(doc, text, after=3):
    p = doc.add_paragraph()
    p.paragraph_format.left_indent = Cm(0.55)
    p.paragraph_format.first_line_indent = Cm(-0.25)
    set_para(p, after=after, line=1.15)
    add_text(p, "• ", bold=True, color=TEAL)
    add_text(p, text)
    return p


def add_numbered(doc, number, text, after=3):
    p = doc.add_paragraph()
    p.paragraph_format.left_indent = Cm(0.55)
    p.paragraph_format.first_line_indent = Cm(-0.25)
    set_para(p, after=after, line=1.15)
    add_text(p, f"{number}. ", bold=True, color=TEAL)
    add_text(p, text)
    return p


def add_label_paragraph(doc, label, text, color=NAVY):
    p = doc.add_paragraph()
    set_para(p, after=5, line=1.18)
    add_text(p, label, bold=True, color=color)
    add_text(p, text)
    return p


def add_table(doc, headers, rows, widths=None, font_size=9.2, header_fill=NAVY):
    table = doc.add_table(rows=1, cols=len(headers))
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.autofit = True
    header = table.rows[0]
    set_repeat_header(header)
    for i, value in enumerate(headers):
        cell = header.cells[i]
        shade(cell, header_fill)
        borders(cell)
        margins(cell)
        cell.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
        p = cell.paragraphs[0]
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        set_para(p, after=0, line=1.0)
        add_text(p, str(value), size=font_size, bold=True, color=WHITE)
    for ridx, row in enumerate(rows):
        cells = table.add_row().cells
        for i, value in enumerate(row):
            cell = cells[i]
            shade(cell, "FFFFFF" if ridx % 2 == 0 else LIGHT_GRAY)
            borders(cell)
            margins(cell)
            cell.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
            p = cell.paragraphs[0]
            p.alignment = WD_ALIGN_PARAGRAPH.LEFT
            set_para(p, after=0, line=1.1)
            add_text(p, str(value), size=font_size)
    if widths:
        for row in table.rows:
            for idx, width in enumerate(widths):
                row.cells[idx].width = Inches(width)
    spacer = doc.add_paragraph()
    set_para(spacer, after=2, line=1.0)
    return table


def add_picture(doc, path, caption, width=6.35):
    path = Path(path)
    if not path.exists():
        return
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_para(p, before=3, after=2, line=1.0)
    inline = p.add_run().add_picture(str(path), width=Inches(width))
    inline._inline.docPr.set("descr", caption)
    inline._inline.docPr.set("title", caption)
    cap = doc.add_paragraph()
    cap.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_para(cap, after=7, line=1.0)
    add_text(cap, caption, size=8.8, color=MUTED, italic=True)


def page_break(doc):
    p = doc.add_paragraph()
    p.add_run().add_break(WD_BREAK.PAGE)


def configure_document(doc):
    section = doc.sections[0]
    section.page_width = Inches(8.5)
    section.page_height = Inches(11)
    section.top_margin = Cm(1.65)
    section.bottom_margin = Cm(1.55)
    section.left_margin = Cm(2.0)
    section.right_margin = Cm(1.8)
    section.header_distance = Cm(0.75)
    section.footer_distance = Cm(0.7)

    styles = doc.styles
    normal = styles["Normal"]
    normal.font.name = "Microsoft YaHei"
    normal._element.rPr.rFonts.set(qn("w:eastAsia"), "Microsoft YaHei")
    normal.font.size = Pt(10.5)
    normal.font.color.rgb = RGBColor.from_string(TEXT)
    normal.paragraph_format.line_spacing = 1.22
    normal.paragraph_format.space_after = Pt(7)
    for style_name, size in (("Heading 1", 15), ("Heading 2", 12.5), ("Heading 3", 11.2)):
        style = styles[style_name]
        style.font.name = "Microsoft YaHei"
        style._element.rPr.rFonts.set(qn("w:eastAsia"), "Microsoft YaHei")
        style.font.size = Pt(size)
        style.font.bold = True
        style.font.color.rgb = RGBColor.from_string("000000")
        style.paragraph_format.keep_with_next = True

    header = section.header.paragraphs[0]
    header.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    set_para(header, after=0, line=1.0)
    add_text(header, "ChemVR 个人实训报告", size=8.5, color=MUTED)

    footer = section.footer.paragraphs[0]
    footer.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_para(footer, after=0, line=1.0)
    add_text(footer, "个人实训报告  |  第 ", size=8.5, color=MUTED)
    add_page_number(footer)
    add_text(footer, " 页", size=8.5, color=MUTED)


def add_cover(doc):
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_para(p, before=22, after=6, line=1.0)
    add_text(p, "个人实训报告", size=28, bold=True, color=NAVY)

    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_para(p, after=10, line=1.0)
    add_text(p, "ChemVR AI与VR高危化学实验虚拟仿真平台", size=16, bold=True, color=TEXT)

    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_para(p, after=20, line=1.0)
    add_text(p, "阶段三 个人实训成果总结", size=11.5, color=TEAL)

    meta_rows = [
        ["姓名", "________________", "学号", "________________"],
        ["班级", "________________", "指导教师", "________________"],
        ["实训项目", "ChemVR AI与VR高危化学实验虚拟仿真平台", "报告日期", "2026年11月"],
    ]
    table = doc.add_table(rows=0, cols=4)
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    for ridx, row in enumerate(meta_rows):
        cells = table.add_row().cells
        for i, value in enumerate(row):
            cell = cells[i]
            shade(cell, "F7FAFC" if ridx % 2 == 0 else "FFFFFF")
            borders(cell)
            margins(cell, top=125, start=150, bottom=125, end=150)
            cell.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
            p = cell.paragraphs[0]
            p.alignment = WD_ALIGN_PARAGRAPH.CENTER if i in (0, 2) else WD_ALIGN_PARAGRAPH.LEFT
            set_para(p, after=0, line=1.05)
            add_text(p, value, size=10.5, bold=(i in (0, 2)), color=NAVY if i in (0, 2) else TEXT)
    set_repeat_header(table.rows[0])
    for row in table.rows:
        for i, width in enumerate((0.9, 2.25, 1.05, 2.2)):
            row.cells[i].width = Inches(width)

    add_small(doc, "提交前请将封面中的个人信息和“个人工作内容”部分按本人真实情况补充或修改。", color=MUTED, after=4, italic=True)
    add_small(doc, "本报告中的项目技术事实依据当前工程文件、自动化验证记录和本机运行证据整理；真机头显和课堂实证结果按实际验收情况填写。", color=MUTED, after=4, italic=True)
    page_break(doc)


def add_report_body(doc):
    add_heading(doc, "一 实训项目概况", 1)
    add_body(doc, "本次实训项目为 ChemVR AI与VR高危化学实验虚拟仿真平台，目标是将高危化学实验转化为可交互、可重复、可记录的虚拟实验过程。项目以团结引擎和 OpenXR 为 VR 客户端基础，以 Spring Boot 提供业务服务，以 Python FastAPI 提供语音、视觉和大模型辅助能力，并通过教师端查看实验进度、危险事件、问答记录和成绩。")
    add_body(doc, "项目重点解决真实高危化学实验中的安全风险、试剂和设备成本、练习次数有限以及教师难以实时观察等问题。平台内置浓硫酸稀释、酸碱中和滴定、沉淀反应、二氧化碳制取与检验、过氧化氢催化分解、氯气制备与尾气处理、钠与水反应、焰色反应八个实验场景。")
    add_table(
        doc,
        ["项目维度", "主要内容"],
        [
            ["项目名称", "ChemVR AI与VR高危化学实验虚拟仿真平台"],
            ["项目类型", "虚拟仿真教学系统与高危实验安全训练平台"],
            ["客户端", "团结引擎或 Unity 兼容工程、C#、XR Interaction Toolkit、OpenXR"],
            ["业务后端", "Spring Boot、Java、REST、SSE或WebSocket、H2或SQLite业务存储"],
            ["AI辅助", "Python FastAPI、Vosk离线语音识别、本地知识库、可选大模型、TTS"],
            ["核心闭环", "真实操作、状态识别、危险判定、反馈干预、数据回流与教师复盘"],
        ],
        widths=[1.45, 4.85],
    )
    add_picture(
        doc,
        ROOT / "outputs" / "quarterly_report_2026_q3" / "VR技术架构图-v2.png",
        "图1 ChemVR 项目技术架构与证据出口",
        width=6.35,
    )

    add_heading(doc, "二 实训目标与个人任务", 1)
    add_body(doc, "本次实训的总体目标是完成一个能够运行、能够展示、能够记录、能够验证的 VR 化学实验系统。除完成功能开发外，还需要通过接口测试、编译检查、服务冒烟、运行捕获和验收清单证明工程状态。")
    add_heading(doc, "二点一 实训目标", 2)
    for text in [
        "理解 VR 化学实验项目从需求分析、场景搭建、交互实现到测试验收的完整流程。",
        "掌握 Unity或团结引擎中的 XR 交互、实验状态机、空间 UI 和实验反馈设计。",
        "理解客户端、Java业务服务、Python辅助服务和数据库之间的接口调用关系。",
        "能够使用测试、日志、运行截图和验收表对项目成果进行可复核说明。",
    ]:
        add_bullet(doc, text)

    add_heading(doc, "二点二 个人工作内容", 2)
    add_body(doc, "由于本报告用于个人提交，个人分工必须以本人实际参与情况为准。下面列出项目中可供填写的工作方向，请在提交前保留本人真实承担的内容，并删除未参与的条目。")
    add_table(
        doc,
        ["工作方向", "可填写的个人任务", "本人实际完成情况"],
        [
            ["VR交互与实验流程", "抓取、倾倒、搅拌、步骤引导、状态机和实验反馈", "请按实际情况填写"],
            ["后端接口与数据", "实验、进度、成绩、危险事件、问答和教师端接口联调", "请按实际情况填写"],
            ["AI语音与问答", "Vosk语音识别、本地知识库、AI问答和TTS链路", "请按实际情况填写"],
            ["界面与视觉效果", "世界空间UI、教师端页面、实验器材表现和反应特效", "请按实际情况填写"],
            ["测试与验收", "编译、冒烟测试、运行捕获、问题记录和材料整理", "请按实际情况填写"],
            ["文档与汇报", "实验指导书、使用手册、答辩材料和个人报告", "请按实际情况填写"],
        ],
        widths=[1.45, 3.25, 1.6],
        font_size=8.9,
    )
    add_label_paragraph(doc, "个人贡献概述：", "我在本次实训中主要围绕上述工作方向中的 __________________ 展开，具体完成了 __________________。在项目协作中，我与组员通过接口约定、问题记录和运行验证保持任务衔接。")

    add_heading(doc, "三 主要技术实现", 1)
    add_heading(doc, "三点一 VR实验交互", 2)
    add_body(doc, "VR端将实验拆分为一组可观察、可操作、可记录的步骤。学生可以通过控制器或模拟输入完成抓取、倾倒、量取、搅拌和传送等动作。实验流程控制器记录当前实验、当前步骤和运行编号，并将关键操作转换为可上传的事件。这样可以把“完成实验”从一个结果变成一组可追溯的过程记录。")
    add_heading(doc, "三点二 危险操作识别与干预", 2)
    add_body(doc, "安全规则优先于大模型判断。对于水倒入浓硫酸、氯气操作缺少通风、钠块过大、加热密闭容器等明确危险，系统通过本地规则引擎进行低延迟、可解释的分级判定。危险等级可以对应提示、警告、暂停和强拦截，并在教学模式下展示虚拟后果。")
    add_picture(
        doc,
        ROOT / "outputs" / "quarterly_report_2026_q3" / "VR交互闭环图-v2.png",
        "图2 从真实操作到教师复盘的 VR 交互闭环",
        width=6.15,
    )
    add_heading(doc, "三点三 AI问答和语音能力", 2)
    add_body(doc, "AI问答支持文字和语音入口。语音先由 Vosk 进行离线中文识别，再把问题和当前实验上下文提交给问答接口。高频安全问题优先由本地知识库回答；配置大模型后可以获得更灵活的解释。模型或网络不可用时，系统仍保留本地回答和明确的重试提示，避免辅助服务故障阻塞实验主流程。")
    add_heading(doc, "三点四 教师端数据闭环", 2)
    add_body(doc, "Java业务服务保存实验运行、操作日志、危险事件、问答记录、进度和成绩。教师端通过健康接口、数据查询接口和实时通知了解当前状态。实时通知用于触发页面刷新，权威数据仍通过接口快照读取，从而减少消息丢失造成的显示不一致。")

    page_break(doc)
    add_heading(doc, "四 项目测试与成果验证", 1)
    add_body(doc, "本阶段验证以工程可复现和证据边界清晰为原则。测试结果说明当前代码和本机运行状态，不把桌面捕获或模拟器结果等同于 Quest/PICO 真机验收。")
    add_table(
        doc,
        ["验证项目", "结果", "说明"],
        [
            ["Spring Boot 测试与打包", "通过", "11个测试套件、57个测试，0 failures、0 errors、0 skipped"],
            ["Unity C# 主程序集", "通过", "编译检查完成，0 errors"],
            ["Unity C# Editor 程序集", "通过", "编译检查完成，0 errors"],
            ["后端运行 smoke", "通过", "覆盖系统状态、问答、危险操作、教师端数据和视觉接口"],
            ["Windows展示捕获", "通过", "5张1600×900证据图，平均约50.8 FPS，未发现运行时错误"],
            ["APK配置检查", "通过", "ARM64、minSdk 29、targetSdk 34、OpenXR已配置"],
            ["Quest或PICO真机", "待验收", "最近一次设备检测未发现已授权实体头显"],
        ],
        widths=[1.8, 1.0, 3.8],
        font_size=8.8,
    )
    add_picture(
        doc,
        ROOT / "outputs" / "quarterly_report_2026_q3" / "VR本机运行证据总览-v2.png",
        "图3 本机运行证据地图及验收边界",
        width=6.35,
    )
    add_label_paragraph(doc, "验证结论：", "项目的软件工程侧已形成较完整的运行闭环，能够支持本机展示、接口调用和自动化检查；VR真机安装、手柄与麦克风权限、局域网连接及课堂试用数据仍需现场补齐。")

    add_heading(doc, "五 实训中遇到的问题与解决方法", 1)
    add_numbered(doc, 1, "服务职责容易混淆。项目同时包含 Java 业务服务和 Python AI辅助服务，初期如果把 Unity 主业务接口直接指向 Python，容易造成数据落点和教师端查询不一致。解决方法是固定 Java 作为业务与数据库主服务，Python负责可选的语音、视觉和模型能力。")
    add_numbered(doc, 2, "危险判定不能只依赖界面提示。仅显示弹窗并不能阻止真实的倾倒或混合动作。解决方法是把危险结果接入交互状态和实验流程，在暂停、确认和后果模拟之间建立明确的状态转换。")
    add_numbered(doc, 3, "运行证据与真机证据需要区分。桌面捕获可以验证画面、接口和流程，但不能证明实体头显的权限、定位、手柄和摄像头表现。解决方法是把本机验证、工程具备和待真机验收分开记录。")
    add_numbered(doc, 4, "多人协作时接口字段容易漂移。学生编号、实验编号、运行编号和操作字段如果没有统一命名，联调会出现难以定位的问题。解决方法是以接口契约、JSON字段和 runId 作为协作边界，并配套健康检查和冒烟测试。")

    add_heading(doc, "六 个人收获与能力提升", 1)
    add_body(doc, "本次实训让我认识到，一个完整的软件成果不只是把功能做出来，还要能说明功能如何运行、异常如何处理、数据如何留存以及结果如何复核。VR项目尤其需要同时关注交互体验、物理反馈、网络请求、服务降级和设备验收。")
    add_body(doc, "在技术方法上，我对分层架构、接口契约、状态机、规则引擎、离线兜底、日志追踪和自动化测试有了更具体的理解。相比只看最终画面，操作事件、危险事件、问答记录和成绩快照更能说明一次实验是否真正形成了教学闭环。")
    add_body(doc, "在协作方法上，我体会到任务拆分和证据整理同样重要。将问题记录到具体文件、接口或验收项，可以减少重复沟通；把已验证结果和待验证事项分开，可以让团队在汇报时更加准确，也能为后续改进留下清晰入口。")
    add_label_paragraph(doc, "个人反思：", "我仍需要继续加强 __________________，下一阶段计划通过 __________________ 提升自己的 __________________ 能力。")

    add_heading(doc, "七 后续改进计划", 1)
    add_table(
        doc,
        ["改进方向", "具体计划", "预期结果"],
        [
            ["真机闭环", "接入Quest或PICO，完成安装、启动、手柄、传送、射线、触觉和返回实验室验证", "形成可归档的真机录屏、截图和验收表"],
            ["VR UI交互", "启用XRUIInputModule，校验TrackedDeviceGraphicRaycaster和XRI UI动作映射", "头显射线可以稳定操作世界空间UI"],
            ["语音和视觉", "完成麦克风、摄像头权限以及局域网服务联调", "记录授权、拒绝、超时和降级路径"],
            ["教学实证", "组织匿名前测、实验任务、后测、满意度问卷和课堂观察", "用真实样本计算学习效果与使用反馈"],
            ["材料归档", "按日期、版本、runId和文件清单整理源文件与证据", "提交材料可追溯、可复核、可复现"],
        ],
        widths=[1.35, 3.55, 1.8],
        font_size=8.8,
    )

    add_heading(doc, "八 实训总结", 1)
    add_body(doc, "ChemVR 将化学实验知识、VR交互、智能问答和教学数据结合起来，为高危实验提供了一个可以安全练习和持续改进的工程载体。通过本次实训，我不仅了解了一个虚拟仿真项目的技术组成，也更加重视需求、实现、验证和复盘之间的联系。")
    add_body(doc, "目前项目已经完成软件工程侧的主要建设，后续工作的重点是完成真实头显验收和课堂数据采集。个人提交本报告时，我会根据实际分工补充个人贡献、问题和收获，使报告内容与本人真实参与情况保持一致。")

    add_heading(doc, "附录 项目材料索引", 1)
    add_table(
        doc,
        ["材料", "用途"],
        [
            ["docs/项目申报书.md", "项目背景、技术方案、实验内容和团队分工"],
            ["outputs/vr_acceptance_2026-10-28/VR结项验收报告.md", "自动化验证、APK信息和真机验收边界"],
            ["backend/README.md", "后端启动方式、接口和数据库说明"],
            ["docs/实验指导书.md", "八个实验的教学步骤和安全提示"],
            ["scripts/smoke.ps1", "后端服务冒烟测试入口"],
            ["scripts/accept-vr.ps1", "Quest或PICO设备验收入口"],
            ["outputs/quarterly_report_2026_q3/", "运行截图、架构图、交互闭环图和证据索引"],
        ],
        widths=[3.0, 3.7],
        font_size=8.9,
    )
    add_small(doc, "说明：本附录只列出项目材料位置，提交时可根据学校要求保留或删除。", color=MUTED, italic=True)


def main():
    OUT.parent.mkdir(parents=True, exist_ok=True)
    doc = Document()
    configure_document(doc)
    add_cover(doc)
    add_report_body(doc)
    doc.core_properties.title = "ChemVR 个人实训报告"
    doc.core_properties.subject = "阶段三个人实训成果总结"
    doc.core_properties.author = "个人提交"
    doc.core_properties.comments = ""
    doc.save(OUT)
    print(OUT)


if __name__ == "__main__":
    main()
