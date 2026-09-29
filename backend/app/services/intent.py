"""语音文本意图识别：判断是提问还是危险描述（离线规则）。"""
import re

_QUESTION_MARKS = ("吗", "呢", "怎么", "为什么", "如何", "啥", "什么", "哪", "几",
                   "?", "？", "请问", "为何", "何以")

_DANGER_WORDS = ("火", "燃", "爆炸", "飞溅", "溅", "烫", "中毒", "泄漏",
                 "破裂", "氯气", "毒", "触电", "烧伤", "灼伤")


def is_question(text: str) -> bool:
    if not text:
        return False
    return any(m in text for m in _QUESTION_MARKS)


def is_danger(text: str) -> bool:
    if not text:
        return False
    if any(w in text for w in _DANGER_WORDS):
        return True
    # 组合危险：把水倒进浓硫酸
    if "浓硫酸" in text and "水" in text:
        return True
    return False


def danger_message(text: str) -> str:
    if "浓硫酸" in text and "水" in text:
        return "检测到可能将水倒入浓硫酸，请立即停止，务必酸入水！"
    if "氯气" in text:
        return "涉及氯气操作，请确认已在通风橱中进行。"
    if "钠" in text and "水" in text:
        return "钠与水反应剧烈，请确认钠块仅绿豆大小。"
    return "检测到潜在危险操作，请暂停并核对安全规范。"


_QUESTION_RE = re.compile(r"[?？]")
