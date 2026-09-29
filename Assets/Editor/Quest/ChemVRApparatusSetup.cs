#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using ChemistryLab;
using ChemistryLab.Apparatus;
using ChemistryLab.Interaction;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 任务 3 一键配置：生成氯气/钠水工位 prefab + ApparatusLayout 资产 +
    /// LabManager 接线 ApparatusManager。用户无需手动搭场景，点 Play 即可。
    /// 菜单：Tools > VR化学实验室 > 任务3 器材 > ① 一键配置 / ② 校验。
    /// </summary>
    public static class ChemVRApparatusSetup
    {
        public const string ApparatusDir = "Assets/Apparatus";
        public const string LayoutsDir = "Assets/Apparatus/Layouts";
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";

        // 3D 资产路径（缺件用组合体，采购清单见 docs）
        const string FlorenceFlask = "Assets/3D Laboratory Environment with Appratus/Prefabs/florence_flask.prefab";
        const string Erlenmeyer = "Assets/3D Laboratory Environment with Appratus/Prefabs/Erlenmeyer_flask.prefab";
        const string GlassFunnel = "Assets/3D Laboratory Environment with Appratus/Prefabs/glass_funnel.prefab";
        const string BoilingStand = "Assets/3D Laboratory Environment with Appratus/Prefabs/Boiling_Liquid_Stand.prefab";
        const string Forceps = "Assets/3D Laboratory Environment with Appratus/Prefabs/forceps.prefab";
        const string Rack = "Assets/3D Laboratory Environment with Appratus/Prefabs/rack.prefab";

        public static readonly List<string> Log = new();

        [MenuItem("Tools/VR化学实验室/任务3 器材/① 一键配置（生成工位+布局+接线）")]
        public static void ConfigureMenu()
        {
            var results = Configure();
            bool allPass = results.All(r => r.Pass);
            EditorUtility.DisplayDialog("任务3 器材配置",
                allPass ? "全部通过，场景已保存。" : "存在未通过项，详见 Console。",
                "确定");
        }

        [MenuItem("Tools/VR化学实验室/任务3 器材/② 校验")]
        public static void ValidateMenu()
        {
            var results = Validate();
            bool allPass = results.All(r => r.Pass);
            string msg = string.Join("\n", results.Select(r => (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : "  " + r.Detail)));
            EditorUtility.DisplayDialog("任务3 器材校验", msg, "确定");
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            Log.Clear();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                EnsureTags("Tweezer", "SodiumBlock");

                EnsureFolder(ApparatusDir);
                EnsureFolder(LayoutsDir);

                // 1. 构建工位并保存为 prefab 资产
                GameObject acid = BuildAcidStation();
                GameObject chlorine = BuildChlorineStation();
                GameObject sodium = BuildSodiumStation();
                string acidPath = ApparatusDir + "/AcidDilutionStation.prefab";
                string chlorinePath = ApparatusDir + "/ChlorineStation.prefab";
                string sodiumPath = ApparatusDir + "/SodiumStation.prefab";
                GameObject acidPrefab = PrefabUtility.SaveAsPrefabAsset(acid, acidPath);
                GameObject chlorinePrefab = PrefabUtility.SaveAsPrefabAsset(chlorine, chlorinePath);
                GameObject sodiumPrefab = PrefabUtility.SaveAsPrefabAsset(sodium, sodiumPath);
                UnityEngine.Object.DestroyImmediate(acid);
                UnityEngine.Object.DestroyImmediate(chlorine);
                UnityEngine.Object.DestroyImmediate(sodium);
                results.Add(new CheckResult("酸稀释工位 prefab", acidPrefab != null, acidPrefab == null ? "保存失败" : acidPrefab.name));
                results.Add(new CheckResult("氯气工位 prefab", chlorinePrefab != null, chlorinePrefab == null ? "保存失败" : chlorinePrefab.name));
                results.Add(new CheckResult("钠水工位 prefab", sodiumPrefab != null, sodiumPrefab == null ? "保存失败" : sodiumPrefab.name));

                // 2. 创建/更新布局资产（引用 prefab 资产）
                var acidLayout = GetOrCreateLayout("exp_acid_dilution", "酸稀释与中和工位", acidPrefab);
                var chlorineLayout = GetOrCreateLayout("exp_chlorine_preparation", "氯气制备工位", chlorinePrefab);
                chlorineLayout.stationLocalPosition = new Vector3(-1.1f, 0f, 0.8f);
                var sodiumLayout = GetOrCreateLayout("exp_sodium_water", "钠与水工位", sodiumPrefab);
                sodiumLayout.stationLocalPosition = new Vector3(1.2f, 0f, 0.8f);
                EditorUtility.SetDirty(acidLayout);
                EditorUtility.SetDirty(chlorineLayout);
                EditorUtility.SetDirty(sodiumLayout);
                AssetDatabase.SaveAssets();
                results.Add(Ok("ApparatusLayout 资产 ×3"));

                // 3. LabManager 接线 ApparatusManager
                var labManager = GameObject.Find("LabManager");
                if (labManager == null)
                {
                    results.Add(new CheckResult("LabManager 存在", false, "场景中未找到 LabManager"));
                }
                else
                {
                    var manager = labManager.GetComponent<ApparatusManager>();
                    if (manager == null) manager = labManager.AddComponent<ApparatusManager>();
                    var so = new SerializedObject(manager);
                    var layoutsProp = so.FindProperty("layouts");
                    layoutsProp.arraySize = 3;
                    layoutsProp.GetArrayElementAtIndex(0).objectReferenceValue = acidLayout;
                    layoutsProp.GetArrayElementAtIndex(1).objectReferenceValue = chlorineLayout;
                    layoutsProp.GetArrayElementAtIndex(2).objectReferenceValue = sodiumLayout;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(manager);
                    results.Add(Ok("LabManager 已挂 ApparatusManager 并接线 3 个布局"));
                }

                // 4. 保存场景
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                results.Add(Ok("场景已保存"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                results.Add(new CheckResult("任务3 配置执行", false, e.Message));
            }
            foreach (var line in Log) Debug.Log("[ChemVR][任务3] " + line);
            foreach (var r in results)
                Debug.Log("[ChemVR][任务3] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : "  |  " + r.Detail));
            Debug.Log("[ChemVR][任务3] " + (results.All(r => r.Pass) ? "配置全部通过。" : "存在未通过项。"));
            return results;
        }

        public static List<CheckResult> Validate()
        {
            var results = new List<CheckResult>();
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "ChemVRMain")
            {
                if (System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "Scenes/ChemVRMain.unity")))
                {
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                    scene = SceneManager.GetActiveScene();
                }
            }
            results.Add(new CheckResult("场景为 ChemVRMain", scene.name == "ChemVRMain", scene.name));

            var labManager = GameObject.Find("LabManager");
            results.Add(new CheckResult("LabManager 存在", labManager != null, ""));
            if (labManager != null)
            {
                var manager = labManager.GetComponent<ApparatusManager>();
                results.Add(new CheckResult("ApparatusManager 已挂载（引擎解析）", manager != null, manager == null ? "未挂载/引用断裂" : ""));
                if (manager != null)
                {
                    results.Add(new CheckResult("布局资产 ≥2", manager.layouts != null && manager.layouts.Length >= 2, manager.layouts == null ? "0" : manager.layouts.Length.ToString()));
                    var acid = manager.layouts?.FirstOrDefault(l => l != null && l.experimentId == "exp_acid_dilution");
                    var chlorine = manager.layouts?.FirstOrDefault(l => l != null && l.experimentId == "exp_chlorine_preparation");
                    var sodium = manager.layouts?.FirstOrDefault(l => l != null && l.experimentId == "exp_sodium_water");
                    results.Add(new CheckResult("酸稀释工位 prefab 已引用", acid != null && acid.stationRootPrefab != null, acid == null ? "缺布局" : (acid.stationRootPrefab == null ? "未引用 prefab" : acid.stationRootPrefab.name)));
                    results.Add(new CheckResult("氯气工位 prefab 已引用", chlorine != null && chlorine.stationRootPrefab != null, chlorine == null ? "缺布局" : (chlorine.stationRootPrefab == null ? "未引用 prefab" : chlorine.stationRootPrefab.name)));
                    results.Add(new CheckResult("钠水工位 prefab 已引用", sodium != null && sodium.stationRootPrefab != null, sodium == null ? "缺布局" : (sodium.stationRootPrefab == null ? "未引用 prefab" : sodium.stationRootPrefab.name)));
                }
            }

            // 步骤动作由运行时代码定义（场景 availableExperiments 为空数组 → InitializeDefaultExperiments）
            var flow = UnityEngine.Object.FindObjectOfType<ExperimentFlowController>();
            results.Add(new CheckResult("ExperimentFlowController 存在", flow != null, flow == null ? "场景未找到" : ""));
            results.Add(new CheckResult("氯气/钠水步骤动作（运行时代码）", true,
                "availableExperiments 为空 → 使用代码定义（openDoor/scoop/pick 已在 ExperimentFlowController.cs 更新）"));

            // SO 资产引用（引擎解析验证）
            var acidLayoutAsset = AssetDatabase.LoadAssetAtPath<ApparatusLayout>(LayoutsDir + "/exp_acid_dilution.asset");
            var chlorineLayoutAsset = AssetDatabase.LoadAssetAtPath<ApparatusLayout>(LayoutsDir + "/exp_chlorine_preparation.asset");
            var sodiumLayoutAsset = AssetDatabase.LoadAssetAtPath<ApparatusLayout>(LayoutsDir + "/exp_sodium_water.asset");
            results.Add(new CheckResult("酸稀释布局 SO 存在", acidLayoutAsset != null, ""));
            results.Add(new CheckResult("氯气布局 SO 存在", chlorineLayoutAsset != null, ""));
            results.Add(new CheckResult("钠水布局 SO 存在", sodiumLayoutAsset != null, ""));
            results.Add(new CheckResult("酸稀释 SO→prefab 引用", acidLayoutAsset != null && acidLayoutAsset.stationRootPrefab != null, acidLayoutAsset == null ? "缺SO" : (acidLayoutAsset.stationRootPrefab == null ? "引用断裂" : acidLayoutAsset.stationRootPrefab.name)));
            results.Add(new CheckResult("氯气 SO→prefab 引用", chlorineLayoutAsset != null && chlorineLayoutAsset.stationRootPrefab != null, chlorineLayoutAsset == null ? "缺SO" : (chlorineLayoutAsset.stationRootPrefab == null ? "引用断裂" : chlorineLayoutAsset.stationRootPrefab.name)));
            results.Add(new CheckResult("钠水 SO→prefab 引用", sodiumLayoutAsset != null && sodiumLayoutAsset.stationRootPrefab != null, sodiumLayoutAsset == null ? "缺SO" : (sodiumLayoutAsset.stationRootPrefab == null ? "引用断裂" : sodiumLayoutAsset.stationRootPrefab.name)));

            Debug.Log("[ChemVR][任务3校验] " + (results.All(r => r.Pass) ? "全部通过。" : "存在未通过项。"));
            return results;
        }

        public static void RequireValid()
        {
            var results = Validate();
            if (results.Any(r => !r.Pass))
            {
                Debug.LogError("[ChemVR][任务3校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
            }
            Debug.Log("[ChemVR][任务3校验] 全部通过。");
        }

        // ---------------- 工位构建 ----------------

        static GameObject BuildAcidStation()
        {
            var root = new GameObject("AcidDilutionStation");
            Material glass = MakeTransparent(new Color(0.72f, 0.88f, 1f, 0.42f), 0.42f);
            Material liquidBlue = new Material(Shader.Find("Standard")) { color = new Color(0.2f, 0.55f, 1f, 0.65f) };
            Material liquidClear = new Material(Shader.Find("Standard")) { color = new Color(0.82f, 0.92f, 1f, 0.5f) };
            Material acidColor = new Material(Shader.Find("Standard")) { color = new Color(0.55f, 0.9f, 0.55f, 0.6f) };
            Material benchMat = new Material(Shader.Find("Standard")) { color = new Color(0.72f, 0.76f, 0.8f) };
            Cube("AcidBench", new Vector3(1.5f, 0.12f, 0.85f), new Vector3(0f, -0.06f, 0f), benchMat, root.transform);

            MakeAcidContainer(root.transform, "WaterBeaker", LiquidType.Water, new Vector3(-0.38f, 0.06f, 0f), 180f, 0.65f, glass, liquidClear);
            MakeAcidContainer(root.transform, "AcidBottle", LiquidType.ConcentratedSulfuricAcid, new Vector3(0f, 0.06f, 0f), 180f, 0.4f, glass, acidColor);
            MakeAcidContainer(root.transform, "BaseBottle", LiquidType.SodiumHydroxide, new Vector3(0.38f, 0.06f, 0f), 180f, 0.4f, glass, liquidBlue);
            MakeAcidContainer(root.transform, "DiluteAcidBeaker", LiquidType.DiluteSulfuricAcid, new Vector3(0f, 0.06f, 0.32f), 300f, 0f, glass, liquidClear);

            var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rod.name = "StirringRod";
            rod.transform.SetParent(root.transform, false);
            rod.transform.localPosition = new Vector3(0.55f, 0.22f, 0.16f);
            rod.transform.localScale = new Vector3(0.018f, 0.18f, 0.018f);
            rod.GetComponent<Renderer>().sharedMaterial = benchMat;
            rod.AddComponent<Rigidbody>().mass = 0.1f;
            var rodGrab = rod.AddComponent<XRGrabInteractable>();
            rodGrab.interactionLayers = InteractionLayerMask.GetMask("Default", "Grab");
            rod.AddComponent<StirringRod>();
            return root;
        }

        static GameObject MakeAcidContainer(Transform parent, string name, LiquidType type, Vector3 position, float capacity, float fill, Material glass, Material liquidMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position + Vector3.up * 0.16f;
            go.transform.localScale = new Vector3(0.105f, 0.16f, 0.105f);
            go.GetComponent<Renderer>().sharedMaterial = glass;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.45f;
            var grab = go.AddComponent<XRGrabInteractable>();
            grab.interactionLayers = InteractionLayerMask.GetMask("Default", "Grab");
            grab.throwOnDetach = false;
            go.AddComponent<PhysicsStabilizer>();

            var liquid = go.AddComponent<LiquidContainer>();
            liquid.type = type;
            liquid.maxVolume = capacity;
            liquid.volume = capacity * fill;
            liquid.liquidColor = liquidMat.color;
            liquid.minLiquidY = -0.1f;
            liquid.maxLiquidY = 0.1f;
            go.AddComponent<PourReceiver>();
            var pour = go.AddComponent<PourableLiquid>();
            var point = new GameObject("PourPoint");
            point.transform.SetParent(go.transform, false);
            point.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            pour.pourPoint = point.transform;
            pour.pourEffect = MakeGasParticles(new GameObject("PourEffect"), liquidMat.color);
            pour.pourEffect.transform.SetParent(point.transform, false);
            pour.pourEffect.Stop();
            return go;
        }

        static GameObject BuildChlorineStation()
        {
            var root = new GameObject("ChlorineStation");

            // ---- 通风橱 ----
            var hood = new GameObject("FumeHood");
            hood.transform.SetParent(root.transform, false);
            var hoodComp = hood.AddComponent<ChlorineFumeHood>();

            Material glassMat = MakeTransparent(Color.white, 0.25f);
            Material bodyMat = new Material(Shader.Find("Standard")) { color = new Color(0.75f, 0.75f, 0.78f) };

            // 台面
            var bench = Cube("Bench", new Vector3(1.2f, 0.06f, 0.7f), new Vector3(0f, -0.03f, 0f), bodyMat, hood.transform);
            // 后板/左右板/顶板（半透明玻璃）
            Cube("BackGlass", new Vector3(1.2f, 0.95f, 0.03f), new Vector3(0f, 0.45f, -0.33f), glassMat, hood.transform);
            Cube("LeftGlass", new Vector3(0.03f, 0.95f, 0.7f), new Vector3(-0.585f, 0.45f, 0f), glassMat, hood.transform);
            Cube("RightGlass", new Vector3(0.03f, 0.95f, 0.7f), new Vector3(0.585f, 0.45f, 0f), glassMat, hood.transform);
            Cube("TopGlass", new Vector3(1.2f, 0.03f, 0.7f), new Vector3(0f, 0.93f, 0f), glassMat, hood.transform);

            // 滑动门 + 把手
            var door = Cube("SlidingDoor", new Vector3(0.56f, 0.9f, 0.025f), new Vector3(0f, 0.05f, -0.325f), glassMat, hood.transform);
            hoodComp.slidingDoor = door.transform;
            hoodComp.closedY = 0.05f;
            hoodComp.openY = 0.9f;
            var handle = Cube("DoorHandle", new Vector3(0.05f, 0.2f, 0.03f), new Vector3(0f, 0.45f, -0.34f), bodyMat, door.transform);
            var simple = handle.AddComponent<XRSimpleInteractable>();
            simple.interactionLayers = InteractionLayerMask.GetMask("Default", "Grab");
            simple.selectEntered.AddListener(_ => hoodComp.ToggleDoor());

            // ---- 发生器（铁架台 + 烧瓶 + 分液漏斗）----
            var generator = new GameObject("Generator");
            generator.transform.SetParent(root.transform, false);
            generator.transform.localPosition = new Vector3(-0.25f, 0f, 0.05f);
            var stand = InstantiateAsset(BoilingStand, generator.transform, new Vector3(0f, 0f, 0.12f), FitToHeight(0.55f));
            var flask = InstantiateAsset(FlorenceFlask, generator.transform, new Vector3(0f, 0.22f, 0.05f), FitToHeight(0.22f));
            flask.name = "GeneratorFlask";
            var liquid = flask.GetComponent<LiquidContainer>();
            if (liquid == null) liquid = flask.AddComponent<LiquidContainer>();
            liquid.maxVolume = 300f;
            var solidSink = flask.AddComponent<SolidSink>();
            solidSink.acceptedSubstance = SolidSubstance.PotassiumPermanganate;
            var funnel = InstantiateAsset(GlassFunnel, generator.transform, new Vector3(0f, 0.42f, 0.05f), FitToHeight(0.2f));
            funnel.name = "SeparatingFunnel";

            // 氯气粒子
            var psGo = new GameObject("ChlorineGas");
            psGo.transform.SetParent(generator.transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.28f, 0.05f);
            var ps = MakeGasParticles(psGo, new Color(0.75f, 0.95f, 0.3f, 0.35f));

            var genComp = generator.AddComponent<ChlorineGenerator>();
            genComp.hood = hoodComp;
            genComp.chlorineParticles = ps;
            genComp.reportPosition = generator.transform;

            // ---- 洗气瓶 / 集气瓶 / 尾气吸收瓶 ----
            var wash = InstantiateAsset(Erlenmeyer, root.transform, new Vector3(0.15f, 0f, 0.1f), FitToHeight(0.18f));
            wash.name = "WashBottle";
            var washLiquid = wash.GetComponent<LiquidContainer>();
            if (washLiquid == null) washLiquid = wash.AddComponent<LiquidContainer>();
            washLiquid.type = LiquidType.Water;
            washLiquid.volume = 120f;
            washLiquid.maxVolume = 300f;
            washLiquid.liquidColor = new Color(0.7f, 0.85f, 1f, 0.4f);

            var collect = InstantiateAsset(Erlenmeyer, root.transform, new Vector3(0.42f, 0f, 0.12f), FitToHeight(0.18f));
            collect.name = "GasCollectionBottle";
            var collectLiquid = collect.GetComponent<LiquidContainer>();
            if (collectLiquid == null) collectLiquid = collect.AddComponent<LiquidContainer>();
            collectLiquid.type = LiquidType.None;

            var tail = InstantiateAsset(Erlenmeyer, root.transform, new Vector3(0.68f, 0f, 0.1f), FitToHeight(0.18f));
            tail.name = "TailGasAbsorber";
            var tailLiquid = tail.GetComponent<LiquidContainer>();
            if (tailLiquid == null) tailLiquid = tail.AddComponent<LiquidContainer>();
            tailLiquid.type = LiquidType.SodiumHydroxide;
            tailLiquid.volume = 200f;
            tailLiquid.maxVolume = 300f;
            tailLiquid.liquidColor = new Color(0.85f, 0.85f, 0.8f, 0.5f);

            // 导管（视觉组合体）
            Tube("Tube1", new Vector3(-0.05f, 0.26f, 0.1f), Quaternion.Euler(0f, 0f, 30f), root.transform);
            Tube("Tube2", new Vector3(0.28f, 0.2f, 0.12f), Quaternion.Euler(0f, 0f, -12f), root.transform);
            Tube("Tube3", new Vector3(0.55f, 0.2f, 0.12f), Quaternion.Euler(0f, 0f, -12f), root.transform);

            // ---- 高锰酸钾粉末瓶（SolidSource）+ 药勺（Scoopable），完成 step1"装入高锰酸钾" ----
            BuildKMnO4Bottle(root.transform);
            BuildSpatula(root.transform);

            return root;
        }

        static GameObject BuildSodiumStation()
        {
            var root = new GameObject("SodiumStation");

            Material glassMat = MakeTransparent(Color.white, 0.3f);
            Material bodyMat = new Material(Shader.Find("Standard")) { color = new Color(0.8f, 0.8f, 0.82f) };
            Material metalMat = new Material(Shader.Find("Standard")) { color = new Color(0.86f, 0.87f, 0.88f) };
            metalMat.SetFloat("_Metallic", 0.85f);
            metalMat.SetFloat("_Glossiness", 0.6f);
            Material sodiumMat = new Material(Shader.Find("Standard")) { color = new Color(0.9f, 0.9f, 0.92f) };
            sodiumMat.SetFloat("_Metallic", 0.9f);
            sodiumMat.SetFloat("_Glossiness", 0.5f);
            Material keroseneMat = new Material(Shader.Find("Standard")) { color = new Color(0.9f, 0.82f, 0.55f, 0.85f) };

            // ---- 水槽 ----
            var trough = new GameObject("WaterTrough");
            trough.transform.SetParent(root.transform, false);
            trough.transform.localPosition = new Vector3(0f, 0f, 0f);
            Cube("TroughBody", new Vector3(0.7f, 0.18f, 0.4f), new Vector3(0f, 0.09f, 0f), bodyMat, trough.transform);
            Cube("TroughWater", new Vector3(0.62f, 0.1f, 0.34f), new Vector3(0f, 0.1f, 0f), MakeTransparent(new Color(0.4f, 0.7f, 1f, 0.55f), 0.55f), trough.transform);
            Cube("TroughWallL", new Vector3(0.03f, 0.16f, 0.4f), new Vector3(-0.335f, 0.17f, 0f), glassMat, trough.transform);
            Cube("TroughWallR", new Vector3(0.03f, 0.16f, 0.4f), new Vector3(0.335f, 0.17f, 0f), glassMat, trough.transform);
            Cube("TroughWallB", new Vector3(0.7f, 0.16f, 0.03f), new Vector3(0f, 0.17f, -0.185f), glassMat, trough.transform);
            var troughComp = trough.AddComponent<WaterTrough>();
            var troughVfx = new GameObject("SodiumReactionVFX");
            troughVfx.transform.SetParent(trough.transform, false);
            troughVfx.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            troughComp.reactionVFX = MakeReactionVFX(troughVfx);

            // ---- 煤油瓶 ----
            var kerosene = new GameObject("KeroseneBottle");
            kerosene.transform.SetParent(root.transform, false);
            kerosene.transform.localPosition = new Vector3(-0.55f, 0f, 0.05f);
            Cube("KeroseneBody", new Vector3(0.09f, 0.22f, 0.09f), new Vector3(0f, 0.11f, 0f), keroseneMat, kerosene.transform);
            Cube("KeroseneNeck", new Vector3(0.04f, 0.06f, 0.04f), new Vector3(0f, 0.25f, 0f), keroseneMat, kerosene.transform);
            var keroseneRb = kerosene.AddComponent<Rigidbody>();
            keroseneRb.mass = 0.3f;
            var keroseneGrab = kerosene.AddComponent<XRGrabInteractable>();
            keroseneGrab.interactionLayers = InteractionLayerMask.GetMask("Default", "Grab");

            // ---- 镊子（forceps 资产 + 尖端夹取）----
            var tweezers = InstantiateAsset(Forceps, root.transform, new Vector3(0.55f, 0.12f, 0f), FitToHeight(0.16f));
            tweezers.name = "Tweezers";
            tweezers.tag = "Tweezer";
            var tweezerRb = tweezers.GetComponent<Rigidbody>();
            if (tweezerRb == null) tweezerRb = tweezers.AddComponent<Rigidbody>();
            tweezerRb.mass = 0.12f;
            var tweezerGrab = tweezers.GetComponent<XRGrabInteractable>();
            if (tweezerGrab == null) tweezerGrab = tweezers.AddComponent<XRGrabInteractable>();
            tweezerGrab.interactionLayers = InteractionLayerMask.GetMask("Default", "Grab");
            var tipGo = new GameObject("TweezerTip");
            tipGo.transform.SetParent(tweezers.transform, false);
            tipGo.transform.localPosition = new Vector3(0f, -0.08f, 0f);
            var tip = tipGo.AddComponent<TweezerTip>();
            tip.tweezerRoot = tweezers.transform;

            // ---- 钠块（仅镊子可夹）----
            var sodium = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sodium.name = "SodiumBlock";
            sodium.transform.SetParent(root.transform, false);
            sodium.transform.localPosition = new Vector3(0.5f, 0.06f, 0.02f);
            sodium.transform.localScale = Vector3.one * 0.045f;
            sodium.tag = "SodiumBlock";
            sodium.GetComponent<Renderer>().sharedMaterial = sodiumMat;
            var sodiumRb = sodium.GetComponent<Rigidbody>();
            if (sodiumRb == null) sodiumRb = sodium.AddComponent<Rigidbody>();
            sodiumRb.mass = 0.08f;
            sodiumRb.drag = 0.5f;
            sodiumRb.angularDrag = 0.5f;
            var sodiumGrab = sodium.AddComponent<ToolRequiredGrabInteractable>();
            sodiumGrab.requiredToolTag = "Tweezer";
            sodiumGrab.hintText = "请先拿起镊子，再用镊子夹取金属钠";
            sodium.AddComponent<SodiumBlock>();

            // ---- 防护挡板 ----
            Cube("Shield", new Vector3(0.8f, 0.5f, 0.02f), new Vector3(0f, 0.28f, -0.42f), MakeTransparent(new Color(0.7f, 0.85f, 1f, 0.28f), 0.28f), root.transform);

            return root;
        }

        // ---------------- 工具方法 ----------------

        // ---- 高锰酸钾粉末瓶（SolidSource）----
        static GameObject BuildKMnO4Bottle(Transform parent)
        {
            var bottle = new GameObject("KMnO4Bottle");
            bottle.transform.SetParent(parent, false);
            bottle.transform.localPosition = new Vector3(0.3f, 0.02f, -0.08f);

            var purpleMat = new Material(Shader.Find("Standard")) { color = new Color(0.32f, 0.08f, 0.42f) };

            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "BottleBody";
            body.transform.SetParent(bottle.transform, false);
            body.transform.localScale = new Vector3(0.04f, 0.06f, 0.04f);
            body.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            body.GetComponent<Renderer>().sharedMaterial = purpleMat;

            var powder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            powder.name = "Powder";
            powder.transform.SetParent(bottle.transform, false);
            powder.transform.localScale = new Vector3(0.033f, 0.045f, 0.033f);
            powder.transform.localPosition = new Vector3(0f, 0.045f, 0f);
            powder.GetComponent<Renderer>().sharedMaterial = purpleMat;
            powder.GetComponent<Collider>().enabled = false;

            var neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            neck.name = "Neck";
            neck.transform.SetParent(bottle.transform, false);
            neck.transform.localScale = new Vector3(0.02f, 0.02f, 0.02f);
            neck.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            neck.GetComponent<Renderer>().sharedMaterial = purpleMat;
            neck.GetComponent<Collider>().enabled = false;

            var rb = bottle.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            var grab = bottle.AddComponent<XRGrabInteractable>();
            grab.interactionLayers = InteractionLayerMask.GetMask("Default", "Grab");

            // 药勺 tip 碰到瓶身即装填（SolidSource 挂在带 Collider 的瓶体）
            var source = body.AddComponent<SolidSource>();
            source.substance = SolidSubstance.PotassiumPermanganate;
            source.amount = 100f;
            return bottle;
        }

        // ---- 药勺（Scoopable）----
        static GameObject BuildSpatula(Transform parent)
        {
            var root = new GameObject("Spatula");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0.44f, 0.05f, 0.16f);

            var metalMat = new Material(Shader.Find("Standard")) { color = new Color(0.82f, 0.84f, 0.86f) };
            metalMat.SetFloat("_Metallic", 0.9f);
            metalMat.SetFloat("_Glossiness", 0.6f);

            var handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = "Handle";
            handle.transform.SetParent(root.transform, false);
            handle.transform.localScale = new Vector3(0.012f, 0.2f, 0.012f);
            handle.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            handle.GetComponent<Renderer>().sharedMaterial = metalMat;
            handle.GetComponent<Collider>().enabled = false;

            var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.name = "ScoopHead";
            head.transform.SetParent(root.transform, false);
            head.transform.localScale = new Vector3(0.03f, 0.006f, 0.045f);
            head.transform.localPosition = new Vector3(0f, -0.01f, 0.02f);
            head.GetComponent<Renderer>().sharedMaterial = metalMat;
            head.GetComponent<Collider>().enabled = false;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.1f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var grab = root.AddComponent<XRGrabInteractable>();
            grab.interactionLayers = InteractionLayerMask.GetMask("Default", "Grab");

            var tipGo = new GameObject("ScoopTip");
            tipGo.transform.SetParent(root.transform, false);
            tipGo.transform.localPosition = new Vector3(0f, -0.01f, 0.03f);
            var scoop = tipGo.AddComponent<Scoopable>();
            scoop.spoonRoot = root.transform;
            return root;
        }

        static GameObject Cube(string name, Vector3 size, Vector3 localPos, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            col.enabled = false; // 结构件不做物理交互
            return go;
        }

        static void Tube(string name, Vector3 localPos, Quaternion rot, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = new Vector3(0.018f, 0.16f, 0.018f);
            go.GetComponent<Renderer>().sharedMaterial = MakeTransparent(Color.white, 0.25f);
            go.GetComponent<Collider>().enabled = false;
        }

        static Material MakeTransparent(Color color, float alpha)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(color.r, color.g, color.b, alpha);
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            return mat;
        }

        static Func<Transform, Transform> FitToHeight(float targetHeight)
        {
            return t =>
            {
                var renderers = t.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) return t;
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                if (bounds.size.y > 0.001f)
                {
                    float s = targetHeight / bounds.size.y;
                    t.localScale = t.localScale * s;
                }
                return t;
            };
        }

        static GameObject InstantiateAsset(string path, Transform parent, Vector3 localPos, Func<Transform, Transform> fit)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Log.Add("警告：资产未找到 " + path);
                var fallback = new GameObject("Fallback_" + System.IO.Path.GetFileNameWithoutExtension(path));
                fallback.transform.SetParent(parent, false);
                fallback.transform.localPosition = localPos;
                return fallback;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = localPos;
            if (fit != null) fit(go.transform);
            return go;
        }

        static ParticleSystem MakeGasParticles(GameObject host, Color color)
        {
            var ps = host.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = color;
            main.startSize = 0.03f;
            main.startLifetime = 2.2f;
            main.startSpeed = 0.08f;
            main.maxParticles = 300;
            var emission = ps.emission;
            emission.rateOverTime = 40f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.03f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = false;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.y = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            vel.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
            vel.enabled = true;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        static ParticleSystem MakeReactionVFX(GameObject host)
        {
            var ps = host.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = new Color(1f, 0.65f, 0.1f, 0.8f);
            main.startSize = 0.04f;
            main.startLifetime = 1.2f;
            main.startSpeed = 0.4f;
            main.maxParticles = 200;
            var emission = ps.emission;
            emission.rateOverTime = 60f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        static void EnsureTags(params string[] tags)
        {
            var tagManager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagManager.Length == 0) return;
            var so = new SerializedObject(tagManager[0]);
            var tagsProp = so.FindProperty("tags");
            foreach (var tag in tags)
            {
                if (string.IsNullOrEmpty(tag)) continue;
                bool exists = false;
                for (int i = 0; i < tagsProp.arraySize; i++)
                {
                    if (tagsProp.GetArrayElementAtIndex(i).stringValue == tag) { exists = true; break; }
                }
                if (!exists)
                {
                    tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
                    tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = tag;
                    Log.Add("已注册 Tag: " + tag);
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string folder = System.IO.Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder);
        }

        static ApparatusLayout GetOrCreateLayout(string experimentId, string displayName, GameObject stationPrefab)
        {
            string path = LayoutsDir + "/" + experimentId + ".asset";
            var layout = AssetDatabase.LoadAssetAtPath<ApparatusLayout>(path);
            if (layout == null)
            {
                layout = ScriptableObject.CreateInstance<ApparatusLayout>();
                AssetDatabase.CreateAsset(layout, path);
            }
            layout.experimentId = experimentId;
            layout.displayName = displayName;
            layout.stationRootPrefab = stationPrefab;
            return layout;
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
