package com.example.chemvr.service;

import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/**
 * 化学实验术语纠错器。
 * <p>
 * Vosk 小模型（vosk-model-small-cn-0.22）对化学专业术语的识别准确率有限，
 * 常见表现为同音/近音字错误（如“浓硫酸”被识别为“农硫酸”、“量筒”被识别为
 * “量同”）。本类在最终识别文本上做确定性的术语级纠错：按“识别错误 → 正确术语”
 * 映射表执行长词优先替换，显著提升命令解析与 AI 答疑的下游准确率。
 * <p>
 * 纠错仅作用于最终结果（final result），不改动原始识别文本（originalText 保留可溯源）。
 */
public final class ChemistryTermCorrector {

    private static final Map<String, String> CORRECTIONS = new LinkedHashMap<>();

    static {
        // 药品与试剂
        put("农硫酸", "浓硫酸");
        put("弄硫酸", "浓硫酸");
        put("浓硫算", "浓硫酸");
        put("青氧化纳", "氢氧化钠");
        put("青氧化钠", "氢氧化钠");
        put("氢氧化纳", "氢氧化钠");
        put("氢氧化那", "氢氧化钠");
        put("碳酸那", "碳酸钠");
        put("碳酸纳", "碳酸钠");
        put("碳酸盖", "碳酸钙");
        put("氯化纳", "氯化钠");
        put("氯化那", "氯化钠");
        put("高猛酸钾", "高锰酸钾");
        put("高锰酸甲", "高锰酸钾");
        put("二氧化猛", "二氧化锰");
        put("过养化氢", "过氧化氢");
        put("硫酸同", "硫酸铜");
        put("硫酸童", "硫酸铜");
        put("西盐酸", "稀盐酸");
        put("硒盐酸", "稀盐酸");
        put("西流酸", "稀硫酸");
        put("养气", "氧气");
        put("轻气", "氢气");
        put("二氧化痰", "二氧化碳");
        put("二氧化炭", "二氧化碳");
        put("澄清石灰睡", "澄清石灰水");
        put("成清石灰水", "澄清石灰水");
        put("成清石灰睡", "澄清石灰水");
        put("石灰睡", "石灰水");
        put("石蕊试液", "石蕊试液");
        put("实蕊", "石蕊");
        put("粉肽", "酚酞");
        put("芬肽", "酚酞");
        put("酚汰", "酚酞");
        put("紫色石蕊", "紫色石蕊");

        // 器材
        put("量同", "量筒");
        put("量通", "量筒");
        put("稍杯", "烧杯");
        put("少杯", "烧杯");
        put("试馆", "试管");
        put("试灌", "试管");
        put("玻璃帮", "玻璃棒");
        put("玻璃棒棒", "玻璃棒");
        put("捏子", "镊子");
        put("通风厨", "通风橱");
        put("通风除", "通风橱");
        put("露斗", "漏斗");
        put("路斗", "漏斗");
        put("蒸发敏", "蒸发皿");
        put("集汽瓶", "集气瓶");
        put("集气并", "集气瓶");
        put("酒精等", "酒精灯");
        put("水朝", "水槽");

        // 气体与现象
        put("绿气", "氯气");
        put("绿其", "氯气");
        put("氯其", "氯气");
        put("沉淀物", "沉淀物");
        put("催化剂", "催化剂");
        put("焰色反映", "焰色反应");
        put("尾气处理", "尾气处理");
        put("中和滴顶", "中和滴定");
        put("中和滴定", "中和滴定");

        // 操作
        put("加热", "加热");
        put("搅拌", "搅拌");
        put("倾倒", "倾倒");
        put("过滤", "过滤");
    }

    private static void put(String wrong, String correct) {
        if (wrong == null || correct == null || wrong.equals(correct)) return;
        CORRECTIONS.put(wrong, correct);
    }

    /** 按错误词长度降序的替换规则，保证长词（更具体）优先于其子串短词。 */
    private static final List<Map.Entry<String, String>> SORTED_RULES = buildSortedRules();

    private static List<Map.Entry<String, String>> buildSortedRules() {
        List<Map.Entry<String, String>> rules = new ArrayList<>(CORRECTIONS.entrySet());
        rules.sort((a, b) -> Integer.compare(b.getKey().length(), a.getKey().length()));
        return rules;
    }

    private ChemistryTermCorrector() {
    }

    /**
     * 对识别文本执行化学术语纠错。
     *
     * @param text 原始识别文本，可为 null
     * @return 纠错后的文本；null 输入返回空串
     */
    public static String correct(String text) {
        if (text == null) return "";
        String result = text;
        for (Map.Entry<String, String> rule : SORTED_RULES) {
            String wrong = rule.getKey();
            String correct = rule.getValue();
            if (result.contains(wrong)) {
                result = result.replace(wrong, correct);
            }
        }
        return result;
    }

    /**
     * 判断文本是否包含实验室高频术语（用于识别质量统计）。
     */
    public static boolean containsLabTerm(String text) {
        if (text == null || text.isEmpty()) return false;
        for (String term : new String[]{"硫酸", "氢氧化", "碳酸", "氯化", "高锰", "过氧化氢", "量筒", "烧杯", "试管", "玻璃棒", "酒精灯", "氯气", "氧气", "氢气", "酚酞", "石蕊", "通风橱", "尾气", "沉淀", "滴定", "焰色"}) {
            if (text.contains(term)) return true;
        }
        return false;
    }
}
