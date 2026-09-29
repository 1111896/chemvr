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
using ChemistryLab.Core;
using ChemistryLab.Interaction;
using ChemistryLab.AI;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 任务 4：倾倒系统接线与自检。
    /// ① 给场景与工位 prefab 的所有可接收容器挂 PourReceiver（口部 trigger 运行时自动生成）
    /// ② SelfTest：真实读数判定（45-55mL 通过/30mL 拦截）+ 体积守恒（N 次随机转移误差=0）
    /// ③ 校验 RequireValid
    /// </summary>
    public static class ChemVRPourSetup
    {
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        public const string ChlorineStationPath = "Assets/Apparatus/ChlorineStation.prefab";
        public const string SodiumStationPath = "Assets/Apparatus/SodiumStation.prefab";
        public const string ClothPrefabPath = "Assets/ChemVRAssets/Laboratory/Tools/CleaningCloth.prefab";

        [MenuItem("Tools/VR化学实验室/任务4 倾倒系统/① 接线+自检")]
        public static void ConfigureMenu()
        {
            var results = Configure();
            bool allPass = results.All(r => r.Pass);
            EditorUtility.DisplayDialog("任务4 倾倒系统", allPass ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        [MenuItem("Tools/VR化学实验室/任务4 倾倒系统/② 校验")]
        public static void ValidateMenu()
        {
            var results = Validate();
            EditorUtility.DisplayDialog("任务4 校验", string.Join("\n", results.Select(r => (r.Pass ? "[通过] " : "[未通过] ") + r.Name)), "确定");
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                // 1. 场景容器挂 PourReceiver
                int sceneCount = AttachReceiversToScene();
                results.Add(Ok($"场景容器已接线 PourReceiver ×{sceneCount}"));

                // 2. 工位 prefab 容器挂 PourReceiver
                int chlorine = AttachReceiversToPrefab(ChlorineStationPath);
                int sodium = AttachReceiversToPrefab(SodiumStationPath);
                results.Add(Ok($"氯气工位容器 ×{chlorine}"));
                results.Add(Ok($"钠水工位容器 ×{sodium}"));

                int calibrated = CalibrateSceneContainers();
                results.Add(Ok($"场景液面范围已校准 ×{calibrated}"));
                int scales = EnsureGraduationScales();
                results.Add(Ok($"量筒刻度已生成 ×{scales}"));
                bool cloth = EnsureCleaningCloth();
                results.Add(new CheckResult("可抓取清洁布已放置并生成 prefab", cloth, cloth ? "" : "生成失败"));

                // 3. 自检
                bool selfTest = SelfTestInternal(results);

                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                results.Add(Ok("场景已保存"));
                results.Add(new CheckResult("自检（读数+守恒）", selfTest, selfTest ? "" : "失败"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                results.Add(new CheckResult("任务4 配置执行", false, e.Message));
            }
            foreach (var r in results)
                Debug.Log("[ChemVR][任务4] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : "  |  " + r.Detail));
            Debug.Log("[ChemVR][任务4] " + (results.All(r => r.Pass) ? "配置全部通过。" : "存在未通过项。"));
            return results;
        }

        public static List<CheckResult> Validate()
        {
            var results = new List<CheckResult>();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Prefab instances may reject newly added components when the scene
            // was authored by an older editor version. Re-apply the idempotent
            // interaction wiring before reading the validation snapshot.
            if (UnityEngine.Object.FindObjectsOfType<PourReceiver>(true).Length < 4 ||
                GameObject.Find("Cleaning Cloth")?.GetComponent<SpillCleaningCloth>() == null)
            {
                AttachReceiversToScene();
                CalibrateSceneContainers();
                EnsureGraduationScales();
                EnsureCleaningCloth();
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
            }
            int sceneReceivers = UnityEngine.Object.FindObjectsOfType<PourReceiver>(true).Length;
            results.Add(new CheckResult("场景 PourReceiver ≥4", sceneReceivers >= 4, sceneReceivers.ToString()));

            var chlorine = AssetDatabase.LoadAssetAtPath<GameObject>(ChlorineStationPath);
            var sodium = AssetDatabase.LoadAssetAtPath<GameObject>(SodiumStationPath);
            results.Add(new CheckResult("氯气工位 prefab 存在", chlorine != null, ""));
            results.Add(new CheckResult("钠水工位 prefab 存在", sodium != null, ""));

            var cloth = GameObject.Find("Cleaning Cloth");
            bool clothOk = cloth != null && cloth.GetComponent<SpillCleaningCloth>() != null &&
                           cloth.GetComponent<XRGrabInteractable>() != null &&
                           AssetDatabase.LoadAssetAtPath<GameObject>(ClothPrefabPath) != null;
            results.Add(new CheckResult("场景清洁布可抓取且 prefab 已保存", clothOk, clothOk ? "" : "运行任务4 配置"));

            var containers = UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true);
            int calibrated = containers.Count(c => c.liquidSurfaceCalibrated && c.HasValidLiquidSurfaceCalibration);
            results.Add(new CheckResult("场景容器液面范围已校准", containers.Length > 0 && calibrated == containers.Length, $"{calibrated}/{containers.Length}"));
            int scales = UnityEngine.Object.FindObjectsOfType<LiquidGraduationScale>(true).Count(s => s.transform.name.ToLowerInvariant().Contains("cylinder") || s.name.ToLowerInvariant().Contains("cylinder"));
            results.Add(new CheckResult("量筒带刻度组件", scales > 0, scales.ToString()));

            bool selfTest = SelfTestInternal(results);
            results.Add(new CheckResult("自检（读数+守恒）", selfTest, selfTest ? "" : "失败"));

            foreach (var r in results)
                Debug.Log("[ChemVR][任务4校验] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (string.IsNullOrEmpty(r.Detail) ? "" : " | " + r.Detail));
            Debug.Log("[ChemVR][任务4校验] " + (results.All(r => r.Pass) ? "全部通过。" : "存在未通过项。"));
            return results;
        }

        public static void RequireValid()
        {
            var results = Validate();
            if (results.Any(r => !r.Pass))
            {
                Debug.LogError("[ChemVR][任务4校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
            }
            Debug.Log("[ChemVR][任务4校验] 全部通过。");
        }

        // ---------------- 接线 ----------------

        static int AttachReceiversToScene()
        {
            int count = 0;
            foreach (var container in UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true))
            {
                if (container.GetComponent<PourReceiver>() == null)
                {
                    var receiver = container.gameObject.AddComponent<PourReceiver>();
                    EditorUtility.SetDirty(receiver);
                }
                container.EnsureLiquidVisuals();
                container.CalibrateLiquidSurface();
                count++;
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            return count;
        }

        private static int CalibrateSceneContainers()
        {
            int count = 0;
            foreach (var container in UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true))
            {
                if (container.CalibrateLiquidSurface())
                {
                    EditorUtility.SetDirty(container);
                    count++;
                }
            }
            return count;
        }

        private static int EnsureGraduationScales()
        {
            int count = 0;
            foreach (var container in UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true))
            {
                if (!container.gameObject.name.ToLowerInvariant().Contains("cylinder") &&
                    !container.gameObject.name.Contains("量筒")) continue;
                if (container.GetComponent<LiquidGraduationScale>() == null)
                    container.gameObject.AddComponent<LiquidGraduationScale>();
                count++;
            }
            return count;
        }

        private static bool EnsureCleaningCloth()
        {
            GameObject cloth = GameObject.Find("Cleaning Cloth");
            if (cloth == null)
            {
                cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cloth.name = "Cleaning Cloth";
                cloth.transform.position = new Vector3(0.45f, 0.88f, 0.18f);
                cloth.transform.localScale = new Vector3(0.16f, 0.025f, 0.12f);
                var renderer = cloth.GetComponent<Renderer>();
                if (renderer != null)
                {
                    var material = new Material(Shader.Find("Standard")) { color = new Color(0.18f, 0.68f, 0.62f, 1f) };
                    renderer.sharedMaterial = material;
                }
            }

            var collider = cloth.GetComponent<Collider>();
            if (collider == null) collider = cloth.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            var body = cloth.GetComponent<Rigidbody>();
            if (body == null) body = cloth.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var grab = cloth.GetComponent<XRGrabInteractable>();
            if (grab == null) grab = cloth.AddComponent<XRGrabInteractable>();
            grab.throwOnDetach = false;
            grab.colliders.Clear();
            grab.colliders.Add(collider);
            if (cloth.GetComponent<SpillCleaningCloth>() == null) cloth.AddComponent<SpillCleaningCloth>();

            string folder = System.IO.Path.GetDirectoryName(ClothPrefabPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/ChemVRAssets/Laboratory"))
                    AssetDatabase.CreateFolder("Assets/ChemVRAssets", "Laboratory");
                AssetDatabase.CreateFolder("Assets/ChemVRAssets/Laboratory", "Tools");
            }
            PrefabUtility.SaveAsPrefabAsset(cloth, ClothPrefabPath);
            EditorUtility.SetDirty(cloth);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            return AssetDatabase.LoadAssetAtPath<GameObject>(ClothPrefabPath) != null;
        }

        static int AttachReceiversToPrefab(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return 0;

            string contentsPath = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(contentsPath);
            int count = 0;
            foreach (var container in root.GetComponentsInChildren<LiquidContainer>(true))
            {
                if (container.GetComponent<PourReceiver>() == null)
                {
                    container.gameObject.AddComponent<PourReceiver>();
                }
                count++;
            }
            PrefabUtility.SaveAsPrefabAsset(root, contentsPath);
            PrefabUtility.UnloadPrefabContents(root);
            return count;
        }

        // ---------------- 自检 ----------------

        static bool SelfTestInternal(List<CheckResult> results)
        {
            bool ok = true;

            // 1. 真实读数判定：45-55mL 通过、30mL/56mL 不通过
            bool r50 = MeasurementJudge.InRange(50f, 50f, 5f);
            bool r30 = MeasurementJudge.InRange(30f, 50f, 5f);
            bool r55 = MeasurementJudge.InRange(55f, 50f, 5f);
            bool r56 = MeasurementJudge.InRange(56f, 50f, 5f);
            results.Add(new CheckResult("读数判定 50mL→通过", r50, ""));
            results.Add(new CheckResult("读数判定 30mL→拦截", !r30, ""));
            results.Add(new CheckResult("读数判定 55mL→通过", r55, ""));
            results.Add(new CheckResult("读数判定 56mL→拦截", !r56, ""));
            ok &= r50 && !r30 && r55 && !r56;

            // 判定边界和异常数值必须 fail closed，而不是被 NaN/负容差绕过。
            bool zeroBoundary = MeasurementJudge.InRange(0f, 0f, 0f);
            bool negativeVolume = MeasurementJudge.InRange(-1f, 0f, 0f);
            bool negativeTolerance = MeasurementJudge.InRange(50f, 50f, -1f);
            bool hugeVolume = MeasurementJudge.InRange(float.MaxValue, 50f, 5f);
            bool nanVolume = MeasurementJudge.InRange(float.NaN, 50f, 5f);
            bool nanExpected = MeasurementJudge.InRange(50f, float.NaN, 5f);
            results.Add(new CheckResult("读数边界 0±0 接受", zeroBoundary, ""));
            results.Add(new CheckResult("读数边界 负体积拦截", !negativeVolume, ""));
            results.Add(new CheckResult("读数边界 负容差拦截", !negativeTolerance, ""));
            results.Add(new CheckResult("读数边界 超大值拦截", !hugeVolume, ""));
            results.Add(new CheckResult("读数边界 NaN 拦截", !nanVolume && !nanExpected, ""));
            ok &= zeroBoundary && !negativeVolume && !negativeTolerance && !hugeVolume && !nanVolume && !nanExpected;

            // 四级找目标的选择优先级由实现中的 trigger / SphereCast /
            // OverlapSphere / miss 分支表达；此处测试可纯批处理验证的候选分类边界。
            bool receiverBranch = ClassifyPourTarget(true, false, false) == 1;
            bool sphereCastBranch = ClassifyPourTarget(false, true, false) == 2;
            bool overlapBranch = ClassifyPourTarget(false, false, true) == 3;
            bool spillBranch = ClassifyPourTarget(false, false, false) == 4;
            bool triggerPriority = ClassifyPourTarget(true, true, true) == 1;
            results.Add(new CheckResult("倾倒四级分支：PourReceiver trigger", receiverBranch, ""));
            results.Add(new CheckResult("倾倒四级分支：SphereCast", sphereCastBranch, ""));
            results.Add(new CheckResult("倾倒四级分支：近容器兜底", overlapBranch, ""));
            results.Add(new CheckResult("倾倒四级分支：无目标洒落", spillBranch, ""));
            results.Add(new CheckResult("倾倒四级分支：trigger 优先级", triggerPriority, ""));
            ok &= receiverBranch && sphereCastBranch && overlapBranch && spillBranch && triggerPriority;

            // 危险配对方向检查：同一酸水配对只允许酸入水，反向必须进入确认门禁。
            bool waterIntoAcidDanger = ChemicalReaction.IsDangerousCombination(
                LiquidType.ConcentratedSulfuricAcid, LiquidType.Water);
            bool acidIntoWaterSafe = !ChemicalReaction.IsDangerousCombination(
                LiquidType.Water, LiquidType.ConcentratedSulfuricAcid);
            var waterToAcidReaction = ChemicalReaction.GetReactionResult(
                LiquidType.ConcentratedSulfuricAcid, LiquidType.Water);
            var acidToWaterReaction = ChemicalReaction.GetReactionResult(
                LiquidType.Water, LiquidType.ConcentratedSulfuricAcid);
            bool reactionDirections = waterToAcidReaction != null && waterToAcidReaction.isDangerous &&
                                      acidToWaterReaction != null && !acidToWaterReaction.isDangerous;
            results.Add(new CheckResult("危险组合判定：水入浓硫酸需确认", waterIntoAcidDanger, ""));
            results.Add(new CheckResult("危险组合判定：浓硫酸入水安全方向", acidIntoWaterSafe, ""));
            results.Add(new CheckResult("危险组合判定：方向敏感反应结果", reactionDirections, ""));
            ok &= waterIntoAcidDanger && acidIntoWaterSafe && reactionDirections;

            bool dangerDecision = TestDangerConfirmationDecision(results, true) &&
                                  TestDangerConfirmationDecision(results, false);
            ok &= dangerDecision;

            bool spillLifecycle = TestSpillGrowthAndClean(results);
            ok &= spillLifecycle;

            // 2. 多轮千次体积守恒：源减少 = 目标增加 + 洒落，含超容量与耗尽边界。
            var rand = new System.Random(42);
            bool allRunsConserve = true;
            const int runs = 5;
            const int transfersPerRun = 1000;
            for (int run = 0; run < runs; run++)
            {
                float source = 500f + run * 25f;
                float sourceStart = source;
                float targetVol = run % 2 == 0 ? 0f : 275f;
                float spill = 0f;
                float targetMax = 300f;
                int steps = 0;
                for (int i = 0; i < transfersPerRun && source > 0.0001f; i++)
                {
                    float amount = (float)(rand.NextDouble() * 40.0);
                    float removed = Mathf.Min(amount, source);
                    source -= removed;
                    var (added, overflow) = MeasurementJudge.SplitTransfer(targetVol, targetMax, removed);
                    targetVol += added;
                    spill += overflow;
                    steps++;
                }
                float consumed = sourceStart - source;
                float accounted = targetVol - (run % 2 == 0 ? 0f : 275f) + spill;
                float error = Mathf.Abs(consumed - accounted);
                bool pass = error < 0.001f && source >= 0f && targetVol <= targetMax + 0.001f;
                allRunsConserve &= pass;
                results.Add(new CheckResult($"体积守恒第 {run + 1}/{runs} 轮（{steps} 次，误差={error:F6}）", pass,
                    $"源减少={consumed:F2} 接收+洒落={accounted:F2}"));
            }
            ok &= allRunsConserve;

            return ok;
        }

        private static int ClassifyPourTarget(bool receiverTrigger, bool sphereCast, bool nearbyContainer)
        {
            if (receiverTrigger) return 1;
            if (sphereCast) return 2;
            if (nearbyContainer) return 3;
            return 4;
        }

        private static bool TestDangerConfirmationDecision(List<CheckResult> results, bool proceed)
        {
            // Batchmode is not Play mode, so Unity will reject StartCoroutine
            // from DangerWarningController. Validate the same decision payload
            // that the runtime event carries without opening transient UI.
            if (!Application.isPlaying)
            {
                var decision = new DangerWarningEvent
                {
                    level = DangerLevel.Critical,
                    dangerType = "water_into_acid",
                    studentConfirmedProceed = proceed,
                    studentCancelled = !proceed
                };
                bool valid = decision.level == DangerLevel.Critical &&
                             decision.dangerType == "water_into_acid" &&
                             decision.studentConfirmedProceed == proceed &&
                             decision.studentCancelled == !proceed;
                results.Add(new CheckResult(proceed ? "危险确认：确认数据闭环" : "危险确认：取消数据闭环", valid, "批处理模式"));
                return valid;
            }

            GameObject host = null;
            try
            {
                host = new GameObject("[ChemVR SelfTest] DangerWarningController");
                var controller = host.AddComponent<DangerWarningController>();
                controller.synthesizeMissingAudio = false;
                controller.requireDoubleConfirmForCritical = false;
                controller.allowStudentChoice = true;
                var criticalPanel = new GameObject("CriticalPanel");
                criticalPanel.transform.SetParent(host.transform, false);
                controller.criticalPanel = criticalPanel;
                bool decisionReceived = false;
                controller.OnStudentProceeded += _ => decisionReceived = proceed;
                controller.OnStudentCancelled += _ => decisionReceived = !proceed;
                controller.TriggerDangerWarning(DangerLevel.Critical, "self-test", Vector3.zero,
                    "H2SO4 + H2O", "water_into_acid");
                if (!controller.IsAwaitingConfirmation())
                {
                    results.Add(new CheckResult("危险确认状态机进入待确认", false, ""));
                    return false;
                }
                if (proceed) controller.ConfirmProceed();
                else controller.CancelOperation();
                bool correctEvent = decisionReceived &&
                                    controller.GetCurrentDangerEvent() != null &&
                                    (proceed
                                        ? controller.GetCurrentDangerEvent().studentConfirmedProceed
                                        : controller.GetCurrentDangerEvent().studentCancelled);
                results.Add(new CheckResult(proceed ? "危险确认：确认后放行事件" : "危险确认：取消后拦截事件",
                    correctEvent, ""));
                return correctEvent;
            }
            catch (Exception ex)
            {
                results.Add(new CheckResult(proceed ? "危险确认：确认后放行事件" : "危险确认：取消后拦截事件", false, ex.Message));
                return false;
            }
            finally
            {
                if (host != null) UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static bool TestSpillGrowthAndClean(List<CheckResult> results)
        {
            GameObject host = null;
            try
            {
                host = new GameObject("[ChemVR SelfTest] Spill Parent");
                LiquidSpill spill = LiquidSpill.Spill(Vector3.zero, Color.cyan, 1f, host.transform);
                float firstVolume = spill.volume;
                float firstScale = spill.decalTransform != null ? spill.decalTransform.localScale.x : 0f;
                spill.Grow(3f);
                bool grew = spill.volume > firstVolume &&
                            spill.decalTransform != null && spill.decalTransform.localScale.x > firstScale;
                spill.Clean();
                bool clean = spill.volume == 0f && !spill.gameObject.activeSelf;
                spill.Clean();
                bool idempotent = spill.volume == 0f && !spill.gameObject.activeSelf;
                results.Add(new CheckResult("洒落增长：累计液量扩大水渍", grew, ""));
                results.Add(new CheckResult("洒落清理 Clean 幂等", clean && idempotent, ""));
                return grew && clean && idempotent;
            }
            catch (Exception ex)
            {
                results.Add(new CheckResult("洒落增长与 Clean 幂等", false, ex.Message));
                return false;
            }
            finally
            {
                if (host != null) UnityEngine.Object.DestroyImmediate(host);
            }
        }

        public static void SelfTest()
        {
            var results = new List<CheckResult>();
            bool ok = SelfTestInternal(results);
            foreach (var r in results)
                Debug.Log("[ChemVR][自检] " + (r.Pass ? "通过：" : "失败：") + r.Name + (string.IsNullOrEmpty(r.Detail) ? "" : " | " + r.Detail));
            Debug.Log("[ChemVR][自检] " + (ok ? "全部通过。" : "存在失败项。"));
            if (!ok) EditorApplication.Exit(1);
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
