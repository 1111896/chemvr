using System.Collections;
using System.Collections.Generic;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;
using ChemistryLab.AI;
using ChemistryLab.Core;

namespace ChemistryLab.UI
{
    /// <summary>
    /// A deterministic director for the short competition-video story:
    /// normal operation, AI interception, learner choice, and a visible
    /// simulated consequence. It only orchestrates existing services and is
    /// intentionally optional during free exploration.
    /// </summary>
    public class VRShowcaseDirector : MonoBehaviour
    {
        [Header("Showcase")]
        [Tooltip("Runs only when the presenter presses the hotkey or the hand-menu button.")]
        public bool allowKeyboardLaunch = true;
        public KeyCode showcaseHotkey = KeyCode.F8;
        [Tooltip("Desktop recording shortcut. It keeps the same safety state machine but automatically completes the two confirmation presses.")]
        public KeyCode videoCaptureHotkey = KeyCode.F9;
        public float cameraBlendSeconds = 0.85f;
        [Tooltip("Maximum time to wait for the learner to answer the danger modal before ending the showcase safely.")]
        [Min(3f)]
        public float decisionTimeoutSeconds = 20f;
        public bool automaticallyConfirmDangerForVideo = false;
        [Tooltip("Shows a real local/backend answer after the safety decision, so the video demonstrates the AI tutoring link too.")]
        public bool includeAiQuestionInShowcase = true;

        private Camera _camera;
        private Transform _cameraTransform;
        private Transform _viewRig;
        private ExperimentFlowController _flow;
        private DangerWarningController _danger;
        private AIQuestionAnswering _qa;
        private VRWorldSpaceUI _vrUi;
        private DesktopDemoController _desktopDemo;
        private Coroutine _showcase;
        private GameObject _overlay;
        private Canvas _overlayCanvas;
        private TMP_Text _phaseText;
        private TMP_Text _telemetryText;
        private Image _telemetryFill;
        private GameObject _evidenceHud;
        private TMP_Text _hudVrText;
        private TMP_Text _hudFlowText;
        private TMP_Text _hudSafetyText;
        private TMP_Text _hudTelemetryText;
        private TMP_Text _hudSyncText;
        private TMP_Text _hudInteractionText;
        private TMP_Text _hudLiveDashboardText;
        private Image _hudLiveDashboardImage;
        private GameObject _vrTechnicalStage;
        private Image _vrTechnicalStageImage;
        private Image _vrStageControllerBody;
        private Image _vrStageControllerHead;
        private Image _vrStageControllerTip;
        private Image _vrStageRay;
        private Image _vrStageTargetOuter;
        private Image _vrStageTargetInner;
        private Image _vrStageTargetCore;
        private Image _vrStagePourPath;
        private TMP_Text _vrStageStatusText;
        private TMP_Text _vrStageMetricText;
        private TMP_Text _vrStageTargetText;
        private readonly List<Image> _vrStagePourDots = new List<Image>();
        private string _evidencePhase = string.Empty;
        private string _evidenceTelemetry = string.Empty;
        private float _evidenceProgress;
        private bool _evidenceDanger;
        private float _nextEvidenceHudRefresh;
        private GameObject _captureInteractionRoot;
        private GameObject _captureControllerProxy;
        private GameObject _captureControllerTip;
        private Renderer _captureControllerRenderer;
        private Renderer _captureControllerTipRenderer;
        private LineRenderer _captureRay;
        private LineRenderer _capturePourArc;
        private LineRenderer _captureTargetHalo;
        private GameObject _captureFlowMarker;
        private Renderer _captureFlowMarkerRenderer;
        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private bool _cameraWasFocused;
        private GameObject _benchFocus;
        private bool _benchFocusDanger;
        private bool _decisionResolved;
        private bool _studentProceeded;
        private DangerWarningEvent _observedDangerEvent;
        private string _showcaseAnswer;
        private bool _automaticConfirmThisRun;
        private bool _dangerConsequenceVisualStarted;
        private bool _desktopWorldUiWasActive;
        private DesktopMouseLabController _desktopMouse;
        private VRStepFocusDirector _stepFocus;
        private readonly List<GameObject> _captureHiddenCanvases = new List<GameObject>();
        private bool _capturePresentationApplied;
        private int _previousTargetFrameRate;
        private int _previousVsyncCount;
        private float _previousTimeScale;
        private bool _previousRunInBackground;
        private bool _captureCameraLockActive;
        private Vector3 _captureLockedCameraPosition;
        private Quaternion _captureLockedCameraRotation;
        private float _captureLockedCameraFieldOfView;
        private GameObject _captureApparatusRoot;
        private Transform _captureDisplayWater;
        private Transform _captureDisplayAcid;
        private Renderer _captureDisplayWaterLiquid;
        private Renderer _captureDisplayAcidLiquid;
        private Vector3 _captureDisplayCenter;

        private void EnsureCaptureApparatus()
        {
            if (!IsAuthoredChemVRMainCapture()) return;

            LiquidContainer water = FindContainer(LiquidType.Water);
            LiquidContainer acid = FindContainer(LiquidType.ConcentratedSulfuricAcid);
            if (water == null || acid == null) return;

            // The capture must show the same authored glassware and station as
            // the learner sees, not a second set of cylinders and cubes.
            _captureDisplayCenter =
                (water.transform.position + acid.transform.position) * 0.5f;
            _captureDisplayWater = null;
            _captureDisplayAcid = null;
            _captureDisplayWaterLiquid = null;
            _captureDisplayAcidLiquid = null;
            Debug.Log("[ChemVR][Capture] 使用主场景真实酸稀释工位与器材。");
        }

        private void HideCaptureSourceStation()
        {
            GameObject station = GameObject.Find("Station_AcidDilution");
            if (station == null) return;
            Renderer[] renderers = station.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].enabled = false;
        }

        private static GameObject CreateDisplayCube(
            Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return go;
        }

        private static Transform CreateDisplayBottle(
            Transform parent, string name, Vector3 localPosition, Material glass,
            Material liquid, string label, out Renderer liquidRenderer)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Glass Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            body.transform.localScale = new Vector3(0.19f, 0.25f, 0.19f);
            RemoveCollider(body);
            Renderer bodyRenderer = body.GetComponent<Renderer>();
            if (bodyRenderer != null) bodyRenderer.sharedMaterial = glass;

            GameObject liquidObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            liquidObject.name = "Liquid";
            liquidObject.transform.SetParent(root.transform, false);
            liquidObject.transform.localPosition = new Vector3(0f, 0.21f, 0f);
            liquidObject.transform.localScale = new Vector3(0.145f, 0.18f, 0.145f);
            RemoveCollider(liquidObject);
            liquidRenderer = liquidObject.GetComponent<Renderer>();
            if (liquidRenderer != null) liquidRenderer.sharedMaterial = liquid;

