using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.XR;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;
using ChemistryLab.Interaction;
using TMPro;
using ChemistryLab.Core;

using TPD = UnityEngine.InputSystem.XR.TrackedPoseDriver;

namespace ChemistryLab.Editor
{
    public static class VRSceneAutoSetup
    {
        private const string MENU_PATH = "Tools/VR化学实验室/";

        [MenuItem(MENU_PATH + "1. 一键配置VR场景 (Full VR Setup)")]
        public static void FullVRSetup()
        {
            int step = 0;
            int total = 7;

            SetupXROrigin(ref step, total);
            SetupEventSystem(ref step, total);
            SetupInteractionManager(ref step, total);
            SetupLabManager(ref step, total);
            SetupVRUI(ref step, total);
            ConfigureCamera(ref step, total);
            SetupPhysicsMaterials(ref step, total);

            Debug.Log($"<color=cyan><b>═══════════════════════════════════════</b></color>");
            Debug.Log($"<color=green><b>✔ VR场景配置全部完成！({total}/{total})</b></color>");
            Debug.Log($"<color=cyan><b>═══════════════════════════════════════</b></color>");
            Debug.Log($"<color=yellow>提示：请保存场景 (Ctrl+S) 并检查各对象引用是否正确。</color>");
        }

        [MenuItem(MENU_PATH + "2. 添加XR Origin")]
        public static void SetupXROriginMenuItem()
        {
            int step = 0;
            SetupXROrigin(ref step, 1);
        }

        private static void SetupXROrigin(ref int step, int total)
        {
            step++;
            Debug.Log($"<color=cyan>[{step}/{total}] 配置 XR Origin...</color>");

            GameObject existingOrigin = GameObject.Find("XR Origin (VR)");
            if (existingOrigin == null) existingOrigin = GameObject.Find("XROrigin");
            if (existingOrigin == null) existingOrigin = GameObject.Find("XR Origin");

            GameObject xrOriginObj = existingOrigin;
            XROrigin xrOrigin = xrOriginObj != null ? xrOriginObj.GetComponent<XROrigin>() : null;
            if (xrOrigin == null)
            {
                if (xrOriginObj == null)
                {
                    xrOriginObj = new GameObject("XR Origin (VR)");
                }
                xrOrigin = xrOriginObj.AddComponent<XROrigin>();
            }
            else
            {
                Debug.Log($"  ✔ XR Origin 已存在，继续补齐缺失配置: {xrOriginObj.name}");
            }

            GameObject cameraOffset = xrOrigin.CameraFloorOffsetObject != null
                ? xrOrigin.CameraFloorOffsetObject
                : FindChild(xrOriginObj.transform, "Camera Offset");
            if (cameraOffset == null)
            {
                cameraOffset = new GameObject("Camera Offset");
                cameraOffset.transform.SetParent(xrOriginObj.transform, false);
            }
            cameraOffset.transform.localPosition = Vector3.zero;
            cameraOffset.transform.localRotation = Quaternion.identity;

            GameObject mainCamera = GameObject.Find("Main Camera");
            GameObject cameraForOrigin = mainCamera;
            if (mainCamera != null)
            {
                mainCamera.transform.SetParent(cameraOffset.transform);
                mainCamera.transform.localPosition = new Vector3(0f, 1.36144f, 0f);
                mainCamera.transform.localRotation = Quaternion.identity;

                Camera cam = mainCamera.GetComponent<Camera>();
                if (cam != null)
                {
                    cam.stereoTargetEye = StereoTargetEyeMask.Both;
                    Debug.Log("  ✔ Main Camera 已设置为立体渲染");
                }

                TPD trackedPose = mainCamera.GetComponent<TPD>();
                if (trackedPose == null)
                {
                    mainCamera.AddComponent<TPD>();
                    Debug.Log("  ✔ 已添加 TrackedPoseDriver 到 Main Camera");
                }
            }
            else
            {
                GameObject vrCamera = new GameObject("Main Camera");
                vrCamera.transform.SetParent(cameraOffset.transform, false);
                vrCamera.transform.localPosition = new Vector3(0f, 1.36144f, 0f);
                cameraForOrigin = vrCamera;

                Camera cam = vrCamera.AddComponent<Camera>();
                cam.stereoTargetEye = StereoTargetEyeMask.Both;

                vrCamera.AddComponent<TPD>();
                vrCamera.AddComponent<AudioListener>();

                Debug.Log("  ✔ 已创建新的 VR Main Camera");
            }

            if (cameraForOrigin != null)
            {
                xrOrigin.Camera = cameraForOrigin.GetComponent<Camera>();
                Debug.Log("  ✔ XROrigin.Camera 已绑定到 Main Camera");
            }

            CreateVRController("Left Controller", cameraOffset.transform, XRNode.LeftHand, new Vector3(-0.2f, 1.0f, 0.4f));
            CreateVRController("Right Controller", cameraOffset.transform, XRNode.RightHand, new Vector3(0.2f, 1.0f, 0.4f));

            xrOrigin.CameraFloorOffsetObject = cameraOffset;
            xrOrigin.Origin = xrOriginObj;

            Debug.Log("  <color=green>✔ XR Origin 配置完成</color>");
        }

        private static void CreateVRController(string name, Transform parent, XRNode xrNode, Vector3 localPos)
        {
            GameObject controllerObj = FindChild(parent, name);
            if (controllerObj == null)
            {
                controllerObj = new GameObject(name);
                controllerObj.transform.SetParent(parent, false);
            }
            controllerObj.transform.localPosition = localPos;

            // Controller input is supplied by the scene's XR Origin. Avoid
            // adding deprecated controller components during auto-setup.

            if (controllerObj.GetComponent<TPD>() == null)
                controllerObj.AddComponent<TPD>();

            XRRayInteractor rayInteractor = controllerObj.GetComponent<XRRayInteractor>();
            if (rayInteractor == null)
                rayInteractor = controllerObj.AddComponent<XRRayInteractor>();
            rayInteractor.enableUIInteraction = true;

            if (controllerObj.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals.XRInteractorLineVisual>() == null)
                controllerObj.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals.XRInteractorLineVisual>();
            LineRenderer lineRenderer = controllerObj.GetComponent<LineRenderer>();
            if (lineRenderer != null)
            {
                lineRenderer.startWidth = 0.005f;
                lineRenderer.endWidth = 0.005f;
            }

            UnityEngine.Rendering.SortingGroup sortingGroup = controllerObj.GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (sortingGroup == null)
                sortingGroup = controllerObj.AddComponent<UnityEngine.Rendering.SortingGroup>();
            sortingGroup.sortingOrder = 30005;

            Debug.Log($"  ✔ 已配置 {name} ({xrNode})");
        }

        private static GameObject FindChild(Transform parent, string childName)
        {
            if (parent == null) return null;
            Transform child = parent.Find(childName);
            return child != null ? child.gameObject : null;
        }

        [MenuItem(MENU_PATH + "3. 添加EventSystem")]
        public static void SetupEventSystemMenuItem()
        {
            int step = 0;
            SetupEventSystem(ref step, 1);
        }

        private static void SetupEventSystem(ref int step, int total)
        {
            step++;
            Debug.Log($"<color=cyan>[{step}/{total}] 配置 EventSystem...</color>");

            UnityEngine.EventSystems.EventSystem existingES = UnityEngine.Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
            if (existingES != null)
            {
                if (existingES.GetComponent<XRUIInputModule>() == null)
                {
                    existingES.gameObject.AddComponent<XRUIInputModule>();
                    Debug.Log("  ✔ 已添加 XRUIInputModule");
                }

                StandaloneInputModule desktopModule = existingES.GetComponent<StandaloneInputModule>();
                if (desktopModule != null)
                    desktopModule.enabled = false;
#if ENABLE_INPUT_SYSTEM
                var desktopInputModule = existingES.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                if (desktopInputModule != null)
                    desktopInputModule.enabled = false;
#endif

                Debug.Log($"  ✔ EventSystem 已存在");
                return;
            }

            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemObj.AddComponent<XRUIInputModule>();

            Debug.Log("  <color=green>✔ EventSystem 已创建</color>");
        }

        [MenuItem(MENU_PATH + "4. 添加XR Interaction Manager")]
        public static void SetupInteractionManagerMenuItem()
        {
            int step = 0;
            SetupInteractionManager(ref step, 1);
        }

        private static void SetupInteractionManager(ref int step, int total)
        {
            step++;
            Debug.Log($"<color=cyan>[{step}/{total}] 配置 XR Interaction Manager...</color>");

            XRInteractionManager existingManager = UnityEngine.Object.FindObjectOfType<XRInteractionManager>();
            if (existingManager != null)
            {
                Debug.Log($"  ✔ XR Interaction Manager 已存在");
                return;
            }

            GameObject managerObj = new GameObject("XR Interaction Manager");
            managerObj.AddComponent<XRInteractionManager>();

            Debug.Log("  <color=green>✔ XR Interaction Manager 已创建</color>");
        }

        [MenuItem(MENU_PATH + "5. 配置LabManager")]
        public static void SetupLabManagerMenuItem()
        {
            int step = 0;
            SetupLabManager(ref step, 1);
        }

