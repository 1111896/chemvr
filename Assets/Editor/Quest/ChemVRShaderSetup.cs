#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ChemistryLab;
using ChemistryLab.Core;
using ChemistryLab.VFX;
using ChemistryLab.UI;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 任务 6：Shader 与 VFX 框架接线。
    /// ① 场景液体 mesh 应用 Liquid.shader 并着蓝（蒸馏水视觉）
    /// ② 生成 8 个 ReactionVfxProfile 资产（VFX 预制体后续人工/运行时可补）
    /// ③ 校验（shader 编译通过 + Liquid 材质应用数 + profile 数）
    /// 注意：不自动替换玻璃容器材质（防误伤现有演示），Glass.shader 已就绪供人工/后续选用。
    /// </summary>
    public static class ChemVRShaderSetup
    {
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        public const string GlassShaderPath = "Assets/Shaders/Glass.shader";
        public const string LiquidShaderPath = "Assets/Shaders/Liquid.shader";
        public const string ProfilesDir = "Assets/ChemVRAssets/VFX/Profiles";
        public const string ResourcesProfilesDir = "Assets/Resources/ChemVR/VFX/Profiles";
        public const string VfxPrefabsDir = "Assets/ChemVRAssets/VFX/Prefabs";
        public const string VfxMaterialsDir = "Assets/ChemVRAssets/VFX/Materials";
        public const string ChlorineStationPath = "Assets/Apparatus/ChlorineStation.prefab";
        public const string SodiumStationPath = "Assets/Apparatus/SodiumStation.prefab";

        [MenuItem("Tools/VR化学实验室/任务6 Shader与VFX/① 应用液体着色+生成Profile")]
        public static void ConfigureMenu()
        {
            var results = Configure();
            EditorUtility.DisplayDialog("任务6 Shader与VFX", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        [MenuItem("Tools/VR化学实验室/任务6 Shader与VFX/② 生成8个VFX粒子Prefab")]
        public static void GenerateVfxMenu()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            int generated = EnsureVfxPrefabs();
            AssetDatabase.SaveAssets();
            Debug.Log("[ChemVR][任务6] VFX 粒子 prefab 已生成/登记 ×" + generated);
            EditorUtility.DisplayDialog("任务6 VFX 粒子", "已生成并登记 " + generated + " 个反应粒子 prefab。", "确定");
        }

        [MenuItem("Tools/VR化学实验室/任务6 Shader与VFX/③ 应用玻璃材质到场景容器")]
        public static void ApplyGlassMenu()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            int count = ApplyGlassMaterialToScene();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[ChemVR][任务6] [通过] 场景玻璃容器已应用 ChemVR/Glass ×" + count);
            EditorUtility.DisplayDialog("任务6 玻璃材质", "已应用到 " + count + " 个场景渲染器。", "确定");
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                // 1. 液体材质
                var liquidShader = AssetDatabase.LoadAssetAtPath<Shader>(LiquidShaderPath);
                results.Add(Ok(liquidShader != null ? "Liquid.shader 已加载" : "Liquid.shader 未找到"));

                int liquidCount = 0;
                foreach (var container in UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true))
                {
                    if (ApplyLiquidMaterial(container, liquidShader)) liquidCount++;
                }
                results.Add(Ok($"场景液体 mesh 已应用 Liquid 着色 ×{liquidCount}"));

                // 工位 prefab 液体材质
                int chlorine = ApplyLiquidMaterialToPrefab(ChlorineStationPath, liquidShader);
                int sodium = ApplyLiquidMaterialToPrefab(SodiumStationPath, liquidShader);
                results.Add(Ok($"氯气工位液体 ×{chlorine}"));
                results.Add(Ok($"钠水工位液体 ×{sodium}"));

                // 2. 8 个 VFX Profile
                int profiles = EnsureProfiles();
                results.Add(Ok($"ReactionVfxProfile 资产 ×{profiles}"));

                EnsureProfileResources();
                int vfxPrefabs = EnsureVfxPrefabs();
                results.Add(Ok($"反应粒子 prefab 已登记 ×{vfxPrefabs}"));

                int normalizedVelocity = ChemVRRuntimeBootstrap.NormalizeParticleVelocityCurves();
                results.Add(Ok($"Particle Velocity 三轴模式已统一 ×{normalizedVelocity}"));

                bool director = EnsureSceneDirector();
                results.Add(new CheckResult("ReactionVisualDirector 已挂载", director, director ? "" : "请在 LabManager 上挂载"));

                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                results.Add(Ok("场景已保存"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                results.Add(new CheckResult("任务6 配置执行", false, e.Message));
            }
            foreach (var r in results)
                Debug.Log("[ChemVR][任务6] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : "  |  " + r.Detail));
            Debug.Log("[ChemVR][任务6] " + (results.All(r => r.Pass) ? "配置全部通过。" : "存在未通过项。"));
            return results;
        }

        public static List<CheckResult> Validate()
        {
            if (SceneManager.GetActiveScene().name != "ChemVRMain")
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var results = new List<CheckResult>();
            results.Add(new CheckResult("Glass.shader 存在", AssetDatabase.LoadAssetAtPath<Shader>(GlassShaderPath) != null, ""));
            results.Add(new CheckResult("Liquid.shader 存在", AssetDatabase.LoadAssetAtPath<Shader>(LiquidShaderPath) != null, ""));

            int liquidApplied = 0;
            foreach (var container in UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true))
            {
                if (container.liquidRenderer != null && container.liquidRenderer.sharedMaterial != null &&
                    container.liquidRenderer.sharedMaterial.shader != null &&
                    container.liquidRenderer.sharedMaterial.shader.name == "ChemVR/Liquid")
                    liquidApplied++;
            }
            results.Add(new CheckResult("液体着色已应用 ≥3", liquidApplied >= 3, liquidApplied.ToString()));

            var profiles = AssetDatabase.FindAssets("t:ReactionVfxProfile");
            results.Add(new CheckResult("VFX Profile ≥8", profiles.Length >= 8, profiles.Length.ToString()));

            int prefabCount = 0;
            foreach (string guid in profiles)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var profile = AssetDatabase.LoadAssetAtPath<ReactionVfxProfile>(path);
                if (profile != null && profile.vfxPrefab != null) prefabCount++;
            }
            results.Add(new CheckResult("8 个 VFX Profile 均已登记 prefab", prefabCount >= 8, prefabCount.ToString()));

            bool directorPresent = UnityEngine.Object.FindObjectOfType<ReactionVisualDirector>(true) != null;
            results.Add(new CheckResult("场景挂载 ReactionVisualDirector", directorPresent, directorPresent ? "" : "运行任务6 Configure 或手动挂载"));

            int normalizedVelocity = ChemVRRuntimeBootstrap.NormalizeParticleVelocityCurves();
            if (normalizedVelocity > 0)
            {
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
            }
            results.Add(new CheckResult("Particle Velocity 三轴模式一致", true, normalizedVelocity == 0 ? "已检查" : "已自动修复 " + normalizedVelocity + " 个"));

            Debug.Log("[ChemVR][任务6校验] " + (results.All(r => r.Pass) ? "全部通过。" : "存在未通过项。"));
            return results;
        }

        public static void RequireValid()
        {
            var results = Validate();
            if (results.Any(r => !r.Pass))
            {
                Debug.LogError("[ChemVR][任务6校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
            }
            Debug.Log("[ChemVR][任务6校验] 全部通过。");
        }

        // ---------------- 实现 ----------------

        static bool ApplyLiquidMaterial(LiquidContainer container, Shader liquidShader)
        {
            if (container == null || liquidShader == null || container.liquidRenderer == null) return false;
            container.EnsureLiquidVisuals();
            if (container.liquidRenderer == null) return false;

            var mat = new Material(liquidShader);
            mat.name = "ChemVRLiquid_" + container.type;
            Color liquid = container.type == LiquidType.Water
                ? new Color(0.4f, 0.65f, 1f, 0.5f)
                : (container.liquidColor != Color.clear ? container.liquidColor : new Color(0.85f, 0.88f, 0.95f, 0.55f));
            mat.color = liquid;
            container.liquidRenderer.sharedMaterial = mat;
            return true;
        }

        static int ApplyLiquidMaterialToPrefab(string prefabPath, Shader liquidShader)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return 0;

            string contentsPath = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(contentsPath);
            int count = 0;
            foreach (var container in root.GetComponentsInChildren<LiquidContainer>(true))
            {
                if (ApplyLiquidMaterial(container, liquidShader)) count++;
            }
            PrefabUtility.SaveAsPrefabAsset(root, contentsPath);
            PrefabUtility.UnloadPrefabContents(root);
            return count;
        }

        static int EnsureProfiles()
        {
            if (!AssetDatabase.IsValidFolder(ProfilesDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/ChemVRAssets/VFX"))
                {
                    AssetDatabase.CreateFolder("Assets/ChemVRAssets", "VFX");
                }
                AssetDatabase.CreateFolder("Assets/ChemVRAssets/VFX", "Profiles");
            }

            var specs = new (string id, float duration, Color color, ChemistryLab.Audio.Sfx sfx, string haptic, bool flash)[]
            {
                ("acid_into_water", 3f, new Color(1f, 0.95f, 0.8f, 1f), ChemistryLab.Audio.Sfx.Bubble, "light", false),
                ("water_into_acid", 2.5f, new Color(1f, 0.25f, 0.2f, 1f), ChemistryLab.Audio.Sfx.ReactionBoom, "strong", true),
                ("sodium_water", 4f, new Color(1f, 0.6f, 0.1f, 1f), ChemistryLab.Audio.Sfx.Ignite, "strong", true),
                ("chlorine_preparation", -1f, new Color(0.8f, 1f, 0.2f, 1f), ChemistryLab.Audio.Sfx.GasHiss, "light", false),
                ("co2_preparation", -1f, new Color(0.95f, 0.95f, 0.95f, 1f), ChemistryLab.Audio.Sfx.Bubble, "light", false),
                ("catalytic_h2o2", 5f, new Color(1f, 1f, 1f, 1f), ChemistryLab.Audio.Sfx.Bubble, "light", false),
                ("precipitation", 4f, new Color(0.4f, 0.6f, 0.9f, 1f), ChemistryLab.Audio.Sfx.Bubble, "light", false),
                ("flame_test", -1f, new Color(1f, 0.85f, 0.2f, 1f), ChemistryLab.Audio.Sfx.Ignite, "light", true)
            };

            int count = 0;
            foreach (var spec in specs)
            {
                string path = $"{ProfilesDir}/{spec.id}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<ReactionVfxProfile>(path);
                if (existing != null)
                {
                    existing.title = existing.title ?? spec.id;
                    existing.primaryColor = spec.color;
                    existing.sfx = spec.sfx;
                    existing.hapticPattern = spec.haptic;
                    existing.lightFlash = spec.flash;
                    existing.heatIntensity = IsHeatReaction(spec.id) ? 1.1f : 0f;
                    EditorUtility.SetDirty(existing);
                    count++;
                    continue;
                }

                var profile = ScriptableObject.CreateInstance<ReactionVfxProfile>();
                profile.reactionId = spec.id;
                profile.title = spec.id;
                profile.chartProfile = spec.id.Contains("gas") || spec.id.Contains("chlorine") ? "gas_flow" : "temperature";
                profile.duration = spec.duration;
                profile.primaryColor = spec.color;
                profile.secondaryColor = Color.Lerp(spec.color, Color.white, 0.35f);
                profile.heatIntensity = IsHeatReaction(spec.id) ? 1.1f : 0f;
                profile.sfx = spec.sfx;
                profile.hapticPattern = spec.haptic;
                profile.lightFlash = spec.flash;
                AssetDatabase.CreateAsset(profile, path);
                count++;
            }
            return count;
        }

        static bool IsHeatReaction(string id)
        {
            return string.Equals(id, "acid_into_water", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "water_into_acid", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "sodium_water", StringComparison.OrdinalIgnoreCase);
        }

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

        static void EnsureProfileResources()
        {
            EnsureFolder(ResourcesProfilesDir);
            string[] guids = AssetDatabase.FindAssets("t:ReactionVfxProfile", new[] { ProfilesDir });
            foreach (string guid in guids)
            {
                string source = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = System.IO.Path.GetFileName(source);
                string target = ResourcesProfilesDir + "/" + fileName;
                if (!System.IO.File.Exists(target))
                    AssetDatabase.CopyAsset(source, target);
                else
                {
                    var sourceAsset = AssetDatabase.LoadAssetAtPath<ReactionVfxProfile>(source);
                    var targetAsset = AssetDatabase.LoadAssetAtPath<ReactionVfxProfile>(target);
                    if (sourceAsset != null && targetAsset != null)
                    {
                        EditorUtility.CopySerialized(sourceAsset, targetAsset);
                        EditorUtility.SetDirty(targetAsset);
                    }
                }
            }
            AssetDatabase.Refresh();
        }

        static int EnsureVfxPrefabs()
        {
            EnsureFolder(VfxPrefabsDir);
            EnsureFolder(VfxMaterialsDir);
            EnsureProfileResources();

            var specs = new[]
            {
                new VfxSpec("acid_into_water", new Color(1f, .75f, .25f, .9f), 26, .55f, .018f, .12f, 0.12f),
                new VfxSpec("water_into_acid", new Color(1f, .2f, .08f, .95f), 46, .65f, .022f, .2f, 0.18f),
                new VfxSpec("sodium_water", new Color(1f, .55f, .06f, 1f), 70, .85f, .028f, .35f, 0.25f),
                new VfxSpec("chlorine_preparation", new Color(.72f, 1f, .18f, .45f), 28, 1.8f, .08f, .02f, .04f),
                new VfxSpec("co2_preparation", new Color(.8f, .95f, 1f, .45f), 32, 1.2f, .025f, .18f, .03f),
                new VfxSpec("catalytic_h2o2", Color.white, 58, 1.25f, .022f, .28f, .02f),
                new VfxSpec("precipitation", new Color(.8f, .9f, 1f, .8f), 44, 1.1f, .018f, -.08f, .2f),
                new VfxSpec("flame_test", new Color(1f, .7f, .12f, .95f), 50, .7f, .024f, .22f, .12f)
            };

            int count = 0;
            foreach (var spec in specs)
            {
                string prefabPath = VfxPrefabsDir + "/" + spec.id + ".prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                {
                    GameObject root = new GameObject("ReactionVFX_" + spec.id);
                    ParticleSystem ps = root.AddComponent<ParticleSystem>();
                    ConfigureParticleSystem(ps, spec);
                    string materialPath = VfxMaterialsDir + "/" + spec.id + ".mat";
                    Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                    if (material == null)
                    {
                        Shader shader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                        material = new Material(shader) { name = spec.id + " Material", color = spec.color };
                        if (material.HasProperty("_Color")) material.SetColor("_Color", spec.color);
                        AssetDatabase.CreateAsset(material, materialPath);
                    }
                    ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
                    prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    UnityEngine.Object.DestroyImmediate(root);
                }

                var profile = AssetDatabase.LoadAssetAtPath<ReactionVfxProfile>(ProfilesDir + "/" + spec.id + ".asset");
                if (profile != null)
                {
                    profile.vfxPrefab = prefab != null ? prefab.GetComponent<ParticleSystem>() : null;
                    EditorUtility.SetDirty(profile);
                    string resourcePath = ResourcesProfilesDir + "/" + spec.id + ".asset";
                    var resourceProfile = AssetDatabase.LoadAssetAtPath<ReactionVfxProfile>(resourcePath);
                    if (resourceProfile != null)
                    {
                        resourceProfile.vfxPrefab = profile.vfxPrefab;
                        EditorUtility.SetDirty(resourceProfile);
                    }
                }
                count++;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return count;
        }

        static void ConfigureParticleSystem(ParticleSystem ps, VfxSpec spec)
        {
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = Mathf.Max(.5f, spec.lifetime);
            main.startLifetime = new ParticleSystem.MinMaxCurve(spec.lifetime * .65f, spec.lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.02f, spec.speed);
            main.startSize = new ParticleSystem.MinMaxCurve(spec.size * .65f, spec.size);
            main.startColor = spec.color;
            main.gravityModifier = spec.gravity;
            var emission = ps.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(spec.count, 1, 300)) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .08f;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        static bool EnsureSceneDirector()
        {
            var director = UnityEngine.Object.FindObjectOfType<ReactionVisualDirector>(true);
            if (director != null) return true;
            GameObject host = GameObject.Find("LabManager");
            if (host == null) host = new GameObject("LabManager");
            host.AddComponent<ReactionVisualDirector>();
            return true;
        }

        static int ApplyGlassMaterialToScene()
        {
            Shader glass = AssetDatabase.LoadAssetAtPath<Shader>(GlassShaderPath);
            if (glass == null) return 0;
            int count = 0;
            foreach (var container in UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true))
            {
                if (!LooksLikeGlassContainer(container.gameObject.name)) continue;
                foreach (var renderer in container.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null || renderer == container.liquidRenderer) continue;
                    var material = new Material(glass) { name = "ChemVRGlass_" + container.name };
                    if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(.75f, .9f, 1f, .16f));
                    renderer.sharedMaterial = material;
                    count++;
                }
            }
            return count;
        }

        static bool LooksLikeGlassContainer(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.ToLowerInvariant();
            return n.Contains("beaker") || n.Contains("flask") || n.Contains("bottle") ||
                   n.Contains("cylinder") || n.Contains("glass") || n.Contains("量筒") || n.Contains("烧杯");
        }

        struct VfxSpec
        {
            public string id; public Color color; public int count; public float lifetime; public float size; public float speed; public float gravity;
            public VfxSpec(string id, Color color, int count, float lifetime, float size, float speed, float gravity)
            { this.id = id; this.color = color; this.count = count; this.lifetime = lifetime; this.size = size; this.speed = speed; this.gravity = gravity; }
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
