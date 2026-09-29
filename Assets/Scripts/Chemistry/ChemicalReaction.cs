using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ChemistryLab.Core;

namespace ChemistryLab
{
    public enum ReactionType
    {
        None, Neutralization, DangerousSplash, GasGeneration,
        Precipitation, ColorChange, Exothermic, Decomposition, Displacement
    }

    public class ReactionResult
    {
        public LiquidType productType;
        public Color productColor;
        public float temperatureChange;
        public ReactionType reactionType;
        public string message;
        public string equation;
        public bool isDangerous;
    }

    public class ChemicalReaction : MonoBehaviour
    {
        private static readonly Dictionary<string, ReactionResult> ReactionDb = new();

        private static readonly ReactionResult WaterToAcidDanger = new()
        {
            productType = LiquidType.DiluteSulfuricAcid,
            productColor = new Color(0.75f, 0.75f, 0.7f, 0.5f),
            temperatureChange = 50f,
            reactionType = ReactionType.DangerousSplash,
            message = "危险：将水倒入浓硫酸会导致酸液剧烈飞溅！正确做法是将浓硫酸缓慢倒入水中并不断搅拌。",
            equation = "H2SO4(浓)+H2O->H2SO4(稀)+大量热",
            isDangerous = true
        };

        private static readonly ReactionResult AcidToWaterSafe = new()
        {
            productType = LiquidType.DiluteSulfuricAcid,
            productColor = new Color(0.75f, 0.75f, 0.7f, 0.5f),
            temperatureChange = 30f,
            reactionType = ReactionType.Exothermic,
            message = "浓硫酸稀释：酸入水，放出大量热。请沿容器壁缓慢加入并搅拌。",
            equation = "H2SO4(浓)+H2O->H2SO4(稀)+热",
            isDangerous = false
        };