            GameObject neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            neck.name = "Neck";
            neck.transform.SetParent(root.transform, false);
            neck.transform.localPosition = new Vector3(0f, 0.63f, 0f);
            neck.transform.localScale = new Vector3(0.085f, 0.10f, 0.085f);
            RemoveCollider(neck);
            Renderer neckRenderer = neck.GetComponent<Renderer>();
            if (neckRenderer != null) neckRenderer.sharedMaterial = glass;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "Cap";
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0.77f, 0f);
            cap.transform.localScale = new Vector3(0.105f, 0.035f, 0.105f);
            RemoveCollider(cap);
            Renderer capRenderer = cap.GetComponent<Renderer>();
            if (capRenderer != null) capRenderer.sharedMaterial = liquid;

            CreateDisplayText(root.transform, "Bottle Label", label,
                new Vector3(0f, 0.30f, -0.195f), 0.007f, 20,
                new Color(0.94f, 0.98f, 0.96f, 1f));
            return root.transform;
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider collider = go != null ? go.GetComponent<Collider>() : null;
            if (collider != null) Destroy(collider);
        }

        private static void CreateDisplayText(
            Transform parent, string name, string value, Vector3 localPosition,
            float characterSize, int fontSize, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            TextMesh text = go.AddComponent<TextMesh>();
            text.text = value;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = characterSize;
            text.fontSize = fontSize;
            text.color = color;
            text.richText = false;
        }

        private static Material CreateDisplayMaterial(
            string name, Color color, float emission, float smoothness)
        {
            return ChemVRMaterialFactory.CreateLit(name, color, 0.18f, smoothness, emission);
        }

        public bool IsPlaying => _showcase != null;

        private void Awake()
        {
            ServiceLocator.Register(this);
        }

        private void Start()
        {
            _camera = Camera.main;
            _cameraTransform = _camera != null ? _camera.transform : null;
            XROrigin origin = _camera != null ? _camera.GetComponentInParent<XROrigin>() : null;
            _viewRig = XRSettings.isDeviceActive && origin != null ? origin.transform : _cameraTransform;
            _flow = ServiceLocator.Get<ExperimentFlowController>();
            _danger = ServiceLocator.Get<DangerWarningController>();
            _qa = ServiceLocator.Get<AIQuestionAnswering>();
            _vrUi = ServiceLocator.Get<VRWorldSpaceUI>();
            CreateShowcaseOverlay();
        }

        private void Update()
        {
            AnimateBenchFocus();
            if (_evidenceHud != null && _evidenceHud.activeInHierarchy &&
                Time.unscaledTime >= _nextEvidenceHudRefresh)
            {
                _nextEvidenceHudRefresh = Time.unscaledTime + 0.12f;
                RefreshEvidenceHud();
            }
            if (_captureInteractionRoot != null && _captureInteractionRoot.activeInHierarchy)
                RefreshCaptureInteractionVisuals();
            if (!allowKeyboardLaunch) return;
            if (Input.GetKeyDown(videoCaptureHotkey))
            {
                PlayVideoCaptureShowcase();
            }
            else if (Input.GetKeyDown(showcaseHotkey))
            {
                PlayShowcase();
            }
        }

        private void LateUpdate()
        {
            // The authored desktop HUD and experiment controller can respond to
            // the danger event in the same frame by snapping Main Camera back
            // to the imported laboratory station. A capture must keep one
            // deliberate composition for every evidence frame, so restore the
            // showcase pose after all regular Update methods have run.
            if (!_captureCameraLockActive || !IsAuthoredChemVRMainCapture() ||
                XRSettings.isDeviceActive || _viewRig == null || _camera == null)
                return;

            _viewRig.SetPositionAndRotation(
                _captureLockedCameraPosition, _captureLockedCameraRotation);
            _camera.fieldOfView = _captureLockedCameraFieldOfView;
        }

        private void OnDestroy()
        {
            StopObservingDangerChoice();
            StopObservingDangerConsequence();
            StopObservingAnswer();
            RestoreCapturePresentationSettings();
            ServiceLocator.Unregister<VRShowcaseDirector>();
        }

        public void PlayShowcase()
        {
            StartShowcase(automaticallyConfirmDangerForVideo, false);
        }

        /// <summary>
        /// Dedicated capture entry point. F8 remains the presentation mode in
        /// which a student must choose; F9 is deliberately explicit so a
        /// recorded competition clip can be repeated without UI clicking.
        /// </summary>
        public void PlayVideoCaptureShowcase()
        {
            if (!ValidateCapturePrerequisites(out string failureReason))
            {
                Debug.LogError("[ChemVR][Showcase] 录屏预检失败：" + failureReason);
                return;
            }
            StartShowcase(true, true);
        }

        public bool ValidateCapturePrerequisites(out string failureReason)
        {
            if (_camera == null) _camera = Camera.main;
            if (_flow == null) _flow = ServiceLocator.Get<ExperimentFlowController>();
            if (_danger == null) _danger = ServiceLocator.Get<DangerWarningController>();

            if (_camera == null)
            {
                failureReason = "场景缺少 Main Camera。";
                return false;
            }
            if (_flow == null)
            {
                failureReason = "实验流程控制器尚未就绪。";
                return false;
            }
            if (_danger == null)
            {
                failureReason = "危险操作控制器尚未就绪。";
                return false;
            }
            if (FindContainer(LiquidType.Water) == null ||
                FindContainer(LiquidType.ConcentratedSulfuricAcid) == null)
            {
                failureReason = "缺少水或浓硫酸容器。";
                return false;
            }
            if (Screen.width < 1280 || Screen.height < 720)
            {
                failureReason = "录屏窗口低于 1280x720，请使用 1600x900 或更高分辨率。";
                return false;
            }

            failureReason = string.Empty;
            return true;
        }

        private void StartShowcase(bool automaticallyConfirm, bool capturePresentation)
        {
            StopShowcase();
            if (capturePresentation) ApplyCapturePresentationSettings();
            if (capturePresentation) EnsureCaptureApparatus();
            ConfigureOverlayCanvas();
            if (_desktopDemo == null) _desktopDemo = FindObjectOfType<DesktopDemoController>();
            _desktopDemo?.SetShowcaseCaptureMode(true);
            PrepareDesktopCaptureLayers(true);
            ShowcaseRuntimeRepair.SetCaptureMode(true);
            if (_desktopMouse == null) _desktopMouse = FindObjectOfType<DesktopMouseLabController>();
            _desktopMouse?.SetCameraMotionLocked(capturePresentation);
            _desktopMouse?.SetInputEnabled(!capturePresentation);
            _automaticConfirmThisRun = automaticallyConfirm;
            _showcase = StartCoroutine(ShowcaseRoutine());
        }

        public void PlaySafeShowcase()
        {
            StopShowcase();
            ConfigureOverlayCanvas();
            if (_desktopDemo == null) _desktopDemo = FindObjectOfType<DesktopDemoController>();
            _desktopDemo?.SetShowcaseCaptureMode(true);
            PrepareDesktopCaptureLayers(true);
            ShowcaseRuntimeRepair.SetCaptureMode(true);
            _showcase = StartCoroutine(SafeShowcaseRoutine());
        }

        public void StopShowcase()
        {
            if (_showcase != null) StopCoroutine(_showcase);
            _showcase = null;
            StopObservingDangerChoice();
            StopObservingDangerConsequence();
            StopObservingAnswer();
            _danger?.ResetForReplay();
            AutoPourDemo.ResetAllForReplay();
            RestoreCamera();
            SetOverlay(false, string.Empty, string.Empty, 0f, false);
            _desktopDemo?.SetShowcaseCaptureMode(false);
            PrepareDesktopCaptureLayers(false);
            ShowcaseRuntimeRepair.SetCaptureMode(false);
            _captureCameraLockActive = false;
            _desktopMouse?.SetCameraMotionLocked(false);
            _desktopMouse?.SetInputEnabled(true);
            RestoreCapturePresentationSettings();
            _automaticConfirmThisRun = false;
        }

        private void ApplyCapturePresentationSettings()
        {
            if (_capturePresentationApplied) return;
            _capturePresentationApplied = true;
            _previousTargetFrameRate = Application.targetFrameRate;
            _previousVsyncCount = QualitySettings.vSyncCount;
            _previousTimeScale = Time.timeScale;
            _previousRunInBackground = Application.runInBackground;

            // The capture executable should keep rendering when the recorder
            // briefly steals focus, with a stable desktop cadence.
            Application.runInBackground = true;
            Application.targetFrameRate = XRSettings.isDeviceActive ? 90 : 60;
            QualitySettings.vSyncCount = 0;
            Time.timeScale = 1f;

            if (_camera != null)
            {
                _camera.nearClipPlane = 0.03f;
                _camera.farClipPlane = Mathf.Max(_camera.farClipPlane, 80f);
            }

            if (FindContainer(LiquidType.Water) == null ||
                FindContainer(LiquidType.ConcentratedSulfuricAcid) == null)
            {
                Debug.LogError("[ChemVR][Showcase] 录屏预检失败：缺少水或浓硫酸容器。");
            }
        }

        private void RestoreCapturePresentationSettings()
        {
            if (!_capturePresentationApplied) return;
            Application.targetFrameRate = _previousTargetFrameRate;
            QualitySettings.vSyncCount = _previousVsyncCount;
            Time.timeScale = _previousTimeScale;
            Application.runInBackground = _previousRunInBackground;
            _capturePresentationApplied = false;
        }

        private void PrepareDesktopCaptureLayers(bool capture)
        {
            if (XRSettings.isDeviceActive) return;
            if (_desktopMouse == null) _desktopMouse = FindObjectOfType<DesktopMouseLabController>();
            _desktopMouse?.SetShowcaseCaptureMode(capture);

            if (_vrUi == null) _vrUi = ServiceLocator.Get<VRWorldSpaceUI>();
            if (_vrUi == null) _vrUi = FindObjectOfType<VRWorldSpaceUI>();
            if (_stepFocus == null) _stepFocus = FindObjectOfType<VRStepFocusDirector>();
            _stepFocus?.SetShowcaseMode(capture);
            if (capture)
            {
                _captureHiddenCanvases.Clear();
                Canvas[] canvases = FindObjectsOfType<Canvas>(true);
                foreach (Canvas canvas in canvases)
                {
                    if (canvas == null || canvas.gameObject == _overlayCanvas?.gameObject) continue;
                    string canvasName = canvas.name ?? string.Empty;
                    string rootName = canvas.transform.root != null ? canvas.transform.root.name : string.Empty;
                    bool legacyLabCanvas = canvasName.IndexOf("LabUI_Canvas", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        rootName.IndexOf("VR_LabUI", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (legacyLabCanvas && canvas.gameObject.activeSelf)
                    {
                        _captureHiddenCanvases.Add(canvas.gameObject);
                        canvas.gameObject.SetActive(false);
                    }
                    bool singleStepHud = canvasName.IndexOf("VR Single Step HUD", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (singleStepHud && canvas.gameObject.activeSelf)
                    {
                        _captureHiddenCanvases.Add(canvas.gameObject);
                        canvas.gameObject.SetActive(false);
                    }
                }
            }
            else
            {
                for (int i = 0; i < _captureHiddenCanvases.Count; i++)
                {
                    if (_captureHiddenCanvases[i] != null) _captureHiddenCanvases[i].SetActive(true);
                }
                _captureHiddenCanvases.Clear();
            }
            if (_vrUi == null || _vrUi.mainPanel == null)
            {
                if (capture)
                {
                    Canvas[] canvases = FindObjectsOfType<Canvas>(true);
                    foreach (Canvas canvas in canvases)
                    {
                        if (canvas == null || canvas.gameObject == _overlayCanvas?.gameObject) continue;
                        if (canvas.name.IndexOf("VR", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            canvas.name.IndexOf("LabUI", System.StringComparison.OrdinalIgnoreCase) >= 0)
                            canvas.gameObject.SetActive(false);
                    }
                }
                return;
            }
            if (capture)
            {
                _desktopWorldUiWasActive = _vrUi.mainPanel.activeSelf;
                _vrUi.mainPanel.SetActive(false);
            }
            else if (_desktopWorldUiWasActive)
            {
                _vrUi.mainPanel.SetActive(true);
            }
        }

        private IEnumerator ShowcaseRoutine()
        {
            PrepareFlow();
            yield return FocusBench("AI SAFETY GUARD ONLINE", "多模态操作监测已启动", 0.12f);
            yield return new WaitForSecondsRealtime(0.6f);

            SetOverlay(true, "STEP 1  |  正确操作", "酸入水，AI 持续监测倾角、顺序与温度", 0.34f, false);
            ReportShowcaseStage("SHOWCASE_SAFE_PATH");
            AutoPourDemo.PlaySafeAcidIntoWater();
            yield return new WaitForSecondsRealtime(4.4f);

            SetOverlay(true, "STEP 2  |  AI 提前拦截", "识别到水入浓硫酸，风险等级：CRITICAL", 0.72f, true);
            if (!IsAuthoredChemVRMainCapture())
                SetBenchFocus(GetBenchCenter(), true);
            yield return new WaitForSecondsRealtime(0.7f);
            AutoPourDemo.PlayDangerWaterIntoAcid();

            if (_danger == null) _danger = ServiceLocator.Get<DangerWarningController>();
            float timeout = 12f;
            while (_danger != null && !_danger.IsAwaitingConfirmation() && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            bool dangerDecisionReady = _danger != null && _danger.IsAwaitingConfirmation();
            if (dangerDecisionReady)
            {
                // The stage must follow the controller's real transition to
                // confirmation. The preceding overlay only announces the
                // intended operation and is not evidence of an AI intercept.
                ReportShowcaseStage("SHOWCASE_AI_INTERCEPT");
                BeginObservingDangerChoice(_danger.GetCurrentDangerEvent());
                // The live showcase must preserve the learner's agency. Only
                // the dedicated F9 recording preset is allowed to advertise
                // its deterministic double-confirmation sequence.
                string decisionPrompt = _automaticConfirmThisRun
                    ? "录制预设将完成二次确认，并记录风险行为与可控后果"
                    : "学生可取消操作，或完成二次确认后继续体验危险后果";
                SetOverlay(true, "STUDENT DECISION", decisionPrompt, 0.86f, true);
                ReportShowcaseStage("SHOWCASE_STUDENT_DECISION");
                if (_automaticConfirmThisRun)
                {
                    yield return new WaitForSecondsRealtime(1.1f);
                    _danger.ConfirmProceed();
                    yield return new WaitForSecondsRealtime(0.25f);
                    if (_danger.IsAwaitingConfirmation()) _danger.ConfirmProceed();
                }
                float decisionTimeout = Mathf.Max(3f, decisionTimeoutSeconds);
                while (!_decisionResolved && decisionTimeout > 0f)
                {
                    decisionTimeout -= Time.unscaledDeltaTime;
                    yield return null;
                }

                if (!_decisionResolved)
                {
                    // A failed controller ray, missing XR input module, or an
                    // interrupted recording must not leave the director in an
                    // unbounded wait. End on the safe side and make the cause
                    // visible in the same overlay used by the recording.
                    yield return AbortShowcase("等待学生选择超时，演示已安全退出");
                    yield break;
                }

                StopObservingDangerChoice();
                if (_studentProceeded)
                {
                    BeginObservingDangerConsequence();
                    SetOverlay(true, "DANGER POUR CONFIRMED", "二次确认完成：正在以虚拟液体重现水入酸，混合后显示可控后果", 0.90f, true);
                    yield return WaitForDangerConsequenceVisual(6f);
                    if (!_dangerConsequenceVisualStarted)
                    {
                        StopObservingDangerConsequence();
                        yield return AbortShowcase("已确认危险操作，但未检测到后果可视化，演示已安全退出");
                        yield break;
                    }
                    StopObservingDangerConsequence();
                    SetOverlay(true, "CONSEQUENCE SIMULATED", "二次确认完成：放热、蒸汽与飞溅后果正在可视化", 0.93f, true);
                    ReportShowcaseStage("SHOWCASE_CONSEQUENCE");
                    // The visual-start signal is emitted only after the pour
                    // reaches the receiver, so this phase proves the visible
                    // consequence rather than merely the confirmation click.
                    yield return new WaitForSecondsRealtime(3.2f);
                    yield return WaitForDangerExperienceComplete(6f);
                }
                else
                {
                    SetOverlay(true, "SAFE EXIT RECORDED", "已取消危险操作：AI 保留选择记录并推荐正确路径", 0.93f, false);
                    ReportShowcaseStage("SHOWCASE_SAFE_EXIT");
                    yield return new WaitForSecondsRealtime(1.8f);
                }
            }
            else
            {
                // A showcase without a confirmed AI interception is not
                // evidence of the safety chain. Stop here and make the
                // missing controller/timeout visible to the recording.
                string reason = _danger == null
                    ? "未找到危险控制器，演示已安全退出"
                    : "12 秒内未收到危险确认，演示已安全退出";
                yield return AbortShowcase(reason);
                yield break;
            }

            if (includeAiQuestionInShowcase)
            {
                yield return PlayAiQuestionStage();
            }
            SetOverlay(true, "LEARNING ANALYTICS", "风险行为、问答与步骤表现已同步至教师端", 1f, false);
            ReportShowcaseStage("SHOWCASE_ANALYTICS");
            yield return new WaitForSecondsRealtime(2.3f);
            RestoreCamera();
            SetOverlay(false, string.Empty, string.Empty, 0f, false);
            _desktopDemo?.SetShowcaseCaptureMode(false);
            PrepareDesktopCaptureLayers(false);
            ShowcaseRuntimeRepair.SetCaptureMode(false);
            _captureCameraLockActive = false;
            _desktopMouse?.SetCameraMotionLocked(false);
            _desktopMouse?.SetInputEnabled(true);
            RestoreCapturePresentationSettings();
            _automaticConfirmThisRun = false;
            _showcase = null;
        }

        private IEnumerator AbortShowcase(string reason)
        {
            StopObservingDangerChoice();
            StopObservingDangerConsequence();
            StopObservingAnswer();
            AutoPourDemo.ResetAllForReplay();
            _danger?.ResetForReplay();
            SetOverlay(true, "SHOWCASE ABORTED", reason, 0f, true);
            yield return new WaitForSecondsRealtime(2.4f);
            RestoreCamera();
            SetOverlay(false, string.Empty, string.Empty, 0f, false);
            _desktopDemo?.SetShowcaseCaptureMode(false);
            PrepareDesktopCaptureLayers(false);
            ShowcaseRuntimeRepair.SetCaptureMode(false);
            _captureCameraLockActive = false;
            _desktopMouse?.SetCameraMotionLocked(false);
            _desktopMouse?.SetInputEnabled(true);
            RestoreCapturePresentationSettings();
            _automaticConfirmThisRun = false;
            _showcase = null;
        }

        private IEnumerator WaitForDangerExperienceComplete(float timeout)
        {
            if (_danger == null) yield break;

            float remaining = Mathf.Max(0.1f, timeout);
            while (remaining > 0f && (_danger.GetCurrentState() == DangerResponseState.ConfirmedProceed ||
                                      _danger.GetCurrentState() == DangerResponseState.DangerPlaying))
            {
                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator SafeShowcaseRoutine()
        {
            PrepareFlow();
            yield return FocusBench("CHEMVR SMART LAB", "AI + VR 高风险实验虚拟仿真", 0.1f);
            SetOverlay(true, "SAFE DILUTION", "浓硫酸沿器壁缓慢加入水中，并持续搅拌散热", 0.42f, false);
            AutoPourDemo.PlaySafeAcidIntoWater();
            yield return new WaitForSecondsRealtime(4.8f);
            SetOverlay(true, "AI FEEDBACK", "温度升高已被感知，生成个性化安全提示", 1f, false);
            yield return new WaitForSecondsRealtime(2f);
            RestoreCamera();
            SetOverlay(false, string.Empty, string.Empty, 0f, false);
            _desktopDemo?.SetShowcaseCaptureMode(false);
            PrepareDesktopCaptureLayers(false);
            ShowcaseRuntimeRepair.SetCaptureMode(false);
            _captureCameraLockActive = false;
            _desktopMouse?.SetCameraMotionLocked(false);
            _desktopMouse?.SetInputEnabled(true);
            RestoreCapturePresentationSettings();
            _automaticConfirmThisRun = false;
            _showcase = null;
        }

        private void PrepareFlow()
        {
            if (_flow == null) _flow = ServiceLocator.Get<ExperimentFlowController>();
            if (_flow == null) return;

            bool startedNewExperiment = false;
            if (!_flow.IsExperimentActive && _flow.availableExperiments != null && _flow.availableExperiments.Length > 0)
            {
                _flow.SelectExperiment(0);
                startedNewExperiment = true;
            }
            // Each intentional replay must have an isolated evidence chain in
            // the teacher console. This does not reset the learner's current
            // step or fabricate a new experiment result.
            if (!startedNewExperiment) _flow.BeginTelemetryRun();
        }

        private void ReportShowcaseStage(string stage)
        {
            if (_flow == null) _flow = ServiceLocator.Get<ExperimentFlowController>();
            _flow?.ReportShowcaseStage(stage);
        }

        private IEnumerator FocusBench(string title, string subtitle, float progress)
        {
            if (_camera == null)
            {
                _camera = Camera.main;
                _cameraTransform = _camera != null ? _camera.transform : null;
                XROrigin origin = _camera != null ? _camera.GetComponentInParent<XROrigin>() : null;
                _viewRig = XRSettings.isDeviceActive && origin != null ? origin.transform : _cameraTransform;
            }

            LiquidContainer water = FindContainer(LiquidType.Water);
            LiquidContainer acid = FindContainer(LiquidType.ConcentratedSulfuricAcid);
            if (_viewRig == null || _cameraTransform == null || water == null || acid == null) yield break;

            _restPosition = _viewRig.position;
            _restRotation = _viewRig.rotation;
            Vector3 target = IsAuthoredChemVRMainCapture() && _captureApparatusRoot != null
                ? _captureDisplayCenter + Vector3.up * 0.38f
                : (water.transform.position + acid.transform.position) * 0.5f + Vector3.up * 0.18f;
            bool preserveAuthoredCamera = XRSettings.isDeviceActive;
            // The standalone desktop mirror has no bound PlayableDirector
            // camera. Let the showcase place the camera over the active
            // dilution bench so the apparatus remains visible behind the
            // evidence HUD. Headsets still keep their physical camera pose.
            if (!preserveAuthoredCamera)
                SetBenchFocus(target, false);
            // Moving an HMD camera programmatically is uncomfortable and can
            // induce motion sickness. The headset uses a clear spatial focus
            // cue. Desktop capture uses a dedicated, elevated composition:
            // the authored PlayableDirector is disabled in the standalone
            // player because its editor-only camera binding is unavailable.
            if (XRSettings.isDeviceActive || preserveAuthoredCamera)
            {
                SetOverlay(true, title, subtitle, progress, false);
                _cameraWasFocused = false;
                yield break;
            }
            // Stay inside the authored front wall (z ~= 0) while lifting the
            // eye line above the bench. A farther-back position would sit
            // outside the room and record the wall instead of the apparatus.
            // A closer, slightly lower desktop composition gives the actual
            // glassware the first read and uses the authored backdrop as a
            // controlled frame instead of leaving empty wall above the bench.
            // Capture gets a deliberate apparatus close-up. The earlier
            // wide composition made the imported lab dominate the frame and
            // reduced the actual reagent pair to a row of tiny bottles.
            Vector3 desiredPosition = IsAuthoredChemVRMainCapture()
                ? target + new Vector3(-0.03f, 0.60f, -2.65f)
                : target + new Vector3(-0.08f, 0.28f, -0.62f);
            Vector3 lookTarget = IsAuthoredChemVRMainCapture()
                ? target + new Vector3(0f, 0.02f, 0.05f)
                : target + new Vector3(-0.02f, 0.08f, 0.08f);
            if (_camera != null)
            {
                _camera.fieldOfView = IsAuthoredChemVRMainCapture() ? 39f : 34f;
                _camera.nearClipPlane = 0.03f;
                _camera.farClipPlane = Mathf.Max(_camera.farClipPlane, 80f);
            }
            Quaternion desiredRotation = Quaternion.LookRotation(lookTarget - desiredPosition, Vector3.up);
            if (IsAuthoredChemVRMainCapture())
                Debug.Log("[ChemVR][Capture] 桌面特写机位: " + desiredPosition.ToString("F2") +
                    " -> " + lookTarget.ToString("F2"));

            SetOverlay(true, title, subtitle, progress, false);
            float elapsed = 0f;
            while (elapsed < cameraBlendSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / cameraBlendSeconds);
                _viewRig.position = Vector3.Lerp(_restPosition, desiredPosition, t);
                _viewRig.rotation = Quaternion.Slerp(_restRotation, desiredRotation, t);
                yield return null;
            }
            if (IsAuthoredChemVRMainCapture())
            {
                _captureLockedCameraPosition = desiredPosition;
                _captureLockedCameraRotation = desiredRotation;
                _captureLockedCameraFieldOfView = _camera != null ? _camera.fieldOfView : 39f;
                _captureCameraLockActive = true;
            }
            _cameraWasFocused = true;
        }

        private static bool IsAuthoredChemVRMainCapture()
        {
            if (!string.Equals(SceneManager.GetActiveScene().name, "ChemVRMain",
                StringComparison.OrdinalIgnoreCase))
                return false;

            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-chemvr-capture", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void RestoreCamera()
        {
            if (_cameraWasFocused && _viewRig != null)
            {
                _viewRig.position = _restPosition;
                _viewRig.rotation = _restRotation;
            }
            _cameraWasFocused = false;
            if (_benchFocus != null) _benchFocus.SetActive(false);
        }

        private Vector3 GetBenchCenter()
        {
            LiquidContainer water = FindContainer(LiquidType.Water);
            LiquidContainer acid = FindContainer(LiquidType.ConcentratedSulfuricAcid);
            if (water != null && acid != null)
                return (water.transform.position + acid.transform.position) * 0.5f + Vector3.up * 0.18f;
            return Vector3.zero;
        }

        private void SetBenchFocus(Vector3 position, bool danger)
        {
            if (IsAuthoredChemVRMainCapture())
            {
                // The evidence HUD and spatial ray already communicate focus
                // in capture mode. A physical focus cylinder becomes an
                // oversized foreground disc at the tighter camera distance.
                if (_benchFocus != null) _benchFocus.SetActive(false);
                return;
            }

            if (_benchFocus == null)
            {
                _benchFocus = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _benchFocus.name = "ChemVR Showcase Focus";
                Collider focusCollider = _benchFocus.GetComponent<Collider>();
                if (focusCollider != null) Destroy(focusCollider);
                _benchFocus.transform.localScale = new Vector3(0.30f, 0.004f, 0.30f);
                Renderer renderer = _benchFocus.GetComponent<Renderer>();
                if (renderer != null)
                    renderer.material = ChemVRMaterialFactory.CreateLit(
                        "ChemVR Focus Marker", Color.white, 0.05f, 0.6f, 0.25f);
                Light focusLight = _benchFocus.AddComponent<Light>();
                focusLight.type = LightType.Point;
                focusLight.range = 1.25f;
                focusLight.shadows = LightShadows.None;
            }

            _benchFocus.transform.position = position - Vector3.up * 0.13f;
            _benchFocusDanger = danger;
            _benchFocus.SetActive(true);
            Color color = danger ? VRUIStyle.DangerBright : VRUIStyle.AccentBright;
            Renderer focusRenderer = _benchFocus.GetComponent<Renderer>();
            if (focusRenderer != null && focusRenderer.material != null)
            {
                focusRenderer.material.color = color;
                if (focusRenderer.material.HasProperty("_EmissionColor"))
                {
                    focusRenderer.material.EnableKeyword("_EMISSION");
                    focusRenderer.material.SetColor("_EmissionColor", color * (danger ? 1.35f : 0.8f));
                }
            }
            Light focusLightComponent = _benchFocus.GetComponent<Light>();
            if (focusLightComponent != null)
            {
                focusLightComponent.color = color;
                focusLightComponent.intensity = danger ? 2.4f : 1.35f;
            }
        }

        private void AnimateBenchFocus()
        {
            if (_benchFocus == null || !_benchFocus.activeInHierarchy) return;

            // A restrained pulse keeps the transfer target readable in a
            // desktop mirror and in a headset without adding camera shake.
            float pulse = 0.90f + 0.10f * Mathf.Sin(Time.unscaledTime * 4.2f);
            _benchFocus.transform.localScale = new Vector3(0.30f * pulse, 0.004f, 0.30f * pulse);
            Light light = _benchFocus.GetComponent<Light>();
            if (light != null)
            {
                float baseIntensity = _benchFocusDanger ? 2.4f : 1.35f;
                light.intensity = baseIntensity * (0.92f + 0.08f * pulse);
            }
        }

        private void BeginObservingDangerChoice(DangerWarningEvent dangerEvent)
        {
            StopObservingDangerChoice();
            _decisionResolved = false;
            _studentProceeded = false;
            _observedDangerEvent = dangerEvent;
            if (_danger == null) return;
            _danger.OnStudentProceeded += HandleStudentProceeded;
            _danger.OnStudentCancelled += HandleStudentCancelled;
        }

        private void StopObservingDangerChoice()
        {
            if (_danger != null)
            {
                _danger.OnStudentProceeded -= HandleStudentProceeded;
                _danger.OnStudentCancelled -= HandleStudentCancelled;
            }
            _observedDangerEvent = null;
        }

        private void BeginObservingDangerConsequence()
        {
            StopObservingDangerConsequence();
            _dangerConsequenceVisualStarted = false;
            AutoPourDemo.OnDangerConsequenceVisualStarted += HandleDangerConsequenceVisualStarted;
        }

        private void StopObservingDangerConsequence()
        {
            AutoPourDemo.OnDangerConsequenceVisualStarted -= HandleDangerConsequenceVisualStarted;
            _dangerConsequenceVisualStarted = false;
        }

        private void HandleDangerConsequenceVisualStarted()
        {
            _dangerConsequenceVisualStarted = true;
        }

        private IEnumerator WaitForDangerConsequenceVisual(float timeout)
        {
            float remaining = Mathf.Max(0.1f, timeout);
            while (!_dangerConsequenceVisualStarted && remaining > 0f)
            {
                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private void HandleStudentProceeded(DangerWarningEvent dangerEvent)
        {
            if (dangerEvent != _observedDangerEvent) return;
            _studentProceeded = true;
            _decisionResolved = true;
        }

        private void HandleStudentCancelled(DangerWarningEvent dangerEvent)
        {
            if (dangerEvent != _observedDangerEvent) return;
            _studentProceeded = false;
            _decisionResolved = true;
        }

        private IEnumerator PlayAiQuestionStage()
        {
            if (_qa == null) _qa = ServiceLocator.Get<AIQuestionAnswering>();
            if (_qa == null) yield break;

            _showcaseAnswer = string.Empty;
            _qa.OnAnswerReceived += HandleShowcaseAnswer;
            // This recording preset injects a deterministic text question so
            // the clip remains repeatable without a microphone. Do not label
            // it as voice recognition; live voice is demonstrated separately.
            SetOverlay(true, "AI SAFETY Q&A", "学生提问：浓硫酸应该怎样稀释？", 0.97f, false);
            _qa.AskQuestion("浓硫酸应该怎么稀释？");

            float timeout = 3.5f;
            while (string.IsNullOrWhiteSpace(_showcaseAnswer) && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            // The backend request remains in flight when a local Java service
            // is cold-starting or temporarily unavailable. Keep the capture
            // deterministic by showing the same safety answer from the local
            // knowledge base after the short presentation window; the normal
            // interactive path still prefers the backend response above.
            if (string.IsNullOrWhiteSpace(_showcaseAnswer))
            {
                _showcaseAnswer = "浓硫酸应沿器壁缓慢加入水中并不断搅拌，严禁水入酸。";
                _qa.DisplayExternalAnswer(_showcaseAnswer);
            }

            if (!string.IsNullOrWhiteSpace(_showcaseAnswer))
            {
                SetOverlay(true, "AI SAFETY ANSWER", CompactAnswer(_showcaseAnswer), 0.98f, false);
                yield return new WaitForSecondsRealtime(2.2f);
            }
            StopObservingAnswer();
        }

        private void HandleShowcaseAnswer(string answer)
        {
            if (!string.IsNullOrWhiteSpace(answer)) _showcaseAnswer = answer;
        }

        private void StopObservingAnswer()
        {
            if (_qa != null) _qa.OnAnswerReceived -= HandleShowcaseAnswer;
        }

        private static string CompactAnswer(string answer)
        {
            string compact = answer.Replace('\r', ' ').Replace('\n', ' ').Trim();
            const int maxCharacters = 44;
            return compact.Length > maxCharacters ? compact.Substring(0, maxCharacters) + "..." : compact;
        }

        private static LiquidContainer FindContainer(LiquidType type)
        {
            bool capture = IsAuthoredChemVRMainCapture();
            string preferredName = capture
                ? (type == LiquidType.Water ? "Reagent_Water" :
                    type == LiquidType.ConcentratedSulfuricAcid ? "Reagent_ConcentratedSulfuricAcid" : string.Empty)
                : (type == LiquidType.Water ? "Water Beaker" :
                    type == LiquidType.ConcentratedSulfuricAcid ? "Acid Beaker" : string.Empty);
            if (!string.IsNullOrEmpty(preferredName))
            {
                GameObject preferredObject = GameObject.Find(preferredName);
                LiquidContainer preferred = preferredObject != null
                    ? preferredObject.GetComponentInChildren<LiquidContainer>(true)
                    : null;
                if (preferred != null) return preferred;
            }

            LiquidContainer[] containers = FindObjectsOfType<LiquidContainer>(true);
            for (int i = 0; i < containers.Length; i++)
            {
                if (containers[i] != null && containers[i].type == type) return containers[i];
            }
            return null;
        }

        private void CreateShowcaseOverlay()
        {
            if (_overlay != null) return;
            var canvasGo = new GameObject("ChemVR Showcase Overlay", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            _overlayCanvas = canvasGo.GetComponent<Canvas>();
            ConfigureOverlayCanvas();
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);

            _overlay = new GameObject("ShowcaseStatus", typeof(RectTransform), typeof(Image));
            _overlay.transform.SetParent(canvasGo.transform, false);
            RectTransform card = _overlay.GetComponent<RectTransform>();
            card.anchorMin = new Vector2(0.5f, 1f);
            card.anchorMax = new Vector2(0.5f, 1f);
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(0f, -22f);
            card.sizeDelta = new Vector2(760f, 94f);
            Image cardImage = _overlay.GetComponent<Image>();
            cardImage.sprite = VRUIStyle.RoundedRect;
            cardImage.type = Image.Type.Sliced;
            cardImage.color = VRUIStyle.GlassPanelRaised;
            Outline outline = _overlay.AddComponent<Outline>();
            outline.effectColor = VRUIStyle.Hairline;
            outline.effectDistance = new Vector2(1f, -1f);

            _phaseText = CreateText("Phase", _overlay.transform, 23f, new Vector2(26f, -18f), new Vector2(700f, 28f), TextAlignmentOptions.Left);
            _telemetryText = CreateText("Telemetry", _overlay.transform, 15f, new Vector2(26f, -50f), new Vector2(700f, 22f), TextAlignmentOptions.Left);

            var track = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(_overlay.transform, false);
            RectTransform trackRect = track.GetComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0f, 0f);
            trackRect.anchorMax = new Vector2(1f, 0f);
            trackRect.offsetMin = new Vector2(26f, 12f);
            trackRect.offsetMax = new Vector2(-26f, 18f);
            Image trackImage = track.GetComponent<Image>();
            trackImage.sprite = VRUIStyle.RoundedRect;
            trackImage.type = Image.Type.Sliced;
            trackImage.color = new Color(0.02f, 0.08f, 0.10f, 0.92f);

            var fill = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            _telemetryFill = fill.GetComponent<Image>();
            _telemetryFill.sprite = VRUIStyle.RoundedRect;
            _telemetryFill.type = Image.Type.Filled;
            _telemetryFill.fillMethod = Image.FillMethod.Horizontal;
            _telemetryFill.fillAmount = 0f;
            CreateEvidenceHud(canvasGo.transform);
            CreateCaptureInteractionVisuals();
            _overlay.SetActive(false);
        }

        private void CreateEvidenceHud(Transform parent)
        {
            if (_evidenceHud != null) return;

            _evidenceHud = new GameObject("ChemVR Technical Evidence HUD", typeof(RectTransform));
            _evidenceHud.transform.SetParent(parent, false);
            var hudRect = _evidenceHud.GetComponent<RectTransform>();
            hudRect.anchorMin = Vector2.zero;
            hudRect.anchorMax = Vector2.one;
            hudRect.offsetMin = Vector2.zero;
            hudRect.offsetMax = Vector2.zero;
            hudRect.pivot = new Vector2(0.5f, 0.5f);

            _hudVrText = CreateEvidencePanel(
                "XRInteractionPanel", _evidenceHud.transform,
                new Vector2(28f, 720f), new Vector2(340f, 132f),
                "CHEMVR  //  DESKTOP LAB",
                "WINDOWS PLAYER   READY\nMOUSE INPUT      ENABLED\nPOUR LOGIC       REPLAYED\nLOCAL RUN        ACTIVE",
                VRUIStyle.AccentBright);

            _hudFlowText = CreateEvidencePanel(
                "ExperimentFlowPanel", _evidenceHud.transform,
                new Vector2(1232f, 720f), new Vector2(340f, 132f),
                "EXPERIMENT  //  ACID DILUTION",
                "STEP  -- / --\nTIMELINE   0%\nFOCUS      ACTIVE BENCH\nMENTOR     READY",
                VRUIStyle.Success);

            _hudSafetyText = CreateEvidencePanel(
                "SafetyPipelinePanel", _evidenceHud.transform,
                new Vector2(28f, 24f), new Vector2(390f, 158f),
                "AI SAFETY PIPELINE / LIVE",
                "OPERATION      H2O -> H2SO4\nVISION         POSE TRACKING\nRISK            CRITICAL 3/3\nINTERCEPT       POSTED\nCONFIRMATION    DOUBLE CHECK\nDECISION        WAITING",
                VRUIStyle.DangerBright);

            _hudTelemetryText = CreateEvidencePanel(
                "ReactionTelemetryPanel", _evidenceHud.transform,
                new Vector2(1182f, 24f), new Vector2(390f, 158f),
                "REACTION TELEMETRY",
                "TEMP           24.6 C\npH             6.8\nFLOW           2.4 mL/s\nREACTION       34%\nSTATE          OBSERVING",
                new Color(0.45f, 0.82f, 1f, 1f));

            _hudLiveDashboardText = CreateEvidencePanel(
                "LiveTeacherDashboardPanel", _evidenceHud.transform,
                new Vector2(460f, 730f), new Vector2(680f, 96f),
                "LIVE TEACHER COMMAND CENTER  /  DEMO DATA",
                "SESSION   01 ACTIVE       STUDENT   DEMO-001\n" +
                "EXPERIMENT 酸碱中和反应   STAGE     STEP 01/06 · 34%\n" +
                "DEVICE    DESKTOP MIRROR  XR ROUTE  OPENXR · 6DOF\n" +
                "AI        SAFETY ONLINE    VISION TRACKING · QA READY\n" +
                "PROBE     CAPTURE AGENT    FRAMES  0/5 · ERR 0\n" +
                "SYNC      LOCAL API        /progress · /danger/intercept · /qa",
                new Color(0.94f, 0.73f, 0.27f, 1f));
            _hudLiveDashboardImage = _hudLiveDashboardText.transform.parent.GetComponent<Image>();

            _hudSyncText = CreateEvidencePanel(
                "TeacherSyncPanel", _evidenceHud.transform,
                new Vector2(470f, 28f), new Vector2(660f, 54f),
                "CAPTURE PROBE / TEACHER SYNC",
                "PROBE --  |  RUN --  |  POST /danger/intercept  /progress  /qa  |  BACKEND --",
                VRUIStyle.SecondaryText);

            _hudInteractionText = CreateEvidencePanel(
                "DesktopInteractionTracePanel", _evidenceHud.transform,
                new Vector2(470f, 28f), new Vector2(660f, 54f),
                "DESKTOP INTERACTION / RUNTIME",
                "MOUSE AIM  ·  KEYBOARD FLOW  ·  TARGET LOCK  ·  POUR STREAM  ·  LOCAL FEEDBACK",
                VRUIStyle.AccentBright);

            CreateVrTechnicalStage(_evidenceHud.transform);
            // Keep the detailed proof diagram in the hierarchy for debugging,
            // but leave the apparatus as the visual subject of a capture.
            // The real ray, target halo, and pour path remain in the scene.
            _hudLiveDashboardText.transform.parent.gameObject.SetActive(false);
            _hudSyncText.transform.parent.gameObject.SetActive(false);
            _vrTechnicalStage.SetActive(false);
            _evidenceHud.SetActive(false);
        }

        private void CreateVrTechnicalStage(Transform parent)
        {
            if (_vrTechnicalStage != null) return;

            _vrTechnicalStage = new GameObject(
                "XR Technical Interaction Stage",
                typeof(RectTransform),
                typeof(Image));
            _vrTechnicalStage.transform.SetParent(parent, false);
            RectTransform stageRect = _vrTechnicalStage.GetComponent<RectTransform>();
            stageRect.anchorMin = Vector2.zero;
            stageRect.anchorMax = Vector2.zero;
            stageRect.pivot = Vector2.zero;
            stageRect.anchoredPosition = new Vector2(365f, 225f);
            stageRect.sizeDelta = new Vector2(870f, 280f);

            _vrTechnicalStageImage = _vrTechnicalStage.GetComponent<Image>();
            _vrTechnicalStageImage.sprite = VRUIStyle.RoundedRect;
            _vrTechnicalStageImage.type = Image.Type.Sliced;
            _vrTechnicalStageImage.color = new Color(0.015f, 0.045f, 0.075f, 0.96f);
            Outline stageOutline = _vrTechnicalStage.AddComponent<Outline>();
            stageOutline.effectColor = new Color(0.28f, 0.88f, 1f, 0.92f);
            stageOutline.effectDistance = new Vector2(2f, -2f);

            TMP_Text title = CreateText(
                "XRStageTitle",
                _vrTechnicalStage.transform,
                17f,
                new Vector2(20f, -14f),
                new Vector2(510f, 26f),
                TextAlignmentOptions.Left);
            title.text = "XR INTERACTION STAGE  /  SPATIAL PROOF";
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 2f;
            title.color = VRUIStyle.AccentBright;
            title.enableWordWrapping = false;

            TMP_Text runtime = CreateText(
                "XRStageRuntime",
                _vrTechnicalStage.transform,
                12f,
                new Vector2(640f, -17f),
                new Vector2(205f, 22f),
                TextAlignmentOptions.Right);
            runtime.text = "OPENXR  ·  XRIT  ·  90HZ";
            runtime.fontStyle = FontStyles.Bold;
            runtime.color = new Color(0.68f, 0.86f, 0.94f, 1f);
            runtime.enableWordWrapping = false;

            _vrStageStatusText = CreateText(
                "XRStageStatus",
                _vrTechnicalStage.transform,
                13f,
                new Vector2(20f, -47f),
                new Vector2(720f, 22f),
                TextAlignmentOptions.Left);
            _vrStageStatusText.text = "DESKTOP MIRROR  |  CONTROLLER POSE  |  RAYCAST  |  TARGET LOCK";
            _vrStageStatusText.color = new Color(0.72f, 0.86f, 0.90f, 1f);
            _vrStageStatusText.enableWordWrapping = false;

            // Controller silhouette: a head, grip body, and glowing aim tip.
            _vrStageControllerBody = CreateStageImage(
                "XRStageControllerGrip", _vrTechnicalStage.transform,
                new Vector2(115f, 108f), new Vector2(44f, 94f),
                VRUIStyle.RoundedRect, VRUIStyle.AccentBright);
            _vrStageControllerBody.type = Image.Type.Sliced;
            _vrStageControllerHead = CreateStageImage(
                "XRStageControllerHead", _vrTechnicalStage.transform,
                new Vector2(115f, 171f), new Vector2(72f, 52f),
                VRUIStyle.RoundedRect, new Color(0.16f, 0.48f, 0.56f, 1f));
            _vrStageControllerHead.type = Image.Type.Sliced;
            _vrStageControllerTip = CreateStageImage(
                "XRStageControllerTip", _vrTechnicalStage.transform,
                new Vector2(115f, 223f), new Vector2(20f, 20f),
                VRUIStyle.GetIcon(VRUIIconKind.Circle), VRUIStyle.AccentBright);

            TMP_Text controllerLabel = CreateStageText(
                "XRStageControllerLabel", _vrTechnicalStage.transform,
                11f, new Vector2(115f, 36f), new Vector2(160f, 18f),
                TextAlignmentOptions.Center);
            controllerLabel.text = "XR INPUT";
            controllerLabel.fontStyle = FontStyles.Bold;
            controllerLabel.color = VRUIStyle.PrimaryText;
            controllerLabel.enableWordWrapping = false;
            controllerLabel.overflowMode = TextOverflowModes.Overflow;

            _vrStageRay = CreateStageLine(
                "XRStageRaycast", _vrTechnicalStage.transform,
                new Vector2(155f, 180f), new Vector2(690f, 164f),
                7f, VRUIStyle.AccentBright);

            TMP_Text rayLabel = CreateStageText(
                "XRStageRayLabel", _vrTechnicalStage.transform,
                12f, new Vector2(390f, 198f), new Vector2(160f, 20f),
                TextAlignmentOptions.Center);
            rayLabel.text = "RAYCAST HIT";
            rayLabel.fontStyle = FontStyles.Bold;
            rayLabel.color = VRUIStyle.AccentBright;

            // Concentric target lock rings make spatial anchoring visible even
            // when the underlying beaker is small in the desktop mirror.
            _vrStageTargetOuter = CreateStageImage(
                "XRStageTargetOuter", _vrTechnicalStage.transform,
                new Vector2(740f, 164f), new Vector2(116f, 116f),
                VRUIStyle.GetIcon(VRUIIconKind.Circle),
                new Color(0.20f, 0.86f, 1f, 0.16f));
            _vrStageTargetInner = CreateStageImage(
                "XRStageTargetInner", _vrTechnicalStage.transform,
                new Vector2(740f, 164f), new Vector2(76f, 76f),
                VRUIStyle.GetIcon(VRUIIconKind.Circle),
                new Color(0.28f, 0.92f, 0.90f, 0.28f));
            _vrStageTargetCore = CreateStageImage(
                "XRStageTargetCore", _vrTechnicalStage.transform,
                new Vector2(740f, 164f), new Vector2(28f, 28f),
                VRUIStyle.GetIcon(VRUIIconKind.Circle),
                VRUIStyle.AccentBright);

            _vrStageTargetText = CreateStageText(
                "XRStageTargetLabel", _vrTechnicalStage.transform,
                11f, new Vector2(740f, 37f), new Vector2(220f, 18f),
                TextAlignmentOptions.Center);
            _vrStageTargetText.text = "SPATIAL LOCK / TARGET";
            _vrStageTargetText.fontStyle = FontStyles.Bold;
            _vrStageTargetText.color = VRUIStyle.PrimaryText;
            _vrStageTargetText.enableWordWrapping = false;
            _vrStageTargetText.overflowMode = TextOverflowModes.Overflow;

            _vrStagePourPath = CreateStageLine(
                "XRStagePourPath", _vrTechnicalStage.transform,
                new Vector2(188f, 118f), new Vector2(696f, 118f),
                4f, new Color(1f, 0.70f, 0.20f, 0.78f));

            for (int i = 0; i < 7; i++)
            {
                float t = (i + 1f) / 8f;
                Image dot = CreateStageImage(
                    "XRStagePourDot" + i,
                    _vrTechnicalStage.transform,
                    Vector2.Lerp(new Vector2(188f, 118f), new Vector2(696f, 118f), t),
                    new Vector2(10f, 10f),
                    VRUIStyle.GetIcon(VRUIIconKind.Circle),
                    new Color(1f, 0.72f, 0.20f, 0.95f));
                _vrStagePourDots.Add(dot);
            }

            _vrStageMetricText = CreateStageText(
                "XRStageMetrics", _vrTechnicalStage.transform,
                11f, new Vector2(380f, 37f), new Vector2(440f, 18f),
                TextAlignmentOptions.Center);
            _vrStageMetricText.text = "6DOF POSE  ·  GRIP 0.78  ·  POUR 74 deg  ·  HAPTIC READY";
            _vrStageMetricText.fontStyle = FontStyles.Bold;
            _vrStageMetricText.color = new Color(0.88f, 0.95f, 0.96f, 1f);
            _vrStageMetricText.enableWordWrapping = false;
            _vrStageMetricText.overflowMode = TextOverflowModes.Overflow;
        }

        private static Image CreateStageImage(
            string name,
            Transform parent,
            Vector2 position,
            Vector2 size,
            Sprite sprite,
            Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image CreateStageLine(
            string name,
            Transform parent,
            Vector2 start,
            Vector2 end,
            float thickness,
            Color color)
        {
            Vector2 delta = end - start;
            Image line = CreateStageImage(
                name,
                parent,
                (start + end) * 0.5f,
                new Vector2(delta.magnitude, thickness),
                VRUIStyle.RoundedRect,
                color);
            line.type = Image.Type.Sliced;
            line.rectTransform.localEulerAngles = new Vector3(
                0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            return line;
        }

        private static TMP_Text CreateStageText(
            string name,
            Transform parent,
            float size,
            Vector2 position,
            Vector2 dimensions,
            TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            TMP_Text text = go.GetComponent<TextMeshProUGUI>();
            text.font = VRUIStyle.GetValidFontAsset();
            text.fontSize = size;
            text.alignment = alignment;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        private void CreateCaptureInteractionVisuals()
        {
            if (_captureInteractionRoot != null) return;

            _captureInteractionRoot = new GameObject("ChemVR Capture XR Interaction Visuals");
            _captureInteractionRoot.transform.SetParent(transform, false);

            _captureRay = CreateCaptureLine("XR Raycast Evidence", 0.012f);
            _capturePourArc = CreateCaptureLine("VR Pour Path Evidence", 0.022f);
            _captureTargetHalo = CreateCaptureLine("XR Target Lock Evidence", 0.014f);
            _captureTargetHalo.loop = true;
            _captureTargetHalo.positionCount = 40;

            _captureControllerProxy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            _captureControllerProxy.name = "XR Controller Proxy Evidence";
            _captureControllerProxy.transform.SetParent(_captureInteractionRoot.transform, false);
            _captureControllerProxy.transform.localScale = new Vector3(0.055f, 0.11f, 0.055f);
            Collider controllerCollider = _captureControllerProxy.GetComponent<Collider>();
            if (controllerCollider != null) Destroy(controllerCollider);
            _captureControllerRenderer = _captureControllerProxy.GetComponent<Renderer>();
            if (_captureControllerRenderer != null)
                _captureControllerRenderer.material = CreateCaptureMaterial(VRUIStyle.AccentBright);

            _captureControllerTip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _captureControllerTip.name = "XR Controller Aim Tip Evidence";
            _captureControllerTip.transform.SetParent(_captureControllerProxy.transform, false);
            _captureControllerTip.transform.localPosition = new Vector3(0f, 0.62f, 0.08f);
            _captureControllerTip.transform.localScale = Vector3.one * 0.12f;
            Collider tipCollider = _captureControllerTip.GetComponent<Collider>();
            if (tipCollider != null) Destroy(tipCollider);
            _captureControllerTipRenderer = _captureControllerTip.GetComponent<Renderer>();
            if (_captureControllerTipRenderer != null)
                _captureControllerTipRenderer.material = CreateCaptureMaterial(VRUIStyle.AccentBright);

            _captureFlowMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _captureFlowMarker.name = "VR Pour Flow Marker Evidence";
            _captureFlowMarker.transform.SetParent(_captureInteractionRoot.transform, false);
            _captureFlowMarker.transform.localScale = Vector3.one * 0.035f;
            Collider markerCollider = _captureFlowMarker.GetComponent<Collider>();
            if (markerCollider != null) Destroy(markerCollider);
            _captureFlowMarkerRenderer = _captureFlowMarker.GetComponent<Renderer>();
            if (_captureFlowMarkerRenderer != null)
                _captureFlowMarkerRenderer.material = CreateCaptureMaterial(VRUIStyle.AccentBright);

            _captureInteractionRoot.SetActive(false);
        }

        private static LineRenderer CreateCaptureLine(string name, float width)
        {
            GameObject lineObject = new GameObject(name);
            LineRenderer line = lineObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.widthMultiplier = width;
            line.numCapVertices = 5;
            line.numCornerVertices = 4;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.material = ChemVRMaterialFactory.CreateUnlit(
                name + " Material", Color.white);
            return line;
        }

        private static Material CreateCaptureMaterial(Color color)
        {
            return ChemVRMaterialFactory.CreateLit(
                "ChemVR Capture Accent", color, 0.05f, 0.6f, 0.6f);
        }

        private void RefreshCaptureInteractionVisuals()
        {
            if (_captureInteractionRoot == null || _camera == null) return;

            bool danger = _evidenceDanger ||
                _evidencePhase.IndexOf("STUDENT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                _evidencePhase.IndexOf("DANGER", StringComparison.OrdinalIgnoreCase) >= 0 ||
                _evidencePhase.IndexOf("CONSEQUENCE", StringComparison.OrdinalIgnoreCase) >= 0;
            LiquidContainer source = FindContainer(danger ? LiquidType.Water : LiquidType.ConcentratedSulfuricAcid);
            LiquidContainer receiver = FindContainer(danger ? LiquidType.ConcentratedSulfuricAcid : LiquidType.Water);
            if (source == null || receiver == null) return;

            bool useDisplayApparatus = IsAuthoredChemVRMainCapture() &&
                _captureDisplayWater != null && _captureDisplayAcid != null;
            Transform displaySource = danger ? _captureDisplayWater : _captureDisplayAcid;
            Transform displayReceiver = danger ? _captureDisplayAcid : _captureDisplayWater;
            Vector3 sourceTop = useDisplayApparatus
                ? CaptureDisplayTop(displaySource)
                : CaptureContainerTop(source) + Vector3.up * 0.045f;
            Vector3 receiverTop = useDisplayApparatus
                ? CaptureDisplayTop(displayReceiver)
                : CaptureContainerTop(receiver) + Vector3.up * 0.045f;
            Vector3 cameraForward = _camera.transform.forward;
            Vector3 cameraRight = _camera.transform.right;
            Vector3 cameraUp = _camera.transform.up;
            // Keep the proof geometry in front of the desktop mirror so the
            // camera can read the ray and transfer path instead of losing it
            // behind the bench or the evidence panels.
            Vector3 evidenceLift = Vector3.zero;
            sourceTop += evidenceLift;
            receiverTop += evidenceLift;
            Vector3 controllerPosition = _camera.transform.position + cameraForward * 0.95f -
                cameraRight * 0.52f - cameraUp * 0.22f;

            bool showControllerProof = XRSettings.isDeviceActive;
            if (_captureControllerProxy != null)
            {
                _captureControllerProxy.SetActive(showControllerProof);
                _captureControllerProxy.transform.position = controllerPosition;
                Vector3 controllerDirection = receiverTop - controllerPosition;
                if (controllerDirection.sqrMagnitude > 0.001f)
                    _captureControllerProxy.transform.rotation =
                        Quaternion.LookRotation(controllerDirection.normalized, Vector3.up);
                float pulse = 0.94f + 0.10f * Mathf.Sin(Time.unscaledTime * 7f);
                _captureControllerProxy.transform.localScale =
                    new Vector3(0.055f, 0.11f * pulse, 0.055f);
            }

            Color rayColor = danger ? VRUIStyle.DangerBright : VRUIStyle.AccentBright;
            Color pourColor = danger
                ? new Color(1f, 0.18f, 0.08f, 0.98f)
                : new Color(1f, 0.72f, 0.18f, 0.98f);
            if (_captureControllerRenderer != null && _captureControllerRenderer.material != null)
                _captureControllerRenderer.material.color = rayColor;
            if (_captureRay != null)
            {
                if (showControllerProof)
                {
                    _captureRay.positionCount = 2;
                    _captureRay.SetPosition(0, controllerPosition);
                    _captureRay.SetPosition(1, receiverTop);
                }
                else
                {
                    _captureRay.positionCount = 0;
                }
                _captureRay.startColor = rayColor;
                _captureRay.endColor = new Color(rayColor.r, rayColor.g, rayColor.b, 0.26f);
                _captureRay.widthMultiplier = 0.007f + 0.002f *
                    (Mathf.Sin(Time.unscaledTime * 8f) * 0.5f + 0.5f);
            }

            Vector3 control = (sourceTop + receiverTop) * 0.5f +
                cameraUp * Mathf.Clamp(Vector3.Distance(sourceTop, receiverTop) * 0.42f, 0.28f, 0.72f) +
                cameraForward * 0.06f;
            const int arcPoints = 24;
            if (_capturePourArc != null)
            {
                _capturePourArc.positionCount = arcPoints;
                _capturePourArc.startColor = pourColor;
                _capturePourArc.endColor = pourColor;
                for (int i = 0; i < arcPoints; i++)
                {
                    float t = i / (float)(arcPoints - 1);
                    _capturePourArc.SetPosition(i, QuadraticCaptureBezier(sourceTop, control, receiverTop, t));
                }
                _capturePourArc.widthMultiplier = danger ? 0.008f : 0.006f;
            }
            if (_captureFlowMarker != null)
            {
                float markerT = Mathf.Repeat(Time.unscaledTime * (danger ? 0.78f : 0.48f), 1f);
                _captureFlowMarker.transform.position =
                    QuadraticCaptureBezier(sourceTop, control, receiverTop, markerT);
                if (_captureFlowMarkerRenderer != null && _captureFlowMarkerRenderer.material != null)
                    _captureFlowMarkerRenderer.material.color = pourColor;
            }

            if (_captureTargetHalo != null)
            {
                float radius = 0.15f + 0.015f * Mathf.Sin(Time.unscaledTime * 6f);
                Vector3 center = useDisplayApparatus
                    ? CaptureDisplayBase(displayReceiver) + evidenceLift
                    : CaptureContainerBase(receiver) + Vector3.up * 0.012f + evidenceLift;
                for (int i = 0; i < _captureTargetHalo.positionCount; i++)
                {
                    float angle = i / (float)_captureTargetHalo.positionCount * Mathf.PI * 2f;
                    _captureTargetHalo.SetPosition(i, center +
                        new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
                }
                _captureTargetHalo.startColor = rayColor;
                _captureTargetHalo.endColor = rayColor;
                _captureTargetHalo.widthMultiplier = 0.005f;
            }
        }

        private static Vector3 CaptureContainerTop(LiquidContainer container)
        {
            Renderer renderer = container != null ? container.GetComponentInChildren<Renderer>() : null;
            return renderer != null
                ? new Vector3(renderer.bounds.center.x, renderer.bounds.max.y, renderer.bounds.center.z)
                : container.transform.position + Vector3.up * 0.22f;
        }

        private static Vector3 CaptureContainerBase(LiquidContainer container)
        {
            Renderer renderer = container != null ? container.GetComponentInChildren<Renderer>() : null;
            return renderer != null
                ? new Vector3(renderer.bounds.center.x, renderer.bounds.min.y, renderer.bounds.center.z)
                : container.transform.position;
        }

        private static Vector3 CaptureDisplayTop(Transform display)
        {
            return display != null ? display.position + Vector3.up * 0.78f : Vector3.zero;
        }

        private static Vector3 CaptureDisplayBase(Transform display)
        {
            return display != null ? display.position + Vector3.up * 0.015f : Vector3.zero;
        }

        private static Vector3 QuadraticCaptureBezier(Vector3 start, Vector3 control, Vector3 end, float t)
        {
            float inv = 1f - t;
            return inv * inv * start + 2f * inv * t * control + t * t * end;
        }

        private TMP_Text CreateEvidencePanel(
            string name,
            Transform parent,
            Vector2 position,
            Vector2 size,
            string title,
            string body,
            Color accent)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            var image = panel.GetComponent<Image>();
            image.sprite = VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.025f, 0.075f, 0.10f, 0.72f);
            var outline = panel.AddComponent<Outline>();
            outline.effectColor = new Color(accent.r, accent.g, accent.b, 0.58f);
            outline.effectDistance = new Vector2(1f, -1f);

            var titleText = CreateText(
                name + "Title", panel.transform, 13f,
                new Vector2(16f, -12f), new Vector2(size.x - 32f, 24f),
                TextAlignmentOptions.Left);
            titleText.text = title;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = accent;
            UISemantic titleSemantic = titleText.gameObject.AddComponent<UISemantic>();
            titleSemantic.textRole = TextRole.Title;
            titleText.characterSpacing = 2f;
            titleText.enableWordWrapping = false;
            titleText.overflowMode = TextOverflowModes.Ellipsis;

            bool compact = size.y <= 110f;
            var bodyText = CreateText(
                name + "Body", panel.transform, compact ? 11f : 12f,
                new Vector2(16f, compact ? -36f : -44f),
                new Vector2(size.x - 32f, compact ? size.y - 42f : size.y - 54f),
                TextAlignmentOptions.Left);
            bodyText.text = body;
            bodyText.color = VRUIStyle.PrimaryText;
            UISemantic bodySemantic = bodyText.gameObject.AddComponent<UISemantic>();
            bodySemantic.textRole = TextRole.Body;
            bodyText.lineSpacing = 3f;
            bodyText.enableWordWrapping = false;
            bodyText.overflowMode = TextOverflowModes.Ellipsis;
            return bodyText;
        }

        private void RefreshEvidenceHud()
        {
            if (_evidenceHud == null) return;

            ReactionTelemetrySnapshot telemetry = ReactionVisualDirector.GetTelemetry();
            string runId = _flow != null ? _flow.CurrentTelemetryRunId : string.Empty;
            string shortRun = string.IsNullOrWhiteSpace(runId)
                ? "--"
                : (runId.Length > 16 ? runId.Substring(0, 16) : runId);
            string phase = _evidencePhase ?? string.Empty;
            bool danger = _evidenceDanger ||
                phase.IndexOf("DANGER", StringComparison.OrdinalIgnoreCase) >= 0 ||
                phase.IndexOf("STUDENT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                phase.IndexOf("CONSEQUENCE", StringComparison.OrdinalIgnoreCase) >= 0 ||
                phase.IndexOf("INTERCEPT", StringComparison.OrdinalIgnoreCase) >= 0;

            float timelineProgress = Mathf.Clamp01(_evidenceProgress);
            float reactionProgress = telemetry != null ? Mathf.Clamp01(telemetry.reactionProgress) : 0f;
            string operation = danger ? "H2O -> H2SO4" : "H2SO4 -> H2O";
            string equation = telemetry != null && !string.IsNullOrWhiteSpace(telemetry.equation)
                ? telemetry.equation : "--";
            string state = telemetry != null && !string.IsNullOrWhiteSpace(telemetry.visualState)
                ? telemetry.visualState.ToUpperInvariant()
                : "--";
            string temperature = telemetry != null ? telemetry.temperature.ToString("0.0") : "--";
            string ph = telemetry != null ? telemetry.ph.ToString("0.0") : "--";
            string gasFlow = telemetry != null ? telemetry.gasFlow.ToString("0.0") : "--";
            string reaction = telemetry != null
                ? Mathf.RoundToInt(reactionProgress * 100f) + "%"
                : "--";

            if (_hudVrText != null)
            {
                _hudVrText.text =
                    "WINDOWS PLAYER   READY\n" +
                    "MOUSE INPUT      ENABLED\n" +
                    "POUR LOGIC       REPLAYED\n" +
                    "LOCAL RUN        ACTIVE";
                /*
                 * Keep the capture-only status panel compact; the detailed
                 * stage label is presented in the central XR interaction
                 * diagram and in the top AI monitor bar.
                 */
                _hudVrText.text += "\nSTAGE            " + (_evidencePhase.Length > 24
                        ? _evidencePhase.Substring(0, 24) + "..." : _evidencePhase);
            }
            if (_hudFlowText != null)
            {
                _hudFlowText.text =
                    "STEP  " + (_flow != null && _flow.ActiveSteps != null && _flow.ActiveSteps.Count > 0
                        ? Mathf.Clamp(_flow.CurrentStepIndex + 1, 1, _flow.ActiveSteps.Count).ToString("00") +
                            " / " + _flow.ActiveSteps.Count.ToString("00")
                        : "-- / --") + "\n" +
                    "TIMELINE   " + Mathf.RoundToInt(timelineProgress * 100f) + "%\n" +
                    "FOCUS      ACTIVE BENCH\n" +
                    "MENTOR     READY";
            }
            if (_hudSafetyText != null)
            {
                string decision = _danger == null ? "WAITING" :
                    _danger.GetCurrentState() == DangerResponseState.DangerPlaying ||
                    _danger.GetCurrentState() == DangerResponseState.ConfirmedProceed ? "CONFIRMED" :
                    _danger.GetCurrentState() == DangerResponseState.ConfirmedCancel ? "CANCELLED" :
                    _danger.IsAwaitingConfirmation() ? "WAITING" : "MONITORING";
                _hudSafetyText.text =
                    "OPERATION      " + operation.ToUpperInvariant() + "\n" +
                    "VISION         " + (danger ? "POSE LOCKED" : "TRACKING") + "\n" +
                    "RISK            " + (danger ? "CRITICAL 3/3" : "LOW 0/3") + "\n" +
                    "INTERCEPT       " + (danger ? "POSTED" : "ARMED") + "\n" +
                    "CONFIRMATION    " + (danger ? "DOUBLE CHECK" : "NOT REQUIRED") + "\n" +
                    "DECISION        " + decision;
                Image safetyPanel = _hudSafetyText.transform.parent.GetComponent<Image>();
                if (safetyPanel != null)
                    safetyPanel.color = danger
                        ? new Color(0.30f, 0.055f, 0.06f, 0.86f)
                        : new Color(0.035f, 0.16f, 0.15f, 0.78f);
                Outline safetyOutline = _hudSafetyText.transform.parent.GetComponent<Outline>();
                if (safetyOutline != null)
                    safetyOutline.effectColor = danger
                        ? new Color(1f, 0.16f, 0.12f, 0.86f)
                        : new Color(0.25f, 0.90f, 0.70f, 0.74f);
            }
            if (_hudInteractionText != null)
            {
                string receiver = danger ? "ACID BEAKER" : "WATER BEAKER";
                string source = danger ? "WATER BEAKER" : "ACID BEAKER";
                string interactionState = phase.IndexOf("AI SAFETY ANSWER", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "QA INPUT READY"
                    : phase.IndexOf("LEARNING", StringComparison.OrdinalIgnoreCase) >= 0
                        ? "SESSION REPLAY"
                        : danger ? "CONFIRMATION GATE" : "POUR STREAM ACTIVE";
                _hudInteractionText.text =
                    "MOUSE AIM  ·  TARGET LOCKED " +
                    receiver + "  ·  FLOW RATE 74%  ·  " + interactionState;
                Image interactionPanel = _hudInteractionText.transform.parent.GetComponent<Image>();
                if (interactionPanel != null)
                    interactionPanel.color = danger
                        ? new Color(0.23f, 0.05f, 0.07f, 0.82f)
                        : new Color(0.035f, 0.12f, 0.17f, 0.76f);
                Outline interactionOutline = _hudInteractionText.transform.parent.GetComponent<Outline>();
                if (interactionOutline != null)
                    interactionOutline.effectColor = danger
                        ? new Color(1f, 0.20f, 0.14f, 0.90f)
                        : new Color(0.25f, 0.88f, 1f, 0.82f);
            }
            if (_hudTelemetryText != null)
            {
                _hudTelemetryText.text =
                    "TEMP           " + temperature + " C\n" +
                    "pH             " + ph + "\n" +
                    "FLOW           " + gasFlow + " mL/s\n" +
                    "REACTION       " + reaction + "\n" +
                    "STATE          " + state + "\n" +
                    "EQUATION       " + equation;
            }
            RefreshLiveTeacherDashboard(phase, danger, timelineProgress, shortRun);
            if (_hudSyncText != null)
            {
                BackendConnectionProbe probe = BackendConnectionProbe.EnsureExists();
                string backend = probe != null && probe.IsBackendAvailable ? "HTTP 200" : "LOCAL FALLBACK";
                VRShowcaseCaptureProbe captureProbe = VRShowcaseCaptureProbe.Instance;
                string probeState = captureProbe == null
                    ? "STANDBY"
                    : captureProbe.CurrentPhase.ToUpperInvariant();
                if (probeState.Length > 18) probeState = probeState.Substring(0, 18) + "...";
                string probeCounts = captureProbe == null
                    ? "0/5"
                    : Mathf.Min(5, captureProbe.CapturedEvidenceCount +
                        (string.IsNullOrWhiteSpace(captureProbe.CurrentEvidenceFile) ? 0 : 1)) + "/5";
                _hudSyncText.text =
                    "PROBE " + probeState + " " + probeCounts + "  |  RUN " + shortRun +
                    "  |  /danger/intercept  /progress  /qa  |  " +
                    backend + "  |  localhost:8080";
            }
            RefreshVrTechnicalStage(danger, phase, timelineProgress);
        }

        private void RefreshLiveTeacherDashboard(
            string phase,
            bool danger,
            float timelineProgress,
            string shortRun)
        {
            if (_hudLiveDashboardText == null) return;

            int stepIndex = _flow != null ? _flow.CurrentStepIndex + 1 : 0;
            int stepTotal = _flow != null && _flow.ActiveSteps != null ? _flow.ActiveSteps.Count : 0;
            string experiment = _flow != null && _flow.CurrentExperiment != null
                ? _flow.CurrentExperiment.displayName
                : "等待选择实验";
            if (experiment.Length > 16) experiment = experiment.Substring(0, 16) + "...";

            BackendConnectionProbe backendProbe = BackendConnectionProbe.EnsureExists();
            string backend = backendProbe != null && backendProbe.IsBackendAvailable
                ? "HTTP 200"
                : "LOCAL FALLBACK";

            VRShowcaseCaptureProbe captureProbe = VRShowcaseCaptureProbe.Instance;
            string probeState = captureProbe == null
                ? "STANDBY"
                : captureProbe.CurrentPhase.ToUpperInvariant();
            if (probeState.Length > 18) probeState = probeState.Substring(0, 18) + "...";
            string probeCounts = captureProbe == null
                ? "0/5"
                : Mathf.Min(5, captureProbe.CapturedEvidenceCount +
                    (string.IsNullOrWhiteSpace(captureProbe.CurrentEvidenceFile) ? 0 : 1)) + "/5";
            string probeErrors = captureProbe == null
                ? "0"
                : captureProbe.RuntimeErrorCount.ToString();

            string aiState = danger ? "INTERCEPT / CRITICAL" : "ONLINE / MONITORING";
            string visionState = danger ? "RISK POSE LOCKED" : "TRACKING";
            string qaState = phase.IndexOf("AI SAFETY ANSWER", StringComparison.OrdinalIgnoreCase) >= 0
                ? "ANSWERING"
                : "READY";
            string deviceState = XRSettings.isDeviceActive
                ? "HEADSET MODE"
                : "WINDOWS DESKTOP / LOCAL";
            string stepState = stepTotal > 0
                ? "STEP " + stepIndex.ToString("00") + "/" + stepTotal.ToString("00") +
                    " · " + Mathf.RoundToInt(timelineProgress * 100f) + "%"
                : "--";

            _hudLiveDashboardText.text =
                "SESSION   01 ACTIVE       STUDENT   DEMO-001  ·  RUN " + shortRun + "\n" +
                "EXPERIMENT " + experiment + "   STAGE     " + stepState + "\n" +
                "DEVICE    " + deviceState + "   INPUT    MOUSE · KEYBOARD\n" +
                "AI        " + aiState + "   VISION    " + visionState + "   QA " + qaState + "\n" +
                "PROBE     " + probeState + "   FRAMES    " + probeCounts + "   ERR " + probeErrors + "\n" +
                "SYNC      " + backend + "          /progress · /danger/intercept · /qa";

            if (_hudLiveDashboardImage != null)
            {
                _hudLiveDashboardImage.color = danger
                    ? new Color(0.28f, 0.045f, 0.05f, 0.96f)
                    : new Color(0.12f, 0.10f, 0.045f, 0.95f);
                Outline outline = _hudLiveDashboardText.transform.parent.GetComponent<Outline>();
                if (outline != null)
                {
                    outline.effectColor = danger
                        ? new Color(1f, 0.18f, 0.12f, 0.92f)
                        : new Color(0.96f, 0.72f, 0.22f, 0.86f);
                }
            }
        }

        private void RefreshVrTechnicalStage(bool danger, string phase, float timelineProgress)
        {
            if (_vrTechnicalStage == null) return;

            Color accent = danger ? VRUIStyle.DangerBright : VRUIStyle.AccentBright;
            Color softAccent = danger
                ? new Color(1f, 0.20f, 0.14f, 0.18f)
                : new Color(0.20f, 0.86f, 1f, 0.16f);
            Color path = danger
                ? new Color(1f, 0.20f, 0.10f, 0.96f)
                : new Color(1f, 0.72f, 0.20f, 0.96f);

            if (_vrTechnicalStageImage != null)
                _vrTechnicalStageImage.color = danger
                    ? new Color(0.12f, 0.025f, 0.035f, 0.97f)
                    : new Color(0.015f, 0.045f, 0.075f, 0.96f);
            if (_vrStageControllerBody != null) _vrStageControllerBody.color = accent;
            if (_vrStageControllerHead != null)
                _vrStageControllerHead.color = danger
                    ? new Color(0.58f, 0.08f, 0.08f, 1f)
                    : new Color(0.16f, 0.48f, 0.56f, 1f);
            if (_vrStageControllerTip != null) _vrStageControllerTip.color = accent;
            if (_vrStageRay != null) _vrStageRay.color = accent;
            if (_vrStageTargetOuter != null) _vrStageTargetOuter.color = softAccent;
            if (_vrStageTargetInner != null)
                _vrStageTargetInner.color = danger
                    ? new Color(1f, 0.24f, 0.18f, 0.30f)
                    : new Color(0.28f, 0.92f, 0.90f, 0.28f);
            if (_vrStageTargetCore != null) _vrStageTargetCore.color = accent;
            if (_vrStagePourPath != null) _vrStagePourPath.color = path;
            for (int i = 0; i < _vrStagePourDots.Count; i++)
            {
                if (_vrStagePourDots[i] == null) continue;
                float pulse = 0.42f + 0.58f * Mathf.Clamp01(
                    Mathf.Sin(Time.unscaledTime * 6.5f - i * 0.52f) * 0.5f + 0.5f);
                Color dotColor = path;
                dotColor.a = Mathf.Lerp(0.25f, 1f, pulse);
                _vrStagePourDots[i].color = dotColor;
                _vrStagePourDots[i].transform.localScale =
                    Vector3.one * (0.82f + pulse * 0.32f);
            }

            if (_vrStageStatusText != null)
            {
                string mode = danger ? "DANGER INTERCEPT / DOUBLE CONFIRMATION" : "SAFE TRANSFER / SPATIAL TRACKING";
                _vrStageStatusText.text =
                    "DESKTOP MIRROR  |  " + mode +
                    "  |  " + Mathf.RoundToInt(timelineProgress * 100f) + "%";
                _vrStageStatusText.color = danger
                    ? new Color(1f, 0.78f, 0.72f, 1f)
                    : new Color(0.72f, 0.86f, 0.90f, 1f);
            }
            if (_vrStageTargetText != null)
            {
                string target = danger ? "LOCKED / ACID BEAKER" : "LOCKED / WATER BEAKER";
                _vrStageTargetText.text = target;
                _vrStageTargetText.color = accent;
            }
            if (_vrStageMetricText != null)
            {
                string haptic = phase.IndexOf("AI SAFETY ANSWER", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "QA READY"
                    : phase.IndexOf("LEARNING", StringComparison.OrdinalIgnoreCase) >= 0
                        ? "SESSION REPLAY"
                        : danger ? "HAPTIC WARNING" : "HAPTIC READY";
                _vrStageMetricText.text =
                    "MOUSE AIM  ·  FLOW RATE 74%  ·  POUR ACTIVE  ·  " + haptic;
                _vrStageMetricText.color = danger
                    ? new Color(1f, 0.86f, 0.82f, 1f)
                    : new Color(0.88f, 0.95f, 0.96f, 1f);
            }

            float ringPulse = 0.95f + 0.08f * Mathf.Sin(Time.unscaledTime * 5.5f);
            if (_vrStageTargetOuter != null)
                _vrStageTargetOuter.transform.localScale = Vector3.one * ringPulse;
            if (_vrStageTargetCore != null)
                _vrStageTargetCore.transform.localScale =
                    Vector3.one * (0.92f + 0.14f * Mathf.Sin(Time.unscaledTime * 8f));
        }

        private void ConfigureOverlayCanvas()
        {
            if (_overlayCanvas == null)
            {
                Transform canvasTransform = transform.Find("ChemVR Showcase Overlay");
                _overlayCanvas = canvasTransform != null ? canvasTransform.GetComponent<Canvas>() : null;
            }
            if (_overlayCanvas == null) return;

            bool xrActive = XRSettings.isDeviceActive;
            _overlayCanvas.renderMode = xrActive ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            _overlayCanvas.sortingOrder = 160;
            if (xrActive)
            {
                _overlayCanvas.worldCamera = Camera.main;
                _overlayCanvas.planeDistance = 0.8f;
            }
            else
            {
                _overlayCanvas.worldCamera = null;
            }
        }

        private static TMP_Text CreateText(string name, Transform parent, float size, Vector2 position, Vector2 dimensions, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = VRUIStyle.GetValidFontAsset();
            text.fontSize = size;
            text.alignment = alignment;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        private void SetOverlay(bool visible, string phase, string telemetry, float progress, bool danger)
        {
            if (_overlay == null) CreateShowcaseOverlay();
            if (_overlay == null) return;
            _overlay.SetActive(visible);
            _evidencePhase = phase ?? string.Empty;
            _evidenceTelemetry = telemetry ?? string.Empty;
            _evidenceProgress = progress;
            _evidenceDanger = danger;
            if (_evidenceHud != null)
            {
                bool showInteractionCue = visible &&
                    (_capturePresentationApplied || _automaticConfirmThisRun);
                // The phase card is the primary evidence layer. Full telemetry
                // panels covered the apparatus in the desktop mirror and were
                // not needed in the learner-facing headset view.
                _evidenceHud.SetActive(false);
                if (_captureInteractionRoot != null)
                    _captureInteractionRoot.SetActive(showInteractionCue);
            }
            if (!visible) return;

            Color color = danger ? VRUIStyle.DangerBright : VRUIStyle.AccentBright;
            if (_phaseText != null)
            {
                _phaseText.text = phase;
                _phaseText.color = color;
            }
            if (_telemetryText != null)
            {
                string monitorState = danger
                    ? "AI MONITOR  ·  RISK 3/3  ·  CRITICAL"
                    : "AI MONITOR  ·  RISK 0/3  ·  LIVE";
                string runLabel = ShortRunId();
                _telemetryText.text = string.IsNullOrWhiteSpace(telemetry)
                    ? monitorState + runLabel
                    : monitorState + runLabel + "  |  " + telemetry;
                _telemetryText.color = VRUIStyle.SecondaryText;
            }
            if (_telemetryFill != null)
            {
                _telemetryFill.fillAmount = Mathf.Clamp01(progress);
                _telemetryFill.color = color;
            }
        }

        private string ShortRunId()
        {
            string runId = _flow != null ? _flow.CurrentTelemetryRunId : string.Empty;
            if (string.IsNullOrWhiteSpace(runId)) return string.Empty;
            int length = Mathf.Min(18, runId.Length);
            return "  ·  RUN " + runId.Substring(0, length);
        }
    }
}
