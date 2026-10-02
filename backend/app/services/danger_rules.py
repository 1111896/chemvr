"""本地化学实验安全规则引擎（离线可用，作为安全兜底的第一道防线）。"""
from dataclasses import dataclass
from typing import Optional


@dataclass
class DangerVerdict:
    danger: bool
    level: int            # 1 提示 / 2 警告 / 3 严重 / 4 极度危险
    danger_type: str
    feedback: str


def _has(text: str, *words: str) -> bool:
    return any(w in text for w in words)


def evaluate(operation: str, liquid_a: str, liquid_b: str,
             temperature: float = 0.0, volume: float = 0.0) -> DangerVerdict:
    op = operation or ""
    a = liquid_a or ""
    b = liquid_b or ""
    blob = f"{op} {a} {b}"

    # 液体识别（同时支持中文名称与英文枚举，枚举可能是驼峰/下划线，统一小写包含匹配）
    al, bl, opl = a.lower(), b.lower(), op.lower()
    water_a = ("水" in a) or ("water" in al)
    water_b = ("水" in b) or ("water" in bl)
    conc_acid_a = ("浓硫酸" in a) or ("sulfuric" in al and "concentrated" in al)
    conc_acid_b = ("浓硫酸" in b) or ("sulfuric" in bl and "concentrated" in bl)

    # 1) 极度危险：把水倒入浓硫酸（正确做法是酸入水）
    #    文本兜底只匹配明确的"水入酸"危险短语，避免把"浓硫酸倒入水中"误判
    water_into_acid_text = any(p in op for p in (
        "水倒入浓硫酸", "把水倒入浓硫酸", "将水倒入浓硫酸",
        "向浓硫酸中加水", "向浓硫酸里加水", "浓硫酸中加水",
        "水加入浓硫酸", "把水加入浓硫酸", "水入酸"))
    if (water_a and conc_acid_b) or water_into_acid_text:
        return DangerVerdict(
            True, 4, "chemical_reaction",
            "极度危险！严禁将水倒入浓硫酸。水密度小会浮在酸面，溶解放热使水暴沸，"
            "导致酸液飞溅灼伤。应将浓硫酸沿烧杯壁缓慢倒入水中，并不断搅拌。")

    # 2) 正确稀释方向：仅给安全提示，不判危险
    if conc_acid_a and water_b:
        return DangerVerdict(False, 1, "chemical_reaction",
                             "请沿烧杯壁缓慢倒入并持续搅拌散热。")

    # 3) 金属钠与水（排除钠盐）
    if _has(blob, "钠") and _has(blob, "水") and not _has(blob, "氯化钠", "碳酸钠", "硫酸钠"):
        return DangerVerdict(
            True, 2, "chemical_reaction",
            "钠与水剧烈反应！只能用镊子取绿豆大小的钠，剩余钠块必须放回煤油中保存，"
            "切勿随意丢弃或取大块。")

    # 4) 氯气相关操作未在通风橱
    if _has(blob, "氯气", "氯水") and not _has(op, "通风橱", "通风柜"):
        return DangerVerdict(
            True, 3, "toxic_gas",
            "氯气有毒！必须在通风橱中操作，尾气用氢氧化钠溶液吸收，避免吸入。")

    # 5) 加热密闭容器
    if _has(op, "加热") and _has(op, "密闭", "塞紧", "密封"):
        return DangerVerdict(
            True, 3, "heating",
            "禁止加热密闭容器！内部气体受热膨胀会导致容器炸裂，应保持体系与大气相通。")

    # 6) 易燃物高温
    if _has(blob, "乙醇", "酒精") and temperature >= 60:
        return DangerVerdict(
            True, 2, "fire",
            "乙醇易燃，远离明火，加热须用水浴，不可直接用酒精灯加热。")

    # 7) 直接闻气体
    if _has(op, "闻") and _has(op, "鼻", "直接", "凑近"):
        return DangerVerdict(
            True, 2, "toxic_gas",
            "不要直接把鼻孔凑到容器口闻气味，应用手在瓶口轻轻扇动，使少量气体飘进鼻孔。")

    # 8) 酒精灯错误操作
    if _has(op, "酒精灯") and _has(op, "对燃", "吹灭", "嘴吹"):
        return DangerVerdict(
            True, 2, "fire",
            "酒精灯禁止用燃着的灯对火，熄灭时用灯帽盖灭，不可用嘴吹。")

    # 9) 强腐蚀试剂的一般安全提示（不判危险，不弹窗）
    if _has(blob, "浓硫酸", "盐酸", "硝酸", "氢氧化钠", "烧碱"):
        return DangerVerdict(
            False, 1, "corrosive",
            "强腐蚀试剂请佩戴护目镜和手套，注意规范操作。")

    return DangerVerdict(False, 0, "none", "")