        static ChemicalReaction()
        {
            // 稀释反应（顺序敏感，由 CheckReaction 特殊处理）

            // 中和反应
            Add(HCl, NaOH, new() { productType = SodiumChloride, productColor = C(0.9f, 0.9f, 0.85f, 0.4f), temperatureChange = 15f, reactionType = ReactionType.Neutralization, message = "盐酸与氢氧化钠中和生成氯化钠和水。", equation = "HCl+NaOH->NaCl+H2O", isDangerous = false });
            Add(DiluteSulfuric, NaOH, new() { productType = SodiumSulfate, productColor = C(0.9f, 0.9f, 0.85f, 0.4f), temperatureChange = 15f, reactionType = ReactionType.Neutralization, message = "稀硫酸与氢氧化钠中和生成硫酸钠和水。", equation = "H2SO4+2NaOH->Na2SO4+2H2O", isDangerous = false });
            Add(HCl, SodiumCarbonate, new() { productType = SodiumChloride, productColor = C(0.9f, 0.9f, 0.85f, 0.4f), temperatureChange = 3f, reactionType = ReactionType.GasGeneration, message = "产生大量气泡：碳酸钠与盐酸反应生成CO2气体。", equation = "Na2CO3+2HCl->2NaCl+H2O+CO2(g)", isDangerous = false });
            Add(SodiumBicarbonate, HCl, new() { productType = SodiumChloride, productColor = C(0.9f, 0.9f, 0.85f, 0.4f), temperatureChange = 2f, reactionType = ReactionType.GasGeneration, message = "小苏打与盐酸反应生成CO2气体。", equation = "NaHCO3+HCl->NaCl+H2O+CO2(g)", isDangerous = false });
            Add(AceticAcid, NaOH, new() { productType = SodiumChloride, productColor = C(0.9f, 0.9f, 0.85f, 0.4f), temperatureChange = 5f, reactionType = ReactionType.Neutralization, message = "醋酸与氢氧化钠中和反应。", equation = "CH3COOH+NaOH->CH3COONa+H2O", isDangerous = false });

            // 沉淀反应
            Add(CopperSulfate, NaOH, new() { productType = SodiumSulfate, productColor = C(0.2f, 0.15f, 0.05f, 0.9f), temperatureChange = 5f, reactionType = ReactionType.Precipitation, message = "生成蓝色氢氧化铜沉淀 Cu(OH)2(s)", equation = "CuSO4+2NaOH->Cu(OH)2(s)+Na2SO4", isDangerous = false });
            Add(SilverNitrate, HCl, new() { productType = SodiumChloride, productColor = C(0.95f, 0.95f, 0.9f, 0.9f), temperatureChange = 2f, reactionType = ReactionType.Precipitation, message = "生成白色氯化银沉淀 AgCl(s)（不溶于稀硝酸）", equation = "AgNO3+HCl->AgCl(s)+HNO3", isDangerous = false });
            Add(BariumChloride, DiluteSulfuric, new() { productType = SodiumChloride, productColor = C(0.95f, 0.95f, 0.9f, 0.9f), temperatureChange = 2f, reactionType = ReactionType.Precipitation, message = "生成白色硫酸钡沉淀 BaSO4(s)（不溶于稀硝酸）", equation = "BaCl2+H2SO4->BaSO4(s)+2HCl", isDangerous = false });
            Add(LeadNitrate, PotassiumIodide, new() { productType = SodiumChloride, productColor = C(1f, 1f, 0.2f, 0.9f), temperatureChange = 2f, reactionType = ReactionType.Precipitation, message = "生成黄色碘化铅沉淀 PbI2(s)", equation = "Pb(NO3)2+2KI->PbI2(s)+2KNO3", isDangerous = false });
            Add(IronChloride, NaOH, new() { productType = SodiumChloride, productColor = C(0.6f, 0.2f, 0.1f, 0.9f), temperatureChange = 5f, reactionType = ReactionType.Precipitation, message = "生成红褐色氢氧化铁沉淀 Fe(OH)3(s)", equation = "FeCl3+3NaOH->Fe(OH)3(s)+3NaCl", isDangerous = false });

            // 颜色变化
            Add(Phenolphthalein, NaOH, new() { productType = NaOH, productColor = C(1f, 0.4f, 0.6f, 0.8f), temperatureChange = 0, reactionType = ReactionType.ColorChange, message = "酚酞遇碱变红：溶液呈碱性", equation = "酚酞(无色)->(碱性)红色", isDangerous = false });
            Add(Litmus, HCl, new() { productType = HCl, productColor = C(1f, 0.3f, 0.3f, 0.7f), temperatureChange = 0, reactionType = ReactionType.ColorChange, message = "石蕊遇酸变红：溶液呈酸性", equation = "石蕊(紫色)->(酸性)红色", isDangerous = false });
            Add(PotassiumPermanganate, HydrogenPeroxide, new() { productType = Water, productColor = C(0.7f, 0.5f, 0.3f, 0.5f), temperatureChange = 10f, reactionType = ReactionType.ColorChange, message = "高锰酸钾被过氧化氢还原，紫色褪去。", equation = "2KMnO4+5H2O2+3H2SO4->K2SO4+2MnSO4+5O2(g)+8H2O", isDangerous = false });

            // 催化分解
            Add(HydrogenPeroxide, ManganeseDioxide, new() { productType = Water, productColor = C(0.85f, 0.9f, 0.95f, 0.4f), temperatureChange = 20f, reactionType = ReactionType.Decomposition, message = "MnO2催化H2O2分解产生大量氧气气泡。MnO2是催化剂，反应前后质量和化学性质不变。", equation = "2H2O2->(MnO2)2H2O+O2(g)", isDangerous = false });

            // 有毒气体制备：在 VR 中仍需经过严重风险二次确认，
            // 确认后只播放程序化气体与热效应，不接触真实试剂。
            Add(PotassiumPermanganate, HCl, new() { productType = LiquidType.ChlorineWater, productColor = C(0.72f, 0.86f, 0.22f, 0.58f), temperatureChange = 18f, reactionType = ReactionType.GasGeneration, message = "高锰酸钾与浓盐酸反应会产生有毒氯气，必须在通风橱中并连接尾气吸收装置。", equation = "2KMnO4+16HCl->2KCl+2MnCl2+5Cl2(g)+8H2O", isDangerous = true });

            // 危险反应
            Add(SodiumMetal, Water, new() { productType = NaOH, productColor = C(0.9f, 0.9f, 0.8f, 0.7f), temperatureChange = 80f, reactionType = ReactionType.Exothermic, message = "安全提示：钠与水剧烈反应！浮在水面->熔成银白色小球->四处游动->可能燃烧。", equation = "2Na+2H2O->2NaOH+H2(g)", isDangerous = true });
            Add(PotassiumMetal, Water, new() { productType = NaOH, productColor = C(0.9f, 0.9f, 0.8f, 0.7f), temperatureChange = 90f, reactionType = ReactionType.Exothermic, message = "安全提示：钾与水反应更剧烈！可能发生爆炸！", equation = "2K+2H2O->2KOH+H2(g)", isDangerous = true });

            // 置换反应
            Add(CopperSulfate, SodiumMetal, new() { productType = SodiumSulfate, productColor = C(0.85f, 0.55f, 0.3f, 0.9f), temperatureChange = 30f, reactionType = ReactionType.Displacement, message = "钠置换出铜：析出红色金属铜。", equation = "CuSO4+2Na->Cu(s)+Na2SO4（伴随Na+H2O副反应）", isDangerous = true });
        }

