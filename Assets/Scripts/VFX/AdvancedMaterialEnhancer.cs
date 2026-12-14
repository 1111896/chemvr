using UnityEngine;
using System.Collections.Generic;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// 高级材质增强器：运行时为所有实验室器材替换为PBR材质。
    /// 玻璃器皿（透明+折射+高光）、金属（金属度+光滑度）、
    /// 液体（半透明+颜色+发光）、实验台（木纹+粗糙度）。
    /// 纯视觉层，不影响交互和物理。
    /// </summary>
    public class AdvancedMaterialEnhancer : MonoBehaviour
    {
        private static AdvancedMaterialEnhancer _instance;
        private readonly Dictionary<string, Material> _materialCache = new Dictionary<string, Material>();
        private bool _enhanced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<AdvancedMaterialEnhancer>() != null) return;
            var go = new GameObject("AdvancedMaterialEnhancer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AdvancedMaterialEnhancer>();
            _instance.Invoke(nameof(EnhanceAll), 0.8f);
        }

        private void EnhanceAll()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_enhanced) return;
            _enhanced = true;

            int count = 0;

            // 增强所有 Renderer
            foreach (var renderer in FindObjectsOfType<Renderer>(true))
            {
                if (renderer == null) continue;
                if (EnhanceRenderer(renderer)) count++;
            }

            // 增强灯光设置
            EnhanceLighting();

            Debug.Log($"[ChemVR][材质] 已增强 {count} 个渲染器的材质");
        }

        private bool EnhanceRenderer(Renderer renderer)
        {
            string name = renderer.gameObject.name.ToLower();
            // Authored URP materials already carry the imported albedo,
            // normal and metallic maps. Keep them intact; replacing every
            // renderer with a flat runtime material destroys the laboratory.
            if (renderer.sharedMaterial != null &&
                !ChemistryLab.Core.ChemVRMaterialFactory.IsLegacyOrUnsupported(renderer.sharedMaterial))
                return false;

            Material mat = null;

            // 玻璃器皿
            if (name.Contains("beaker") || name.Contains("flask") || name.Contains("cylinder") ||
                name.Contains("burette") || name.Contains("tube") || name.Contains("glass") ||
                name.Contains("烧杯") || name.Contains("烧瓶") || name.Contains("量筒") || name.Contains("滴定管"))
            {
                mat = GetGlassMaterial();
            }
            // 金属器材
            else if (name.Contains("rod") || name.Contains("tweezer") || name.Contains("scoop") ||
                     name.Contains("spoon") || name.Contains("stand") || name.Contains("clamp") ||
                     name.Contains("玻璃棒") || name.Contains("镊子") || name.Contains("钥匙") || name.Contains("铁架台"))
            {
                mat = GetMetalMaterial();
            }
            // 液体
            else if (name.Contains("liquid") || name.Contains("water") || name.Contains("acid") ||
                     name.Contains("base") || name.Contains("溶液") || name.Contains("液体"))
            {
                mat = GetLiquidMaterial(new Color(0.3f, 0.6f, 0.9f, 0.6f));
            }
            // 实验台/桌面
            else if (name.Contains("table") || name.Contains("bench") || name.Contains("desk") ||
                     name.Contains("桌面") || name.Contains("实验台"))
            {
                mat = GetTableMaterial();
            }
            // 钠块（金属光泽）
            else if (name.Contains("sodium") || name.Contains("钠"))
            {
                mat = GetSodiumMaterial();
            }
            // 通风橱
            else if (name.Contains("hood") || name.Contains("fume") || name.Contains("通风橱"))
            {
                mat = GetMetalMaterial();
            }

            if (mat != null)
            {
                renderer.sharedMaterial = mat;
                return true;
            }
            return false;
        }

        private Material GetGlassMaterial()
        {
            if (_materialCache.TryGetValue("glass", out var cached)) return cached;

            var mat = ChemistryLab.Core.ChemVRMaterialFactory.CreateGlass(
                "ChemVR Runtime Glass", new Color(0.82f, 0.94f, 1f, 0.20f));
            if (mat == null) return null;
            mat.SetFloat("_Mode", 3); // Fade
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = 3000;

            _materialCache["glass"] = mat;
            return mat;
        }

        private Material GetMetalMaterial()
        {
            if (_materialCache.TryGetValue("metal", out var cached)) return cached;

            var mat = ChemistryLab.Core.ChemVRMaterialFactory.CreateLit(
                "ChemVR Runtime Metal", new Color(0.75f, 0.78f, 0.82f, 1f), 0.85f, 0.6f);
            if (mat == null) return null;

            _materialCache["metal"] = mat;
            return mat;
        }

        private Material GetLiquidMaterial(Color color)
        {
            string key = "liquid_" + color.ToString();
            if (_materialCache.TryGetValue(key, out var cached)) return cached;

            var mat = ChemistryLab.Core.ChemVRMaterialFactory.CreateLiquid(
                "ChemVR Runtime Liquid", color);
            if (mat == null) return null;

            _materialCache[key] = mat;
            return mat;
        }

        private Material GetTableMaterial()
        {
            if (_materialCache.TryGetValue("table", out var cached)) return cached;

            var mat = ChemistryLab.Core.ChemVRMaterialFactory.CreateLit(
                "ChemVR Runtime Table", new Color(0.22f, 0.26f, 0.28f, 1f), 0.1f, 0.4f);
            if (mat == null) return null;

            _materialCache["table"] = mat;
            return mat;
        }

        private Material GetSodiumMaterial()
        {
            if (_materialCache.TryGetValue("sodium", out var cached)) return cached;

            var mat = ChemistryLab.Core.ChemVRMaterialFactory.CreateLit(
                "ChemVR Runtime Sodium", new Color(0.85f, 0.82f, 0.75f, 1f), 0.9f, 0.7f, 0.3f);
            if (mat == null) return null;

            _materialCache["sodium"] = mat;
            return mat;
        }

        private void EnhanceLighting()
        {
            if (ChemistryLab.Core.ChemVRVisualQualityDirector.IsVisualAuthorityActive)
                return;
            // 环境光
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.56f, 0.60f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.38f, 0.40f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.19f, 0.20f, 1f);
            RenderSettings.ambientIntensity = 0.68f;
            RenderSettings.reflectionIntensity = 0.75f;

            // 雾效
            RenderSettings.fog = false;
            RenderSettings.fogColor = new Color(0.24f, 0.30f, 0.32f, 1f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0015f;

            // 主相机背景
            var cam = Camera.main;
            if (cam != null)
            {
                cam.backgroundColor = new Color(0.07f, 0.1f, 0.12f, 1f);
                cam.clearFlags = IsCaptureMode()
                    ? CameraClearFlags.Skybox
                    : CameraClearFlags.SolidColor;
            }
        }

        private static bool IsCaptureMode()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-chemvr-capture", System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static Material CreateMaterial()
        {
            return ChemistryLab.Core.ChemVRMaterialFactory.CreateLit(
                "ChemVR Runtime Material", Color.white);
        }
    }
}
