package com.example.chemvr.service;

import com.example.chemvr.entity.QARequest;
import com.example.chemvr.entity.QAResponse;
import io.github.resilience4j.circuitbreaker.annotation.CircuitBreaker;
import io.github.resilience4j.retry.annotation.Retry;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.stereotype.Service;

import java.util.*;

@Service
public class SmartQAService {
    private static final Logger log = LoggerFactory.getLogger(SmartQAService.class);
    private final Map<String, KnowledgeEntry> knowledgeBase;

    @org.springframework.beans.factory.annotation.Autowired(required = false)
    private PythonAiClient pythonAiClient;

    private static class KnowledgeEntry {
        String answer;
        String formula;
        List<String> relatedTopics;

        KnowledgeEntry(String answer, String formula, String... related) {
            this.answer = answer;
            this.formula = formula;
            this.relatedTopics = Arrays.asList(related);
        }
    }

    public SmartQAService() {
        knowledgeBase = new LinkedHashMap<>();

        knowledgeBase.put("浓硫酸", new KnowledgeEntry(
            "浓硫酸（H₂SO₄）是一种无色油状液体，密度1.84g/cm³，质量分数可达98%。\n" +
            "【重要性质】\n" +
            "1. 吸水性：可做干燥剂，能干燥H₂、O₂、CO₂等气体\n" +
            "2. 脱水性：能使蔗糖、纸张等有机物碳化\n" +
            "3. 强氧化性：与铜反应生成SO₂而非H₂\n" +
            "4. 稀释时放出大量热\n\n" +
            "【安全守则】\n" +
            "⚠ 稀释浓硫酸时，必须将酸缓慢倒入水中，并不断搅拌！\n" +
            "⚠ 严禁将水倒入浓硫酸！\n" +
            "⚠ 若不慎沾到皮肤，立即用大量水冲洗，再涂3%-5%NaHCO₃溶液。",
            "H₂SO₄", "稀硫酸", "脱水性", "吸水性", "氧化性", "酸碱中和"));

        knowledgeBase.put("盐酸", new KnowledgeEntry(
            "盐酸（HCl水溶液）是氯化氢气体的水溶液，浓盐酸质量分数约37%。\n" +
            "【重要性质】\n" +
            "1. 强挥发性：打开瓶盖有白雾（HCl气体遇水蒸气形成小液滴）\n" +
            "2. 强酸性：能使石蕊变红，酚酞不变色\n" +
            "3. 与金属反应生成H₂：Zn + 2HCl = ZnCl₂ + H₂↑\n" +
            "4. 与碳酸盐反应生成CO₂：CaCO₃ + 2HCl = CaCl₂ + H₂O + CO₂↑\n\n" +
            "【常见用途】\n" +
            "除锈、制药、实验室制取H₂和CO₂",
            "HCl", "氯化氢", "挥发性", "强酸", "制氢气"));

        knowledgeBase.put("氢氧化钠", new KnowledgeEntry(
            "氢氧化钠（NaOH）俗称烧碱、火碱、苛性钠，白色固体，极易溶于水并放热。\n" +
            "【重要性质】\n" +
            "1. 强腐蚀性：能灼伤皮肤和衣物\n" +
            "2. 强碱性：能使酚酞变红，石蕊变蓝\n" +
            "3. 易潮解：可做干燥剂（干燥中性或碱性气体）\n" +
            "4. 与CO₂反应：2NaOH + CO₂ = Na₂CO₃ + H₂O\n\n" +
            "【安全守则】\n" +
            "⚠ 操作时必须戴手套和护目镜\n" +
            "⚠ 若沾到皮肤，立即用大量水冲洗，再涂稀硼酸",
            "NaOH", "烧碱", "碱", "腐蚀性", "酚酞", "潮解"));

        knowledgeBase.put("中和反应", new KnowledgeEntry(
            "中和反应是酸和碱作用生成盐和水的反应。\n" +
            "【本质】H⁺ + OH⁻ = H₂O\n\n" +
            "【典型反应】\n" +
            "1. HCl + NaOH = NaCl + H₂O\n" +
            "2. H₂SO₄ + 2NaOH = Na₂SO₄ + 2H₂O\n" +
            "3. HCl + KOH = KCl + H₂O\n\n" +
            "【实验现象】\n" +
            "在NaOH溶液中滴加酚酞（变红），再逐滴加入稀盐酸，红色逐渐变浅直至消失，说明碱被中和。\n\n" +
            "【应用】\n" +
            "治疗胃酸过多、改良酸性土壤、处理工业废水",
            "H⁺ + OH⁻ = H₂O", "酸碱中和", "酚酞", "盐", "pH值"));

        knowledgeBase.put("酚酞", new KnowledgeEntry(
            "酚酞是一种酸碱指示剂，在酸性和中性溶液中为无色，在碱性溶液中为红色。\n" +
            "【变色范围】pH 8.2 ~ 10.0\n" +
            "- pH < 8.2：无色\n" +
            "- pH 8.2~10.0：浅红→红色\n" +
            "- pH > 10.0：红色（浓碱中又变无色）\n\n" +
            "【使用方法】\n" +
            "取少量待测液于试管中，滴加1-2滴酚酞试液，观察颜色变化。\n\n" +
            "【典型应用】\n" +
            "验证NaOH与HCl的中和反应：NaOH溶液加酚酞变红，加HCl后红色消失",
            "C₂₀H₁₄O₄", "酸碱指示剂", "中和反应", "pH", "碱性"));

        knowledgeBase.put("石蕊", new KnowledgeEntry(
            "石蕊是一种酸碱指示剂，变色范围pH 5.0~8.0。\n" +
            "【变色规律】\n" +
            "- 酸性溶液（pH < 5.0）：红色\n" +
            "- 中性溶液（pH 5.0~8.0）：紫色\n" +
            "- 碱性溶液（pH > 8.0）：蓝色\n\n" +
            "【使用方法】\n" +
            "可直接使用石蕊试液或石蕊试纸（红色石蕊试纸遇碱变蓝，蓝色石蕊试纸遇酸变红）",
            "C₇H₇O₄N", "酸碱指示剂", "pH", "酸性", "碱性"));

        knowledgeBase.put("氯气制备", new KnowledgeEntry(
            "氯气（Cl₂）是黄绿色有刺激性气味的有毒气体。\n" +
            "【实验室制备】\n" +
            "MnO₂ + 4HCl(浓) →(加热) MnCl₂ + Cl₂↑ + 2H₂O\n\n" +
            "也可用KMnO₄代替MnO₂（无需加热）：\n" +
            "2KMnO₄ + 16HCl(浓) = 2KCl + 2MnCl₂ + 5Cl₂↑ + 8H₂O\n\n" +
            "【收集方法】向上排空气法（Cl₂密度比空气大）\n" +
            "【尾气处理】用NaOH溶液吸收：Cl₂ + 2NaOH = NaCl + NaClO + H₂O\n\n" +
            "⚠ 必须在通风橱中操作！",
            "MnO₂ + 4HCl → MnCl₂ + Cl₂↑ + 2H₂O", "氯气", "氧化剂", "通风橱", "有毒气体"));

        knowledgeBase.put("过氧化氢", new KnowledgeEntry(
            "过氧化氢（H₂O₂）俗称双氧水，无色液体。\n" +
            "【重要性质】\n" +
            "1. 不稳定性：2H₂O₂ →(MnO₂催化) 2H₂O + O₂↑\n" +
            "2. 氧化性：可做氧化剂和消毒剂\n" +
            "3. 还原性：遇强氧化剂时表现还原性\n\n" +
            "【实验室制O₂】\n" +
            "2H₂O₂ →(MnO₂) 2H₂O + O₂↑\n" +
            "优点：无需加热，操作简便，产物无污染\n\n" +
            "【安全】3%双氧水可用于消毒，高浓度有腐蚀性",
            "2H₂O₂ → 2H₂O + O₂↑", "催化分解", "MnO₂", "氧气", "氧化剂"));

        knowledgeBase.put("沉淀", new KnowledgeEntry(
            "化学中常见的沉淀反应：\n\n" +
            "【白色沉淀】\n" +
            "1. BaSO₄（不溶于稀硝酸）：BaCl₂ + Na₂SO₄ = BaSO₄↓ + 2NaCl\n" +
            "2. AgCl（不溶于稀硝酸）：AgNO₃ + HCl = AgCl↓ + HNO₃\n" +
            "3. CaCO₃（溶于稀盐酸）：CaCl₂ + Na₂CO₃ = CaCO₃↓ + 2NaCl\n" +
            "4. BaCO₃（溶于稀盐酸）：BaCl₂ + Na₂CO₃ = BaCO₃↓ + 2NaCl\n" +
            "5. Mg(OH)₂（溶于稀盐酸）：MgCl₂ + 2NaOH = Mg(OH)₂↓ + 2NaCl\n\n" +
            "【蓝色沉淀】\n" +
            "Cu(OH)₂：CuSO₄ + 2NaOH = Cu(OH)₂↓ + Na₂SO₄\n\n" +
            "【红褐色沉淀】\n" +
            "Fe(OH)₃：FeCl₃ + 3NaOH = Fe(OH)₃↓ + 3NaCl\n\n" +
            "【鉴别方法】\n" +
            "加稀硝酸：沉淀不消失→BaSO₄或AgCl；沉淀消失产生气泡→碳酸盐沉淀",
            "", "BaSO₄", "AgCl", "Cu(OH)₂", "Fe(OH)₃", "不溶物"));

        knowledgeBase.put("碳酸钠", new KnowledgeEntry(
            "碳酸钠（Na₂CO₃）俗称纯碱、苏打，白色粉末，易溶于水。\n" +
            "【重要性质】\n" +
            "1. 水溶液呈碱性（纯碱不是碱，是盐）\n" +
            "2. 与酸反应产生CO₂：Na₂CO₃ + 2HCl = 2NaCl + H₂O + CO₂↑\n" +
            "3. 与碱反应：Na₂CO₃ + Ca(OH)₂ = CaCO₃↓ + 2NaOH\n" +
            "4. 与盐反应：Na₂CO₃ + BaCl₂ = BaCO₃↓ + 2NaCl\n\n" +
            "【用途】玻璃制造、造纸、纺织、洗涤剂",
            "Na₂CO₃", "纯碱", "苏打", "碳酸盐", "CO₂"));

        knowledgeBase.put("稀释操作", new KnowledgeEntry(
            "稀释浓酸的正确操作：\n\n" +
            "【浓硫酸稀释】\n" +
            "1. 将浓硫酸沿烧杯内壁缓慢倒入水中\n" +
            "2. 边倒边用玻璃棒不断搅拌\n" +
            "3. 绝对禁止将水倒入浓硫酸！\n\n" +
            "【原因】\n" +
            "浓硫酸密度大于水，将酸倒入水中，酸会下沉，热量分散在大量水中；\n" +
            "若将水倒入酸中，水浮在酸表面，局部剧烈沸腾导致酸液飞溅。\n\n" +
            "【记忆口诀】酸入水，沿器壁，慢慢倒，不断搅",
            "", "浓硫酸", "安全操作", "放热反应", "实验规范"));

        knowledgeBase.put("铜", new KnowledgeEntry(
            "铜（Cu）是紫红色金属，导电性仅次于银。\n" +
            "【化学性质】\n" +
            "1. 与浓硫酸反应（需加热）：Cu + 2H₂SO₄(浓) →(△) CuSO₄ + SO₂↑ + 2H₂O\n" +
            "2. 与稀硝酸反应：3Cu + 8HNO₃(稀) = 3Cu(NO₃)₂ + 2NO↑ + 4H₂O\n" +
            "3. 与浓硝酸反应：Cu + 4HNO₃(浓) = Cu(NO₃)₂ + 2NO₂↑ + 2H₂O\n" +
            "4. 在空气中加热：2Cu + O₂ →(△) 2CuO（黑色）\n\n" +
            "【铜盐溶液】\n" +
            "CuSO₄溶液呈蓝色，CuCl₂稀溶液呈蓝色，浓溶液呈绿色",
            "Cu", "金属", "硫酸铜", "氧化还原", "硝酸铜"));

        knowledgeBase.put("硫酸铜", new KnowledgeEntry(
            "硫酸铜（CuSO₄）：无水为白色粉末，五水合物（CuSO₄·5H₂O）为蓝色晶体，俗称胆矾、蓝矾。\n" +
            "【重要性质】\n" +
            "1. 溶液呈蓝色\n" +
            "2. 与NaOH反应：CuSO₄ + 2NaOH = Cu(OH)₂↓ + Na₂SO₄（蓝色沉淀）\n" +
            "3. 与Fe反应：CuSO₄ + Fe = FeSO₄ + Cu（湿法炼铜）\n" +
            "4. 与BaCl₂反应：CuSO₄ + BaCl₂ = BaSO₄↓ + CuCl₂（白色沉淀）\n\n" +
            "【用途】配制波尔多液（农药）、电镀、精炼铜",
            "CuSO₄", "胆矾", "蓝矾", "蓝色沉淀", "湿法炼铜"));

        knowledgeBase.put("焰色反应", new KnowledgeEntry(
            "焰色反应是某些金属或其化合物在灼烧时使火焰呈现特殊颜色的现象。\n\n" +
            "【常见焰色】\n" +
            "- 钠（Na）：黄色 🔴\n" +
            "- 钾（K）：紫色（透过蓝色钴玻璃观察）🟣\n" +
            "- 锂（Li）：紫红色\n" +
            "- 钙（Ca）：砖红色\n" +
            "- 锶（Sr）：洋红色\n" +
            "- 钡（Ba）：黄绿色\n" +
            "- 铜（Cu）：绿色\n\n" +
            "【注意】\n" +
            "1. 焰色反应是物理变化，不是化学变化\n" +
            "2. 观察钾的焰色必须透过蓝色钴玻璃（滤去钠的黄色光）\n" +
            "3. 实验前需用稀盐酸清洗铂丝",
            "", "钠", "钾", "金属检验", "物理变化"));

        knowledgeBase.put("蒸馏", new KnowledgeEntry(
            "蒸馏是利用混合物中各组分沸点不同来分离物质的方法。\n\n" +
            "【操作要点】\n" +
            "1. 蒸馏烧瓶中加沸石（防止暴沸）\n" +
            "2. 温度计水银球在支管口处（测量蒸气温度）\n" +
            "3. 冷凝管水流方向：下进上出（逆流冷却效果好）\n" +
            "4. 不可蒸干（防止过热爆炸）\n\n" +
            "【应用】\n" +
            "制取蒸馏水、石油分馏、酒精提纯",
            "", "分离提纯", "沸点", "沸石", "冷凝"));

        knowledgeBase.put("氧化还原", new KnowledgeEntry(
            "氧化还原反应是电子转移的化学反应。\n\n" +
            "【基本概念】\n" +
            "- 氧化：失去电子，化合价升高\n" +
            "- 还原：得到电子，化合价降低\n" +
            "- 氧化剂：得电子的物质（被还原）\n" +
            "- 还原剂：失电子的物质（被氧化）\n\n" +
            "【口诀】升失氧还，降得还氧\n" +
            "（化合价升高→失电子→氧化反应→还原剂）\n\n" +
            "【常见氧化剂】KMnO₄、HNO₃、浓H₂SO₄、Cl₂、O₂\n" +
            "【常见还原剂】活泼金属、H₂、CO、C",
            "", "电子转移", "化合价", "氧化剂", "还原剂"));

        knowledgeBase.put("原电池", new KnowledgeEntry(
            "原电池是将化学能转化为电能的装置。\n\n" +
            "【构成条件】\n" +
            "1. 两个活泼性不同的电极\n" +
            "2. 电解质溶液\n" +
            "3. 形成闭合回路\n\n" +
            "【锌铜原电池】\n" +
            "负极（Zn）：Zn - 2e⁻ = Zn²⁺（氧化反应）\n" +
            "正极（Cu）：2H⁺ + 2e⁻ = H₂↑（还原反应）\n" +
            "总反应：Zn + 2H⁺ = Zn²⁺ + H₂↑\n\n" +
            "【电子流向】负极→导线→正极\n" +
            "【电流方向】正极→导线→负极",
            "Zn + 2H⁺ = Zn²⁺ + H₂↑", "化学能转电能", "电极", "电解质", "氧化还原"));

        knowledgeBase.put("金属钠", new KnowledgeEntry(
            "金属钠（Na）是碱金属元素，银白色软金属，可用刀切割。\n\n" +
            "【物理性质】\n" +
            "银白色、质软、密度0.97g/cm³（比水小）、熔点97.8°C\n\n" +
            "【化学性质】\n" +
            "1. 与水反应：2Na + 2H₂O → 2NaOH + H₂↑（剧烈，可能燃烧）\n" +
            "2. 与氧气反应：常温→Na₂O（白色）；点燃→Na₂O₂（淡黄色）\n" +
            "3. 与氯气反应：2Na + Cl₂ →(点燃) 2NaCl\n\n" +
            "【保存方法】保存在煤油中（隔绝空气和水）\n" +
            "【取用方法】用镊子取出，滤纸吸干煤油，在玻璃片上用小刀切割",
            "2Na + 2H₂O → 2NaOH + H₂↑", "碱金属", "活泼金属", "煤油保存"));

        knowledgeBase.put("金属钾", new KnowledgeEntry(
            "金属钾（K）比钠更活泼，是碱金属元素。\n\n" +
            "【与水反应】\n" +
            "2K + 2H₂O → 2KOH + H₂↑\n" +
            "反应比钠更剧烈，遇水立即爆炸，极度危险！\n\n" +
            "【焰色反应】钾的焰色为紫色，需透过蓝色钴玻璃观察\n" +
            "（滤去钠的黄光干扰）",
            "2K + 2H₂O → 2KOH + H₂↑", "碱金属", "活泼金属", "焰色反应"));

        knowledgeBase.put("白磷", new KnowledgeEntry(
            "白磷（P₄）是一种危险化学物质。\n\n" +
            "【物理性质】白色或淡黄色蜡状固体，有蒜臭味\n" +
            "【着火点】仅40°C，在空气中会自燃！\n" +
            "【保存方法】必须保存在水中，隔绝空气\n" +
            "【毒性】剧毒，0.1g可致死\n\n" +
            "【燃烧反应】\n" +
            "4P + 5O₂ →(点燃) 2P₂O₅\n" +
            "产生大量白烟（P₂O₅）\n\n" +
            "【红磷对比】红磷着火点240°C，较安全",
            "4P + 5O₂ → 2P₂O₅", "自燃", "有毒物质", "红磷"));

        knowledgeBase.put("浓硝酸", new KnowledgeEntry(
            "浓硝酸（HNO₃）是强氧化性酸。\n\n" +
            "【物理性质】无色液体，有刺激性气味，易挥发\n" +
            "【浓度】常用浓硝酸质量分数约69%\n" +
            "【发烟硝酸】浓度98%以上，产生白色烟雾\n\n" +
            "【化学性质】\n" +
            "1. 强氧化性：与金属反应不放出H₂，而产生NO或NO₂\n" +
            "   Cu + 4HNO₃(浓) → Cu(NO₃)₂ + 2NO₂↑ + 2H₂O\n" +
            "   3Cu + 8HNO₃(稀) → 3Cu(NO₃)₂ + 2NO↑ + 4H₂O\n" +
            "2. 不稳定性：见光分解 4HNO₃ → 4NO₂↑ + O₂↑ + 2H₂O\n" +
            "3. 钝化：常温下使Al、Fe表面形成致密氧化膜\n\n" +
            "【保存】棕色瓶中，阴凉处",
            "Cu + 4HNO₃(浓) → Cu(NO₃)₂ + 2NO₂↑ + 2H₂O", "强氧化性酸", "钝化", "氮氧化物"));

        knowledgeBase.put("碘", new KnowledgeEntry(
            "碘（I₂）是卤素元素。\n\n" +
            "【物理性质】紫黑色固体，易升华，有刺激性气味\n" +
            "【溶解性】难溶于水，易溶于有机溶剂（酒精等）\n" +
            "【碘水】棕黄色溶液\n" +
            "【碘的淀粉检验】碘遇淀粉变蓝色——经典检验方法\n\n" +
            "【卤素置换规律】\n" +
            "Cl₂ + 2KI → 2KCl + I₂（氯置换碘）\n" +
            "Br₂ + 2KI → 2KBr + I₂（溴置换碘）\n" +
            "活泼性：F₂ > Cl₂ > Br₂ > I₂",
            "Cl₂ + 2KI → 2KCl + I₂", "卤素", "淀粉检验", "置换反应"));

        knowledgeBase.put("黄金雨实验", new KnowledgeEntry(
            "黄金雨实验是经典的化学演示实验。\n\n" +
            "【反应原理】\n" +
            "2KI + Pb(NO₃)₂ → PbI₂↓ + 2KNO₃\n\n" +
            "【实验步骤】\n" +
            "1. 配制KI和Pb(NO₃)₂的稀溶液\n" +
            "2. 将两种溶液混合\n" +
            "3. 观察金黄色沉淀生成\n" +
            "4. 加热使沉淀溶解，冷却后重新析出金色晶体\n\n" +
            "【现象】\n" +
            "混合后立即产生金黄色沉淀PbI₂\n" +
            "加热后沉淀溶解，冷却时金色晶体缓缓落下，如\"黄金雨\"\n\n" +
            "【安全提示】硝酸铅有毒，操作时注意防护",
            "2KI + Pb(NO₃)₂ → PbI₂↓ + 2KNO₃", "沉淀反应", "演示实验", "铅盐"));

        knowledgeBase.put("硫代硫酸钠", new KnowledgeEntry(
            "硫代硫酸钠（Na₂S₂O₃）俗称大苏打、海波。\n\n" +
            "【与酸反应】\n" +
            "Na₂S₂O₃ + 2HCl → 2NaCl + S↓(浑浊) + SO₂↑ + H₂O\n\n" +
            "【现象】溶液逐渐变浑浊（产生硫沉淀）\n" +
            "【应用】\n" +
            "1. 照相定影剂\n" +
            "2. 脱氯剂\n" +
            "3. 化学钟实验（与酸反应计时）",
            "Na₂S₂O₃ + 2HCl → 2NaCl + S↓ + SO₂↑ + H₂O", "浑浊反应", "化学钟", "硫沉淀"));

        knowledgeBase.put("氢氧化铁", new KnowledgeEntry(
            "氢氧化铁 Fe(OH)₃ 是红褐色沉淀。\n\n" +
            "【制备】FeCl₃ + 3NaOH → Fe(OH)₃↓(红褐) + 3NaCl\n" +
            "【性质】\n" +
            "1. 不溶于水的红褐色固体\n" +
            "2. 加热分解：2Fe(OH)₃ →(加热) Fe₂O₃ + 3H₂O\n" +
            "3. 与酸反应：Fe(OH)₃ + 3HCl → FeCl₃ + 3H₂O\n\n" +
            "【对比】Fe(OH)₂为白色沉淀，在空气中迅速变灰绿再变红褐",
            "FeCl₃ + 3NaOH → Fe(OH)₃↓ + 3NaCl", "红褐色沉淀", "铁的化合物", "沉淀反应"));

        knowledgeBase.put("实验安全", new KnowledgeEntry(
            "化学实验安全规范要点：\n\n" +
            "【个人防护】\n" +
            "1. 穿实验服、戴护目镜和手套\n" +
            "2. 长发须束起，不穿拖鞋\n\n" +
            "【操作规范】\n" +
            "1. 闻气体：用手扇闻，不可直接凑近\n" +
            "2. 加热试管：管口不对人，液体不超过1/3\n" +
            "3. 稀释浓硫酸：酸入水，沿壁慢倒，不断搅拌\n" +
            "4. 使用酒精灯：不用燃着的灯点另一灯\n\n" +
            "【应急处理】\n" +
            "1. 酸沾皮肤：大量水冲洗→3%~5%NaHCO₃溶液\n" +
            "2. 碱沾皮肤：大量水冲洗→2%醋酸溶液\n" +
            "3. 浓硫酸沾皮肤：先用干布擦去→大量水冲洗\n" +
            "4. 酸液入眼：立即大量水冲洗→就医\n" +
            "5. 着火：湿布盖灭/灭火器，不可用水灭油类火",
            "", "安全规范", "应急处理", "个人防护"));

        knowledgeBase.put("钡盐检验", new KnowledgeEntry(
            "硫酸根离子(SO₄²⁻)的检验方法：\n\n" +
            "【检验步骤】\n" +
            "1. 取待测液于试管中\n" +
            "2. 先加入稀盐酸（排除CO₃²⁻和SO₃²⁻干扰）\n" +
            "3. 再加入BaCl₂溶液\n" +
            "4. 若产生白色沉淀不溶于稀硝酸，则含SO₄²⁻\n\n" +
            "【反应方程式】\n" +
            "BaCl₂ + Na₂SO₄ → BaSO₄↓(白) + 2NaCl\n\n" +
            "【注意】\n" +
            "BaSO₄不溶于稀硝酸，而BaCO₃和BaSO₃溶于稀硝酸\n" +
            "可溶性钡盐有毒，操作时注意防护",
            "BaCl₂ + Na₂SO₄ → BaSO₄↓ + 2NaCl", "离子检验", "白色沉淀", "硫酸根"));

        knowledgeBase.put("氯离子检验", new KnowledgeEntry(
            "氯离子(Cl⁻)的检验方法：\n\n" +
            "【检验步骤】\n" +
            "1. 取待测液于试管中\n" +
            "2. 先加入稀硝酸（排除CO₃²⁻等干扰）\n" +
            "3. 再加入AgNO₃溶液\n" +
            "4. 若产生白色沉淀不溶于稀硝酸，则含Cl⁻\n\n" +
            "【反应方程式】\n" +
            "AgNO₃ + NaCl → AgCl↓(白) + NaNO₃\n\n" +
            "【注意】AgCl不溶于稀硝酸，见光分解变紫黑色",
            "AgNO₃ + NaCl → AgCl↓ + NaNO₃", "离子检验", "白色沉淀", "氯离子"));

        knowledgeBase.put("氧化还原反应", new KnowledgeEntry(
            "氧化还原反应是电子转移的化学反应。\n\n" +
            "【核心概念】\n" +
            "1. 氧化：失去电子，化合价升高\n" +
            "2. 还原：得到电子，化合价降低\n" +
            "3. 氧化剂：得电子的物质（被还原）\n" +
            "4. 还原剂：失电子的物质（被氧化）\n\n" +
            "【口诀】升失氧还、降得还氧\n" +
            "化合价升高→失电子→氧化反应→还原剂\n" +
            "化合价降低→得电子→还原反应→氧化剂\n\n" +
            "【常见氧化剂】KMnO₄、浓H₂SO₄、HNO₃、Cl₂、O₂\n" +
            "【常见还原剂】活泼金属、H₂、CO、C、I⁻、S²⁻",
            "", "电子转移", "化合价", "氧化剂", "还原剂"));

        knowledgeBase.put("原电池", new KnowledgeEntry(
            "原电池是将化学能转化为电能的装置。\n\n" +
            "【构成条件】\n" +
            "1. 两个活泼性不同的电极\n" +
            "2. 电解质溶液\n" +
            "3. 形成闭合回路\n\n" +
            "【工作原理】以锌铜原电池为例\n" +
            "负极(Zn)：Zn - 2e⁻ → Zn²⁺（氧化反应）\n" +
            "正极(Cu)：2H⁺ + 2e⁻ → H₂↑（还原反应）\n" +
            "总反应：Zn + 2H⁺ → Zn²⁺ + H₂↑\n\n" +
            "【电子流向】负极→导线→正极\n" +
            "【电流方向】正极→导线→负极",
            "Zn + 2H⁺ → Zn²⁺ + H₂↑", "电化学", "化学能转电能", "电极反应"));

        knowledgeBase.put("电解池", new KnowledgeEntry(
            "电解池是将电能转化为化学能的装置。\n\n" +
            "【与原电池对比】\n" +
            "原电池：化学能→电能（自发）\n" +
            "电解池：电能→化学能（非自发，需外接电源）\n\n" +
            "【电解饱和食盐水】\n" +
            "阳极：2Cl⁻ - 2e⁻ → Cl₂↑\n" +
            "阴极：2H₂O + 2e⁻ → H₂↑ + 2OH⁻\n" +
            "总反应：2NaCl + 2H₂O →(电解) 2NaOH + H₂↑ + Cl₂↑\n\n" +
            "【电解水】\n" +
            "阳极：4OH⁻ - 4e⁻ → 2H₂O + O₂↑\n" +
            "阴极：4H⁺ + 4e⁻ → 2H₂↑",
            "2NaCl + 2H₂O → 2NaOH + H₂↑ + Cl₂↑", "电化学", "电能转化学能", "电解"));

        knowledgeBase.put("化学平衡", new KnowledgeEntry(
            "化学平衡状态：正反应速率=逆反应速率，各组分浓度不变。\n\n" +
            "【勒夏特列原理】\n" +
            "改变影响平衡的条件，平衡向减弱这种改变的方向移动。\n\n" +
            "【影响因素】\n" +
            "1. 浓度：增大反应物浓度→正移；增大生成物浓度→逆移\n" +
            "2. 温度：升温→向吸热方向移动；降温→向放热方向移动\n" +
            "3. 压强：增压→向气体体积减小方向移动\n" +
            "4. 催化剂：同等程度加快正逆反应速率，不使平衡移动\n\n" +
            "【平衡常数K】\n" +
            "K只与温度有关，与浓度、压强无关\n" +
            "K越大，正反应程度越大",
            "", "平衡移动", "勒夏特列", "可逆反应", "平衡常数"));

        knowledgeBase.put("酸碱中和", new KnowledgeEntry(
            "酸碱中和反应：酸+碱→盐+水\n\n" +
            "【本质】H⁺ + OH⁻ → H₂O\n\n" +
            "【常见中和反应】\n" +
            "1. NaOH + HCl → NaCl + H₂O\n" +
            "2. Ca(OH)₂ + 2HCl → CaCl₂ + 2H₂O\n" +
            "3. NaOH + H₂SO₄ → Na₂SO₄ + 2H₂O\n\n" +
            "【中和滴定】\n" +
            "1. 用已知浓度的酸（碱）滴定未知浓度的碱（酸）\n" +
            "2. 指示剂选择：强酸强碱→酚酞或甲基橙\n" +
            "3. 终点判断：指示剂变色且半分钟不恢复\n\n" +
            "【应用】治疗胃酸过多、改良酸性土壤、处理工业废水",
            "H⁺ + OH⁻ → H₂O", "中和反应", "滴定", "盐和水"));

        knowledgeBase.put("焰色反应", new KnowledgeEntry(
            "焰色反应：某些金属或其化合物在灼烧时使火焰呈现特殊颜色。\n\n" +
            "【常见焰色】\n" +
            "Na（钠）→ 黄色\n" +
            "K（钾）→ 紫色（透过蓝色钴玻璃观察）\n" +
            "Li（锂）→ 紫红色\n" +
            "Ca（钙）→ 砖红色\n" +
            "Ba（钡）→ 黄绿色\n" +
            "Cu（铜）→ 绿色\n" +
            "Sr（锶）→ 洋红色\n\n" +
            "【操作要点】\n" +
            "1. 铂丝（或铁丝）用稀盐酸洗净后在火焰上灼烧至无色\n" +
            "2. 蘸取待测物在酒精灯火焰上灼烧\n" +
            "3. 观察火焰颜色（钾需透过蓝色钴玻璃）\n\n" +
            "【注意】焰色反应是物理变化，不是化学变化",
            "", "金属检验", "火焰颜色", "物理变化"));

        knowledgeBase.put("蒸馏", new KnowledgeEntry(
            "蒸馏是利用沸点差异分离混合物的方法。\n\n" +
            "【原理】加热混合液体，沸点低的先汽化，冷凝后收集\n\n" +
            "【装置要点】\n" +
            "1. 蒸馏烧瓶：液体不超过2/3，加沸石防暴沸\n" +
            "2. 温度计：水银球在支管口处\n" +
            "3. 冷凝管：水从下口进上口出（逆流冷却）\n" +
            "4. 锥形瓶：收集馏分\n\n" +
            "【应用】\n" +
            "1. 制取蒸馏水\n" +
            "2. 石油分馏\n" +
            "3. 分离互溶液体混合物（沸点差>30°C）",
            "", "分离提纯", "沸点", "冷凝", "分馏"));

        knowledgeBase.put("过滤", new KnowledgeEntry(
            "过滤是分离不溶性固体和液体混合物的方法。\n\n" +
            "【操作要点】\"一贴二低三靠\"\n" +
            "一贴：滤纸紧贴漏斗内壁\n" +
            "二低：滤纸边缘低于漏斗边缘；液面低于滤纸边缘\n" +
            "三靠：烧杯嘴靠玻璃棒；玻璃棒靠三层滤纸处；漏斗下端靠烧杯内壁\n\n" +
            "【适用范围】\n" +
            "分离不溶性固体和液体，如泥水混合物、CaCO₃与水\n\n" +
            "【注意】\n" +
            "过滤后滤液仍浑浊，应重新过滤\n" +
            "不能分离可溶物与溶液",
            "", "分离提纯", "固液分离", "滤纸"));

        knowledgeBase.put("蒸发结晶", new KnowledgeEntry(
            "蒸发结晶：通过加热蒸发溶剂使溶质从溶液中析出。\n\n" +
            "【操作要点】\n" +
            "1. 蒸发皿放在铁圈上，用酒精灯加热\n" +
            "2. 用玻璃棒不断搅拌，防止局部过热液滴飞溅\n" +
            "3. 当出现大量固体时停止加热，利用余热蒸干\n\n" +
            "【适用范围】\n" +
            "溶解度随温度变化小的物质（如NaCl）\n\n" +
            "【与降温结晶对比】\n" +
            "蒸发结晶：适用于溶解度随温度变化小的物质\n" +
            "降温结晶：适用于溶解度随温度变化大的物质（如KNO₃）",
            "", "分离提纯", "蒸发", "结晶", "溶解度"));

        knowledgeBase.put("有机化学基础", new KnowledgeEntry(
            "有机化学是研究含碳化合物的化学。\n\n" +
            "【有机物特点】\n" +
            "1. 种类繁多（超过千万种）\n" +
            "2. 大多数难溶于水，易溶于有机溶剂\n" +
            "3. 熔点低，受热易分解\n" +
            "4. 多数可燃\n" +
            "5. 反应复杂、速率慢、副反应多\n\n" +
            "【常见有机物】\n" +
            "甲烷 CH₄：最简单有机物，天然气主要成分\n" +
            "乙醇 C₂H₅OH：酒精，可做燃料和消毒\n" +
            "乙酸 CH₃COOH：食醋主要成分\n" +
            "葡萄糖 C₆H₁₂O₆：人体重要能量来源",
            "", "有机物", "碳化合物", "烃", "醇"));

        knowledgeBase.put("甲烷", new KnowledgeEntry(
            "甲烷 CH₄ 是最简单的有机化合物。\n\n" +
            "【物理性质】无色无味气体，密度比空气小，难溶于水\n" +
            "【化学性质】\n" +
            "1. 可燃性：CH₄ + 2O₂ →(点燃) CO₂ + 2H₂O\n" +
            "   火焰呈淡蓝色，是天然气燃烧的主要反应\n" +
            "2. 取代反应：CH₄ + Cl₂ →(光照) CH₃Cl + HCl\n" +
            "   可逐步取代生成CH₂Cl₂、CHCl₃、CCl₄\n" +
            "3. 热分解：CH₄ →(高温) C + 2H₂\n\n" +
            "【安全】甲烷与空气混合遇明火会爆炸（瓦斯爆炸）\n" +
            "【来源】天然气、沼气、可燃冰",
            "CH₄ + 2O₂ → CO₂ + 2H₂O", "烷烃", "天然气", "取代反应", "可燃性"));

        knowledgeBase.put("乙醇", new KnowledgeEntry(
            "乙醇 C₂H₅OH 俗称酒精。\n\n" +
            "【物理性质】无色有特殊香味的液体，易挥发，与水以任意比互溶\n" +
            "【化学性质】\n" +
            "1. 可燃性：C₂H₅OH + 3O₂ →(点燃) 2CO₂ + 3H₂O\n" +
            "   火焰呈淡蓝色\n" +
            "2. 与钠反应：2C₂H₅OH + 2Na → 2C₂H₅ONa + H₂↑\n" +
            "3. 催化氧化：2C₂H₅OH + O₂ →(Cu/△) 2CH₃CHO + 2H₂O\n" +
            "4. 酯化反应：C₂H₅OH + CH₃COOH →(浓H₂SO₄/△) CH₃COOC₂H₅ + H₂O\n\n" +
            "【用途】燃料、消毒（75%最佳）、溶剂、化工原料\n" +
            "【注意】工业酒精含甲醇(CH₃OH)，有毒，不可饮用！",
            "C₂H₅OH + 3O₂ → 2CO₂ + 3H₂O", "醇类", "酒精", "可燃", "酯化"));

        knowledgeBase.put("胶体", new KnowledgeEntry(
            "胶体是分散质粒子直径在1nm~100nm之间的分散系。\n\n" +
            "【丁达尔效应】\n" +
            "光束通过胶体时，从侧面可看到一条光亮的通路\n" +
            "这是鉴别胶体和溶液的重要方法\n\n" +
            "【常见胶体】\n" +
            "Fe(OH)₃胶体：红褐色，用FeCl₃沸水制备\n" +
            "制备：FeCl₃ + 3H₂O →(沸水) Fe(OH)₃(胶体) + 3HCl\n\n" +
            "【胶体性质】\n" +
            "1. 丁达尔效应（鉴别方法）\n" +
            "2. 布朗运动（不停的无规则运动）\n" +
            "3. 电泳（胶粒带电，在电场中定向移动）\n" +
            "4. 聚沉（加电解质或加热使胶体沉淀）\n\n" +
            "【应用】制豆腐、净水（明矾）、果冻",
            "FeCl₃ + 3H₂O → Fe(OH)₃(胶体) + 3HCl", "分散系", "丁达尔效应", "聚沉"));

        knowledgeBase.put("金属腐蚀与防护", new KnowledgeEntry(
            "金属腐蚀是金属与周围物质发生化学反应而损耗的过程。\n\n" +
            "【化学腐蚀】金属与干燥气体或非电解质直接反应\n" +
            "例：2Fe + 3Cl₂ → 2FeCl₃\n\n" +
            "【电化学腐蚀】（更普遍）\n" +
            "析氢腐蚀（酸性环境）：Fe - 2e⁻ → Fe²⁺；2H⁺ + 2e⁻ → H₂↑\n" +
            "吸氧腐蚀（中性/弱酸性）：Fe - 2e⁻ → Fe²⁺；O₂ + 2H₂O + 4e⁻ → 4OH⁻\n\n" +
            "【防护方法】\n" +
            "1. 涂保护层（刷漆、涂油、镀层）\n" +
            "2. 制成合金（不锈钢）\n" +
            "3. 电化学保护：牺牲阳极法（Zn保护Fe）、外加电流法",
            "", "铁锈", "电化学腐蚀", "吸氧腐蚀", "防护"));
    }