        private static LiquidType Water => LiquidType.Water;
        private static LiquidType ConcSulfuric => LiquidType.ConcentratedSulfuricAcid;
        private static LiquidType DiluteSulfuric => LiquidType.DiluteSulfuricAcid;
        private static LiquidType HCl => LiquidType.HydrochloricAcid;
        private static LiquidType NaOH => LiquidType.SodiumHydroxide;
        private static LiquidType SodiumChloride => LiquidType.SodiumChloride;
        private static LiquidType SodiumSulfate => LiquidType.SodiumSulfate;
        private static LiquidType CopperSulfate => LiquidType.CopperSulfate;
        private static LiquidType SodiumCarbonate => LiquidType.SodiumCarbonate;
        private static LiquidType SodiumBicarbonate => LiquidType.SodiumBicarbonate;
        private static LiquidType AceticAcid => LiquidType.AceticAcid;
        private static LiquidType SilverNitrate => LiquidType.SilverNitrate;
        private static LiquidType BariumChloride => LiquidType.BariumChloride;
        private static LiquidType LeadNitrate => LiquidType.LeadNitrate;
        private static LiquidType PotassiumIodide => LiquidType.PotassiumIodide;
        private static LiquidType IronChloride => LiquidType.IronChloride;
        private static LiquidType Phenolphthalein => LiquidType.Phenolphthalein;
        private static LiquidType Litmus => LiquidType.Litmus;
        private static LiquidType PotassiumPermanganate => LiquidType.PotassiumPermanganate;
        private static LiquidType HydrogenPeroxide => LiquidType.HydrogenPeroxide;
        private static LiquidType ManganeseDioxide => LiquidType.ManganeseDioxide;
        private static LiquidType SodiumMetal => LiquidType.SodiumMetal;
        private static LiquidType PotassiumMetal => LiquidType.PotassiumMetal;

        private static Color C(float r, float g, float b, float a) => new(r, g, b, a);

        private static void Add(LiquidType a, LiquidType b, ReactionResult r) { ReactionDb[Key(a, b)] = r; }
        private static string Key(LiquidType a, LiquidType b) { int av = (int)a, bv = (int)b; return av < bv ? $"{av}_{bv}" : $"{bv}_{av}"; }

        public static bool CheckReaction(LiquidContainer container, LiquidType otherType, float otherVolume)
        {
            return CheckReaction(container, otherType, otherVolume, false);
        }

        public static bool CheckReaction(LiquidContainer container, LiquidType otherType, float otherVolume, bool suppressDangerWarning)
        {
            if (container.type == LiquidType.Water && otherType == LiquidType.ConcentratedSulfuricAcid)
                return ApplyReaction(container, AcidToWaterSafe, otherVolume, suppressDangerWarning);
            if (container.type == LiquidType.ConcentratedSulfuricAcid && otherType == LiquidType.Water)
                return ApplyReaction(container, WaterToAcidDanger, otherVolume, suppressDangerWarning);

            string key = Key(container.type, otherType);
            if (!ReactionDb.TryGetValue(key, out var result)) return false;
            return ApplyReaction(container, result, otherVolume, suppressDangerWarning);
        }

