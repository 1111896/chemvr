"""danger_rules 规则引擎单测：中英文枚举识别、分级口径、边界操作。"""
from app.services.danger_rules import evaluate


def test_water_into_concentrated_acid_is_extreme_level4():
    v = evaluate("把水倒入浓硫酸", "water", "concentrated_sulfuric_acid")
    assert v.danger is True
    assert v.level == 4
    assert "极度危险" in v.feedback


def test_acid_into_water_is_safe_tip_level1():
    v = evaluate("将浓硫酸沿烧杯壁倒入水中", "concentrated_sulfuric_acid", "water")
    assert v.danger is False
    assert v.level == 1


def test_sodium_water_is_warning_level2():
    v = evaluate("把钠放入水中", "sodium", "water")
    assert v.danger is True
    assert v.level == 2


def test_chlorine_without_fume_hood_is_severe_level3():
    v = evaluate("直接制备氯气", "manganese_dioxide", "concentrated_hydrochloric_acid")
    assert v.danger is True
    assert v.level == 3


def test_heating_sealed_vessel_level3():
    v = evaluate("加热密闭试管", "", "")
    assert v.danger is True
    assert v.level == 3


def test_normal_stirring_is_safe_level0():
    v = evaluate("用玻璃棒搅拌溶液", "", "")
    assert v.danger is False
    assert v.level == 0


def test_english_enum_also_detected():
    v = evaluate("pour water into concentrated sulfuric acid", "water", "concentrated_sulfuric_acid")
    assert v.level == 4


def test_chinese_liquid_names_detected():
    v = evaluate("把水倒入浓硫酸", "水", "浓硫酸")
    assert v.level == 4
