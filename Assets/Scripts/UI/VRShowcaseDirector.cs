using System.Collections;
using System.Collections.Generic;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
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

        private void OnDestroy()
        {
            StopObservingDangerChoice();
            StopObservingDangerConsequence();
            StopObservingAnswer();
            ServiceLocator.Unregister<VRShowcaseDirector>();
        }

        public void PlayShowcase()
        {
            StartShowcase(automaticallyConfirmDangerForVideo);
        }

        /// <summary>
        /// Dedicated capture entry point. F8 remains the presentation mode in
        /// which a student must choose; F9 is deliberately explicit so a
        /// recorded competition clip can be repeated without UI clicking.
        /// </summary>
        public void PlayVideoCaptureShowcase()
        {
            StartShowcase(true);
        }

        private void StartShowcase(bool automaticallyConfirm)
        {
            StopShowcase();
            ConfigureOverlayCanvas();
            if (_desktopDemo == null) _desktopDemo = FindObjectOfType<DesktopDemoController>();
            _desktopDemo?.SetShowcaseCaptureMode(true);
            PrepareDesktopCaptureLayers(true);
            ShowcaseRuntimeRepair.SetCaptureMode(true);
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
            _automaticConfirmThisRun = false;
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
            Vector3 target = (water.transform.position + acid.transform.position) * 0.5f + Vector3.up * 0.18f;
            SetBenchFocus(target, false);
            // Moving an HMD camera programmatically is uncomfortable and can
            // induce motion sickness. The headset uses a clear spatial focus
            // cue; the desktop mirror keeps the cinematic camera push-in for
            // competition video capture.
            if (XRSettings.isDeviceActive) yield break;
            // Use a deterministic eye-level hero angle for the desktop mirror.
            // The old composition reused the previous camera direction, which
            // was usually the authored top-down lab view. That made every
            // evidence frame look like a cluttered workbench instead of a
            // focused VR experiment. Keep the headset untouched, but give the
            // competition capture a low three-quarter close-up.
            Vector3 desiredPosition = target + new Vector3(0f, 0.36f, -1.18f);
            if (_camera != null)
            {
                _camera.fieldOfView = 48f;
                _camera.nearClipPlane = 0.03f;
            }
            Quaternion desiredRotation = Quaternion.LookRotation(target - desiredPosition, Vector3.up);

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
            _cameraWasFocused = true;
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
            if (_benchFocus == null)
            {
                _benchFocus = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _benchFocus.name = "ChemVR Showcase Focus";
                Collider focusCollider = _benchFocus.GetComponent<Collider>();
                if (focusCollider != null) Destroy(focusCollider);
                _benchFocus.transform.localScale = new Vector3(0.30f, 0.004f, 0.30f);
                Renderer renderer = _benchFocus.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Shader shader = Shader.Find("Standard");
                    if (shader != null) renderer.material = new Material(shader);
                }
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
            string preferredName = type == LiquidType.Water ? "Water Beaker" :
                type == LiquidType.ConcentratedSulfuricAcid ? "Acid Beaker" : string.Empty;
            if (!string.IsNullOrEmpty(preferredName))
            {
                GameObject preferredObject = GameObject.Find(preferredName);
                LiquidContainer preferred = preferredObject != null ? preferredObject.GetComponent<LiquidContainer>() : null;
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
            _overlay.SetActive(false);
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
