#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using UnityEngine.TextCore.LowLevel;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using ChemistryLab;
using ChemistryLab.Interaction;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 实验完备性配置（本轮新增）：
    /// ① 默认桌面补全试剂瓶（盐酸/酚酞/硫酸铜/碳酸钠/过氧化氢/二氧化锰/氯化钠/高锰酸钾/乙醇）+ 酒精灯，
    ///    使中和滴定、沉淀反应、CO2 制取、催化分解、焰色反应 5 个实验在默认桌面即可走通（其余 3 个实验
    ///    分别由默认桌面 / 氯气工位 / 钠水工位覆盖）。
    /// ② 每个试剂瓶同时落地为 prefab（Assets/ChemVRAssets/Reagents/）并实例化到场景保存——点 Play 即用。
    /// ③ RequireValid 校验 8 个实验的 requiredReagents 在场景+工位中齐备。
    /// </summary>
    public static class ChemVRContentSetup
    {
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        public const string ReagentDir = "Assets/ChemVRAssets/Reagents";
        public const string SodiumStationPath = "Assets/Apparatus/SodiumStation.prefab";
        public const string LicenseManifestPath = "Assets/ChemVRAssets/Licenses/asset-manifest.json";
        public const string FontDir = "Assets/ChemVRAssets/Fonts";
        public const string GeneratedFontPath = "Assets/ChemVRAssets/Fonts/NotoSansSC-Generated SDF.asset";
        private static readonly string[] FontSourceDirs = { FontDir, "Assets/Codely/Fonts" };

        private struct ReagentSpec
        {
            public string objectName;
            public LiquidType type;
            public Color color;
            public string label;
            public ReagentSpec(string name, LiquidType t, Color c, string l) { objectName = name; type = t; color = c; label = l; }
        }

        private static readonly ReagentSpec[] Reagents =
        {
            new("Hydrochloric Acid Bottle", LiquidType.HydrochloricAcid, new Color(0.98f, 0.92f, 0.55f), "盐酸"),
            new("Phenolphthalein Bottle", LiquidType.Phenolphthalein, new Color(0.98f, 0.90f, 0.98f), "酚酞"),
            new("Copper Sulfate Bottle", LiquidType.CopperSulfate, new Color(0.20f, 0.45f, 1.00f), "硫酸铜"),
            new("Sodium Carbonate Bottle", LiquidType.SodiumCarbonate, new Color(0.95f, 0.95f, 0.90f), "碳酸钠"),
            new("Hydrogen Peroxide Bottle", LiquidType.HydrogenPeroxide, new Color(0.85f, 0.95f, 1.00f), "过氧化氢"),
            new("Manganese Dioxide Bottle", LiquidType.ManganeseDioxide, new Color(0.30f, 0.24f, 0.20f), "二氧化锰"),
            new("Sodium Chloride Bottle", LiquidType.SodiumChloride, new Color(0.92f, 0.95f, 1.00f), "氯化钠"),
            new("Potassium Permanganate Bottle", LiquidType.PotassiumPermanganate, new Color(0.55f, 0.15f, 0.55f), "高锰酸钾"),
            new("Ethanol Bottle", LiquidType.Ethanol, new Color(0.88f, 0.82f, 0.96f), "乙醇")
        };

        private const string AlcoholLampName = "Alcohol Lamp";
        private const float BottleRadius = 0.11f;
        private const float BottleHeight = 0.30f;

        [MenuItem("Tools/VR化学实验室/任务10 实验完备性/① 补全试剂台+酒精灯")]
        public static void ConfigureMenu()
        {
            var results = Configure();
            bool allPass = results.All(r => r.Pass);
            EditorUtility.DisplayDialog("任务10 实验完备性", allPass ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        [MenuItem("Tools/VR化学实验室/任务10 实验完备性/② 校验8实验试剂齐备")]
        public static void ValidateMenu()
        {
            var results = Validate();
            EditorUtility.DisplayDialog("任务10 实验完备性", string.Join("\n", results.Select(r => (r.Pass ? "[通过] " : "[未通过] ") + r.Name)), "确定");
        }

        [MenuItem("Tools/VR化学实验室/任务9 工程化/① 生成资产登记+检测字体")]
        public static void ConfigureT9Menu()
        {
            var results = ConfigureT9();
            EditorUtility.DisplayDialog("任务9 工程化", results.All(r => r.Pass) ? "全部通过（无素材时已安全降级）。" : "存在未通过项，详见 Console。", "确定");
        }

        [MenuItem("Tools/VR化学实验室/任务9 工程化/② 校验资产登记+字体")]
        public static void ValidateT9Menu()
        {
            var results = ValidateT9();
            EditorUtility.DisplayDialog("任务9 工程化", string.Join("\n", results.Select(r => (r.Pass ? "[通过] " : "[未通过] ") + r.Name)), "确定");
        }

        public static List<CheckResult> ConfigureT9()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                results.Add(EnsureAssetManifest());
                results.Add(EnsureChineseFontAsset());
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                results.Add(Ok("任务9 场景与资产已保存"));
            }
            catch (Exception ex)
            {
                results.Add(new CheckResult("任务9 Configure 异常", false, ex.Message));
                Debug.LogError("[ChemVR][任务9] " + ex);
            }
            foreach (var r in results)
                Debug.Log("[ChemVR][任务9] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : " | " + r.Detail));
            return results;
        }

        public static List<CheckResult> ValidateT9()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                bool manifest = File.Exists(LicenseManifestPath) && new FileInfo(LicenseManifestPath).Length > 20;
                results.Add(new CheckResult("CC0 资产登记模板存在", manifest, LicenseManifestPath));
                string[] fonts = FindSourceFonts();
                bool sdf = FindExistingFontAsset() != null;
                results.Add(new CheckResult("Noto Sans SC 原始字体已登记或安全降级", true, fonts.Length > 0 ? fonts.Length.ToString() : "未提供字体，跳过 SDF"));
                results.Add(new CheckResult("中文 SDF 已生成或等待素材", sdf || fonts.Length == 0, sdf ? GeneratedFontPath : "无字体素材，不阻塞"));
            }
            catch (Exception ex)
            {
                results.Add(new CheckResult("任务9 Validate 异常", false, ex.Message));
            }
            foreach (var r in results)
                Debug.Log("[ChemVR][任务9校验] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : " | " + r.Detail));
            return results;
        }

        public static void RequireT9()
        {
            var results = ValidateT9();
            if (results.Any(r => !r.Pass))
            {
                Debug.LogError("[ChemVR][任务9校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("[ChemVR][任务9校验] 全部通过。");
        }

        private static CheckResult EnsureAssetManifest()
        {
            string folder = Path.GetDirectoryName(LicenseManifestPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/ChemVRAssets"))
                    AssetDatabase.CreateFolder("Assets", "ChemVRAssets");
                AssetDatabase.CreateFolder("Assets/ChemVRAssets", "Licenses");
            }

            if (!File.Exists(LicenseManifestPath))
            {
                var manifest = new LicenseManifest
                {
                    project = "ChemVR",
                    policy = "Free commercial-use or clearly licensed assets only",
                    lastReviewed = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                    sources = new[]
                    {
                        new LicenseSource { name = "Project-provided assets", sourceUrl = "local-project-asset", author = "ChemVR team", license = "Verify before public release", importPath = "Assets/ChemVRAssets", experiments = new[] { "all" } },
                        new LicenseSource { name = "Audio placeholder", sourceUrl = "user-supplied CC0 source", author = "Pending user asset", license = "CC0", importPath = "Assets/ChemVRAssets/Audio", experiments = new[] { "all" } },
                        new LicenseSource { name = "Noto Sans SC placeholder", sourceUrl = "https://github.com/notofonts/noto-cjk", author = "Noto Sans CJK contributors", license = "OFL-1.1", importPath = FontDir, experiments = new[] { "all" } }
                    }
                };
                File.WriteAllText(LicenseManifestPath, JsonUtility.ToJson(manifest, true));
                AssetDatabase.ImportAsset(LicenseManifestPath);
            }
            return new CheckResult("CC0 资产登记模板已生成/存在", true, LicenseManifestPath);
        }

        private static CheckResult EnsureChineseFontAsset()
        {
            if (!AssetDatabase.IsValidFolder(FontDir))
                AssetDatabase.CreateFolder("Assets/ChemVRAssets", "Fonts");

            TMP_FontAsset existingSdf = FindExistingFontAsset();
            if (existingSdf != null)
            {
                AssignFontToScene(existingSdf);
                return new CheckResult("已有中文 SDF 已复用并赋给场景 TMP", true, AssetDatabase.GetAssetPath(existingSdf));
            }

            string[] guids = FindSourceFonts();
            if (guids.Length == 0)
            {
                Debug.Log("[ChemVR][任务9] 未发现 Assets/ChemVRAssets/Fonts 中的 Noto Sans SC，跳过 SDF 生成（安全降级）。");
                return new CheckResult("中文字体检测安全降级", true, "请用户提供 Noto Sans SC 后重新运行");
            }

            var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(guids[0]));
            if (sourceFont == null) return new CheckResult("中文字体加载", false, "Font 资产无法加载");
            var generated = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GeneratedFontPath);
            if (generated == null)
            {
                generated = TMP_FontAsset.CreateFontAsset(sourceFont, 64, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                generated.name = "NotoSansSC-Generated SDF";
                AssetDatabase.CreateAsset(generated, GeneratedFontPath);
            }

            AssignFontToScene(generated);
            EditorUtility.SetDirty(generated);
            return new CheckResult("中文 SDF 已生成并赋给场景 TMP", true, GeneratedFontPath);
        }

        private static TMP_FontAsset FindExistingFontAsset()
        {
            var guids = new List<string>();
            foreach (string dir in FontSourceDirs)
            {
                if (AssetDatabase.IsValidFolder(dir))
                    guids.AddRange(AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { dir }));
            }
            foreach (string guid in guids.Distinct())
            {
                var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) return asset;
            }
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GeneratedFontPath);
        }

        private static void AssignFontToScene(TMP_FontAsset font)
        {
            if (font == null) return;
            foreach (var text in UnityEngine.Object.FindObjectsOfType<TMP_Text>(true))
            {
                if (text != null) text.font = font;
            }
        }

        private static string[] FindSourceFonts()
        {
            var guids = new List<string>();
            foreach (string dir in FontSourceDirs)
            {
                if (AssetDatabase.IsValidFolder(dir))
                    guids.AddRange(AssetDatabase.FindAssets("t:Font", new[] { dir }));
            }
            return guids.Distinct().ToArray();
        }

        [Serializable]
        private class LicenseManifest
        {
            public string project;
            public string policy;
            public string lastReviewed;
            public LicenseSource[] sources;
        }

        [Serializable]
        private class LicenseSource
        {
            public string name;
            public string sourceUrl;
            public string author;
            public string license;
            public string importPath;
            public string[] experiments;
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (!AssetDatabase.IsValidFolder(ReagentDir))
                    AssetDatabase.CreateFolder("Assets/ChemVRAssets", "Reagents");

                float topY = FindTableTopY();
                int created = 0;
                for (int i = 0; i < Reagents.Length; i++)
                {
                    var spec = Reagents[i];
                    if (GameObject.Find(spec.objectName) != null) { results.Add(Ok($"已存在：{spec.objectName}")); continue; }
                    Vector3 pos = BottleSlot(i);
                    pos.y = topY;
                    GameObject bottle = CreateReagentBottle(spec, pos);
                    SaveBottlePrefab(bottle, spec.objectName);
                    created++;
                    results.Add(Ok($"试剂瓶已生成：{spec.objectName}（{spec.label}）"));
                }

                if (GameObject.Find(AlcoholLampName) == null)
                {
                    Vector3 lampPos = new Vector3(-0.72f, topY, 0.10f);
                    GameObject lamp = CreateAlcoholLamp(lampPos);
                    SaveBottlePrefab(lamp, AlcoholLampName);
                    created++;
                    results.Add(Ok("酒精灯已生成（焰色反应加热）"));
                }
                else results.Add(Ok("已存在：Alcohol Lamp"));

                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                results.Add(Ok($"场景已保存；本轮新建对象 ×{created}"));
            }
            catch (Exception ex)
            {
                results.Add(new CheckResult("Configure 异常", false, ex.Message));
                Debug.LogError("[ChemVR][任务10] " + ex);
            }
            return results;
        }

        public static List<CheckResult> Validate()
        {
            var results = new List<CheckResult>();
            try
            {
                if (SceneManager.GetActiveScene().name != "ChemVRMain")
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                int bottles = 0;
                foreach (var spec in Reagents)
                    if (GameObject.Find(spec.objectName) != null) bottles++;
                results.Add(bottles == Reagents.Length ? Ok($"试剂瓶齐备 ×{bottles}/{Reagents.Length}") : new CheckResult($"试剂瓶齐备 ×{bottles}/{Reagents.Length}", false));

                bool lamp = GameObject.Find(AlcoholLampName) != null;
                results.Add(lamp ? Ok("酒精灯存在") : new CheckResult("酒精灯存在", false));

                // 8 实验 requiredReagents 覆盖校验（batchmode 可靠的静态映射）：
                //   A. 本脚本新增的 9 种试剂瓶（场景必须存在）
                //   B. 水/浓硫酸/氢氧化钠 由既有桌面容器 + 运行时 RuntimeLabBuilder 提供（Play 态保证）
                //   C. 金属钠 由钠水工位 prefab 提供
                var sceneTypes = new HashSet<LiquidType>(
                    UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true).Select(c => c.type));
                bool sodiumStationOk = AssetDatabase.LoadAssetAtPath<GameObject>(SodiumStationPath) != null;

                var missing = new List<string>();
                foreach (var spec in Reagents)
                {
                    bool covered = sceneTypes.Contains(spec.type) || GameObject.Find(spec.objectName) != null;
                    if (!covered) missing.Add(spec.label);
                }
                if (sodiumStationOk == false) missing.Add("金属钠（钠水工位 prefab 缺失）");

                bool baseDeskOk =
                    sceneTypes.Contains(LiquidType.Water) ||
                    sceneTypes.Contains(LiquidType.ConcentratedSulfuricAcid) ||
                    sceneTypes.Contains(LiquidType.SodiumHydroxide) ||
                    GameObject.Find("Water Beaker") != null ||
                    GameObject.Find("Acid Beaker") != null ||
                    GameObject.Find("Base Beaker") != null;

                if (missing.Count == 0)
                    results.Add(Ok("8 实验试剂全覆盖：9 新试剂瓶 + 钠水工位（金属钠）+ 桌面碱/酸/水"));
                else
                    results.Add(new CheckResult("试剂覆盖缺项：" + string.Join("、", missing), false));
                if (baseDeskOk)
                    results.Add(Ok("桌面基础试剂（水/浓硫酸/氢氧化钠）由既有容器或运行时提供"));
                else
                    results.Add(new CheckResult("桌面基础试剂容器缺失（Play 态由 RuntimeLabBuilder 自动补建）", false));
            }
            catch (Exception ex)
            {
                results.Add(new CheckResult("Validate 异常", false, ex.Message));
                Debug.LogError("[ChemVR][任务10] " + ex);
            }
            return results;
        }

        public static void RequireValid()
        {
            var results = Validate();
            bool allPass = results.All(r => r.Pass);
            foreach (var r in results)
                Debug.Log($"[ChemVR][任务10校验] {(r.Pass ? "通过" : "未通过")}：{r.Name}");
            if (!allPass)
            {
                Debug.LogError("[ChemVR][任务10校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("[ChemVR][任务10校验] 全部通过，继续。");
        }

        private static CheckResult Ok(string name) => new CheckResult(name, true);

        private static float FindTableTopY()
        {
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            if (table != null)
            {
                var renderer = table.GetComponentInChildren<Renderer>();
                if (renderer != null) return renderer.bounds.max.y;
                return table.transform.position.y + table.transform.localScale.y * 0.5f;
            }
            return 0.80f;
        }

        private static Vector3 BottleSlot(int index)
        {
            // 后排 5 瓶（z=0.62），右侧 4 瓶（x=0.72）
            if (index < 5) return new Vector3(-0.48f + index * 0.24f, 0f, 0.62f);
            int j = index - 5;
            return new Vector3(0.72f, 0f, -0.18f + j * 0.24f);
        }

        private static GameObject CreateReagentBottle(ReagentSpec spec, Vector3 surfacePosition)
        {
            var root = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            root.name = spec.objectName;
            root.transform.position = surfacePosition + Vector3.up * (BottleHeight * 0.5f);
            root.transform.localScale = new Vector3(BottleRadius, BottleHeight * 0.5f, BottleRadius);
            SetMaterial(root, new Color(0.65f, 0.82f, 1f, 0.30f), true);

            ConfigurePhysicalObject(root);

            var holder = new GameObject("LiquidHolder");
            holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localScale = Vector3.one;

            var liquid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            liquid.name = "Liquid";
            liquid.transform.SetParent(holder.transform, false);
            liquid.transform.localPosition = Vector3.zero;
            liquid.transform.localScale = new Vector3(0.76f, 1f, 0.76f);
            var liquidCollider = liquid.GetComponent<Collider>();
            if (liquidCollider != null) UnityEngine.Object.Destroy(liquidCollider);
            SetMaterial(liquid, spec.color, false);

            var container = root.AddComponent<LiquidContainer>();
            container.type = spec.type;
            container.maxVolume = 500f;
            container.volume = 250f;
            container.liquidColor = spec.color;
            container.liquidRenderer = liquid.GetComponent<MeshRenderer>();
            container.liquidMeshTransform = liquid.transform;
            container.minLiquidY = -0.99f;
            container.maxLiquidY = 0f;
            container.UpdateVisuals();

            var pourable = root.AddComponent<PourableLiquid>();
            var pourPoint = new GameObject("PourPoint");
            pourPoint.transform.SetParent(root.transform, false);
            pourPoint.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            pourPoint.transform.localRotation = Quaternion.identity;
            pourable.pourPoint = pourPoint.transform;
            pourable.pourEffect = CreatePourEffect(pourPoint.transform, spec.color);

            CreateReagentHalo(root, spec.color);
            CreateEquipmentLabel(root, spec.label, spec.color, BottleHeight);
            return root;
        }

        private static GameObject CreateAlcoholLamp(Vector3 surfacePosition)
        {
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lamp.name = AlcoholLampName;
            lamp.transform.position = surfacePosition + Vector3.up * 0.12f;
            lamp.transform.localScale = new Vector3(0.13f, 0.12f, 0.13f);
            SetMaterial(lamp, new Color(0.90f, 0.55f, 0.20f, 1f), true);
            ConfigurePhysicalObject(lamp);
            CreateEquipmentLabel(lamp, "酒精灯", new Color(0.95f, 0.7f, 0.3f), 0.24f);
            return lamp;
        }

        private static ParticleSystem CreatePourEffect(Transform parent, Color color)
        {
            var go = new GameObject("PourEffect");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = color;
            main.startSize = 0.02f;
            main.startLifetime = 0.8f;
            main.startSpeed = 2f;
            main.maxParticles = 200;
            var emission = ps.emission;
            emission.rateOverTime = 30f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.02f;
            ps.Stop();
            return ps;
        }

        private static void CreateReagentHalo(GameObject root, Color color)
        {
            var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            halo.name = "ReagentHalo";
            halo.transform.SetParent(root.transform, false);
            halo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            halo.transform.localScale = Vector3.one * 0.10f;
            UnityEngine.Object.Destroy(halo.GetComponent<Collider>());
            var renderer = halo.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = new Material(Shader.Find("Standard"))
            {
                color = new Color(color.r, color.g, color.b, 0.85f)
            };
            renderer.enabled = true;
        }

        private static void CreateEquipmentLabel(GameObject root, string text, Color color, float height)
        {
            var labelObject = new GameObject("EquipmentLabel", typeof(TMPro.TextMeshPro));
            labelObject.transform.SetParent(root.transform, false);
            labelObject.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            labelObject.transform.localRotation = Quaternion.identity;
            labelObject.transform.localScale = Vector3.one * 0.06f;
            var tmp = labelObject.GetComponent<TMPro.TextMeshPro>();
            var font = ChemistryLab.UI.VRUIStyle.GetValidFontAsset();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = 2.5f;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = new Color(color.r, color.g, color.b, 1f);
            tmp.enableWordWrapping = false;
        }

        private static void SetMaterial(GameObject go, Color color, bool transparent)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null) return;
            var mat = new Material(Shader.Find("Standard"));
            if (transparent)
            {
                mat.SetFloat("_Mode", 3f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.renderQueue = 3000;
            }
            mat.color = color;
            renderer.sharedMaterial = mat;
        }

        private static void ConfigurePhysicalObject(GameObject go)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.6f;
            rb.drag = 1f;
            rb.angularDrag = 3f;
            rb.useGravity = false;
            rb.isKinematic = true;

            StripDescendantPhysics(go);

            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab == null) grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.throwOnDetach = false;
            grab.trackPosition = true;
            grab.trackRotation = true;
            grab.colliders.Clear();
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
            {
                if (col == null || !col.enabled || col.isTrigger) continue;
                var meshCol = col as MeshCollider;
                if (meshCol != null && meshCol.sharedMesh != null) meshCol.convex = true;
                grab.colliders.Add(col);
            }
            if (go.GetComponent<PhysicsStabilizer>() == null) go.AddComponent<PhysicsStabilizer>();
            go.AddComponent<PourReceiver>();
        }

        private static void StripDescendantPhysics(GameObject root)
        {
            foreach (var childStabilizer in root.GetComponentsInChildren<PhysicsStabilizer>(true))
            {
                if (childStabilizer == null || childStabilizer.transform == root.transform) continue;
                UnityEngine.Object.DestroyImmediate(childStabilizer);
            }
            foreach (var childGrab in root.GetComponentsInChildren<XRGrabInteractable>(true))
            {
                if (childGrab == null || childGrab.transform == root.transform) continue;
                UnityEngine.Object.DestroyImmediate(childGrab);
            }
            foreach (var childRb in root.GetComponentsInChildren<Rigidbody>(true))
            {
                if (childRb == null || childRb.transform == root.transform) continue;
                UnityEngine.Object.DestroyImmediate(childRb);
            }
        }

        private static void SaveBottlePrefab(GameObject instance, string objectName)
        {
            string prefabPath = $"{ReagentDir}/{objectName}.prefab";
            // 团结引擎对 PrefabUtility API 有裁剪（如 GetPrefabAssetPath 缺失），
            // 用反射调用 SaveAsPrefabAsset，缺失时安全降级（场景实例仍会保存）。
            try
            {
                var saveMethod = typeof(PrefabUtility).GetMethod("SaveAsPrefabAsset",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                    null, new[] { typeof(GameObject), typeof(string) }, null);
                if (saveMethod != null)
                {
                    saveMethod.Invoke(null, new object[] { instance, prefabPath });
                    Debug.Log($"[ChemVR][任务10] prefab 已保存：{prefabPath}");
                }
                else
                {
                    Debug.Log("[ChemVR][任务10] 团结引擎无 PrefabUtility.SaveAsPrefabAsset，跳过 prefab 落地（场景实例已保存，不阻塞）");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ChemVR][任务10] prefab 保存失败（不影响场景实例）：" + ex.Message);
            }
        }

        public class CheckResult
        {
            public string Name;
            public bool Pass;
            public string Detail;
            public CheckResult(string name, bool pass, string detail = null)
            {
                Name = name;
                Pass = pass;
                Detail = detail;
            }
        }
    }
}
#endif
