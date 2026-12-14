from pathlib import Path
import re

from docx import Document
from docx.enum.table import WD_CELL_VERTICAL_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Inches, Pt, RGBColor


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "docs" / "成果孵化" / "07_论文初稿.md"
OUTPUT = (
    ROOT
    / "outputs"
    / "01a19f8f-6f76-7303-b9ce-d756f110e4a7"
    / "ChemVR_风险反馈系统_论文初稿.docx"
)

LATIN_FONT = "Times New Roman"
EAST_ASIA_FONT = "Microsoft YaHei"
BODY_SIZE = 10.5


def set_run_font(run, size=BODY_SIZE, bold=None, italic=None, color="000000", name=None):
    font_name = name or LATIN_FONT
    run.font.name = font_name
    run.font.size = Pt(size)
    run.font.color.rgb = RGBColor.from_string(color)
    if bold is not None:
        run.bold = bold
    if italic is not None:
        run.italic = italic
    r_pr = run._element.get_or_add_rPr()
    r_fonts = r_pr.rFonts
    if r_fonts is None:
        r_fonts = OxmlElement("w:rFonts")
        r_pr.insert(0, r_fonts)
    r_fonts.set(qn("w:ascii"), font_name)
    r_fonts.set(qn("w:hAnsi"), font_name)
    r_fonts.set(qn("w:eastAsia"), EAST_ASIA_FONT)


def add_inline(paragraph, text, size=BODY_SIZE):
    token_pattern = re.compile(r"(\*\*.+?\*\*|\*.+?\*|`.+?`)")
    position = 0
    for match in token_pattern.finditer(text):
        if match.start() > position:
            run = paragraph.add_run(text[position : match.start()])
            set_run_font(run, size=size)
        token = match.group(0)
        if token.startswith("**"):
            run = paragraph.add_run(token[2:-2])
            set_run_font(run, size=size, bold=True)
        elif token.startswith("*"):
            run = paragraph.add_run(token[1:-1])
            set_run_font(run, size=size, italic=True)
        else:
            run = paragraph.add_run(token[1:-1])
            set_run_font(run, size=size - 0.25, name="Consolas")
        position = match.end()
    if position < len(text):
        run = paragraph.add_run(text[position:])
        set_run_font(run, size=size)


def shade_cell(cell, fill):
    tc_pr = cell._tc.get_or_add_tcPr()
    shd = tc_pr.find(qn("w:shd"))
    if shd is None:
        shd = OxmlElement("w:shd")
        tc_pr.append(shd)
    shd.set(qn("w:fill"), fill)


def set_cell_margins(cell, top=100, start=105, bottom=100, end=105):
    tc = cell._tc
    tc_pr = tc.get_or_add_tcPr()
    margins = tc_pr.first_child_found_in("w:tcMar")
    if margins is None:
        margins = OxmlElement("w:tcMar")
        tc_pr.append(margins)
    for edge, value in (("top", top), ("start", start), ("bottom", bottom), ("end", end)):
        node = margins.find(qn(f"w:{edge}"))
        if node is None:
            node = OxmlElement(f"w:{edge}")
            margins.append(node)
        node.set(qn("w:w"), str(value))
        node.set(qn("w:type"), "dxa")


def set_table_borders(table):
    tbl_pr = table._tbl.tblPr
    borders = tbl_pr.find(qn("w:tblBorders"))
    if borders is None:
        borders = OxmlElement("w:tblBorders")
        tbl_pr.append(borders)
    for edge in ("top", "left", "bottom", "right", "insideH", "insideV"):
        element = borders.find(qn(f"w:{edge}"))
        if element is None:
            element = OxmlElement(f"w:{edge}")
            borders.append(element)
        element.set(qn("w:val"), "single")
        element.set(qn("w:sz"), "5")
        element.set(qn("w:space"), "0")
        element.set(qn("w:color"), "D9D9D9")


