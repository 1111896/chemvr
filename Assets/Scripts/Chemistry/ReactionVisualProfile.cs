using System;
using UnityEngine;

namespace ChemistryLab
{
    public enum ReactionParticleStyle
    {
        HeatHalo,
        Bubbles,
        Sediment,
        GasCloud,
        Foam,
        Flame,
        ColorTransition,
        Splash
    }

    [Serializable]
    public sealed class ReactionVisualProfile
    {
        public string reactionId;
        public string title;
        public string equation;
        public string chartProfile;
        public ReactionParticleStyle particleStyle;
        public Color primaryColor;
        public Color secondaryColor;
        public float bubbleRate;
        public float steamRate;
        public float heatIntensity;
        public float sedimentRate;
        public float gasFlow;
        public float phTarget;
        public float precipitateTarget;
        public bool showFlame;

        public static ReactionVisualProfile Resolve(ReactionResult result)
        {
            if (result == null)
                return Neutral("reaction_unknown", "实验现象", "observe", Color.white, Color.cyan);

            string equation = result.equation ?? string.Empty;
            string message = result.message ?? string.Empty;
            if (result.reactionType == ReactionType.DangerousSplash || result.isDangerous &&
                message.IndexOf("水入", StringComparison.Ordinal) >= 0)
            {
                return new ReactionVisualProfile
                {
                    reactionId = "water_into_acid",
                    title = "水误入浓硫酸",
                    chartProfile = "temperature",
                    particleStyle = ReactionParticleStyle.Splash,
                    primaryColor = new Color(1f, 0.38f, 0.18f, 0.9f),
                    secondaryColor = new Color(1f, 0.80f, 0.55f, 0.5f),
                    heatIntensity = 1.25f,
                    equation = equation
                };
            }
            if (equation.Contains("Na2CO3") || equation.Contains("NaHCO3"))
                return Gas("carbon_dioxide", "二氧化碳制取", "gas_flow", new Color(0.72f, 0.9f, 1f, 0.95f), 1.3f);
            if (equation.Contains("Cl2(g)"))
                return Gas("chlorine", "氯气制备与尾气处理", "gas_flow", new Color(0.72f, 0.9f, 0.24f, 0.7f), 0.8f);
            if (equation.Contains("H2O2") && equation.Contains("MnO2"))
                return Foam("hydrogen_peroxide", "过氧化氢催化分解", "gas_flow", new Color(0.82f, 0.95f, 1f, 0.95f), 2.1f);
            if (equation.Contains("KMnO4") && equation.Contains("H2O2"))
                return Neutral("permanganate_fade", "高锰酸钾褪色", "color_change",
                    result.productColor, new Color(0.46f, 0.30f, 0.72f, 0.88f));
            if (result.reactionType == ReactionType.Precipitation)
                return Sediment("precipitation", "沉淀反应", "precipitate", result.productColor, new Color(0.85f, 0.95f, 1f, 0.95f));
            if (result.reactionType == ReactionType.Exothermic &&
                equation.StartsWith("2Na+2H2O", StringComparison.Ordinal))
            {
                var profile = Heat("sodium_water", "钠与水反应", "temperature", new Color(1f, 0.72f, 0.32f, 1f));
                profile.showFlame = true;
                profile.gasFlow = 1.5f;
                return profile;
            }
            if (equation.Contains("H2SO4(浓)") || equation.Contains("H2SO4+H2O"))
                return Heat("acid_dilution", "浓硫酸稀释", "temperature", new Color(1f, 0.46f, 0.18f, 1f));
            if (result.reactionType == ReactionType.Neutralization)
                return Neutral("neutralization", "酸碱中和", "ph", new Color(0.36f, 0.8f, 1f, 1f), new Color(1f, 0.46f, 0.72f, 1f));
            if (result.reactionType == ReactionType.ColorChange)
                return Neutral("color_change", "指示剂颜色变化", "ph", result.productColor, Color.white);
            if (result.reactionType == ReactionType.Exothermic)
                return Heat("exothermic", "放热反应", "temperature", new Color(1f, 0.5f, 0.18f, 1f));
            if (result.reactionType == ReactionType.GasGeneration)
                return Gas("gas_generation", "气体生成", "gas_flow", result.productColor, 1f);
            return Neutral("reaction_observe", "反应现象", "observe", result.productColor, Color.white);
        }

        private static ReactionVisualProfile Neutral(string id, string title, string chart, Color primary, Color secondary)
        {
            return new ReactionVisualProfile
            {
                reactionId = id, title = title, chartProfile = chart,
                particleStyle = ReactionParticleStyle.ColorTransition,
                primaryColor = primary, secondaryColor = secondary,
                bubbleRate = 0.2f, heatIntensity = 0.2f,
                equation = string.Empty, phTarget = chart == "ph" ? 7f : 0f
            };
        }

        private static ReactionVisualProfile Heat(string id, string title, string chart, Color primary)
        {
            return new ReactionVisualProfile
            {
                reactionId = id, title = title, chartProfile = chart,
                particleStyle = ReactionParticleStyle.HeatHalo,
                primaryColor = primary, secondaryColor = new Color(1f, 0.9f, 0.5f, 1f),
                steamRate = 0.8f, heatIntensity = 1.4f, phTarget = 0f
            };
        }

        private static ReactionVisualProfile Gas(string id, string title, string chart, Color primary, float flow)
        {
            return new ReactionVisualProfile
            {
                reactionId = id, title = title, chartProfile = chart,
                particleStyle = ReactionParticleStyle.GasCloud,
                primaryColor = primary, secondaryColor = new Color(primary.r, primary.g, primary.b, 0.25f),
                bubbleRate = flow * 1.5f, gasFlow = flow
            };
        }

        private static ReactionVisualProfile Foam(string id, string title, string chart, Color primary, float flow)
        {
            var profile = Gas(id, title, chart, primary, flow);
            profile.particleStyle = ReactionParticleStyle.Foam;
            profile.sedimentRate = 0f;
            return profile;
        }

        private static ReactionVisualProfile Sediment(string id, string title, string chart, Color primary, Color secondary)
        {
            return new ReactionVisualProfile
            {
                reactionId = id, title = title, chartProfile = chart,
                particleStyle = ReactionParticleStyle.Sediment,
                primaryColor = primary, secondaryColor = secondary,
                sedimentRate = 1.2f, precipitateTarget = 0.72f
            };
        }
    }
}