        private static void SetupLabManager(ref int step, int total)
        {
            step++;
            Debug.Log($"<color=cyan>[{step}/{total}] 配置 LabManager...</color>");

            GameObject labManager = GameObject.Find("LabManager");
            if (labManager == null)
            {
                labManager = new GameObject("LabManager");
                Debug.Log("  ✔ 已创建 LabManager");
            }

            if (labManager.GetComponent<ChemistryLab.Visualizer>() == null)
            {
                labManager.AddComponent<ChemistryLab.Visualizer>();
                Debug.Log("  ✔ 已添加 Visualizer");
            }

            System.Type presentationType = System.Type.GetType("ChemistryLab.UI.VRLabPresentationController, Assembly-CSharp");
            if (presentationType != null && labManager.GetComponent(presentationType) == null)
            {
                labManager.AddComponent(presentationType);
                Debug.Log("  ✔ 已添加 VRLabPresentationController");
            }

            System.Type showcaseType = System.Type.GetType("ChemistryLab.UI.VRShowcaseDirector, Assembly-CSharp");
            if (showcaseType != null && labManager.GetComponent(showcaseType) == null)
            {
                labManager.AddComponent(showcaseType);
                Debug.Log("  ✔ 已添加 VRShowcaseDirector（F8 一键演示）");
            }

            System.Type focusType = System.Type.GetType("ChemistryLab.UI.VRStepFocusDirector, Assembly-CSharp");
            if (focusType != null && labManager.GetComponent(focusType) == null)
            {
                labManager.AddComponent(focusType);
                Debug.Log("  ✔ 已添加 VRStepFocusDirector（单步骤聚焦 / N 下一步）");
            }

            var cfg = AppConfig.Load();

            if (labManager.GetComponent<ChemistryLab.ExperimentMonitor>() == null)
            {
                var monitor = labManager.AddComponent<ChemistryLab.ExperimentMonitor>();
                monitor.uploadEndpoint = cfg.UploadOperationUrl;
                monitor.scoreEndpoint = cfg.SubmitScoreUrl;
                monitor.studentId = cfg.studentId;
                monitor.experimentId = cfg.experimentId;
                Debug.Log("  ✔ 已添加 ExperimentMonitor");
            }

            if (labManager.GetComponent<ChemistryLab.AI.AIQuestionAnswering>() == null)
            {
                var qa = labManager.AddComponent<ChemistryLab.AI.AIQuestionAnswering>();
                qa.qaEndpoint = cfg.QaUrl;
                qa.studentId = cfg.studentId;
                Debug.Log("  ✔ 已添加 AIQuestionAnswering");
            }

            if (labManager.GetComponent<ChemistryLab.Interaction.VRHapticsManager>() == null)
            {
                labManager.AddComponent<ChemistryLab.Interaction.VRHapticsManager>();
                Debug.Log("  ✔ 已添加 VRHapticsManager");
            }

            if (labManager.GetComponent<ChemistryLab.ExperimentFlowController>() == null)
            {
                labManager.AddComponent<ChemistryLab.ExperimentFlowController>();
                Debug.Log("  ✔ 已添加 ExperimentFlowController（实验引导控制器）");
            }

            if (labManager.GetComponent<ChemistryLab.AI.AutonomousLearningSystem>() == null)
            {
                labManager.AddComponent<ChemistryLab.AI.AutonomousLearningSystem>();
                Debug.Log("  ✔ 已添加 AutonomousLearningSystem");
            }

            if (labManager.GetComponent<ChemistryLab.AI.DangerWarningController>() == null)
            {
                labManager.AddComponent<ChemistryLab.AI.DangerWarningController>();
                Debug.Log("  ✔ 已添加 DangerWarningController");
            }

            if (labManager.GetComponent<ChemistryLab.AI.VoiceRecognitionManager>() == null)
            {
                labManager.AddComponent<ChemistryLab.AI.VoiceRecognitionManager>();
                Debug.Log("  ✔ 已添加 VoiceRecognitionManager");
            }

            if (labManager.GetComponent<ChemistryLab.AI.ComputerVisionRecognizer>() == null)
            {
                labManager.AddComponent<ChemistryLab.AI.ComputerVisionRecognizer>();
                Debug.Log("  ✔ 已添加 ComputerVisionRecognizer");
            }

            labManager.tag = "LabManager";
            Debug.Log("  <color=green>✔ LabManager 配置完成</color>");
        }

        [MenuItem(MENU_PATH + "6. 生成VR UI")]
        public static void SetupVRUIMenuItem()
        {
            int step = 0;
            SetupVRUI(ref step, 1);
        }

        private static void SetupVRUI(ref int step, int total)
        {
            step++;
            Debug.Log($"<color=cyan>[{step}/{total}] 配置 VR UI...</color>");

            GameObject uiObj = GameObject.Find("VR_LabUI");
            if (uiObj == null)
            {
                uiObj = new GameObject("VR_LabUI");
            }

            Canvas canvas = uiObj.GetComponent<Canvas>();
            if (canvas == null) canvas = uiObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.transform.localScale = Vector3.one * 0.0018f;

            if (uiObj.GetComponent<CanvasScaler>() == null) uiObj.AddComponent<CanvasScaler>();
            if (uiObj.GetComponent<GraphicRaycaster>() == null) uiObj.AddComponent<GraphicRaycaster>();
            // The desktop raycaster is toggled at runtime. Add the XR-specific
            // raycaster now so controller rays can activate as soon as OpenXR
            // reports a device, including on delayed headset initialization.
            TrackedDeviceGraphicRaycaster trackedRaycaster = uiObj.GetComponent<TrackedDeviceGraphicRaycaster>();
            if (trackedRaycaster == null) trackedRaycaster = uiObj.AddComponent<TrackedDeviceGraphicRaycaster>();
            trackedRaycaster.enabled = false;

            RectTransform canvasRect = uiObj.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1000, 680);

            if (uiObj.GetComponent<ChemistryLab.UI.VRWorldSpaceUI>() == null)
            {
                uiObj.AddComponent<ChemistryLab.UI.VRWorldSpaceUI>();
                Debug.Log("  ✔ 已添加 VRWorldSpaceUI");
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                Vector3 target = mainCam.transform.position + mainCam.transform.forward * 2.0f;
                target.y = mainCam.transform.position.y + 0.4f;
                uiObj.transform.position = target;
                uiObj.transform.rotation = Quaternion.LookRotation(uiObj.transform.position - mainCam.transform.position);
            }

            GameObject labManager = GameObject.Find("LabManager");
            if (labManager == null)
            {
                Debug.LogWarning("  ⚠ 未找到 LabManager，请先执行第 5 步配置 LabManager。");
                return;
            }

            BuildCompleteVRUI(uiObj, labManager);
            BuildHandMenu(uiObj, labManager);
            Debug.Log("  <color=green>✔ VR UI 配置完成，脚本引用已自动绑定</color>");
        }

        private static void BuildHandMenu(GameObject uiObj, GameObject labManager)
        {
            GameObject menu = GetOrCreateChild(uiObj.transform, "VR_HandMenu");
            RectTransform menuRect = GetOrAddComponent<RectTransform>(menu);
            menuRect.sizeDelta = new Vector2(390f, 270f);
            menuRect.anchoredPosition = new Vector2(-280f, -85f);

            var handMenu = GetOrAddComponent<ChemistryLab.UI.VRHandMenu>(menu);
            GetOrAddComponent<CanvasGroup>(menu);
            handMenu.headTransform = Camera.main != null ? Camera.main.transform : null;
            handMenu.menuDistance = 0.55f;
            handMenu.menuHeight = -0.18f;

            GameObject main = CreateUIPanel(menu, "MainMenuPanel", new Vector2(390f, 270f), Vector2.zero);
            CreateText(main.transform, "MenuEyebrow", "CHEMVR / QUICK CONTROL", 12f, TextAlignmentOptions.Left, new Color(0.34f, 0.84f, 0.86f), new Vector2(330f, 22f), new Vector2(0f, 92f));
            CreateText(main.transform, "MenuTitle", "实验控制台", 24f, TextAlignmentOptions.Left, Color.white, new Vector2(330f, 34f), new Vector2(0f, 58f));
            CreateText(main.transform, "MenuHint", "M 键或左手主键打开 / 关闭", 12f, TextAlignmentOptions.Left, new Color(0.54f, 0.65f, 0.68f), new Vector2(330f, 22f), new Vector2(0f, 32f));

            Button selectButton = CreateButton(main.transform, "SelectExperimentButton", "选择实验", new Vector2(150f, 42f), new Vector2(-80f, -34f));
            Button qaButton = CreateButton(main.transform, "OpenQAButton", "AI 问答", new Vector2(130f, 42f), new Vector2(75f, -34f));
            Button showcaseButton = CreateButton(main.transform, "PlayShowcaseButton", "演示模式", new Vector2(150f, 40f), new Vector2(-80f, -83f));
            Button closeButton = CreateButton(main.transform, "CloseMenuButton", "收起", new Vector2(110f, 34f), new Vector2(75f, -83f));

            var flow = labManager.GetComponent<ChemistryLab.ExperimentFlowController>();
            var vrUI = uiObj.GetComponent<ChemistryLab.UI.VRWorldSpaceUI>();
            Transform selection = uiObj.transform.Find("SelectionPanel");
            Transform qa = uiObj.transform.Find("QAPanel");
            if (selectButton != null)
            {
                selectButton.onClick.RemoveAllListeners();
                selectButton.onClick.AddListener(() =>
                {
                    if (flow != null) flow.ShowSelectionPanel();
                    handMenu.ToggleMenu();
                });
            }
            if (qaButton != null)
            {
                qaButton.onClick.RemoveAllListeners();
                qaButton.onClick.AddListener(() =>
                {
                    if (flow != null) flow.ShowQAPage();
                    handMenu.ToggleMenu();
                });
            }
            if (showcaseButton != null)
            {
                showcaseButton.onClick.RemoveAllListeners();
                showcaseButton.onClick.AddListener(() =>
                {
                    System.Type directorType = System.Type.GetType("ChemistryLab.UI.VRShowcaseDirector, Assembly-CSharp");
                    Component director = directorType != null ? labManager.GetComponent(directorType) : null;
                    director?.SendMessage("PlayShowcase", SendMessageOptions.DontRequireReceiver);
                    handMenu.ToggleMenu();
                });
            }
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(() => handMenu.ToggleMenu());
            }