def set_repeat_table_header(row):
    tr_pr = row._tr.get_or_add_trPr()
    tbl_header = OxmlElement("w:tblHeader")
    tbl_header.set(qn("w:val"), "true")
    tr_pr.append(tbl_header)


def clear_paragraph_borders(paragraph_properties):
    if paragraph_properties is None:
        return
    borders = paragraph_properties.find(qn("w:pBdr"))
    if borders is not None:
        paragraph_properties.remove(borders)


def keep_row_together(row):
    tr_pr = row._tr.get_or_add_trPr()
    cant_split = OxmlElement("w:cantSplit")
    tr_pr.append(cant_split)


def add_markdown_table(document, raw_rows):
    parsed = []
    for raw in raw_rows:
        cells = [part.strip() for part in raw.strip().strip("|").split("|")]
        if cells and all(re.fullmatch(r":?-{3,}:?", item.replace(" ", "")) for item in cells):
            continue
        parsed.append(cells)
    if not parsed:
        return

    column_count = max(len(row) for row in parsed)
    table = document.add_table(rows=len(parsed), cols=column_count)
    table.autofit = False
    set_table_borders(table)

    content_width = 7.0
    if column_count == 3:
        widths = (1.72, 3.03, 2.25)
    else:
        widths = tuple([content_width / column_count] * column_count)

    for row_index, values in enumerate(parsed):
        row = table.rows[row_index]
        keep_row_together(row)
        for column_index in range(column_count):
            cell = row.cells[column_index]
            cell.width = Inches(widths[column_index])
            cell.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
            set_cell_margins(cell)
            if row_index == 0:
                shade_cell(cell, "DCE6F1")
            elif row_index % 2 == 0:
                shade_cell(cell, "F5F8FB")
            paragraph = cell.paragraphs[0]
            paragraph.paragraph_format.first_line_indent = Inches(0)
            paragraph.paragraph_format.space_after = Pt(1)
            paragraph.paragraph_format.line_spacing = 1.08
            paragraph.alignment = WD_ALIGN_PARAGRAPH.LEFT
            value = values[column_index] if column_index < len(values) else ""
            add_inline(paragraph, value, size=8.8)
            if row_index == 0:
                for run in paragraph.runs:
                    run.bold = True
        if row_index == 0:
            set_repeat_table_header(row)

    spacer = document.add_paragraph()
    spacer.paragraph_format.space_after = Pt(2)
    spacer.paragraph_format.space_before = Pt(2)


def add_page_number(paragraph):
    paragraph.alignment = WD_ALIGN_PARAGRAPH.CENTER
    run = paragraph.add_run("ChemVR 论文稿  |  ")
    set_run_font(run, size=8, color="555555")
    field = OxmlElement("w:fldSimple")
    field.set(qn("w:instr"), "PAGE")
    paragraph._p.append(field)


