package com.example.chemvr.service;

import com.example.chemvr.entity.DangerOperation;
import org.springframework.stereotype.Service;

import java.util.*;

@Service
public class DangerMonitorService {
    private final List<DangerOperation> dangerList;
    private final Map<String, String> aliasIndex;

    public DangerMonitorService() {
        dangerList = new ArrayList<>();
        aliasIndex = new HashMap<>();

        dangerList.add(new DangerOperation("水倒入浓硫酸", "严禁将水倒入浓硫酸！会产生剧烈放热导致酸液飞溅，必须将浓硫酸缓慢倒入水中并不断搅拌", 4));
        dangerList.add(new DangerOperation("浓硫酸稀释违规", "浓硫酸稀释时必须将酸缓慢倒入水中，切勿反向操作，否则会导致高温喷溅", 4));
        dangerList.add(new DangerOperation("浓硫酸飞溅", "浓硫酸接触水时剧烈放热，可能造成严重灼伤", 4));
        dangerList.add(new DangerOperation("氯气泄漏", "氯气有毒！必须立即在通风橱内操作，操作暂停并规范演示", 3));
        dangerList.add(new DangerOperation("氯气", "氯气是剧毒气体，制备和使用必须在通风橱中进行", 2));
        dangerList.add(new DangerOperation("硝化反应过快", "爆炸风险！需降温控制反应速率，建议冰浴缓慢反应", 3));
        dangerList.add(new DangerOperation("硝化反应", "硝化反应放热剧烈，需要严格控制温度，避免爆炸", 2));
        dangerList.add(new DangerOperation("氢气爆炸", "氢气与空气混合遇明火会爆炸，点燃前必须验纯", 3));
        dangerList.add(new DangerOperation("氢气验纯", "点燃氢气前必须检验纯度，防止发生爆炸", 2));
        dangerList.add(new DangerOperation("一氧化碳中毒", "一氧化碳无色无味但剧毒，必须在通风条件下操作", 3));
        dangerList.add(new DangerOperation("一氧化碳", "一氧化碳有毒，操作时注意通风", 2));
        dangerList.add(new DangerOperation("浓盐酸挥发", "浓盐酸挥发出的氯化氢气体有刺激性，应在通风橱中操作", 2));
        dangerList.add(new DangerOperation("浓盐酸", "浓盐酸挥发性强，有腐蚀性，操作时注意通风和防护", 1));
        dangerList.add(new DangerOperation("氢氧化钠腐蚀", "氢氧化钠强腐蚀性，接触皮肤会造成严重灼伤，操作时戴手套", 2));
        dangerList.add(new DangerOperation("氢氧化钠", "氢氧化钠有强腐蚀性，操作时注意防护", 1));
        dangerList.add(new DangerOperation("高锰酸钾", "高锰酸钾是强氧化剂，与有机物混合可能引发燃烧", 2));
        dangerList.add(new DangerOperation("过氧化氢浓溶液", "高浓度过氧化氢有强氧化性和腐蚀性，操作需谨慎", 2));
        dangerList.add(new DangerOperation("硝酸银", "硝酸银对皮肤有腐蚀性，会使皮肤变黑，操作时注意防护", 1));
        dangerList.add(new DangerOperation("氨气", "氨气有刺激性气味，应在通风条件下操作", 1));
        dangerList.add(new DangerOperation("浓氨水", "浓氨水挥发性强，有刺激性气味，应在通风橱中使用", 2));
        dangerList.add(new DangerOperation("直接加热量筒", "量筒不可直接加热，会导致玻璃炸裂", 3));
        dangerList.add(new DangerOperation("量筒加热", "量筒是量取仪器，不能用于加热或配制溶液", 2));
        dangerList.add(new DangerOperation("试管口对人", "加热试管时管口不可对人，防止液体飞溅伤人", 2));
        dangerList.add(new DangerOperation("先撤酒精灯", "用酒精灯加热后应先撤导管再撤酒精灯，防止倒吸", 2));
        dangerList.add(new DangerOperation("闻气体直接", "闻气体气味应用手扇闻，不可直接将鼻子凑近瓶口", 1));
        dangerList.add(new DangerOperation("直接闻", "化学气体不可直接闻，应用手轻轻扇动闻气味", 1));
        dangerList.add(new DangerOperation("温度计当搅拌", "温度计不可用作搅拌棒，容易损坏", 1));
        dangerList.add(new DangerOperation("酸碱混合过快", "酸碱中和反应放热，混合过快可能导致飞溅，应缓慢加入", 2));
        dangerList.add(new DangerOperation("钠与水", "金属钠与水反应剧烈，会产生氢气可能燃烧爆炸", 3));
        dangerList.add(new DangerOperation("钾与水", "金属钾与水反应极其剧烈，极易爆炸", 3));
        dangerList.add(new DangerOperation("白磷自燃", "白磷着火点低，在空气中会自燃，必须保存在水中", 3));
        dangerList.add(new DangerOperation("酒精灯对点", "禁止用燃着的酒精灯去点燃另一只酒精灯，易引起火灾", 2));
        dangerList.add(new DangerOperation("浓硝酸", "浓硝酸有强氧化性和强腐蚀性，与有机物接触可能引起燃烧", 3));
        dangerList.add(new DangerOperation("稀硝酸", "稀硝酸有腐蚀性，操作时注意防护", 1));
        dangerList.add(new DangerOperation("硝酸与金属", "硝酸与金属反应不放出氢气，而产生氮氧化物，有毒", 2));
        dangerList.add(new DangerOperation("硝酸腐蚀", "硝酸溅到皮肤上会严重灼伤并使皮肤变黄（黄蛋白反应）", 2));
        dangerList.add(new DangerOperation("金属钠", "金属钠是极活泼金属，遇水剧烈反应，取用需用镊子，保存在煤油中", 3));
        dangerList.add(new DangerOperation("金属钾", "金属钾比钠更活泼，遇水立即爆炸，极其危险", 3));
        dangerList.add(new DangerOperation("白磷", "白磷着火点仅40°C，在空气中会自燃，必须保存在水中", 3));
        dangerList.add(new DangerOperation("溴水", "溴水有强腐蚀性和挥发性，溴蒸气有毒，应在通风橱中操作", 2));
        dangerList.add(new DangerOperation("氯水", "氯水含氯气，有刺激性气味和腐蚀性，应在通风条件下使用", 1));
        dangerList.add(new DangerOperation("碘", "碘蒸气有毒，加热碘时应在通风橱中进行", 1));
        dangerList.add(new DangerOperation("硝酸铅", "硝酸铅含铅，有毒，操作时避免吸入和皮肤接触", 2));
        dangerList.add(new DangerOperation("钡盐", "可溶性钡盐（如BaCl₂）有毒，误食会中毒", 2));
        dangerList.add(new DangerOperation("银盐", "硝酸银对皮肤有腐蚀性，会使皮肤变黑", 1));
        dangerList.add(new DangerOperation("加热密闭容器", "严禁加热密闭容器，内部压强增大会导致爆炸", 3));
        dangerList.add(new DangerOperation("液体超过试管1/3", "试管中液体不应超过试管容积的1/3，防止沸腾喷出", 1));
        dangerList.add(new DangerOperation("试管加热液体过多", "加热试管中液体过多容易喷溅伤人", 2));
        dangerList.add(new DangerOperation("湿手触电", "不能用湿手接触电器设备，防止触电", 2));
        dangerList.add(new DangerOperation("浓硫酸沾皮肤", "浓硫酸沾到皮肤上应先用干布擦去再用大量水冲洗", 3));
        dangerList.add(new DangerOperation("碱液沾皮肤", "碱液沾到皮肤上应用大量水冲洗后涂硼酸溶液", 2));
        dangerList.add(new DangerOperation("酸液入眼", "酸液溅入眼内应立即用大量水冲洗并就医", 3));
        dangerList.add(new DangerOperation("药品入口", "实验药品不可品尝，不可直接用手接触", 2));
        dangerList.add(new DangerOperation("废弃物随意倾倒", "实验废液不可随意倾倒，应倒入指定废液缸", 1));
        dangerList.add(new DangerOperation("直接加热烧杯", "烧杯加热需垫石棉网，不可直接加热", 2));
        dangerList.add(new DangerOperation("蒸发皿骤冷", "热的蒸发皿不可骤冷，否则会炸裂", 2));

        registerAliases();
    }

