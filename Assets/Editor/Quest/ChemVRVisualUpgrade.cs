#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using ChemistryLab;
using ChemistryLab.Core;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// VR 实验室视觉升级（高标准美观轮）：
    /// ① 玻璃质感全面应用（场景容器 + 氯气/钠水工位 + 试剂瓶 prefab）
    /// ② 8 个反应 VFX 粒子精调（烟雾/火花/蒸汽/气泡/火焰，带渐变与湍流）
    /// ③ 场景光照与环境升级（主光 + 暖补光 + 青色 rim + Trilight 环境）
    /// 批处理入口 Configure() / RequireValid()，不修改任何交互逻辑。
    /// </summary>
    public static class ChemVRVisualUpgrade
    {
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        public const string GlassShaderPath = "Assets/Shaders/Glass.shader";
        public const string VfxPrefabsDir = "Assets/ChemVRAssets/VFX/Prefabs";
        public const string VfxMaterialsDir = "Assets/ChemVRAssets/VFX/Materials";
        public const string ChlorineStationPath = "Assets/Apparatus/ChlorineStation.prefab";
        public const string SodiumStationPath = "Assets/Apparatus/SodiumStation.prefab";
        public const string ReagentsDir = "Assets/ChemVRAssets/Reagents";

        [MenuItem("Tools/VR化学实验室/视觉升级/① 一键应用玻璃+精调VFX+光照")]
        public static void ConfigureMenu()
        {
            var results = Configure();
            EditorUtility.DisplayDialog("视觉升级", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        [MenuItem("Tools/VR化学实验室/视觉升级/② 校验")]
        public static void ValidateMenu()
        {
            var results = Validate();
            EditorUtility.DisplayDialog("视觉升级校验", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                // ① 玻璃质感：场景容器
                int sceneGlass = ApplyGlassToScene();
                results.Add(Ok($"场景玻璃容器已应用 ChemVR/Glass ×{sceneGlass}"));

                // ① 玻璃质感：工位 prefab
                int chlorine = ApplyGlassToPrefab(ChlorineStationPath);
                int sodium = ApplyGlassToPrefab(SodiumStationPath);
                results.Add(Ok($"氯气工位玻璃 ×{chlorine}"));
                results.Add(Ok($"钠水工位玻璃 ×{sodium}"));

                // ① 玻璃质感：试剂瓶 prefab
                int reagents = ApplyGlassToReagents();
                results.Add(Ok($"试剂瓶玻璃 ×{reagents}"));

                // ② VFX 粒子精调
                int vfx = PolishVfxPrefabs();
                results.Add(Ok($"反应 VFX 粒子精调 ×{vfx}"));

                // ③ 光照与环境
                int lights = UpgradeLighting();
                results.Add(Ok($"光照环境升级（主光+补光+rim 共 {lights} 盏）"));

                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                results.Add(Ok("场景与资产已保存"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                results.Add(new CheckResult("视觉升级执行", false, e.Message));
            }
            foreach (var r in results)
                Debug.Log("[ChemVR][视觉升级] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : "  |  " + r.Detail));
            Debug.Log("[ChemVR][视觉升级] " + (results.All(r => r.Pass) ? "配置全部通过。" : "存在未通过项。"));
            return results;
        }

        public static List<CheckResult> Validate()
        {
            if (SceneManager.GetActiveScene().name != "ChemVRMain")
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var results = new List<CheckResult>();

            Shader glass = AssetDatabase.LoadAssetAtPath<Shader>(GlassShaderPath);
            results.Add(new CheckResult("Glass.shader 存在", glass != null, ""));

            int sceneGlass = 0;
            foreach (var container in UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true))
            {
                foreach (var renderer in container.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null || renderer == container.liquidRenderer) continue;
                    if (renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null &&
                        renderer.sharedMaterial.shader.name == "ChemVR/Glass") sceneGlass++;
                }
            }
            results.Add(new CheckResult("场景容器玻璃 ≥6", sceneGlass >= 6, sceneGlass.ToString()));

            int stationGlass = GlassCountInPrefab(ChlorineStationPath) + GlassCountInPrefab(SodiumStationPath);
            results.Add(new CheckResult("工位 prefab 玻璃 ≥4", stationGlass >= 4, stationGlass.ToString()));

            int reagentGlass = GlassCountInPrefabs();
            results.Add(new CheckResult("试剂瓶玻璃 ≥5", reagentGlass >= 5, reagentGlass.ToString()));

            var ids = new[] { "acid_into_water", "water_into_acid", "sodium_water", "chlorine_preparation", "co2_preparation", "catalytic_h2o2", "precipitation", "flame_test" };
            int polished = 0;
            foreach (string id in ids)
            {
                string path = VfxPrefabsDir + "/" + id + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                var ps = prefab.GetComponent<ParticleSystem>();
                if (ps == null) continue;
                // 精调标记：startLifetime 下限 ≥0.3s（默认生成时为 0.65×lifetime，部分过短；精调后统一拉长）
                if (ps.main.startLifetime.constantMin >= 0.3f) polished++;
            }
            results.Add(new CheckResult("VFX 粒子精调 ≥8", polished >= 8, polished.ToString()));

            int lights = UnityEngine.Object.FindObjectsOfType<Light>(true).Count(l => l.type == LightType.Directional && (l.gameObject.name.StartsWith("ChemVR Polish", StringComparison.Ordinal)));
            results.Add(new CheckResult("场景含 ChemVR Polish 补光 ≥2", lights >= 2, lights.ToString()));

            results.Add(new CheckResult("环境光为 Trilight", RenderSettings.ambientMode == AmbientMode.Trilight, RenderSettings.ambientMode.ToString()));

            Debug.Log("[ChemVR][视觉升级校验] " + (results.All(r => r.Pass) ? "全部通过。" : "存在未通过项。"));
            return results;
        }

        public static void RequireValid()
        {
            var results = Validate();
            if (results.Any(r => !r.Pass))
            {
                Debug.LogError("[ChemVR][视觉升级校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
            }
            Debug.Log("[ChemVR][视觉升级校验] 全部通过。");
        }

        // ---------------- ① 玻璃质感 ----------------

        const string GlassMaterialDir = "Assets/ChemVRAssets/Materials";
        const string GlassMaterialPath = "Assets/ChemVRAssets/Materials/ChemVRGlass.mat";

        /// <summary>
        /// 返回共享玻璃材质资产（若不存在则创建）。
        /// 必须用资产材质而非 new Material：batchmode 下 SaveAsPrefabAsset
        /// 对动态材质写入嵌套 prefab 修改记录时 objectReference 会变 fileID 0。
        /// </summary>
        static Material EnsureGlassMaterialAsset()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(GlassMaterialPath);
            if (existing != null) return existing;

            Shader glass = AssetDatabase.LoadAssetAtPath<Shader>(GlassShaderPath);
            if (glass == null) return null;

            EnsureFolder(GlassMaterialDir);
            var material = new Material(glass) { name = "ChemVRGlass" };
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", new Color(0.72f, 0.9f, 1f, 0.16f));
            AssetDatabase.CreateAsset(material, GlassMaterialPath);
            AssetDatabase.SaveAssets();
            return material;
        }

        static int ApplyGlassToScene()
        {
            var glass = EnsureGlassMaterialAsset();
            if (glass == null) return 0;
            int count = 0;
            foreach (var container in UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true))
            {
                count += ApplyGlassToContainer(container, glass);
            }
            return count;
        }

        static int ApplyGlassToContainer(LiquidContainer container, Material glass)
        {
            int count = 0;
            if (container == null) return 0;
            foreach (var renderer in container.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || renderer == container.liquidRenderer) continue;
                if (!LooksLikeGlass(renderer.gameObject.name)) continue;
                renderer.sharedMaterial = glass;
                count++;
            }
            return count;
        }

        static bool LooksLikeGlass(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.ToLowerInvariant();
            return n.Contains("beaker") || n.Contains("flask") || n.Contains("bottle") ||
                   n.Contains("cylinder") || n.Contains("glass") || n.Contains("tube") ||
                   n.Contains("funnel") || n.Contains("absorber") || n.Contains("pipette") ||
                   n.Contains("trough") || n.Contains("量筒") || n.Contains("烧杯") ||
                   n.Contains("试剂瓶") || n.Contains("水槽");
        }

        static int ApplyGlassToPrefab(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return 0;
            var glass = EnsureGlassMaterialAsset();
            if (glass == null) return 0;

            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            int count = 0;
            foreach (var container in root.GetComponentsInChildren<LiquidContainer>(true))
                count += ApplyGlassToContainer(container, glass);
            // 非 LiquidContainer 的玻璃器件（发生器烧瓶、洗气瓶、集气瓶、尾气吸收器、水槽等）
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null) continue;
                bool covered = renderer.GetComponentInParent<LiquidContainer>(true) != null;
                if (covered) continue;
                if (!LooksLikeGlass(renderer.gameObject.name)) continue;
                renderer.sharedMaterial = glass;
                count++;
            }
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            return count;
        }

        static int ApplyGlassToReagents()
        {
            if (!AssetDatabase.IsValidFolder(ReagentsDir)) return 0;
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { ReagentsDir });
            int count = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(path, ChlorineStationPath, StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(path, SodiumStationPath, StringComparison.OrdinalIgnoreCase)) continue;
                count += ApplyGlassToPrefab(path);
            }
            return count;
        }

        static int GlassCountInPrefab(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return 0;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            int count = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer != null && renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null &&
                    renderer.sharedMaterial.shader.name == "ChemVR/Glass") count++;
            }
            PrefabUtility.UnloadPrefabContents(root);
            return count;
        }

        static int GlassCountInPrefabs()
        {
            if (!AssetDatabase.IsValidFolder(ReagentsDir)) return 0;
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { ReagentsDir });
            int count = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) continue;
                if (path.EndsWith("Alcohol Lamp.prefab", StringComparison.OrdinalIgnoreCase)) continue;
                count += GlassCountInPrefab(path);
            }
            return count;
        }

        // ---------------- ② VFX 粒子精调 ----------------

        static int PolishVfxPrefabs()
        {
            EnsureFolder(VfxPrefabsDir);
            EnsureFolder(VfxMaterialsDir);
            int count = 0;
            count += PolishVfx("acid_into_water", VfxStyle.Steam, new Color(0.92f, 0.96f, 1f, 0.5f), 8f, 0.06f, 0.22f, -0.05f);
            count += PolishVfx("water_into_acid", VfxStyle.Burst, new Color(1f, 0.42f, 0.12f, 0.9f), 0f, 0.5f, 1.4f, 0.15f);
            count += PolishVfx("sodium_water", VfxStyle.Spark, new Color(1f, 0.6f, 0.08f, 1f), 9f, 0.4f, 1.2f, -0.1f);
            count += PolishVfx("chlorine_preparation", VfxStyle.Smoke, new Color(0.72f, 1f, 0.25f, 0.55f), 12f, 0.03f, 0.12f, -0.02f);
            count += PolishVfx("co2_preparation", VfxStyle.Bubbles, new Color(0.85f, 0.95f, 1f, 0.5f), 10f, 0.15f, 0.4f, -0.3f);
            count += PolishVfx("catalytic_h2o2", VfxStyle.Bubbles, new Color(1f, 1f, 1f, 0.6f), 16f, 0.2f, 0.5f, -0.4f);
            count += PolishVfx("precipitation", VfxStyle.Sediment, new Color(0.75f, 0.85f, 1f, 0.8f), 0f, 0.02f, 0.08f, 0.8f);
            count += PolishVfx("flame_test", VfxStyle.Flame, new Color(1f, 0.85f, 0.2f, 0.95f), 20f, 0.2f, 0.55f, 0.05f);
            return count;
        }

        enum VfxStyle { Smoke, Spark, Burst, Steam, Bubbles, Sediment, Flame }

        static int PolishVfx(string id, VfxStyle style, Color baseColor, float rate, float speedMin, float speedMax, float gravity)
        {
            string prefabPath = VfxPrefabsDir + "/" + id + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return 0;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var ps = root.GetComponent<ParticleSystem>();
            if (ps == null)
            {
                PrefabUtility.UnloadPrefabContents(root);
                return 0;
            }

            var main = ps.main;
            main.playOnAwake = false;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            var emission = ps.emission;

            switch (style)
            {
                case VfxStyle.Smoke:      // 氯气：持续黄绿烟雾，扩散渐淡，湍流
                    main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.8f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                    main.startColor = baseColor;
                    main.maxParticles = 220;
                    emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
                    ConfigureShape(ps, ParticleSystemShapeType.Sphere, 0.06f);
                    SetSizeGrowth(ps, 0.45f, 1.7f);
                    SetFade(ps, baseColor, 0.0f, 0.55f);
                    SetNoise(ps, 0.55f, 0.35f);
                    break;
                case VfxStyle.Spark:      // 钠水：橙黄火花上喷 + 白烟淡出
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.95f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
                    main.startColor = baseColor;
                    main.maxParticles = 320;
                    emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
                    ConfigureShape(ps, ParticleSystemShapeType.Sphere, 0.04f);
                    SetSizeGrowth(ps, 0.6f, 1.4f);
                    SetSparkFade(ps, baseColor);
                    SetNoise(ps, 0.35f, 0.5f);
                    break;
                case VfxStyle.Burst:      // 水入酸：白雾+橙核炸开
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
                    main.startColor = new Color(0.98f, 0.95f, 0.9f, 0.85f);
                    main.maxParticles = 400;
                    emission.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 64) });
                    ConfigureShape(ps, ParticleSystemShapeType.Sphere, 0.05f);
                    SetSizeGrowth(ps, 0.7f, 1.9f);
                    SetFade(ps, new Color(0.98f, 0.95f, 0.9f, 0.85f), 0.0f, 0.5f);
                    SetNoise(ps, 0.85f, 0.3f);
                    break;
                case VfxStyle.Steam:      // 酸入水：白蒸汽上腾渐淡
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
                    main.startColor = baseColor;
                    main.maxParticles = 180;
                    emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
                    ConfigureShape(ps, ParticleSystemShapeType.Sphere, 0.05f);
                    SetSizeGrowth(ps, 0.5f, 1.5f);
                    SetFade(ps, baseColor, 0.1f, 0.5f);
                    SetNoise(ps, 0.4f, 0.45f);
                    break;
                case VfxStyle.Bubbles:    // CO2 / 氧气泡：小颗粒上浮
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.028f);
                    main.startColor = baseColor;
                    main.maxParticles = 260;
                    emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
                    ConfigureShape(ps, ParticleSystemShapeType.Sphere, 0.06f);
                    SetSizeGrowth(ps, 0.5f, 1.2f);
                    SetFade(ps, baseColor, 0.0f, 0.45f);
                    SetNoise(ps, 0.25f, 0.6f);
                    break;
                case VfxStyle.Sediment:   // 沉淀：蓝白颗粒下沉
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.028f);
                    main.startColor = baseColor;
                    main.maxParticles = 220;
                    emission.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 48) });
                    ConfigureShape(ps, ParticleSystemShapeType.Sphere, 0.05f);
                    SetSizeGrowth(ps, 0.8f, 1.15f);
                    SetFade(ps, baseColor, 0.0f, 0.5f);
                    break;
                case VfxStyle.Flame:      // 焰色：锥形火焰上飘闪烁
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
                    main.startColor = baseColor;
                    main.maxParticles = 320;
                    emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });
                    ConfigureShape(ps, ParticleSystemShapeType.Cone, 0.0f);
                    SetSizeGrowth(ps, 0.55f, 1.2f);
                    SetFlameFade(ps);
                    SetNoise(ps, 0.45f, 0.5f);
                    break;
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);

            // 材质白化：让粒子系统颜色主导，避免材质色叠加过暗
            string materialPath = VfxMaterialsDir + "/" + id + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material != null && material.HasProperty("_Color"))
            {
                material.SetColor("_Color", Color.white);
                EditorUtility.SetDirty(material);
            }
            return 1;
        }

        static void ConfigureShape(ParticleSystem ps, ParticleSystemShapeType type, float radius)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = type;
            if (type == ParticleSystemShapeType.Sphere)
            {
                shape.radius = Mathf.Max(0.01f, radius);
                shape.randomDirectionAmount = 0.2f;
                shape.sphericalDirectionAmount = 0.1f;
            }
            else if (type == ParticleSystemShapeType.Cone)
            {
                shape.angle = 14f;
                shape.radius = 0.02f;
                shape.randomDirectionAmount = 0.15f;
            }
        }

        static void SetSizeGrowth(ParticleSystem ps, float from, float to)
        {
            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            var curve = new AnimationCurve(new Keyframe(0f, from), new Keyframe(0.55f, from + (to - from) * 0.55f), new Keyframe(1f, to));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        static void SetFade(ParticleSystem ps, Color color, float fadeStart, float fadeMid)
        {
            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.Lerp(color, Color.white, 0.25f), 1f) },
                new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(color.a, fadeStart), new GradientAlphaKey(color.a * 0.35f, fadeMid), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        static void SetSparkFade(ParticleSystem ps, Color color)
        {
            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.Lerp(color, Color.white, 0.6f), 0.55f), new GradientColorKey(new Color(0.95f, 0.95f, 0.95f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        static void SetFlameFade(ParticleSystem ps)
        {
            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.9f, 0.35f, 1f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.12f, 1f), 0.45f), new GradientColorKey(new Color(0.92f, 0.18f, 0.05f, 1f), 0.8f), new GradientColorKey(new Color(0.8f, 0.1f, 0.02f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        static void SetNoise(ParticleSystem ps, float strength, float frequency)
        {
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(strength);
            noise.frequency = frequency;
            noise.scrollSpeed = 0.6f;
            noise.damping = true;
        }

        // ---------------- ③ 光照与环境 ----------------

        static int UpgradeLighting()
        {
            int lights = 0;

            // 主光：取场景第一盏平行光，柔化为暖白 + 软阴影
            Light main = UnityEngine.Object.FindObjectsOfType<Light>(true).FirstOrDefault(l => l.type == LightType.Directional);
            if (main == null)
            {
                var go = new GameObject("ChemVR Polish Main Light");
                main = go.AddComponent<Light>();
                main.type = LightType.Directional;
            }
            main.name = main.name.StartsWith("ChemVR", StringComparison.Ordinal) ? main.name : "ChemVR Polish Main Light";
            main.color = new Color(0.98f, 0.95f, 0.88f, 1f);
            main.intensity = 0.92f;
            main.shadows = LightShadows.Soft;
            main.shadowStrength = 0.72f;
            main.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
            lights++;

            // 暖补光：左侧低照度暖橙
            if (GameObject.Find("ChemVR Polish Fill Light") == null)
            {
                var fill = new GameObject("ChemVR Polish Fill Light");
                var light = fill.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = new Color(1f, 0.58f, 0.3f, 1f);
                light.intensity = 0.38f;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(22f, 118f, 0f);
                lights++;
            }
            else lights++;

            // 青色 rim：右后轮廓光
            if (GameObject.Find("ChemVR Polish Rim Light") == null)
            {
                var rim = new GameObject("ChemVR Polish Rim Light");
                var light = rim.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = new Color(0.3f, 0.82f, 0.95f, 1f);
                light.intensity = 0.42f;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(30f, 138f, 0f);
                lights++;
            }
            else lights++;

            // 环境：Trilight 冷青基调
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.07f, 0.12f, 0.16f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.21f, 0.24f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.035f, 0.05f, 0.06f, 1f);
            RenderSettings.reflectionIntensity = 0.72f;

            return lights;
        }

        // ---------------- 工具 ----------------

        static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        static CheckResult Ok(string name) => new CheckResult(name, true, "");

        public class CheckResult
        {
            public string Name;
            public bool Pass;
            public string Detail;
            public CheckResult(string name, bool pass, string detail)
            {
                Name = name; Pass = pass; Detail = detail;
            }
        }
    }
}
#endif