    @CircuitBreaker(name = "qaService", fallbackMethod = "answerFallback")
    @Retry(name = "qaService")
    public QAResponse answer(QARequest q) {
        if (q == null || q.getQuestion() == null || q.getQuestion().trim().isEmpty()) {
            return new QAResponse("请输入有效的问题。", false, "");
        }

        String question = q.getQuestion().trim();

        // 优先调用 Python AI 服务（LLM 大模型），失败降级到本地知识库
        if (pythonAiClient != null && pythonAiClient.isAvailable()) {
            PythonAiClient.AnswerResult aiResult = pythonAiClient.askQuestionWithMetadata(
                    question,
                    q.getContext(),
                    q.getStudentId(),
                    q.getExperimentId(),
                    q.getRunId()
            );
            if (aiResult != null && !aiResult.getAnswer().isBlank() &&
                    !"fallback".equals(aiResult.getEngine())) {
                boolean llm = "llm".equalsIgnoreCase(aiResult.getEngine());
                log.debug("Python QA 成功: engine={}, question={}", aiResult.getEngine(), question);
                QAResponse response = new QAResponse(
                        aiResult.getAnswer(), aiResult.isAccurate(), "",
                        List.of(llm ? "AI大模型" : "本地知识库"), "");
                response.setEngine(aiResult.getEngine());
                response.setUsedRetrieval(aiResult.isUsedRetrieval());
                return response;
            }
        }

        // 本地知识库兜底
        KnowledgeEntry bestMatch = null;
        int bestScore = 0;

        for (Map.Entry<String, KnowledgeEntry> entry : knowledgeBase.entrySet()) {
            int score = calculateRelevance(question, entry.getKey());
            if (score > bestScore) {
                bestScore = score;
                bestMatch = entry.getValue();
            }
        }

        if (bestMatch != null && bestScore > 0) {
            QAResponse response = new QAResponse(
                bestMatch.answer,
                bestScore >= 2,
                "",
                bestMatch.relatedTopics,
                bestMatch.formula
            );
            response.setEngine("java-knowledge-base");
            return response;
        }

        QAResponse response = new QAResponse(
            "未找到与\"" + question + "\"相关的最佳答案。\n建议：\n" +
            "1. 尝试使用更具体的关键词（如\"浓硫酸\"、\"中和反应\"）\n" +
            "2. 查看教材相关章节\n" +
            "3. 向老师请教",
            false,
            "",
            List.of("浓硫酸", "中和反应", "沉淀", "氧化还原"),
            ""
        );
        response.setEngine("fallback");
        return response;
    }

