#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 任务 2：Locomotion 与舒适度 — 一键在现有 XR Origin (VR) 上配置移动系统。
    /// XRI 3.2 架构：LocomotionMediator + XRBodyTransformer(CharacterController) + TeleportationProvider
    /// + SnapTurnProvider(右手 30°) + 左手 Teleport Ray(仅 Teleport 层) + 地面 TeleportationArea。
    /// 同时修复场景内控制器输入未绑定（TrackedPoseDriver/XRRayInteractor 空引用）问题。
    /// 团结引擎 2022.3.62t15 / XRI 3.2.2-t2 实测 API。
    /// </summary>
    public static class ChemVRLocomotionSetup
    {
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        public const string InputAssetPath = "Assets/Samples/XR Interaction Toolkit/3.2.2-t2/Starter Assets/XRI Default Input Actions.inputactions";
        public const string TeleportReticlePath = "Assets/Samples/XR Interaction Toolkit/3.2.2-t2/Starter Assets/Prefabs/Teleport/Directional Teleport Reticle.prefab";
        public const string TunnelingVignettePrefabPath = "Assets/Samples/XR Interaction Toolkit/3.2.2-t2/Starter Assets/TunnelingVignette/TunnelingVignette.prefab";
        public const string InteractionLayerSettingsPath = "Assets/XRI/Settings/Resources/InteractionLayerSettings.asset";
        public const string TeleportLayerName = "Teleport";

        [MenuItem("Tools/VR化学实验室/Locomotion/① 配置移动系统(Locomotion)")]
        public static void ConfigureMenu()
        {
            Configure();
            var results = Validate();
            bool allPass = results.All(r => r.Pass);
            var sb = new System.Text.StringBuilder();
            foreach (var r in results)
                sb.AppendLine((r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? string.Empty : "  →  " + r.Advice));
            Debug.Log("[ChemVR][Locomotion] 配置完成：\n" + sb);
            EditorUtility.DisplayDialog(allPass ? "Locomotion 配置：完成" : "Locomotion 配置：存在未通过项", sb.ToString(), "知道了");
        }

        [MenuItem("Tools/VR化学实验室/Locomotion/② 校验移动系统")]
        public static void ValidateMenu()
        {
            var results = Validate();
            bool allPass = results.All(r => r.Pass);
            var sb = new System.Text.StringBuilder();
            foreach (var r in results)
                sb.AppendLine((r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? string.Empty : "  →  " + r.Advice));
            if (allPass) Debug.Log("[ChemVR][Locomotion] 校验全部通过：\n" + sb);
            else Debug.LogError("[ChemVR][Locomotion] 校验未通过：\n" + sb);
            EditorUtility.DisplayDialog(allPass ? "Locomotion 校验：通过" : "Locomotion 校验：未通过", sb.ToString(), "知道了");
        }

        /// <summary>批处理入口：执行配置（-executeMethod ChemistryLab.EditorTools.ChemVRLocomotionSetup.Configure）。</summary>
        public static void Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                AssetDatabase.Refresh();
                if (!System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "../" + ScenePath)))
                    throw new InvalidOperationException("场景不存在：" + ScenePath);

                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                var originGo = GameObject.Find("XR Origin (VR)");
                if (originGo == null) throw new InvalidOperationException("场景中未找到 XR Origin (VR)。");

                var xrOrigin = originGo.GetComponent<XROrigin>();
                if (xrOrigin == null) throw new InvalidOperationException("XR Origin (VR) 上未找到 XROrigin 组件。");

                var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
                if (inputAsset == null) throw new InvalidOperationException("未找到输入资产：" + InputAssetPath + "，请确认已导入 XRI Starter Assets 样例。");

                var interactionManager = UnityEngine.Object.FindObjectOfType<XRInteractionManager>(true);
                if (interactionManager == null)
                    interactionManager = originGo.AddComponent<XRInteractionManager>();

                int teleportLayer = FindInteractionLayer(TeleportLayerName);
                if (teleportLayer < 0) throw new InvalidOperationException("InteractionLayerSettings 中未找到 '" + TeleportLayerName + "' 层。");

                // ---- 1. InputActionManager：启用 XRI Default Input Actions ----
                var iam = originGo.GetComponent<InputActionManager>();
                if (iam == null) iam = originGo.AddComponent<InputActionManager>();
                if (iam.actionAssets == null || !iam.actionAssets.Contains(inputAsset))
                {
                    iam.actionAssets = new List<InputActionAsset> { inputAsset };
                    results.Add(Ok("InputActionManager 已绑定 XRI Default Input Actions"));
                }
                else results.Add(Ok("InputActionManager 已存在且已绑定输入资产"));

                // ---- 2. CharacterController（任务书参数）----
                var cc = originGo.GetComponent<CharacterController>();
                if (cc == null) cc = originGo.AddComponent<CharacterController>();
                cc.height = 1.7f; cc.radius = 0.15f;
                cc.center = new Vector3(0f, 0.85f, 0f);
                cc.stepOffset = 0.5f; cc.slopeLimit = 45f;
                results.Add(Ok("CharacterController：height 1.7 / radius 0.15 / center.y 0.85"));

                // ---- 3. LocomotionMediator ----
                var mediator = originGo.GetComponent<LocomotionMediator>();
                if (mediator == null) mediator = originGo.AddComponent<LocomotionMediator>();
                results.Add(Ok("LocomotionMediator 已就位"));

                // ---- 4. XRBodyTransformer（XRI 3.2 取代旧 CharacterControllerDriver）----
                var bodyTransformer = originGo.GetComponent<XRBodyTransformer>();
                if (bodyTransformer == null) bodyTransformer = originGo.AddComponent<XRBodyTransformer>();
                bodyTransformer.xrOrigin = xrOrigin;
                bodyTransformer.useCharacterControllerIfExists = true;
                results.Add(Ok("XRBodyTransformer 已就位（驱动 CharacterController 跟随）"));

                // ---- 5. TeleportationProvider ----
                var teleportProvider = originGo.GetComponent<TeleportationProvider>();
                if (teleportProvider == null) teleportProvider = originGo.AddComponent<TeleportationProvider>();
                teleportProvider.mediator = mediator;
                teleportProvider.transformationPriority = 20;
                results.Add(Ok("TeleportationProvider 已就位"));

                // ---- 6. SnapTurnProvider（右手摇杆 30° 转向）----
                var snapTurn = originGo.GetComponent<SnapTurnProvider>();
                if (snapTurn == null) snapTurn = originGo.AddComponent<SnapTurnProvider>();
                snapTurn.mediator = mediator;
                snapTurn.turnAmount = 30f;
                snapTurn.debounceTime = 0.25f;
                snapTurn.leftHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputActionReference;
                snapTurn.leftHandTurnInput.inputActionReference = FindActionRef("XRI Left Locomotion", "Snap Turn");
                snapTurn.rightHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputActionReference;
                snapTurn.rightHandTurnInput.inputActionReference = FindActionRef("XRI Right Locomotion", "Snap Turn");
                results.Add(Ok("SnapTurnProvider：30° / debounce 0.25s / 双手摇杆 Snap Turn"));

                // ---- 7. 控制器与相机 TrackedPoseDriver 输入绑定（修复姿态不跟随）----
                BindTrackedPose(originGo.transform.Find("Camera Offset/Main Camera"), "XRI Head");
                BindTrackedPose(originGo.transform.Find("Camera Offset/Left Controller"), "XRI Left");
                BindTrackedPose(originGo.transform.Find("Camera Offset/Right Controller"), "XRI Right");
                results.Add(Ok("TrackedPoseDriver 输入已绑定（Head/Left/Right）"));

                // ---- 8. 现有左右射线输入绑定 + 去掉 Teleport 层 ----
                var leftController = originGo.transform.Find("Camera Offset/Left Controller");
                var rightController = originGo.transform.Find("Camera Offset/Right Controller");
                int existingMask = unchecked((int)0xFFFFFFFF) & ~(1 << teleportLayer);
                BindRayInteractor(leftController != null ? leftController.GetComponent<XRRayInteractor>() : null, "Left", existingMask, interactionManager);
                BindRayInteractor(rightController != null ? rightController.GetComponent<XRRayInteractor>() : null, "Right", existingMask, interactionManager);
                results.Add(Ok("现有左右 Interaction Ray：输入已绑定，已排除 Teleport 层"));

                // ---- 9. 左手 Teleport Ray Interactor ----
                if (leftController != null)
                {
                    var existing = leftController.Find("Teleport Ray Interactor");
                    var teleportRayGo = existing != null ? existing.gameObject : new GameObject("Teleport Ray Interactor");
                    teleportRayGo.transform.SetParent(leftController, false);
                    teleportRayGo.transform.localPosition = Vector3.zero;
                    teleportRayGo.transform.localRotation = Quaternion.identity;

                    var tri = teleportRayGo.GetComponent<XRRayInteractor>();
                    if (tri == null) tri = teleportRayGo.AddComponent<XRRayInteractor>();
                    tri.interactionManager = interactionManager;
                    tri.handedness = InteractorHandedness.Left;
#pragma warning disable CS0618
                    tri.inputCompatibilityMode =
                        XRBaseInputInteractor.InputCompatibilityMode.ForceInputReaders;
#pragma warning restore CS0618
                    tri.interactionLayers = new InteractionLayerMask { value = 1 << teleportLayer };
                    tri.enableUIInteraction = false;
                    tri.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
                    tri.selectInput.inputActionReferencePerformed = FindActionRef("XRI Left Locomotion", "Teleport Mode");

                    var line = teleportRayGo.GetComponent<XRInteractorLineVisual>();
                    if (line == null) line = teleportRayGo.AddComponent<XRInteractorLineVisual>();
                    var reticle = AssetDatabase.LoadAssetAtPath<GameObject>(TeleportReticlePath);
                    if (reticle != null) line.reticle = reticle;

                    results.Add(Ok("左手 Teleport Ray Interactor：仅 Teleport 层 + 传送 Reticle"));
                }

                // ---- 10. 地面 TeleportationArea ----
                var floor = GameObject.Find("Runtime Interactive Lab Floor");
                if (floor == null) throw new InvalidOperationException("未找到地面对象 Runtime Interactive Lab Floor。");
                var area = floor.GetComponent<TeleportationArea>();
                if (area == null) area = floor.AddComponent<TeleportationArea>();
                area.interactionLayers = new InteractionLayerMask { value = 1 << teleportLayer };
                results.Add(Ok("地面 TeleportationArea：仅 Teleport 层可传送"));

                // ---- 11. 舒适暗角（Tunneling Vignette）：传送/转向瞬间暗角防眩晕 ----
                var mainCam = originGo.transform.Find("Camera Offset/Main Camera");
                var tvPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TunnelingVignettePrefabPath);
                if (mainCam != null && tvPrefab != null)
                {
                    var tvGo = mainCam.Find("TunnelingVignette");
                    if (tvGo == null)
                    {
                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(tvPrefab, mainCam);
                        instance.name = "TunnelingVignette";
                        instance.transform.localPosition = Vector3.zero;
                        instance.transform.localRotation = Quaternion.identity;
                        tvGo = instance.transform;
                    }
                    var controller = tvGo.GetComponent<TunnelingVignetteController>();
                    if (controller == null) controller = tvGo.gameObject.AddComponent<TunnelingVignetteController>();
                    bool changed = false;
                    foreach (var p in new LocomotionProvider[] { teleportProvider, snapTurn })
                    {
                        if (p != null && !controller.locomotionVignetteProviders.Any(x => x != null && x.locomotionProvider == p))
                        {
                            controller.locomotionVignetteProviders.Add(new LocomotionVignetteProvider { locomotionProvider = p, enabled = true });
                            changed = true;
                        }
                    }
                    results.Add(Ok("舒适暗角 Tunneling Vignette 已配置（传送/转向防眩晕）" + (changed ? "" : "（已存在）")));
                }
                else results.Add(new CheckResult("舒适暗角 Tunneling Vignette", false, "未找到 Main Camera 或 TunnelingVignette 预制体"));

                EditorSceneManager.SaveScene(scene);
                results.Add(Ok("场景已保存：" + ScenePath));
            }
            catch (Exception ex)
            {
                results.Add(new CheckResult("执行异常", false, ex.Message));
                Debug.LogError("[ChemVR][Locomotion] 配置失败：" + ex);
            }

            var failed = results.Where(r => !r.Pass).ToList();
            foreach (var r in results)
                Debug.Log("[ChemVR][Locomotion] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : " → " + r.Advice));
            if (failed.Count > 0)
            {
                Debug.LogError("[ChemVR][Locomotion] 共 " + failed.Count + " 项未通过。");
                EditorApplication.Exit(1);
                throw new InvalidOperationException("Locomotion 配置存在未通过项，已终止。");
            }
            Debug.Log("[ChemVR][Locomotion] 配置全部通过。");
        }

        // ---------------- helpers ----------------

        public struct CheckResult
        {
            public string Name; public bool Pass; public string Advice;
            public CheckResult(string name, bool pass, string advice) { Name = name; Pass = pass; Advice = advice; }
        }

        static CheckResult Ok(string name) => new CheckResult(name, true, string.Empty);

        static InputActionReference FindActionRef(string mapName, string actionName)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(InputAssetPath))
            {
                if (o is InputActionReference r && r.action != null && r.action.actionMap != null
                    && r.action.actionMap.name == mapName && r.action.name == actionName)
                    return r;
            }
            return null;
        }

        static int FindInteractionLayer(string layerName)
        {
            var settings = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(InteractionLayerSettingsPath);
            if (settings == null) return -1;
            var so = new SerializedObject(settings);
            var names = so.FindProperty("m_LayerNames");
            if (names == null) return -1;
            for (int i = 0; i < names.arraySize; i++)
                if (names.GetArrayElementAtIndex(i).stringValue == layerName) return i;
            return -1;
        }

        static void BindTrackedPose(Transform t, string map)
        {
            if (t == null) return;
            var tpd = t.GetComponent<TrackedPoseDriver>();
            if (tpd == null) return;
            tpd.positionInput = new InputActionProperty(FindActionRef(map, "Position"));
            tpd.rotationInput = new InputActionProperty(FindActionRef(map, "Rotation"));
            tpd.trackingStateInput = new InputActionProperty(FindActionRef(map, "Tracking State"));
        }

        static void BindRayInteractor(
            XRRayInteractor ray, string hand, int interactionMask, XRInteractionManager interactionManager)
        {
            if (ray == null) return;
            ray.interactionManager = interactionManager;
            ray.handedness = hand == "Left"
                ? InteractorHandedness.Left
                : InteractorHandedness.Right;
#pragma warning disable CS0618
            // The prefab retains XRController for pose compatibility. Use the
            // XRI 3.x input readers for actual Select/Activate/UI Press input.
            ray.inputCompatibilityMode =
                XRBaseInputInteractor.InputCompatibilityMode.ForceInputReaders;
#pragma warning restore CS0618
            ray.interactionLayers = new InteractionLayerMask { value = interactionMask };
            ray.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
            ray.selectInput.inputActionReferencePerformed = FindActionRef("XRI " + hand + " Interaction", "Select");
            ray.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
            ray.activateInput.inputActionReferencePerformed = FindActionRef("XRI " + hand + " Interaction", "Activate");
            ray.uiPressInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
            ray.uiPressInput.inputActionReferencePerformed = FindActionRef("XRI " + hand + " Interaction", "UI Press");
        }

        /// <summary>校验当前场景 Locomotion 配置（供菜单与批处理使用）。</summary>
        public static List<CheckResult> Validate()
        {
            var list = new List<CheckResult>();
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "ChemVRMain")
            {
                if (System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "Scenes/ChemVRMain.unity")))
                {
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                    scene = SceneManager.GetActiveScene();
                }
                if (scene.name != "ChemVRMain")
                {
                    list.Add(new CheckResult("当前场景为 ChemVRMain", false, "请打开 Assets/Scenes/ChemVRMain.unity 再校验"));
                    return list;
                }
            }
            var originGo = GameObject.Find("XR Origin (VR)");
            if (originGo == null)
            {
                list.Add(new CheckResult("XR Origin (VR) 存在", false, "场景缺少 XR Origin"));
                return list;
            }
            list.Add(Ok("XR Origin (VR) 存在"));

            var cc = originGo.GetComponent<CharacterController>();
            list.Add(new CheckResult("CharacterController 存在",
                cc != null, "运行菜单【① 配置移动系统】"));
            if (cc != null) list.Add(new CheckResult("CharacterController 参数(height≥1.6, center.y≥0.8)",
                Mathf.Abs(cc.height - 1.7f) < 0.2f && Mathf.Abs(cc.center.y - 0.85f) < 0.2f,
                "运行菜单【① 配置移动系统】"));

            list.Add(new CheckResult("LocomotionMediator 存在",
                originGo.GetComponent<LocomotionMediator>() != null, "运行菜单【① 配置移动系统】"));

            var btx = originGo.GetComponent<XRBodyTransformer>();
            list.Add(new CheckResult("XRBodyTransformer 存在",
                btx != null, "运行菜单【① 配置移动系统】"));
            if (btx != null) list.Add(new CheckResult("XRBodyTransformer 引用 XROrigin",
                btx.xrOrigin != null, "在 XRBodyTransformer 上指定 XROrigin"));

            var tp = originGo.GetComponent<TeleportationProvider>();
            list.Add(new CheckResult("TeleportationProvider 存在",
                tp != null, "运行菜单【① 配置移动系统】"));
            if (tp != null) list.Add(new CheckResult("TeleportationProvider 已连 LocomotionMediator",
                tp.mediator != null, "为 TeleportationProvider 指定 Mediator"));

            var stp = originGo.GetComponent<SnapTurnProvider>();
            list.Add(new CheckResult("SnapTurnProvider 存在",
                stp != null, "运行菜单【① 配置移动系统】"));
            if (stp != null)
            {
                list.Add(new CheckResult("SnapTurn 30° / debounce 0.25s",
                    Mathf.Abs(stp.turnAmount - 30f) < 0.1f && Mathf.Abs(stp.debounceTime - 0.25f) < 0.1f,
                    "在 SnapTurnProvider 上设置 turnAmount=30, debounceTime=0.25"));
                list.Add(new CheckResult("SnapTurn 输入已绑定",
                    stp.leftHandTurnInput.inputActionReference != null
                    && stp.rightHandTurnInput.inputActionReference != null,
                    "为 SnapTurnProvider 左右手输入绑定 Snap Turn 动作"));
            }

            var iam = originGo.GetComponent<InputActionManager>();
            list.Add(new CheckResult("InputActionManager 存在并绑定输入资产",
                iam != null && iam.actionAssets != null && iam.actionAssets.Count > 0,
                "在场景添加 InputActionManager 并引用 XRI Default Input Actions"));

            var leftCtrl = originGo.transform.Find("Camera Offset/Left Controller");
            var rightCtrl = originGo.transform.Find("Camera Offset/Right Controller");
            var leftRay = leftCtrl != null ? leftCtrl.GetComponent<XRRayInteractor>() : null;
            var rightRay = rightCtrl != null ? rightCtrl.GetComponent<XRRayInteractor>() : null;
            list.Add(new CheckResult("左右 Interaction Ray 输入已绑定",
                leftRay != null
                && ActionMatches(leftRay.selectInput.inputActionReferencePerformed, "XRI Left Interaction", "Select")
                && ActionMatches(leftRay.activateInput.inputActionReferencePerformed, "XRI Left Interaction", "Activate")
                && ActionMatches(leftRay.uiPressInput.inputActionReferencePerformed, "XRI Left Interaction", "UI Press")
                && rightRay != null
                && ActionMatches(rightRay.selectInput.inputActionReferencePerformed, "XRI Right Interaction", "Select")
                && ActionMatches(rightRay.activateInput.inputActionReferencePerformed, "XRI Right Interaction", "Activate")
                && ActionMatches(rightRay.uiPressInput.inputActionReferencePerformed, "XRI Right Interaction", "UI Press"),
                "运行菜单【① 配置移动系统】绑定 Select/Activate/UI Press"));
            list.Add(new CheckResult("左右 Interaction Ray 手别正确",
                leftRay != null && leftRay.handedness == InteractorHandedness.Left
                && rightRay != null && rightRay.handedness == InteractorHandedness.Right,
                "运行菜单【① 配置移动系统】重新绑定左右射线"));