            handMenu.mainMenuPanel = main;
            handMenu.experimentPanel = null;
            handMenu.qaPanel = null;
            handMenu.settingsPanel = null;
            menu.SetActive(true);
        }

        private static void BuildCompleteVRUI(GameObject uiObj, GameObject labManager)
        {
            var canvas = uiObj.GetComponent<Canvas>();
            var vrUI = uiObj.GetComponent<ChemistryLab.UI.VRWorldSpaceUI>();
            var flow = labManager.GetComponent<ChemistryLab.ExperimentFlowController>();
            var monitor = labManager.GetComponent<ChemistryLab.ExperimentMonitor>();
            var danger = labManager.GetComponent<ChemistryLab.AI.DangerWarningController>();
            var qa = labManager.GetComponent<ChemistryLab.AI.AIQuestionAnswering>();
            var voice = labManager.GetComponent<ChemistryLab.AI.VoiceRecognitionManager>();
            var vision = labManager.GetComponent<ChemistryLab.AI.ComputerVisionRecognizer>();

            var headerTitle = CreateText(uiObj.transform, "HeaderTitle", "CHEMVR LAB", 32f, TextAlignmentOptions.Left, Color.white, new Vector2(520f, 48f), new Vector2(-220f, 292f));
            var headerSubtitle = CreateText(uiObj.transform, "HeaderSubtitle", "精密化学实验 · VR 实训系统", 16f, TextAlignmentOptions.Left, new Color(0.55f, 0.85f, 0.88f), new Vector2(520f, 28f), new Vector2(-220f, 260f));
            var experimentNameText = CreateText(uiObj.transform, "ExperimentName", "等待选择实验", 18f, TextAlignmentOptions.Right, new Color(0.82f, 0.92f, 0.93f), new Vector2(360f, 32f), new Vector2(275f, 274f));
            var telemetryStatusText = CreateText(uiObj.transform, "TelemetryStatus", "SYSTEM READY", 13f, TextAlignmentOptions.Right, new Color(0.30f, 0.75f, 0.78f), new Vector2(360f, 24f), new Vector2(275f, 248f));

            var progressPanel = CreateUIPanel(uiObj, "ProgressPanel", new Vector2(920f, 94f), new Vector2(0f, -278f));
            var progressStepText = CreateText(progressPanel.transform, "StepText", "准备开始实验", 19f, TextAlignmentOptions.Left, Color.white, new Vector2(600f, 28f), new Vector2(-130f, 18f));
            var progressDescText = CreateText(progressPanel.transform, "Description", "请先选择实验", 13f, TextAlignmentOptions.Left, new Color(0.60f, 0.72f, 0.75f), new Vector2(600f, 22f), new Vector2(-130f, -9f));
            var progressScoreText = CreateText(progressPanel.transform, "ScoreText", "0", 24f, TextAlignmentOptions.Right, new Color(0.35f, 0.94f, 0.72f), new Vector2(110f, 34f), new Vector2(365f, 17f));
            var progressPercentText = CreateText(progressPanel.transform, "PercentText", "0%", 14f, TextAlignmentOptions.Right, new Color(0.55f, 0.85f, 0.88f), new Vector2(110f, 22f), new Vector2(365f, -13f));
            var progressFill = CreateProgressBar(progressPanel.transform, new Vector2(620f, 10f), new Vector2(-30f, -29f));

            var telemetryPanel = CreateUIPanel(uiObj, "TelemetryPanel", new Vector2(270f, 170f), new Vector2(350f, 110f));
            var telemetryTitle = CreateText(telemetryPanel.transform, "TelemetryTitle", "LIVE SAMPLE", 13f, TextAlignmentOptions.Left, new Color(0.32f, 0.85f, 0.87f), new Vector2(220f, 24f), new Vector2(-8f, 58f));
            var liquidNameText = CreateText(telemetryPanel.transform, "LiquidName", "无活动样本", 18f, TextAlignmentOptions.Left, Color.white, new Vector2(236f, 32f), new Vector2(-8f, 24f));
            var liquidVolumeText = CreateText(telemetryPanel.transform, "LiquidVolume", "VOLUME  -- / --  mL", 13f, TextAlignmentOptions.Left, new Color(0.72f, 0.82f, 0.84f), new Vector2(236f, 22f), new Vector2(-8f, -8f));
            var liquidTempText = CreateText(telemetryPanel.transform, "LiquidTemperature", "TEMP  -- °C", 13f, TextAlignmentOptions.Left, new Color(0.72f, 0.82f, 0.84f), new Vector2(236f, 22f), new Vector2(-8f, -35f));
            var liquidColorPreview = CreateIcon(telemetryPanel.transform, "LiquidColorPreview", new Color(0.15f, 0.35f, 0.38f, 1f), new Vector2(26f, 26f), new Vector2(108f, 57f));

            var infoPanel = CreateUIPanel(uiObj, "InfoPanel", new Vector2(780f, 170f), new Vector2(0f, 120f));
            var infoTitleText = CreateText(infoPanel.transform, "InfoTitle", "实验信息", 20f, TextAlignmentOptions.Center, Color.white, new Vector2(720f, 30f), new Vector2(0f, 60f));
            var infoMessageText = CreateText(infoPanel.transform, "InfoMessage", "", 17f, TextAlignmentOptions.Left, Color.white, new Vector2(720f, 70f), new Vector2(0f, 8f));
            var infoEquationText = CreateText(infoPanel.transform, "InfoEquation", "", 17f, TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.4f), new Vector2(720f, 30f), new Vector2(0f, -48f));

            var hintPanel = CreateUIPanel(uiObj, "HintPanel", new Vector2(780f, 90f), new Vector2(0f, 210f));
            var hintTitleText = CreateText(hintPanel.transform, "HintTitle", "提示", 19f, TextAlignmentOptions.Center, Color.cyan, new Vector2(720f, 26f), new Vector2(0f, 24f));
            var hintMessageText = CreateText(hintPanel.transform, "HintMessage", "", 16f, TextAlignmentOptions.Left, Color.white, new Vector2(720f, 40f), new Vector2(0f, -14f));
            var hintIcon = CreateIcon(hintPanel.transform, "HintIcon", new Color(0.2f, 0.8f, 1f, 1f), new Vector2(28f, 28f), new Vector2(-365f, 20f));

            var warningPanel = CreateUIPanel(uiObj, "WarningPanel", new Vector2(780f, 190f), new Vector2(0f, 210f));
            var warningTitleText = CreateText(warningPanel.transform, "WarningTitle", "⚠ 危险警告", 22f, TextAlignmentOptions.Center, new Color(1f, 0.85f, 0.2f), new Vector2(700f, 32f), new Vector2(0f, 66f));
            var warningMessageText = CreateText(warningPanel.transform, "WarningMessage", "检测到潜在危险操作", 18f, TextAlignmentOptions.Left, Color.white, new Vector2(700f, 62f), new Vector2(0f, 12f));
            var warningEquationText = CreateText(warningPanel.transform, "WarningEquation", "请先确认操作顺序与安全规范", 17f, TextAlignmentOptions.Center, new Color(1f, 0.75f, 0.3f), new Vector2(700f, 28f), new Vector2(0f, -34f));
            var warningProceedButton = CreateButton(warningPanel.transform, "WarningProceed", "继续体验", new Vector2(190f, 42f), new Vector2(-115f, -65f));
            var warningCancelButton = CreateButton(warningPanel.transform, "WarningCancel", "取消操作", new Vector2(190f, 42f), new Vector2(115f, -65f));
            var warningIcon = CreateIcon(warningPanel.transform, "WarningIcon", new Color(1f, 0.8f, 0.1f, 1f), new Vector2(32f, 32f), new Vector2(-365f, 55f));

            var criticalPanel = CreateUIPanel(uiObj, "CriticalPanel", new Vector2(780f, 280f), new Vector2(0f, 160f));
            var criticalTitleText = CreateText(criticalPanel.transform, "CriticalTitle", "⛔ 高度危险", 24f, TextAlignmentOptions.Center, new Color(1f, 0.25f, 0.2f), new Vector2(700f, 34f), new Vector2(0f, 110f));
            var criticalMessageText = CreateText(criticalPanel.transform, "CriticalMessage", "AI 已拦截潜在危险操作", 18f, TextAlignmentOptions.Left, Color.white, new Vector2(700f, 70f), new Vector2(0f, 48f));
            var criticalEquationText = CreateText(criticalPanel.transform, "CriticalEquation", "请检查物质顺序、速度与防护规范", 17f, TextAlignmentOptions.Center, new Color(1f, 0.7f, 0.3f), new Vector2(700f, 30f), new Vector2(0f, -10f));
            var criticalConsequenceText = CreateText(criticalPanel.transform, "CriticalConsequence", "后果模拟仅用于教学，不接触真实试剂", 15f, TextAlignmentOptions.Center, new Color(1f, 0.55f, 0.5f), new Vector2(700f, 28f), new Vector2(0f, -40f));
            var proceedWarningText = CreateText(criticalPanel.transform, "ProceedWarning", "", 14f, TextAlignmentOptions.Center, new Color(1f, 0.5f, 0.4f), new Vector2(700f, 26f), new Vector2(0f, -72f));
            var criticalProceedButton = CreateButton(criticalPanel.transform, "CriticalProceed", "我已了解风险，继续体验", new Vector2(240f, 42f), new Vector2(-130f, -112f));
            var criticalCancelButton = CreateButton(criticalPanel.transform, "CriticalCancel", "取消操作", new Vector2(160f, 42f), new Vector2(110f, -112f));
            var criticalIcon = CreateIcon(criticalPanel.transform, "CriticalIcon", new Color(1f, 0.15f, 0.1f, 1f), new Vector2(36f, 36f), new Vector2(-365f, 100f));

            var dangerOverlay = CreateUIPanel(uiObj, "DangerExperienceOverlay", new Vector2(800f, 600f), new Vector2(0f, 0f));
            var dangerOverlayText = CreateText(dangerOverlay.transform, "DangerExperienceText", "正在模拟危险后果...", 28f, TextAlignmentOptions.Center, new Color(1f, 0.4f, 0.3f), new Vector2(740f, 140f), Vector2.zero);

            var qaPanel = CreateUIPanel(uiObj, "QAPanel", new Vector2(780f, 190f), new Vector2(0f, -80f));
            var qaInput = CreateInputField(qaPanel.transform, "QuestionInput", new Vector2(700f, 42f), new Vector2(0f, 52f));
            var qaAskButton = CreateButton(qaPanel.transform, "AskButton", "文字提问", new Vector2(150f, 42f), new Vector2(-265f, 52f));
            var qaMicButton = CreateButton(qaPanel.transform, "MicButton", "开始语音", new Vector2(150f, 42f), new Vector2(-100f, 52f));
            var qaStopMicButton = CreateButton(qaPanel.transform, "StopMicButton", "停止", new Vector2(90f, 42f), new Vector2(20f, 52f));
            var qaAnswer = CreateText(qaPanel.transform, "AnswerText", "", 17f, TextAlignmentOptions.Left, Color.white, new Vector2(700f, 84f), new Vector2(0f, -20f));
            var qaStatus = CreateText(qaPanel.transform, "QAStatus", "", 13f, TextAlignmentOptions.Right, new Color(0.8f, 0.85f, 1f), new Vector2(700f, 22f), new Vector2(0f, -78f));
            var loadingIndicator = CreateText(qaPanel.transform, "LoadingIndicator", "正在思考...", 14f, TextAlignmentOptions.Center, new Color(0.6f, 0.9f, 1f), new Vector2(300f, 24f), new Vector2(200f, -78f));
            var microphoneIcon = CreateText(qaPanel.transform, "MicrophoneIcon", "🎤", 24f, TextAlignmentOptions.Center, Color.white, new Vector2(44f, 44f), new Vector2(-335f, -75f));

            var voicePanel = CreateUIPanel(uiObj, "VoicePanel", new Vector2(780f, 110f), new Vector2(0f, -155f));
            var voiceRecognizedText = CreateText(voicePanel.transform, "RecognizedText", "", 17f, TextAlignmentOptions.Left, Color.white, new Vector2(700f, 40f), new Vector2(0f, 20f));
            var voiceStatus = CreateText(voicePanel.transform, "VoiceStatus", "", 13f, TextAlignmentOptions.Left, new Color(0.8f, 0.9f, 1f), new Vector2(700f, 24f), new Vector2(0f, -18f));
            var voiceRecordingIndicator = CreateIcon(voicePanel.transform, "RecordingIndicator", new Color(1f, 0.2f, 0.2f, 1f), new Vector2(16f, 16f), new Vector2(-370f, 35f));
            var voiceStartButton = CreateButton(voicePanel.transform, "VoiceStart", "开始录音", new Vector2(140f, 40f), new Vector2(-270f, -40f));
            var voiceStopButton = CreateButton(voicePanel.transform, "VoiceStop", "停止录音", new Vector2(140f, 40f), new Vector2(-110f, -40f));

            var guidancePanel = CreateUIPanel(uiObj, "GuidancePanel", new Vector2(1000f, 680f), new Vector2(0f, 0f));
            var stepNumberText = CreateText(guidancePanel.transform, "StepNumber", "STEP 00 / 00", 15f, TextAlignmentOptions.Left, new Color(0.30f, 0.83f, 0.86f), new Vector2(280f, 30f), new Vector2(-410f, 224f));
            var stepTitleText = CreateText(guidancePanel.transform, "StepTitle", "实验步骤", 28f, TextAlignmentOptions.Left, Color.white, new Vector2(610f, 48f), new Vector2(-105f, 226f));
            var stepDescriptionText = CreateText(guidancePanel.transform, "StepDescription", "", 19f, TextAlignmentOptions.Left, Color.white, new Vector2(740f, 82f), new Vector2(-90f, 165f));
            var stepDetailedGuideText = CreateText(guidancePanel.transform, "StepDetailedGuide", "", 15f, TextAlignmentOptions.Left, new Color(0.70f, 0.80f, 0.82f), new Vector2(740f, 92f), new Vector2(-90f, 92f));
            var safetyNoteContainer = CreateUIPanel(guidancePanel, "SafetyNoteContainer", new Vector2(740f, 68f), new Vector2(-90f, 25f));
            var stepSafetyNoteText = CreateText(safetyNoteContainer.transform, "SafetyNote", "", 15f, TextAlignmentOptions.Left, new Color(1f, 0.70f, 0.24f), new Vector2(700f, 48f), new Vector2(0f, 0f));
            var stepSuccessCriteriaText = CreateText(guidancePanel.transform, "SuccessCriteria", "", 15f, TextAlignmentOptions.Left, new Color(0.35f, 0.90f, 0.66f), new Vector2(740f, 28f), new Vector2(-90f, -18f));
            var stepProgressText = CreateText(guidancePanel.transform, "StepProgress", "0%", 16f, TextAlignmentOptions.Right, Color.white, new Vector2(120f, 26f), new Vector2(365f, -64f));
            var stepProgressBar = CreateProgressBar(guidancePanel.transform, new Vector2(740f, 10f), new Vector2(-40f, -88f));
            var hintButton = CreateButton(guidancePanel.transform, "HintButton", "查看提示", new Vector2(150f, 44f), new Vector2(-260f, -140f));
            var nextStepButton = CreateButton(guidancePanel.transform, "NextStepButton", "确认步骤", new Vector2(170f, 44f), new Vector2(-65f, -140f));
            var skipButton = CreateButton(guidancePanel.transform, "SkipButton", "跳过", new Vector2(130f, 44f), new Vector2(135f, -140f));
            var modeText = CreateText(guidancePanel.transform, "ModeText", "引导模式", 15f, TextAlignmentOptions.Right, new Color(0.30f, 0.83f, 0.86f), new Vector2(260f, 26f), new Vector2(330f, 224f));

            var selectionPanel = CreateUIPanel(uiObj, "SelectionPanel", new Vector2(800f, 600f), new Vector2(0f, 0f));
            var selectionTitleText = CreateText(selectionPanel.transform, "SelectionTitle", "请选择实验", 28f, TextAlignmentOptions.Center, Color.white, new Vector2(720f, 44f), new Vector2(0f, 272f));
            RemoveDuplicateChildren(selectionPanel.transform, "SelectionButtonContainer");
            GameObject selectionButtonContainer = GetOrCreateChild(selectionPanel.transform, "SelectionButtonContainer");
            var containerRect = GetOrAddComponent<RectTransform>(selectionButtonContainer);
            containerRect.sizeDelta = new Vector2(880f, 420f);
            containerRect.anchoredPosition = new Vector2(0f, 20f);
            var layout = GetOrAddComponent<UnityEngine.UI.VerticalLayoutGroup>(selectionButtonContainer);
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var experimentButtonPrefab = CreateSelectionButtonTemplate(selectionPanel.transform);

            var completePanel = CreateUIPanel(uiObj, "CompletePanel", new Vector2(800f, 600f), new Vector2(0f, 0f));
            var completeTitleText = CreateText(completePanel.transform, "CompleteTitle", "实验完成", 30f, TextAlignmentOptions.Center, Color.green, new Vector2(720f, 44f), new Vector2(0f, 240f));
            var completeScoreText = CreateText(completePanel.transform, "CompleteScore", "最终得分：0 / 100", 24f, TextAlignmentOptions.Center, Color.white, new Vector2(720f, 40f), new Vector2(0f, 160f));
            var completeSummaryText = CreateText(completePanel.transform, "CompleteSummary", "", 17f, TextAlignmentOptions.Left, Color.white, new Vector2(720f, 120f), new Vector2(0f, 50f));
            var restartButton = CreateButton(completePanel.transform, "RestartButton", "重新实验", new Vector2(180f, 44f), new Vector2(-110f, -100f));
            var backToMenuButton = CreateButton(completePanel.transform, "BackToMenuButton", "返回选择", new Vector2(180f, 44f), new Vector2(110f, -100f));

            var floatingIndicator = CreateUIPanel(uiObj, "FloatingIndicator", new Vector2(720f, 54f), new Vector2(0f, 190f));
            var indicatorText = CreateText(floatingIndicator.transform, "IndicatorText", "", 16f, TextAlignmentOptions.Center, Color.white, new Vector2(700f, 40f), Vector2.zero);

            if (vrUI != null)
            {
                vrUI.mainPanel = uiObj;
                vrUI.mainCanvas = canvas;
                vrUI.headerTitle = headerTitle;
                vrUI.headerSubtitle = headerSubtitle;
                vrUI.experimentNameText = experimentNameText;
                vrUI.stepText = progressStepText;
                vrUI.scoreValueText = progressScoreText;
                vrUI.progressBarFill = progressFill;
                vrUI.progressPercentText = progressPercentText;
                vrUI.telemetryStatusText = telemetryStatusText;
                vrUI.liquidNameText = liquidNameText;
                vrUI.liquidVolumeText = liquidVolumeText;
                vrUI.liquidTempText = liquidTempText;
                vrUI.liquidColorPreview = liquidColorPreview;
                vrUI.warningPanel = warningPanel;
                vrUI.warningMessageText = warningMessageText;
                vrUI.warningIcon = warningIcon;
                vrUI.infoPanel = infoPanel;
                vrUI.infoTitleText = infoTitleText;
                vrUI.infoMessageText = infoMessageText;
                vrUI.infoEquationText = infoEquationText;
                vrUI.qaPanel = qaPanel;
                vrUI.questionInput = qaInput;
                vrUI.answerText = qaAnswer;
                vrUI.statusText = qaStatus;
            }

            if (flow != null)
            {
                flow.guidancePanel = guidancePanel;
                flow.stepNumberText = stepNumberText;
                flow.stepTitleText = stepTitleText;
                flow.stepDescriptionText = stepDescriptionText;
                flow.stepDetailedGuideText = stepDetailedGuideText;
                flow.safetyNoteContainer = safetyNoteContainer;
                flow.stepSafetyNoteText = stepSafetyNoteText;
                flow.stepSuccessCriteriaText = stepSuccessCriteriaText;
                flow.stepProgressText = stepProgressText;
                flow.stepProgressBar = stepProgressBar;
                flow.hintButton = hintButton;
                flow.nextStepButton = nextStepButton;
                flow.skipButton = skipButton;
                flow.selectionPanel = selectionPanel;
                flow.selectionButtonContainer = selectionButtonContainer.transform;
                flow.experimentButtonPrefab = experimentButtonPrefab;
                flow.completePanel = completePanel;
                flow.completeTitleText = completeTitleText;
                flow.completeScoreText = completeScoreText;
                flow.completeSummaryText = completeSummaryText;
                flow.restartButton = restartButton;
                flow.backToMenuButton = backToMenuButton;
                flow.floatingIndicator = floatingIndicator;
                flow.indicatorText = indicatorText;
                flow.modeText = modeText;
                flow.skipButtonObj = skipButton.gameObject;
                flow.hintButtonObj = hintButton.gameObject;
            }

            if (monitor != null)
            {
                monitor.visualWarningUI = warningPanel;
                monitor.warningText = warningMessageText;
                monitor.dangerVisualizationUI = dangerOverlay;
                monitor.infoPanel = infoPanel;
                monitor.infoTitleText = infoTitleText;
                monitor.infoMessageText = infoMessageText;
                monitor.infoEquationText = infoEquationText;
                monitor.progressPanel = progressPanel;
                monitor.stepTitleText = progressStepText;
                monitor.stepDescText = progressDescText;
                monitor.scoreText = progressScoreText;
            }

            if (danger != null)
            {
                danger.hintPanel = hintPanel;
                danger.warningPanel = warningPanel;
                danger.criticalPanel = criticalPanel;
                danger.hintTitleText = hintTitleText;
                danger.hintMessageText = hintMessageText;
                danger.hintIcon = hintIcon;
                danger.warningTitleText = warningTitleText;
                danger.warningMessageText = warningMessageText;
                danger.warningEquationText = warningEquationText;
                danger.warningIcon = warningIcon;
                danger.warningProceedButton = warningProceedButton;
                danger.warningCancelButton = warningCancelButton;
                danger.criticalTitleText = criticalTitleText;
                danger.criticalMessageText = criticalMessageText;
                danger.criticalEquationText = criticalEquationText;
                danger.criticalConsequenceText = criticalConsequenceText;
                danger.proceedWarningText = proceedWarningText;
                danger.criticalIcon = criticalIcon;
                danger.criticalProceedButton = criticalProceedButton;
                danger.criticalCancelButton = criticalCancelButton;
                danger.dangerExperienceOverlay = dangerOverlay;
                danger.dangerExperienceText = dangerOverlayText;
            }

            if (qa != null)
            {
                qa.textInputField = qaInput;
                qa.answerDisplay = qaAnswer;
                qa.microphoneIcon = microphoneIcon.gameObject;
                qa.loadingIndicator = loadingIndicator.gameObject;
                qa.statusText = qaStatus;
                qa.voiceButtonLabel = qaMicButton != null ? qaMicButton.GetComponentInChildren<TMP_Text>() : null;
                qa.voicePanelStatus = voiceStatus;
            }

            if (voice != null)
            {
                voice.recognizedTextDisplay = voiceRecognizedText;
                voice.statusDisplay = voiceStatus;
                voice.recordingIndicator = voiceRecordingIndicator.gameObject;
                voice.voicePanel = voicePanel;
            }

            if (vision != null)
            {
                GameObject left = GameObject.Find("Left Controller");
                GameObject right = GameObject.Find("Right Controller");
                vision.leftHand = left != null ? left.transform : null;
                vision.rightHand = right != null ? right.transform : null;
                if (Camera.main != null) vision.headTransform = Camera.main.transform;
            }

            if (qaAskButton != null && qa != null)
            {
                qaAskButton.onClick.RemoveAllListeners();
                qaAskButton.onClick.AddListener(() => { if (qa != null) qa.OnTextSubmit(); });
            }
            if (qaMicButton != null && qa != null)
            {
                qaMicButton.onClick.RemoveAllListeners();
                qaMicButton.onClick.AddListener(() => { if (qa != null) qa.ToggleVoiceInput(); });
            }
            if (qaStopMicButton != null && qa != null)
            {
                qaStopMicButton.onClick.RemoveAllListeners();
                qaStopMicButton.onClick.AddListener(() => { if (qa != null) qa.StopVoiceInput(); });
            }
            if (voiceStartButton != null && voice != null)
            {
                voiceStartButton.onClick.RemoveAllListeners();
                voiceStartButton.onClick.AddListener(() => { if (voice != null) voice.StartRecording(); });
            }
            if (voiceStopButton != null && voice != null)
            {
                voiceStopButton.onClick.RemoveAllListeners();
                voiceStopButton.onClick.AddListener(() => { if (voice != null) voice.StopRecording(); });
            }

            loadingIndicator.gameObject.SetActive(false);
            microphoneIcon.gameObject.SetActive(false);
            voiceRecordingIndicator.gameObject.SetActive(false);
            hintPanel.SetActive(false);
            warningPanel.SetActive(false);
            criticalPanel.SetActive(false);
            dangerOverlay.SetActive(false);
            infoPanel.SetActive(false);
            guidancePanel.SetActive(false);
            completePanel.SetActive(false);
            floatingIndicator.SetActive(false);
            qaPanel.SetActive(false);
            voicePanel.SetActive(false);
            progressPanel.SetActive(true);
            selectionPanel.SetActive(true);
        }

        private static GameObject CreateUIPanel(GameObject parent, string panelName, Vector2 size, Vector2 anchoredPos)
        {
            GameObject panel = GetOrCreateChild(parent.transform, panelName);

            RectTransform rect = GetOrAddComponent<RectTransform>(panel);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPos;

            UnityEngine.UI.Image bg = GetOrAddComponent<UnityEngine.UI.Image>(panel);
            bg.color = ChemistryLab.UI.VRUIStyle.GlassPanel;
            ChemistryLab.UI.VRUIStyle.ApplyToPanel(bg);

            return panel;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string content, float fontSize, TextAlignmentOptions alignment, Color color, Vector2 size, Vector2 anchoredPos)
        {
            GameObject go = GetOrCreateChild(parent, name);

            RectTransform rect = GetOrAddComponent<RectTransform>(go);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPos;

            TextMeshProUGUI text = GetOrAddComponent<TextMeshProUGUI>(go);
            if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.enableWordWrapping = true;

            return text;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 size, Vector2 anchoredPos)
        {
            GameObject go = GetOrCreateChild(parent, name);

            RectTransform rect = GetOrAddComponent<RectTransform>(go);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPos;

            UnityEngine.UI.Image image = GetOrAddComponent<UnityEngine.UI.Image>(go);
            image.color = ChemistryLab.UI.VRUIStyle.GlassPanelSoft;

            Button button = GetOrAddComponent<Button>(go);
            ChemistryLab.UI.VRUIStyle.ApplyToButton(button);
            TextMeshProUGUI text = CreateText(go.transform, "Text", label, 17f, TextAlignmentOptions.Center, Color.white, size, Vector2.zero);
            text.raycastTarget = false;

            return button;
        }

        private static Image CreateIcon(Transform parent, string name, Color color, Vector2 size, Vector2 anchoredPos)
        {
            GameObject go = GetOrCreateChild(parent, name);

            RectTransform rect = GetOrAddComponent<RectTransform>(go);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPos;

            Image image = GetOrAddComponent<Image>(go);
            image.color = color;
            image.raycastTarget = false;
            if (name.IndexOf("Stripe", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Preview", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                image.sprite = ChemistryLab.UI.VRUIStyle.RoundedRect;
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        private static TMP_InputField CreateInputField(Transform parent, string name, Vector2 size, Vector2 anchoredPos)
        {
            GameObject go = GetOrCreateChild(parent, name);

            RectTransform rect = GetOrAddComponent<RectTransform>(go);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPos;

            UnityEngine.UI.Image image = GetOrAddComponent<UnityEngine.UI.Image>(go);
            image.color = new Color(1f, 1f, 1f, 0.95f);

            TMP_InputField input = GetOrAddComponent<TMP_InputField>(go);

            GameObject textArea = GetOrCreateChild(go.transform, "Text");
            RectTransform textRect = GetOrAddComponent<RectTransform>(textArea);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(10f, 6f);
            textRect.offsetMax = new Vector2(-10f, -6f);
            TextMeshProUGUI text = GetOrAddComponent<TextMeshProUGUI>(textArea);
            if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = 17f;
            text.color = new Color(0.05f, 0.05f, 0.1f, 1f);
            text.alignment = TextAlignmentOptions.Left;
            text.enableWordWrapping = true;

            GameObject placeholderGo = GetOrCreateChild(go.transform, "Placeholder");
            RectTransform placeholderRect = GetOrAddComponent<RectTransform>(placeholderGo);
            placeholderRect.anchorMin = Vector2.zero;
            placeholderRect.anchorMax = Vector2.one;
            placeholderRect.offsetMin = new Vector2(10f, 6f);
            placeholderRect.offsetMax = new Vector2(-10f, -6f);
            TextMeshProUGUI placeholder = GetOrAddComponent<TextMeshProUGUI>(placeholderGo);
            if (TMP_Settings.defaultFontAsset != null) placeholder.font = TMP_Settings.defaultFontAsset;
            placeholder.text = "请输入问题，例如：浓硫酸如何稀释";
            placeholder.fontSize = 17f;
            placeholder.color = new Color(0f, 0f, 0f, 0.45f);
            placeholder.alignment = TextAlignmentOptions.Left;
            placeholder.enableWordWrapping = true;

            input.textComponent = text;
            input.textViewport = textRect;
            input.placeholder = placeholder;
            input.caretColor = new Color(0.1f, 0.3f, 0.9f, 1f);

            return input;
        }

        private static Image CreateProgressBar(Transform parent, Vector2 size, Vector2 anchoredPos)
        {
            GameObject background = GetOrCreateChild(parent, "ProgressBackground");
            RectTransform bgRect = GetOrAddComponent<RectTransform>(background);
            bgRect.sizeDelta = size;
            bgRect.anchoredPosition = anchoredPos;
            Image bgImage = GetOrAddComponent<Image>(background);
            bgImage.color = new Color(0.01f, 0.03f, 0.04f, 0.78f);
            ChemistryLab.UI.VRUIStyle.ApplyToPanel(bgImage);

            GameObject fillGo = GetOrCreateChild(background.transform, "ProgressFill");
            RectTransform fillRect = GetOrAddComponent<RectTransform>(fillGo);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            Image fillImage = GetOrAddComponent<Image>(fillGo);
            fillImage.color = ChemistryLab.UI.VRUIStyle.Accent;
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = 0;
            fillImage.fillAmount = 0f;

            return fillImage;
        }

        private static GameObject CreateSelectionButtonTemplate(Transform parent)
        {
            GameObject template = GetOrCreateChild(parent, "ExperimentButtonTemplate");
            RectTransform rect = GetOrAddComponent<RectTransform>(template);
            rect.sizeDelta = new Vector2(860f, 104f);
            Image bg = GetOrAddComponent<Image>(template);
            bg.color = ChemistryLab.UI.VRUIStyle.GlassPanelSoft;
            ChemistryLab.UI.VRUIStyle.ApplyToPanel(bg);
            Button button = GetOrAddComponent<Button>(template);
            ChemistryLab.UI.VRUIStyle.ApplyToButton(button);

            CreateIcon(template.transform, "ColorStripe", ChemistryLab.UI.VRUIStyle.Accent, new Vector2(8f, 82f), new Vector2(-418f, 0f));
            TextMeshProUGUI title = CreateText(template.transform, "Title", "实验名称", 20f, TextAlignmentOptions.Left, Color.white, new Vector2(590f, 30f), new Vector2(-318f, 24f));
            TextMeshProUGUI description = CreateText(template.transform, "Description", "实验描述", 14f, TextAlignmentOptions.Left, new Color(0.72f, 0.82f, 0.84f), new Vector2(590f, 30f), new Vector2(-318f, -14f));
            TextMeshProUGUI difficulty = CreateText(template.transform, "DifficultyBadge", "难度  ·  练习", 12f, TextAlignmentOptions.Right, new Color(0.32f, 0.84f, 0.86f), new Vector2(200f, 24f), new Vector2(300f, 28f));
            TextMeshProUGUI category = CreateText(template.transform, "CategoryText", "CHEMISTRY", 11f, TextAlignmentOptions.Right, new Color(0.45f, 0.58f, 0.61f), new Vector2(200f, 22f), new Vector2(300f, -4f));
            title.raycastTarget = false;
            description.raycastTarget = false;
            difficulty.raycastTarget = false;
            category.raycastTarget = false;

            template.SetActive(false);
            return template;
        }

        private static GameObject GetOrCreateChild(Transform parent, string childName)
        {
            Transform existing = parent != null ? parent.Find(childName) : null;
            if (existing != null) return existing.gameObject;

            GameObject created = new GameObject(childName);
            created.transform.SetParent(parent, false);
            return created;
        }

        private static void RemoveDuplicateChildren(Transform parent, string childName)
        {
            if (parent == null) return;

            bool kept = false;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child.name != childName) continue;
                if (!kept)
                {
                    kept = true;
                    continue;
                }

                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }
        [MenuItem(MENU_PATH + "7. 配置相机")]
        public static void ConfigureCameraMenuItem()
        {
            int step = 0;
            ConfigureCamera(ref step, 1);
        }

        private static void ConfigureCamera(ref int step, int total)
        {
            step++;
            Debug.Log($"<color=cyan>[{step}/{total}] 配置相机...</color>");

            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                Debug.LogWarning("  ⚠ 未找到 Main Camera");
                return;
            }

            mainCam.stereoTargetEye = StereoTargetEyeMask.Both;
            mainCam.nearClipPlane = 0.01f;
            mainCam.farClipPlane = 1000f;

            if (mainCam.GetComponent<TPD>() == null)
            {
                mainCam.gameObject.AddComponent<TPD>();
                Debug.Log("  ✔ 已添加 TrackedPoseDriver");
            }

            AudioListener audioListener = mainCam.GetComponent<AudioListener>();
            if (audioListener == null)
            {
                mainCam.gameObject.AddComponent<AudioListener>();
                Debug.Log("  ✔ 已添加 AudioListener");
            }

            Debug.Log("  <color=green>✔ 相机配置完成</color>");
        }

        [MenuItem(MENU_PATH + "8. 配置物理材质")]
        public static void SetupPhysicsMaterialsMenuItem()
        {
            int step = 0;
            SetupPhysicsMaterials(ref step, 1);
        }

        private static void SetupPhysicsMaterials(ref int step, int total)
        {
            step++;
            Debug.Log($"<color=cyan>[{step}/{total}] 配置物理材质...</color>");

            string materialPath = "Assets/PhysicsMaterials";
            if (!AssetDatabase.IsValidFolder(materialPath))
            {
                AssetDatabase.CreateFolder("Assets", "PhysicsMaterials");
            }

            CreatePhysicMaterial($"{materialPath}/Glass.physicMaterial", 0.4f, 0.3f, PhysicMaterialCombine.Average);
            CreatePhysicMaterial($"{materialPath}/Liquid.physicMaterial", 0.1f, 0.05f, PhysicMaterialCombine.Minimum);
            CreatePhysicMaterial($"{materialPath}/Table.physicMaterial", 0.6f, 0.5f, PhysicMaterialCombine.Average);
            CreatePhysicMaterial($"{materialPath}/Metal.physicMaterial", 0.3f, 0.2f, PhysicMaterialCombine.Average);

            AssetDatabase.SaveAssets();
            Debug.Log("  <color=green>✔ 物理材质配置完成</color>");
        }

        private static void CreatePhysicMaterial(string path, float staticFriction, float dynamicFriction, PhysicMaterialCombine combine)
        {
            PhysicMaterial mat = AssetDatabase.LoadAssetAtPath<PhysicMaterial>(path);
            if (mat == null)
            {
                mat = new PhysicMaterial();
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.staticFriction = staticFriction;
            mat.dynamicFriction = dynamicFriction;
            mat.frictionCombine = combine;
            mat.bounceCombine = combine;
            EditorUtility.SetDirty(mat);
            Debug.Log($"  ✔ 已创建物理材质: {System.IO.Path.GetFileNameWithoutExtension(path)}");
        }

        [MenuItem(MENU_PATH + "9. 自动配置所有器材Tag和Layer")]
        public static void AutoTagAndLayer()
        {
            string[] equipmentKeywords = { "Beaker", "flask", "tube", "Cylinder", "Lamp", "Erlenmeyer", "florence", "Graduated" };
            string[] reagentKeywords = { "water", "sulfuric", "hydrochloric", "NaOH", "CuSO4", "reagent" };

            int taggedCount = 0;
            foreach (GameObject obj in GameObject.FindObjectsOfType<GameObject>())
            {
                string nameLower = obj.name.ToLower();

                bool isEquipment = false;
                foreach (string key in equipmentKeywords)
                {
                    if (nameLower.Contains(key.ToLower()))
                    {
                        isEquipment = true;
                        break;
                    }
                }

                bool isReagent = false;
                foreach (string key in reagentKeywords)
                {
                    if (nameLower.Contains(key.ToLower()))
                    {
                        isReagent = true;
                        break;
                    }
                }

                if (isEquipment)
                {
                    obj.tag = "Equipment";
                    obj.layer = LayerMask.NameToLayer("Equipment");
                    taggedCount++;
                }
                else if (isReagent)
                {
                    obj.tag = "Reagent";
                    obj.layer = LayerMask.NameToLayer("Reagent");
                    taggedCount++;
                }
            }

            Debug.Log($"<color=green>✔ 已为 {taggedCount} 个对象配置 Tag 和 Layer</color>");
        }

        [MenuItem(MENU_PATH + "10. 检查VR场景完整性")]
        public static void ValidateVRScene()
        {
            Debug.Log("<color=cyan><b>════════ VR场景完整性检查 ════════</b></color>");

            bool allGood = true;

            CheckObject("XR Origin", new[] { "XR Origin (VR)", "XROrigin", "XR Origin" }, ref allGood);
            CheckObject("EventSystem", new[] { "EventSystem" }, ref allGood);
            CheckObject("LabManager", new[] { "LabManager" }, ref allGood);
            CheckObject("Main Camera", new[] { "Main Camera" }, ref allGood);
            CheckObject("VR_LabUI", new[] { "VR_LabUI" }, ref allGood);

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                if (mainCam.GetComponent<TPD>() == null)
                {
                    Debug.LogWarning("  ⚠ Main Camera 缺少 TrackedPoseDriver");
                    allGood = false;
                }
                if (mainCam.stereoTargetEye != StereoTargetEyeMask.Both)
                {
                    Debug.LogWarning("  ⚠ Main Camera 未设置为立体渲染");
                    allGood = false;
                }
            }

            XRInteractionManager interactionManager = UnityEngine.Object.FindObjectOfType<XRInteractionManager>();
            if (interactionManager == null)
            {
                Debug.LogWarning("  ⚠ 缺少 XR Interaction Manager");
                allGood = false;
            }

            ValidateLabManagerBindings(ref allGood);
            ValidateUIBindings(ref allGood);

            if (allGood)
            {
                Debug.Log("<color=green><b>✔ VR场景配置完整，所有必要组件和 UI 引用均已就位！</b></color>");
            }
            else
            {
                Debug.LogWarning("<color=yellow>⚠ 场景存在缺失项，请运行 \"一键配置VR场景\" 或 \"生成VR UI\" 后重新检查。</color>");
            }
        }

        private static void ValidateLabManagerBindings(ref bool allGood)
        {
            GameObject lab = GameObject.Find("LabManager");
            if (lab == null)
            {
                Debug.LogWarning("  ⚠ 未找到 LabManager");
                allGood = false;
                return;
            }

            CheckComponent<ChemistryLab.Visualizer>("LabManager.Visualizer", ref allGood);
            CheckComponent<ChemistryLab.ExperimentMonitor>("LabManager.ExperimentMonitor", ref allGood);
            CheckComponent<ChemistryLab.ExperimentFlowController>("LabManager.ExperimentFlowController", ref allGood);
            CheckComponent<ChemistryLab.AI.AIQuestionAnswering>("LabManager.AIQuestionAnswering", ref allGood);
            CheckComponent<ChemistryLab.AI.DangerWarningController>("LabManager.DangerWarningController", ref allGood);
            CheckComponent<ChemistryLab.AI.VoiceRecognitionManager>("LabManager.VoiceRecognitionManager", ref allGood);
            CheckComponent<ChemistryLab.AI.ComputerVisionRecognizer>("LabManager.ComputerVisionRecognizer", ref allGood);
            CheckComponent<ChemistryLab.AI.AutonomousLearningSystem>("LabManager.AutonomousLearningSystem", ref allGood);
            CheckComponent<ChemistryLab.Interaction.VRHapticsManager>("LabManager.VRHapticsManager", ref allGood);
        }

        private static void ValidateUIBindings(ref bool allGood)
        {
            GameObject ui = GameObject.Find("VR_LabUI");
            if (ui == null)
            {
                Debug.LogWarning("  ⚠ 未找到 VR_LabUI");
                allGood = false;
                return;
            }

            var vrUI = ui.GetComponent<ChemistryLab.UI.VRWorldSpaceUI>();
            if (vrUI == null)
            {
                Debug.LogWarning("  ⚠ VR_LabUI 缺少 VRWorldSpaceUI");
                allGood = false;
                return;
            }

            CheckRef("VRWorldSpaceUI.headerTitle", vrUI.headerTitle, ref allGood);
            CheckRef("VRWorldSpaceUI.headerSubtitle", vrUI.headerSubtitle, ref allGood);
            CheckRef("VRWorldSpaceUI.stepText", vrUI.stepText, ref allGood);
            CheckRef("VRWorldSpaceUI.scoreValueText", vrUI.scoreValueText, ref allGood);
            CheckRef("VRWorldSpaceUI.progressBarFill", vrUI.progressBarFill, ref allGood);
            CheckRef("VRWorldSpaceUI.progressPercentText", vrUI.progressPercentText, ref allGood);
            CheckRef("VRWorldSpaceUI.warningPanel", vrUI.warningPanel, ref allGood);
            CheckRef("VRWorldSpaceUI.warningMessageText", vrUI.warningMessageText, ref allGood);
            CheckRef("VRWorldSpaceUI.qaPanel", vrUI.qaPanel, ref allGood);
            CheckRef("VRWorldSpaceUI.questionInput", vrUI.questionInput, ref allGood);
            CheckRef("VRWorldSpaceUI.answerText", vrUI.answerText, ref allGood);

            var flow = GameObject.Find("LabManager")?.GetComponent<ChemistryLab.ExperimentFlowController>();
            if (flow != null)
            {
                CheckRef("ExperimentFlowController.guidancePanel", flow.guidancePanel, ref allGood);
                CheckRef("ExperimentFlowController.selectionPanel", flow.selectionPanel, ref allGood);
                CheckRef("ExperimentFlowController.selectionButtonContainer", flow.selectionButtonContainer, ref allGood);
                CheckRef("ExperimentFlowController.experimentButtonPrefab", flow.experimentButtonPrefab, ref allGood);
                CheckRef("ExperimentFlowController.completePanel", flow.completePanel, ref allGood);
                CheckRef("ExperimentFlowController.stepTitleText", flow.stepTitleText, ref allGood);
                CheckRef("ExperimentFlowController.stepDescriptionText", flow.stepDescriptionText, ref allGood);
                CheckRef("ExperimentFlowController.completeScoreText", flow.completeScoreText, ref allGood);
                CheckRef("ExperimentFlowController.restartButton", flow.restartButton, ref allGood);
                CheckRef("ExperimentFlowController.backToMenuButton", flow.backToMenuButton, ref allGood);
            }

            var danger = GameObject.Find("LabManager")?.GetComponent<ChemistryLab.AI.DangerWarningController>();
            if (danger != null)
            {
                CheckRef("DangerWarningController.warningPanel", danger.warningPanel, ref allGood);
                CheckRef("DangerWarningController.warningMessageText", danger.warningMessageText, ref allGood);
                CheckRef("DangerWarningController.warningProceedButton", danger.warningProceedButton, ref allGood);
                CheckRef("DangerWarningController.warningCancelButton", danger.warningCancelButton, ref allGood);
                CheckRef("DangerWarningController.criticalPanel", danger.criticalPanel, ref allGood);
                CheckRef("DangerWarningController.criticalProceedButton", danger.criticalProceedButton, ref allGood);
                CheckRef("DangerWarningController.criticalCancelButton", danger.criticalCancelButton, ref allGood);
            }

            var qa = GameObject.Find("LabManager")?.GetComponent<ChemistryLab.AI.AIQuestionAnswering>();
            if (qa != null)
            {
                CheckRef("AIQuestionAnswering.textInputField", qa.textInputField, ref allGood);
                CheckRef("AIQuestionAnswering.answerDisplay", qa.answerDisplay, ref allGood);
            }

            var voice = GameObject.Find("LabManager")?.GetComponent<ChemistryLab.AI.VoiceRecognitionManager>();
            if (voice != null)
            {
                CheckRef("VoiceRecognitionManager.recognizedTextDisplay", voice.recognizedTextDisplay, ref allGood);
                CheckRef("VoiceRecognitionManager.statusDisplay", voice.statusDisplay, ref allGood);
            }
        }

        private static void CheckComponent<T>(string label, ref bool allGood) where T : Component
        {
            if (UnityEngine.Object.FindObjectOfType<T>() != null)
            {
                Debug.Log($"  ✔ {label} - 已存在");
            }
            else
            {
                Debug.LogWarning($"  ⚠ {label} - 缺失！");
                allGood = false;
            }
        }

        private static void CheckRef(string label, object value, ref bool allGood)
        {
            if (value == null || (value is UnityEngine.Object unityObject && unityObject == null))
            {
                Debug.LogWarning($"  ⚠ {label} - 未绑定！");
                allGood = false;
            }
            else
            {
                Debug.Log($"  ✔ {label} - 已绑定");
            }
        }
        private static void CheckObject(string displayName, string[] possibleNames, ref bool allGood)
        {
            bool found = false;
            foreach (string name in possibleNames)
            {
                if (GameObject.Find(name) != null)
                {
                    found = true;
                    break;
                }
            }

            if (found)
            {
                Debug.Log($"  ✔ {displayName} - 已存在");
            }
            else
            {
                Debug.LogWarning($"  ⚠ {displayName} - 缺失！");
                allGood = false;
            }
        }

        [MenuItem(MENU_PATH + "11. 修复场景问题 (清理Missing Script + Collider冲突)")]
        public static void FixSceneIssues()
        {
            int missingFixed = RemoveMissingScripts();
            int colliderFixed = FixDuplicateInteractables();
            int duplicateComponentsFixed = RemoveDuplicateComponents();

            Debug.Log($"<color=green><b>✔ 场景修复完成！清理Missing Script: {missingFixed} | 修复Collider冲突: {colliderFixed} | 清理重复组件: {duplicateComponentsFixed}</b></color>");
        }

        private static int RemoveMissingScripts()
        {
            int totalCount = 0;
            GameObject[] allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();

            foreach (GameObject go in allObjects)
            {
                Component[] components = go.GetComponents<Component>();
                bool hasMissing = false;

                foreach (Component comp in components)
                {
                    if (comp == null)
                    {
                        hasMissing = true;
                        break;
                    }
                }

                if (hasMissing)
                {
                    int count = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                    if (count > 0)
                    {
                        Debug.Log($"  ✔ 清理 {go.name} 上的 {count} 个 Missing Script");
                        totalCount += count;
                    }
                }
            }

            return totalCount;
        }

        private static int FixDuplicateInteractables()
        {
            int fixedCount = 0;
            UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable[] allGrabInteractables = UnityEngine.Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();

            foreach (UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grab in allGrabInteractables)
            {
                Collider[] colliders = grab.colliders.ToArray();
                foreach (Collider col in colliders)
                {
                    if (col == null) continue;

                    UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable[] parentInteractables = col.GetComponentsInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();

                    if (parentInteractables.Length > 1)
                    {
                        UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable topMost = parentInteractables[parentInteractables.Length - 1];

                        if (grab != topMost)
                        {
                            Debug.Log($"  ⚠ {col.name} 的Collider同时被 {grab.name} 和 {topMost.name} 注册，移除子级 {grab.name} 上的 XRGrabInteractable");
                            Undo.DestroyObjectImmediate(grab);
                            fixedCount++;
                            break;
                        }
                    }
                }
            }

            return fixedCount;
        }

        private static int RemoveDuplicateComponents()
        {
            int removedCount = 0;
            GameObject[] allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();

            foreach (GameObject go in allObjects)
            {
                RemoveDuplicateComponentType<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(go, ref removedCount);
                RemoveDuplicateComponentType<PourableLiquid>(go, ref removedCount);
                RemoveDuplicateComponentType<LiquidContainer>(go, ref removedCount);
                RemoveDuplicateComponentType<PhysicsStabilizer>(go, ref removedCount);
            }

            return removedCount;
        }

        private static void RemoveDuplicateComponentType<T>(GameObject go, ref int count) where T : Component
        {
            T[] components = go.GetComponents<T>();
            if (components.Length > 1)
            {
                for (int i = 1; i < components.Length; i++)
                {
                    Debug.Log($"  ✔ 移除 {go.name} 上重复的 {typeof(T).Name}");
                    Undo.DestroyObjectImmediate(components[i]);
                    count++;
                }
            }
        }
        private const string CHEMVR_SCENE_PATH = "Assets/Scenes/ChemVRMain.unity";
        [MenuItem(MENU_PATH + "12. 创建并保存完整 ChemVR 场景")]
        public static void CreatePlayableSceneMenuItem()
        {
            CreatePlayableScene();
        }
        public static void CreatePlayableScene()
        {
            string sourcePath = "Assets/3D Laboratory Environment with Appratus/Scenes/Laboratory Scene.unity";
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(sourcePath, OpenSceneMode.Single);
            RemoveImportedInteractionComponents();
            GameObject wizardGo = new GameObject("__LabSetupWizardRuntime");
            ChemistryLab.LabSetupWizard wizard = wizardGo.AddComponent<ChemistryLab.LabSetupWizard>();
            wizard.SetupLabSystem();
            Object.DestroyImmediate(wizardGo);
            FullVRSetup();
            ChemistryLab.Interaction.RuntimeLabBuilder.BuildInteractiveLab();
            PositionXROriginAtPresentationBench();
            AutoTagAndLayer();
            ReplaceOversizedConvexMeshColliders();
            FixSceneIssues();
            ValidateVRScene();
            bool saved = EditorSceneManager.SaveScene(scene, CHEMVR_SCENE_PATH);
            AddSceneToBuildSettings(CHEMVR_SCENE_PATH);
            Debug.Log(saved
                ? "<color=green><b>✔ ChemVRMain.unity 已创建并加入构建列表。</b></color>"
                : "<color=red><b>ChemVRMain.unity 保存失败，请检查场景路径和权限。</b></color>");
        }

        private static void RemoveImportedInteractionComponents()
        {
            var legacyObjects = new System.Collections.Generic.HashSet<GameObject>();
            CollectLegacyObjects(UnityEngine.Object.FindObjectsOfType<ChemistryLab.LiquidContainer>(true), legacyObjects);
            CollectLegacyObjects(UnityEngine.Object.FindObjectsOfType<ChemistryLab.Interaction.PourableLiquid>(true), legacyObjects);
            CollectLegacyObjects(UnityEngine.Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(true), legacyObjects);
            CollectLegacyObjects(UnityEngine.Object.FindObjectsOfType<ChemistryLab.Interaction.PhysicsStabilizer>(true), legacyObjects);
            CollectLegacyObjects(UnityEngine.Object.FindObjectsOfType<ChemistryLab.Interaction.StirringRod>(true), legacyObjects);

            int removed = 0;
            foreach (GameObject legacyObject in legacyObjects)
            {
                if (legacyObject == null) continue;
                removed += RemoveComponent<ChemistryLab.Interaction.PourableLiquid>(legacyObject);
                removed += RemoveComponent<ChemistryLab.Interaction.PhysicsStabilizer>(legacyObject);
                removed += RemoveComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(legacyObject);
                removed += RemoveComponent<ChemistryLab.Interaction.StirringRod>(legacyObject);
                removed += RemoveComponent<Rigidbody>(legacyObject);
                removed += RemoveComponent<ChemistryLab.LiquidContainer>(legacyObject);

                foreach (MeshCollider meshCollider in legacyObject.GetComponents<MeshCollider>())
                {
                    UnityEngine.Object.DestroyImmediate(meshCollider);
                    removed++;
                }
            }

            Debug.Log($"<color=green>✔ 已清理导入环境中的 {removed} 个旧交互/物理组件；正式演示台将使用独立器材。</color>");
        }

        private static void CollectLegacyObjects<T>(T[] components, System.Collections.Generic.HashSet<GameObject> objects)
            where T : Component
        {
            foreach (T component in components)
            {
                if (component != null) objects.Add(component.gameObject);
            }
        }

        private static int RemoveComponent<T>(GameObject owner) where T : Component
        {
            T component = owner.GetComponent<T>();
            if (component == null) return 0;
            UnityEngine.Object.DestroyImmediate(component);
            return 1;
        }

        private static void PositionXROriginAtPresentationBench()
        {
            GameObject water = GameObject.Find("Water Beaker");
            GameObject acid = GameObject.Find("Acid Beaker");
            if (water == null || acid == null) return;

            XROrigin origin = UnityEngine.Object.FindObjectOfType<XROrigin>();
            if (origin == null) return;

            Vector3 focus = (water.transform.position + acid.transform.position) * 0.5f;
            Vector3 start = focus + new Vector3(0f, 0f, -1.35f);
            origin.transform.position = start;
            Vector3 direction = focus - start;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f)
                origin.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

            Debug.Log("<color=green>✔ 已将 XR 起始点定位到演示试剂台正前方。</color>");
        }

        private static void ReplaceOversizedConvexMeshColliders()
        {
            const int maxConvexTriangles = 255;
            int replaced = 0;

            foreach (MeshCollider meshCollider in UnityEngine.Object.FindObjectsOfType<MeshCollider>(true))
            {
                if (meshCollider == null || !meshCollider.convex || meshCollider.sharedMesh == null) continue;

                int triangleCount = meshCollider.sharedMesh.triangles.Length / 3;
                if (triangleCount <= maxConvexTriangles) continue;

                GameObject owner = meshCollider.gameObject;
                Bounds bounds = meshCollider.sharedMesh.bounds;
                PhysicMaterial material = meshCollider.sharedMaterial;
                bool isTrigger = meshCollider.isTrigger;

                UnityEngine.Object.DestroyImmediate(meshCollider);
                BoxCollider replacement = owner.AddComponent<BoxCollider>();
                replacement.center = bounds.center;
                replacement.size = bounds.size;
                replacement.sharedMaterial = material;
                replacement.isTrigger = isTrigger;
                replaced++;
            }

            Debug.Log(replaced > 0
                ? $"<color=green>✔ 已将 {replaced} 个高面数凸网格碰撞体替换为稳定的盒碰撞体。</color>"
                : "<color=green>✔ 未检测到超过凸包限制的网格碰撞体。</color>");
        }
        private static void AddSceneToBuildSettings(string scenePath)
        {
            // The formal demo package must have one deterministic entry point.
            // Keeping imported/sample scenes in Build Settings makes the player
            // scan unrelated missing scripts and weakens release validation.
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(scenePath, true)
            };
            Debug.Log("<color=cyan>✔ 已将 ChemVRMain.unity 设置为唯一构建场景。</color>");
        }
    }
}