def configure_document(document):
    section = document.sections[0]
    section.page_width = Inches(8.5)
    section.page_height = Inches(11)
    section.top_margin = Inches(0.75)
    section.bottom_margin = Inches(0.72)
    section.left_margin = Inches(0.82)
    section.right_margin = Inches(0.82)
    section.footer_distance = Inches(0.35)

    normal = document.styles["Normal"]
    normal.font.name = LATIN_FONT
    normal.font.size = Pt(BODY_SIZE)
    normal.font.color.rgb = RGBColor(0, 0, 0)
    normal._element.rPr.rFonts.set(qn("w:ascii"), LATIN_FONT)
    normal._element.rPr.rFonts.set(qn("w:hAnsi"), LATIN_FONT)
    normal._element.rPr.rFonts.set(qn("w:eastAsia"), EAST_ASIA_FONT)
    normal.paragraph_format.line_spacing = 1.25
    normal.paragraph_format.space_after = Pt(4)
    normal.paragraph_format.first_line_indent = Inches(0.25)

    title = document.styles["Title"]
    title.font.name = EAST_ASIA_FONT
    title.font.size = Pt(19)
    title.font.bold = True
    title.font.color.rgb = RGBColor(0, 0, 0)
    title._element.rPr.rFonts.set(qn("w:eastAsia"), EAST_ASIA_FONT)
    clear_paragraph_borders(title._element.pPr)
    title.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.CENTER
    title.paragraph_format.space_before = Pt(0)
    title.paragraph_format.space_after = Pt(8)
    title.paragraph_format.keep_with_next = True

    for style_name, size, before, after in (
        ("Heading 1", 13, 13, 5),
        ("Heading 2", 11.5, 9, 3),
    ):
        style = document.styles[style_name]
        style.font.name = EAST_ASIA_FONT
        style.font.size = Pt(size)
        style.font.bold = True
        style.font.color.rgb = RGBColor(0, 0, 0)
        style._element.rPr.rFonts.set(qn("w:eastAsia"), EAST_ASIA_FONT)
        style.paragraph_format.space_before = Pt(before)
        style.paragraph_format.space_after = Pt(after)
        style.paragraph_format.keep_with_next = True

    add_page_number(section.footer.paragraphs[0])
    properties = document.core_properties
    properties.title = "面向高风险化学实验的虚拟现实风险反馈系统设计与实现"
    properties.subject = "系统设计与工程验证"
    properties.keywords = "ChemVR, 虚拟现实, 化学实验, 风险反馈"
    properties.author = ""


def add_paragraph(document, text):
    paragraph = document.add_paragraph()
    paragraph.paragraph_format.widow_control = True
    if text.startswith("**英文题目：**"):
        paragraph.alignment = WD_ALIGN_PARAGRAPH.CENTER
        paragraph.paragraph_format.first_line_indent = Inches(0)
        paragraph.paragraph_format.space_after = Pt(8)
        add_inline(paragraph, text, size=10)
    elif text.startswith("**稿件类型：**"):
        paragraph.alignment = WD_ALIGN_PARAGRAPH.CENTER
        paragraph.paragraph_format.first_line_indent = Inches(0)
        paragraph.paragraph_format.space_after = Pt(13)
        add_inline(paragraph, text, size=9.5)
    elif text.startswith("**关键词：**"):
        paragraph.paragraph_format.first_line_indent = Inches(0)
        paragraph.paragraph_format.space_after = Pt(9)
        add_inline(paragraph, text, size=9.5)
    else:
        add_inline(paragraph, text)
    return paragraph


def build():
    markdown = SOURCE.read_text(encoding="utf-8")
    lines = markdown.splitlines()
    document = Document()
    configure_document(document)
    index = 0

    while index < len(lines):
        line = lines[index].strip()
        if not line:
            index += 1
            continue
        if line.startswith("# "):
            paragraph = document.add_paragraph(style="Title")
            paragraph.paragraph_format.first_line_indent = Inches(0)
            clear_paragraph_borders(paragraph._p.pPr)
            add_inline(paragraph, line[2:].strip(), size=19)
            index += 1
            continue
        if line.startswith("## "):
            heading = line[3:].strip()
            document.add_heading(heading, level=1)
            index += 1
            continue
        if line.startswith("### "):
            heading = line[4:].strip()
            document.add_heading(heading, level=2)
            index += 1
            continue
        if line.startswith("|"):
            table_lines = []
            while index < len(lines) and lines[index].strip().startswith("|"):
                table_lines.append(lines[index].strip())
                index += 1
            add_markdown_table(document, table_lines)
            continue
        if line.startswith("- "):
            paragraph = document.add_paragraph(style="List Bullet")
            paragraph.paragraph_format.first_line_indent = Inches(0)
            add_inline(paragraph, line[2:].strip())
            index += 1
            continue

        pieces = [line]
        index += 1
        while index < len(lines):
            following = lines[index].strip()
            if not following or following.startswith(("# ", "## ", "### ", "|", "- ")):
                break
            pieces.append(following)
            index += 1
        add_paragraph(document, " ".join(pieces))

    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    document.save(OUTPUT)
    print(OUTPUT)


if __name__ == "__main__":
    build()
