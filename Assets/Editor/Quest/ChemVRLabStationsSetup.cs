using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ChemistryLab;
using ChemistryLab.Stations;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 3 个导师实验站搭建：每站 = 平台 + 小实验台 + 该实验的器皿/试剂瓶 + 铭牌 + 导师投影锚点。
    /// 配合 ChemVRGuideProjector（立绘导师交互）与 ChemVRStationRef（选中高亮/裁剪）。
    /// </summary>
    public static class ChemVRLabStationsSetup
    {
        private const string RootName = "ChemVR Mentor Stations";
        private const string PrefabDir = "Assets/ChemVRAssets/Props/Prefabs";
        private const string TableDiffuse = "Assets/ChemVRAssets/Textures/LabTable_Diffuse.jpg";
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";

        // 八个实验工位按 4 列 × 2 行布置；每个工位有独立桌面、器材与试剂。
        private static readonly StationSpec[] StationSpecs =
        {
            new StationSpec("Station_AcidDilution", "exp_acid_dilution", "浓硫酸稀释实验",
                new[] { "beaker", "graduated_cylinder" },
                new[] {
                    new ReagentSpec(LiquidType.Water, "去离子水 H₂O", new Color(0.55f, 0.80f, 0.95f, 0.45f)),
                    new ReagentSpec(LiquidType.ConcentratedSulfuricAcid, "浓硫酸 H₂SO₄", new Color(0.90f, 0.88f, 0.80f, 0.55f)),
                    new ReagentSpec(LiquidType.SodiumHydroxide, "氢氧化钠 NaOH", new Color(0.85f, 0.90f, 0.85f, 0.50f)),
                }),
            new StationSpec("Station_Chlorine", "exp_chlorine_preparation", "氯气制备实验",
                new[] { "round_bottom_flask", "erlenmeyer_flask" },
                new[] {
                    new ReagentSpec(LiquidType.HydrochloricAcid, "稀盐酸 HCl", new Color(0.85f, 0.90f, 0.60f, 0.45f)),
                    new ReagentSpec(LiquidType.PotassiumPermanganate, "高锰酸钾 KMnO₄", new Color(0.55f, 0.25f, 0.65f, 0.85f)),
                    new ReagentSpec(LiquidType.ManganeseDioxide, "二氧化锰 MnO₂", new Color(0.25f, 0.25f, 0.25f, 0.9f)),
                }),
            new StationSpec("Station_SodiumWater", "exp_sodium_water", "钠与水反应实验",
                new[] { "beaker" },
                new[] {
                    new ReagentSpec(LiquidType.Water, "去离子水 H₂O", new Color(0.55f, 0.80f, 0.95f, 0.45f)),
                    new ReagentSpec(LiquidType.SodiumMetal, "金属钠 Na", new Color(0.75f, 0.78f, 0.82f, 0.95f)),
                }),
            new StationSpec("Station_Neutralization", "exp_neutralization", "酸碱中和滴定",
                new[] { "burette", "erlenmeyer_flask", "graduated_cylinder" },
                new[] {
                    new ReagentSpec(LiquidType.HydrochloricAcid, "盐酸 HCl", new Color(0.92f, 0.96f, 0.98f, 0.45f)),
                    new ReagentSpec(LiquidType.SodiumHydroxide, "氢氧化钠 NaOH", new Color(0.88f, 0.92f, 0.96f, 0.45f)),
                    new ReagentSpec(LiquidType.Phenolphthalein, "酚酞", new Color(0.96f, 0.45f, 0.68f, 0.65f)),
                }),
            new StationSpec("Station_Precipitation", "exp_precipitation", "沉淀反应实验",
                new[] { "beaker", "test_tube" },
                new[] {
                    new ReagentSpec(LiquidType.CopperSulfate, "硫酸铜 CuSO₄", new Color(0.12f, 0.48f, 0.95f, 0.8f)),
                    new ReagentSpec(LiquidType.SodiumHydroxide, "氢氧化钠 NaOH", new Color(0.9f, 0.94f, 0.98f, 0.45f)),
                }),
            new StationSpec("Station_CarbonDioxide", "exp_gas_generation", "二氧化碳制取与检验",
                new[] { "round_bottom_flask", "erlenmeyer_flask", "separatory_funnel" },
                new[] {
                    new ReagentSpec(LiquidType.HydrochloricAcid, "盐酸 HCl", new Color(0.92f, 0.96f, 0.98f, 0.45f)),
                    new ReagentSpec(LiquidType.SodiumCarbonate, "碳酸钠 Na₂CO₃", new Color(0.93f, 0.94f, 0.9f, 0.8f)),
                }),
            new StationSpec("Station_Catalyst", "exp_catalyst_decomposition", "过氧化氢催化分解",
                new[] { "erlenmeyer_flask", "test_tube", "graduated_cylinder" },
                new[] {
                    new ReagentSpec(LiquidType.HydrogenPeroxide, "过氧化氢 H₂O₂", new Color(0.82f, 0.94f, 1f, 0.5f)),
                    new ReagentSpec(LiquidType.ManganeseDioxide, "二氧化锰 MnO₂", new Color(0.25f, 0.25f, 0.25f, 0.9f)),
                }),
            new StationSpec("Station_FlameTest", "exp_flame_test", "焰色反应",
                new[] { "evaporating_dish", "test_tube", "burette" },
                new[] {
                    new ReagentSpec(LiquidType.SodiumChloride, "氯化钠 NaCl", Color.white),
                    new ReagentSpec(LiquidType.CopperSulfate, "硫酸铜 CuSO₄", new Color(0.12f, 0.48f, 0.95f, 0.8f)),
                    new ReagentSpec(LiquidType.Ethanol, "乙醇 C₂H₅OH", new Color(0.95f, 0.97f, 1f, 0.35f)),
                }),
        };

        private struct ReagentSpec
        {
            public LiquidType type;
            public string label;
            public Color color;
            public ReagentSpec(LiquidType t, string l, Color c) { type = t; label = l; color = c; }
        }

        private struct StationSpec
        {
            public string name;
            public string experimentId;
            public string title;
            public string[] glassware;
            public ReagentSpec[] reagents;
            public StationSpec(string n, string e, string t, string[] g, ReagentSpec[] r)
            { name = n; experimentId = e; title = t; glassware = g; reagents = r; }
        }

        [MenuItem("Tools/VR化学实验室/搭建8个实验工位", false, 60)]
        public static void ConfigureMenu()
        {
            Configure();
        }

        [MenuItem("Tools/VR化学实验室/校验导师实验站", false, 61)]
        public static void ValidateMenu()
        {
            Validate();
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                GameObject root = EnsureRoot();
                Vector3 basePos = FindBaseDeskAnchor();
                for (int i = 0; i < StationSpecs.Length; i++)
                {
                    StationSpec spec = StationSpecs[i];
                    GameObject station = EnsureStation(root, spec, basePos, i);
                    results.Add(Ok($"{spec.title}：站台 {station.name} 就绪"));
                }
                EditorUtility.SetDirty(root);
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                results.Add(Ok("8 个实验工位搭建完成（导师立绘由运行时 ChemVRGuideProjector 生成）"));
            }
            catch (Exception ex)
            {
                results.Add(new CheckResult("搭建导师实验站失败：" + ex.Message, false, ""));
            }
            return results;
        }

        public static List<CheckResult> Validate()
        {
            var results = new List<CheckResult>();
            if (SceneManager.GetActiveScene().name != "ChemVRMain")
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject root = GameObject.Find(RootName);
            if (root == null)
            {
                results.Add(new CheckResult("导师实验站未搭建（场景中无 " + RootName + "）", false, ""));
                return results;
            }
            int ok = 0;
            foreach (StationSpec spec in StationSpecs)
            {
                Transform st = root.transform.Find(spec.name);
                if (st == null) { results.Add(new CheckResult("缺少站台 " + spec.name, false, "")); continue; }
                ChemVRStationRef refComp = st.GetComponent<ChemVRStationRef>();
                if (refComp == null || refComp.mentorSlot == null || refComp.focusPoint == null)
                {
                    results.Add(new CheckResult($"{spec.title}：缺 ChemVRStationRef/锚点", false, ""));
                    continue;
                }
                ok++;
                results.Add(Ok($"{spec.title}：站台完整"));
            }
            results.Add(new CheckResult($"导师实验站 {ok}/{StationSpecs.Length} 完整", ok == StationSpecs.Length, ""));
            return results;
        }

        public static void RequireValid()
        {
            List<CheckResult> results = Validate();
            bool allOk = true;
            foreach (CheckResult r in results) if (!r.Pass) allOk = false;
            if (!allOk)
            {
                Configure();
                results = Validate();
            }
            foreach (CheckResult r in results)
                Debug.Log($"[ChemVR][Stations] {(r.Pass ? "OK" : "FAIL")} {r.Name}");
        }

        private static GameObject EnsureRoot()
        {
            GameObject root = GameObject.Find(RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
            }
            return root;
        }

        private static Vector3 FindBaseDeskAnchor()
        {
            // 以主台第一个玻璃器皿为基准；找不到则用场景原点
            GameObject probe = GameObject.Find("ChemVR Glassware Beaker");
            if (probe == null) probe = GameObject.Find("ChemVR Glassware Test Tube");
            if (probe != null) return probe.transform.position;
            return new Vector3(0f, 0f, 0f);
        }

        private static GameObject EnsureStation(GameObject root, StationSpec spec, Vector3 basePos, int index)
        {
            Transform existing = root.transform.Find(spec.name);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            GameObject station = new GameObject(spec.name);
            station.transform.SetParent(root.transform, false);
            int column = index % 4;
            int row = index / 4;
            float x = basePos.x + (column - 1.5f) * 2.6f;
            float z = basePos.z + 2.5f + row * 3.0f;
            station.transform.position = new Vector3(x, 0f, z);

            // 平台（圆柱）
            GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            platform.name = "Platform";
            platform.transform.SetParent(station.transform, false);
            platform.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            platform.transform.localScale = new Vector3(2.0f, 0.45f, 1.15f);
            SetMaterial(platform, new Color(0.10f, 0.13f, 0.18f, 1f), 0.02f);

            // 桌面（Cube + LabTable 贴图）
            GameObject desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            desk.name = "DeskTop";
            desk.transform.SetParent(station.transform, false);
            desk.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            desk.transform.localScale = new Vector3(1.9f, 0.06f, 1.05f);
            Material deskMat = LoadTextureMaterial(TableDiffuse, new Color(1f, 1f, 1f, 1f));
            if (deskMat != null) desk.GetComponent<Renderer>().sharedMaterial = deskMat;

            // 发光站台环（青色，选中高亮视觉）
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "StationRing";
            ring.transform.SetParent(station.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.965f, 0f);
            ring.transform.localScale = new Vector3(1.6f, 0.015f, 0.9f);
            Material ringMat = SetMaterial(ring, new Color(0.10f, 0.55f, 0.65f, 0.5f), 0.8f);

            // 站台氛围光点粒子（青色上浮）
            GameObject sparks = new GameObject("AmbientSparks");
            sparks.transform.SetParent(station.transform, false);
            sparks.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            var ps = sparks.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 3.5f;
            main.startSpeed = 0.12f;
            main.startSize = 0.03f;
            main.startColor = new Color(0.35f, 0.85f, 1f, 0.55f);
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 12f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.85f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = new Material(Shader.Find("Particles/Standard Unlit"));

            // 铭牌（站名，面向玩家 +Z）
            GameObject label = CreateWorldLabel("StationLabel", spec.title, 0.32f,
                new Vector3(0f, 1.32f, 0f), Quaternion.LookRotation(Vector3.forward));
            label.transform.SetParent(station.transform, false);

            // 聚焦点
            GameObject focus = new GameObject("FocusPoint");
            focus.transform.SetParent(station.transform, false);
            focus.transform.localPosition = new Vector3(0f, 1.05f, 0f);

            // 导师锚点（桌侧）
            GameObject mentor = new GameObject("MentorSlot");
            mentor.transform.SetParent(station.transform, false);
            mentor.transform.localPosition = new Vector3(1.25f, 1.0f, 0.15f);

            // 器材
            GameObject glassRoot = new GameObject("Glassware");
            glassRoot.transform.SetParent(station.transform, false);
            float gx = -0.45f;
            foreach (string prefabName in spec.glassware)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + prefabName + ".prefab");
                if (prefab == null) { Debug.LogWarning("[ChemVR][Stations] 缺少 prefab: " + prefabName); continue; }
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                if (inst == null) continue;
                inst.transform.SetParent(glassRoot.transform, false);
                inst.transform.localPosition = new Vector3(gx, 0.98f, 0f);
                inst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                inst.name = "ChemVR Glassware " + prefabName;
                gx += 0.9f;
            }

            // 试剂瓶
            GameObject reagentRoot = new GameObject("Reagents");
            reagentRoot.transform.SetParent(station.transform, false);
            float rx = -0.55f + Mathf.Max(0f, (spec.reagents.Length - 3) * 0.1f);
            foreach (ReagentSpec reagent in spec.reagents)
            {
                GameObject bottle = CreateReagentBottle(reagent.type, reagent.label, reagent.color);
                bottle.transform.SetParent(reagentRoot.transform, false);
                bottle.transform.localPosition = new Vector3(rx, 0.95f, -0.30f);
                rx += 0.55f;
            }

            // 站台引用组件
            ChemVRStationRef refComp = station.AddComponent<ChemVRStationRef>();
            refComp.experimentId = spec.experimentId;
            refComp.mentorSlot = mentor.transform;
            refComp.focusPoint = focus.transform;
            refComp.stationLabel = label;
            refComp.mentorPortrait = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ChemVRAssets/Textures/ChemVRMentor_Full.png");
            refComp.welcomeSpeech = "你好，我是实验导师小蓝。" + spec.title + "，要现在开始吗？";
            refComp.CollectProps();

            EditorUtility.SetDirty(station);
            return station;
        }

        private static GameObject CreateReagentBottle(LiquidType type, string label, Color liquidColor)
        {
            string prefabPath = GetBottlePrefabPath(type);
            GameObject reagentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (reagentPrefab != null)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(reagentPrefab);
                instance.name = "Reagent_" + type;
                LiquidContainer[] containers = instance.GetComponentsInChildren<LiquidContainer>(true);
                LiquidContainer activeContainer = null;
                foreach (LiquidContainer container in containers)
                    if (container != null && container.type != LiquidType.None) { activeContainer = container; break; }
                if (activeContainer == null && containers.Length > 0) activeContainer = containers[containers.Length - 1];
                if (activeContainer != null)
                {
                    activeContainer.type = type;
                    activeContainer.volume = Mathf.Max(1f, activeContainer.volume);
                    activeContainer.liquidColor = liquidColor;
                    activeContainer.maxVolume = Mathf.Max(activeContainer.maxVolume, 250f);
                    EditorUtility.SetDirty(activeContainer);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(activeContainer);
                }
                TMPro.TextMeshPro[] labels = instance.GetComponentsInChildren<TMPro.TextMeshPro>(true);
                if (labels.Length > 0) labels[0].text = label;
                return instance;
            }

            GameObject bottle = new GameObject("Reagent_" + type);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Body";
            body.transform.SetParent(bottle.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            body.transform.localScale = new Vector3(0.30f, 0.24f, 0.30f);
            Material glass = SetMaterial(body, new Color(0.75f, 0.85f, 0.92f, 0.45f), 0.1f);

            // 液体
            GameObject liquid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            liquid.name = "Liquid";
            liquid.transform.SetParent(bottle.transform, false);
            liquid.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            liquid.transform.localScale = new Vector3(0.24f, 0.16f, 0.24f);
            Material liquidMat = new Material(Shader.Find("Standard"));
            liquidMat.color = liquidColor;
            if (liquidColor.a >= 0.8f) liquidMat.SetFloat("_Mode", 3f); // transparent
            liquidMat.EnableKeyword("_EMISSION");
            liquidMat.SetColor("_EmissionColor", new Color(liquidColor.r, liquidColor.g, liquidColor.b, 1f) * 0.35f);
            liquid.GetComponent<Renderer>().sharedMaterial = liquidMat;

            // 瓶颈 + 瓶塞
            GameObject neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            neck.name = "Neck";
            neck.transform.SetParent(bottle.transform, false);
            neck.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            neck.transform.localScale = new Vector3(0.13f, 0.07f, 0.13f);
            SetMaterial(neck, new Color(0.75f, 0.85f, 0.92f, 0.45f), 0.1f);

            GameObject stopper = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stopper.name = "Stopper";
            stopper.transform.SetParent(bottle.transform, false);
            stopper.transform.localPosition = new Vector3(0f, 0.50f, 0f);
            stopper.transform.localScale = new Vector3(0.14f, 0.045f, 0.14f);
            SetMaterial(stopper, new Color(0.42f, 0.28f, 0.18f, 1f), 0f);

            // 标签
            GameObject tag = CreateWorldLabel("BottleLabel", label, 0.14f,
                new Vector3(0.30f, 0.30f, 0f), Quaternion.LookRotation(Vector3.right));
            tag.transform.SetParent(bottle.transform, false);

            // 容器逻辑
            LiquidContainer container = bottle.AddComponent<LiquidContainer>();
            container.type = type;
            container.maxVolume = 500f;
            container.volume = 400f;
            container.liquidColor = liquidColor;

            // 交互碰撞
            var collider = bottle.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.35f, 0f);
            collider.size = new Vector3(0.4f, 0.55f, 0.4f);

            return bottle;
        }

        private static string GetBottlePrefabPath(LiquidType type)
        {
            string name;
            switch (type)
            {
                case LiquidType.CopperSulfate: name = "Copper Sulfate Bottle"; break;
                case LiquidType.Ethanol: name = "Ethanol Bottle"; break;
                case LiquidType.HydrochloricAcid:
                case LiquidType.ConcentratedSulfuricAcid:
                case LiquidType.DiluteSulfuricAcid: name = "Hydrochloric Acid Bottle"; break;
                case LiquidType.HydrogenPeroxide:
                case LiquidType.Water: name = "Hydrogen Peroxide Bottle"; break;
                case LiquidType.ManganeseDioxide: name = "Manganese Dioxide Bottle"; break;
                case LiquidType.Phenolphthalein: name = "Phenolphthalein Bottle"; break;
                case LiquidType.PotassiumPermanganate: name = "Potassium Permanganate Bottle"; break;
                case LiquidType.SodiumChloride: name = "Sodium Chloride Bottle"; break;
                case LiquidType.SodiumCarbonate:
                case LiquidType.SodiumHydroxide:
                case LiquidType.SodiumMetal: name = "Sodium Carbonate Bottle"; break;
                default: name = "Hydrochloric Acid Bottle"; break;
            }
            return "Assets/ChemVRAssets/Reagents/" + name + ".prefab";
        }

        private static GameObject CreateWorldLabel(string name, string text, float size, Vector3 pos, Quaternion rot)
        {
            GameObject go = new GameObject(name);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var tmp = go.AddComponent<TMPro.TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = new Color(0.85f, 0.95f, 1f, 1f);
            tmp.characterSpacing = 1f;
            tmp.enableWordWrapping = false;
            TMPro.TMP_FontAsset font = FindUsableFont();
            if (font != null) tmp.font = font;
            go.transform.localScale = Vector3.one * size;
            return go;
        }

        private static TMPro.TMP_FontAsset FindUsableFont()
        {
            foreach (TMPro.TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>())
            {
                if (font == null || font.atlasTextures == null || font.atlasTextures.Length == 0) continue;
                if (font.name.Contains("NotoSansSC") || font.name.Contains("NotoSansCJK")) return font;
            }
            foreach (TMPro.TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>())
            {
                if (font == null || font.atlasTextures == null || font.atlasTextures.Length == 0) continue;
                if (font.name.Contains("SDF") || font.name.Contains("LiberationSans")) return font;
            }
            return null;
        }

        private static Material SetMaterial(GameObject go, Color color, float emission)
        {
            Material mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            if (emission > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(color.r, color.g, color.b, 1f) * emission);
            }
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return mat;
        }

        private static Material LoadTextureMaterial(string texturePath, Color tint)
        {
            if (!File.Exists(Path.GetFullPath(texturePath))) return null;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (tex == null) return null;
            Material mat = new Material(Shader.Find("Standard"));
            mat.mainTexture = tex;
            mat.color = tint;
            return mat;
        }

        private static CheckResult Ok(string message) => new CheckResult(message, true, "");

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