    /** 熔断降级：QA 服务异常时返回友好提示，不抛出异常影响主流程 */
    public QAResponse answerFallback(QARequest q, Exception e) {
        log.warn("QA 服务熔断降级，question={}, error={}",
                q == null ? "null" : q.getQuestion(), e.getMessage());
        QAResponse response = new QAResponse(
            "智能答疑暂时繁忙，请稍后再试，或直接查看实验指导书。",
            false, ""
        );
        response.setEngine("unavailable");
        return response;
    }

    public Map<String, Object> getEngineStatus() {
        Map<String, Object> health = pythonAiClient == null
                ? Map.of()
                : pythonAiClient.getStatus();
        boolean serviceAvailable = "ok".equalsIgnoreCase(String.valueOf(health.get("status")));
        boolean llmEnabled = serviceAvailable && Boolean.TRUE.equals(health.get("llm_enabled"));
        String engine = llmEnabled ? "configured-llm"
                : serviceAvailable ? "offline-knowledge-base" : "java-knowledge-base";
        Map<String, Object> result = new LinkedHashMap<>();
        result.put("engine", engine);
        result.put("serviceAvailable", serviceAvailable);
        result.put("llmEnabled", llmEnabled);
        result.put("llmModel", llmEnabled ? health.getOrDefault("llm_model", "") : "");
        result.put("knowledgeBaseSize", getKnowledgeBaseSize());
        return result;
    }