    private void registerAliases() {
        aliasIndex.put("将水倒入浓硫酸", "水倒入浓硫酸");
        aliasIndex.put("把水倒入浓硫酸", "水倒入浓硫酸");
        aliasIndex.put("向浓硫酸中加水", "水倒入浓硫酸");
        aliasIndex.put("水入酸", "水倒入浓硫酸");
        aliasIndex.put("试管口对着人", "试管口对人");
        aliasIndex.put("用燃着的酒精灯点另一只", "酒精灯对点");
        aliasIndex.put("直接凑近闻", "直接闻");
    }

    public DangerOperation detectDanger(String operation) {
        List<DangerOperation> dangers = detectAllDangers(operation);
        return dangers.stream()
            .max(Comparator.comparingInt(DangerOperation::getLevel))
            .orElse(null);
    }

    public List<DangerOperation> detectAllDangers(String operation) {
        List<DangerOperation> dangers = new ArrayList<>();
        if (operation == null) return dangers;

        String normalized = operation.replaceAll("[\\s\\p{Punct}，。！？；：、“”’（）【】]+", "");
        if (normalized.isEmpty()) return dangers;

        Set<DangerOperation> matched = new LinkedHashSet<>();
        for (DangerOperation d : dangerList) {
            if (normalized.contains(d.getDangerType())) {
                matched.add(d);
            }
        }
        for (Map.Entry<String, String> alias : aliasIndex.entrySet()) {
            if (normalized.contains(alias.getKey())) {
                findDangerType(alias.getValue()).ifPresent(matched::add);
            }
        }
        dangers.addAll(matched);
        return dangers;
    }

    private Optional<DangerOperation> findDangerType(String dangerType) {
        return dangerList.stream()
            .filter(d -> d.getDangerType().equals(dangerType))
            .max(Comparator.comparingInt(DangerOperation::getLevel));
    }

    public String getWarning(DangerOperation d) {
        if (d == null) return "";
        return switch (d.getLevel()) {
            case 1 -> "⚠ 提示: " + d.getDescription();
            case 2 -> "🚫 警告: " + d.getDescription();
            case 3 -> "🔴 危险！操作暂停: " + d.getDescription();
            case 4 -> "☠ 极度危险！立即停止: " + d.getDescription();
            default -> "";
        };
    }

    public int getDangerScore(DangerOperation d) {
        if (d == null) return 0;
        return switch (d.getLevel()) {
            case 1 -> -5;
            case 2 -> -15;
            case 3 -> -30;
            case 4 -> -50;
            default -> 0;
        };
    }

    public List<DangerOperation> getAllDangerRules() {
        return new ArrayList<>(dangerList);
    }
}