        private static bool ApplyReaction(LiquidContainer container, ReactionResult result, float otherVolume, bool suppressDangerWarning)
        {
            container.type = result.productType;
            container.liquidColor = result.productColor;
            container.temperature += result.temperatureChange;

            var viz = ServiceLocator.Get<Visualizer>();
            var mon = ServiceLocator.Get<ExperimentMonitor>();

            switch (result.reactionType)
            {
                case ReactionType.DangerousSplash:
                    viz?.PlaySplashingEffect(container.transform.position, Color.white);
                    viz?.PlayExplosionEffect(container.transform.position, Color.gray);
                    TriggerReactionFeedback(mon, result, suppressDangerWarning, container);
                    break;
                case ReactionType.GasGeneration:
                    viz?.PlayGasLeakage(container.transform.position, result.productColor);
                    viz?.PlayBubblingEffect(container.transform.position, result.productColor);
                    if (result.isDangerous)
                        TriggerReactionFeedback(mon, result, suppressDangerWarning, container);
                    else
                        mon?.TriggerInfo(result.message, container.transform.position, result.equation);
                    break;
                case ReactionType.Precipitation:
                    viz?.PlayPrecipitationEffect(container.transform.position, result.productColor);
                    mon?.TriggerInfo(result.message, container.transform.position, result.equation);
                    break;
                case ReactionType.ColorChange:
                    viz?.PlayColorChangeEffect(container.transform.position, result.productColor);
                    mon?.TriggerInfo(result.message, container.transform.position, result.equation);
                    break;
                case ReactionType.Exothermic:
                    viz?.PlayHeatEffect(container.transform.position);
                    TriggerReactionFeedback(mon, result, suppressDangerWarning, container);
                    break;
                case ReactionType.Decomposition:
                    viz?.PlayGasLeakage(container.transform.position, result.productColor);
                    viz?.PlayBubblingEffect(container.transform.position, result.productColor);
                    TriggerReactionFeedback(mon, result, suppressDangerWarning, container);
                    break;
                default:
                    mon?.TriggerInfo(result.message, container.transform.position, result.equation);
                    break;
            }
            // The shared visual director adds reaction-specific bubbles,
            // sediment, heat halos, gas clouds and flame cues while keeping
            // the chemistry result and the teacher telemetry in one place.
            ChemistryLab.UI.ReactionVisualDirector.ReportReaction(result, container, otherVolume);
            return true;
        }

        private static void TriggerReactionFeedback(ExperimentMonitor mon, ReactionResult result,
            bool suppressDangerWarning, LiquidContainer container)
        {
            if (result.isDangerous)
            {
                if (!suppressDangerWarning)
                {
                    mon?.TriggerDanger(result.message, container.transform.position, true);
                }
            }
            else
            {
                mon?.TriggerInfo(result.message, container.transform.position, result.equation);
            }
        }

        public static bool HasReaction(LiquidType a, LiquidType b)
        {
            if ((a == LiquidType.Water && b == LiquidType.ConcentratedSulfuricAcid) ||
                (a == LiquidType.ConcentratedSulfuricAcid && b == LiquidType.Water)) return true;
            return ReactionDb.ContainsKey(Key(a, b));
        }

        public static ReactionResult GetReactionResult(LiquidType receiverType, LiquidType pouredType)
        {
            if (receiverType == LiquidType.Water && pouredType == LiquidType.ConcentratedSulfuricAcid) return AcidToWaterSafe;
            if (receiverType == LiquidType.ConcentratedSulfuricAcid && pouredType == LiquidType.Water) return WaterToAcidDanger;
            ReactionDb.TryGetValue(Key(receiverType, pouredType), out var r);
            return r;
        }

        public static bool IsDangerousCombination(LiquidType receiverType, LiquidType pouredType)
        {
            var result = GetReactionResult(receiverType, pouredType);
            return result != null && result.isDangerous;
        }
    }
}