    private int calculateRelevance(String question, String keyword) {
        int score = 0;
        String normalizedQuestion = normalizeForMatch(question);
        if (normalizedQuestion.contains(keyword)) {
            score += keyword.length() > 4 ? 8 : 5;
        }
        String[] keywordParts = keyword.split("[与和的及]");
        for (String part : keywordParts) {
            if (part.length() >= 2 && normalizedQuestion.contains(part)) {
                score += 2;
            }
        }
        if (normalizedQuestion.length() <= 3 && keyword.length() <= 3 && normalizedQuestion.contains(keyword)) {
            score += 2;
        }
        return score;
    }
    private String normalizeForMatch(String text) {
        if (text == null) return "";
        return text.replaceAll("[\\s\\p{Punct}]+", "");
    }

    public Map<String, Object> answerOffline(String question, String studentId) {
        Map<String, Object> result = new HashMap<>();
        long startTime = System.currentTimeMillis();

        if (question == null || question.trim().isEmpty()) {
            result.put("answer", "请输入有效的问题。");
            result.put("accurate", false);
            result.put("source", "offline");
            result.put("processingTimeMs", System.currentTimeMillis() - startTime);
            return result;
        }

        question = question.trim();
        KnowledgeEntry bestMatch = null;
        int bestScore = 0;

        for (Map.Entry<String, KnowledgeEntry> entry : knowledgeBase.entrySet()) {
            int score = calculateRelevance(question, entry.getKey());
            if (score > bestScore) {
                bestScore = score;
                bestMatch = entry.getValue();
            }
        }

        long elapsed = System.currentTimeMillis() - startTime;

        if (bestMatch != null && bestScore > 0) {
            result.put("answer", bestMatch.answer);
            result.put("accurate", bestScore >= 2);
            result.put("source", "offline-knowledge-base");
            result.put("relatedTopics", bestMatch.relatedTopics);
            result.put("formula", bestMatch.formula);
            result.put("processingTimeMs", elapsed);
        } else {
            result.put("answer", "未找到与\"" + question + "\"相关的最佳答案。\n建议：\n" +
                "1. 尝试使用更具体的关键词（如\"浓硫酸\"、\"中和反应\"）\n" +
                "2. 查看教材相关章节\n" +
                "3. 向老师请教");
            result.put("accurate", false);
            result.put("source", "offline-fallback");
            result.put("processingTimeMs", elapsed);
        }

        return result;
    }

    public int getKnowledgeBaseSize() {
        return knowledgeBase.size();
    }

    public List<String> getAllTopics() {
        return new ArrayList<>(knowledgeBase.keySet());
    }
}