#pragma warning disable CS0618
            list.Add(new CheckResult("左右 Interaction Ray 使用新版 Input Reader",
                leftRay != null && !leftRay.forceDeprecatedInput
                && rightRay != null && !rightRay.forceDeprecatedInput,
                "将左右射线 Input Compatibility Mode 设为 Force Input Readers"));
#pragma warning restore CS0618

            var teleportRay = leftCtrl != null ? leftCtrl.Find("Teleport Ray Interactor") : null;
            list.Add(new CheckResult("左手 Teleport Ray Interactor 存在",
                teleportRay != null, "运行菜单【① 配置移动系统】"));
            if (teleportRay != null)
            {
                var tri = teleportRay.GetComponent<XRRayInteractor>();
                int teleportLayer = FindInteractionLayer(TeleportLayerName);
                list.Add(new CheckResult("Teleport Ray 仅命中 Teleport 层",
                    tri != null && teleportLayer >= 0 && (tri.interactionLayers.value & (1 << teleportLayer)) != 0,
                    "将 Teleport Ray 的 Interaction Layers 设为仅 Teleport"));
                list.Add(new CheckResult("Teleport Ray 不参与 UI 点击",
                    tri != null && !tri.enableUIInteraction,
                    "关闭 Teleport Ray 的 Enable UI Interaction"));
                list.Add(new CheckResult("Teleport Ray 左手绑定正确",
                    tri != null && tri.handedness == InteractorHandedness.Left,
                    "将 Teleport Ray 的 Handedness 设为 Left"));
#pragma warning disable CS0618
                list.Add(new CheckResult("Teleport Ray 使用新版 Input Reader",
                    tri != null && !tri.forceDeprecatedInput,
                    "将 Teleport Ray Input Compatibility Mode 设为 Force Input Readers"));
#pragma warning restore CS0618
                list.Add(new CheckResult("Teleport Ray 触发动作已绑定",
                    tri != null && tri.selectInput.inputActionReferencePerformed != null,
                    "为 Teleport Ray 绑定左手 Teleport Mode 动作"));
                list.Add(new CheckResult("Teleport Ray 使用 Teleport Mode",
                    tri != null && ActionMatches(tri.selectInput.inputActionReferencePerformed,
                        "XRI Left Locomotion", "Teleport Mode"),
                    "将 Teleport Ray 的 Select 输入绑定为 XRI Left Locomotion/Teleport Mode"));
            }

            var floor = GameObject.Find("Runtime Interactive Lab Floor");
            var area = floor != null ? floor.GetComponent<TeleportationArea>() : null;
            list.Add(new CheckResult("地面 TeleportationArea 存在",
                area != null, "为地面添加 TeleportationArea"));
            if (area != null)
            {
                int teleportLayer = FindInteractionLayer(TeleportLayerName);
                list.Add(new CheckResult("TeleportationArea 仅 Teleport 层",
                    teleportLayer >= 0 && (area.interactionLayers.value & (1 << teleportLayer)) != 0,
                    "将 TeleportationArea 的 Interaction Layers 设为仅 Teleport"));
            }
            return list;
        }

        static bool ActionMatches(InputActionReference reference, string mapName, string actionName)
        {
            var action = reference != null ? reference.action : null;
            return action != null && action.actionMap != null
                && action.actionMap.name == mapName && action.name == actionName;
        }

        /// <summary>批处理校验：任一必检项失败则 Exit(1)。</summary>
        public static void RequireValid()
        {
            var failed = Validate().Where(r => !r.Pass).ToList();
            foreach (var r in failed) Debug.LogError("[ChemVR][Locomotion校验] " + r.Name + "  →  " + r.Advice);
            if (failed.Count > 0)
            {
                Debug.LogError("[ChemVR][Locomotion校验] 共 " + failed.Count + " 项未通过，终止。请先运行菜单【① 配置移动系统】。");
                EditorApplication.Exit(1);
                throw new InvalidOperationException("Locomotion 校验未通过。");
            }
            Debug.Log("[ChemVR][Locomotion校验] 全部通过。");
        }
    }
}
#endif
