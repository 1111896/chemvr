using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using TMPro;
using UnityEngine.UI;
using ChemistryLab.Core;

namespace ChemistryLab.UI
{
    public class VRWorldSpaceUI : MonoBehaviour
    {
        public enum PresentationState { Idle, Active, Success, Warning, Critical }

        [Header("Panels")]
        public GameObject mainPanel;
        public Canvas mainCanvas;

        [Header("Header")]
        public TMP_Text headerTitle;
        public TMP_Text headerSubtitle;
        public TMP_Text experimentNameText;

        [Header("Experiment Info")]
        public TMP_Text stepText;
        public TMP_Text scoreValueText;
        public Image progressBarFill;
        public TMP_Text progressPercentText;
        public TMP_Text telemetryStatusText;

        [Header("Liquid Info")]
        public TMP_Text liquidNameText;
        public TMP_Text liquidVolumeText;
        public TMP_Text liquidTempText;
        public Image liquidColorPreview;

        [Header("Warning")]
        public GameObject warningPanel;
        public TMP_Text warningMessageText;
        public Image warningIcon;

        [Header("Info")]
        public GameObject infoPanel;
        public TMP_Text infoTitleText;
        public TMP_Text infoMessageText;
        public TMP_Text infoEquationText;

        [Header("QA")]
        public GameObject qaPanel;
        public TMP_InputField questionInput;
        public TMP_Text answerText;
        public TMP_Text statusText;

        [Header("Presentation")]
        [Tooltip("Keeps the world-space UI centered in front of the active camera so pages can be read without looking around.")]
        public bool followCamera = true;
        [Min(0.6f)] public float cameraDistance = 1.85f;
        public float cameraHeight = 0.08f;
        [Range(0f, 20f)] public float followPositionSpeed = 9f;
        [Range(0f, 20f)]         public float followRotationSpeed = 11f;
        public GameObject navRoot;

        [Header("Style")]
        public Color accentColor = VRUIStyle.Accent;
        public Color dangerColor = VRUIStyle.DangerBright;
        public Color successColor = VRUIStyle.Success;
        public Color infoColor = VRUIStyle.AccentBright;
        public float warningPulseSpeed = 2f;

        private CanvasGroup _canvasGroup;
        private Coroutine _warningPulse;
        private Coroutine _hideInfo;
        private Coroutine _hideWarning;
        private Coroutine _stateTransition;
        private PresentationState _state;
        private float _displayedProgress;
        private float _displayedScore;
        private float _nextLiquidRefresh;
        private float _nextContainerScan;
        private ExperimentFlowController _flow;
        private LiquidContainer[] _containers = new LiquidContainer[0];
        private float _progressVelocity;
        private float _scoreVelocity;
        private string _lastStepText;
        private string _lastScoreText;
        private string _lastPercentText;
        private string _lastStatusText;
        private string _lastExperimentText;
        private bool _presentationInitialized;
        private GameObject _workflowControls;
        private Button _inspectControl;
        private Button _hintControl;
        private Button _menuControl;
        private Button _resetControl;

        private void UpdateWorkflowNavigation()
        {
            if (navRoot == null) return;
            int stage = _flow == null || !_flow.IsExperimentActive ? 0 : 1;
            if (_flow != null && _flow.CurrentExperiment != null && qaPanel != null && qaPanel.activeInHierarchy) stage = 2;
            var complete = mainPanel != null ? mainPanel.transform.Find("CompletePanel") : null;
            if (_flow != null && !_flow.IsExperimentActive && complete != null && complete.gameObject.activeInHierarchy) stage = 3;
            var labels = new[] { "01 选择实验", "02 进行实验", "03 AI 辅助", "04 实验总结" };
            for (int i = 0; i < labels.Length; i++)
            {
                var text = navRoot.transform.Find("Stage" + (i + 1))?.GetComponent<TMP_Text>();
                if (text != null) text.color = i == stage ? VRUIStyle.AccentBright : VRUIStyle.SecondaryText;
            }
        }

        private void Awake()
        {
            ServiceLocator.Register(this);
            _canvasGroup = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
        }

        private void OnDestroy() => ServiceLocator.Unregister<VRWorldSpaceUI>();

        private void Start()
        {
            TryInitializePresentation();
        }

        private void Update()
        {
            // OpenXR may finish creating the display subsystem after scene
            // load. Do not permanently disable the UI during that window.
            if (!_presentationInitialized)
            {
                TryInitializePresentation();
                if (!_presentationInitialized) return;
            }

            if (followCamera) FollowActiveCamera();
            UpdateWorkflowNavigation();
            UpdateExperimentProgress();
            if (Time.unscaledTime >= _nextLiquidRefresh)
            {
                _nextLiquidRefresh = Time.unscaledTime + 0.5f;
                RefreshLiquidTelemetry();
            }
        }

        private void TryInitializePresentation()
        {
            if (!IsXRDisplayActive())
            {
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 0f;
                    _canvasGroup.interactable = false;
                    _canvasGroup.blocksRaycasts = false;
                }
                return;
            }

            SetupCanvas();
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f;
                _canvasGroup.interactable = true;
                _canvasGroup.blocksRaycasts = true;
            }
            HideWarning();
            HideInfo();
            if (headerTitle) headerTitle.text = "CHEMVR LAB";
            if (headerSubtitle) headerSubtitle.text = "精密化学实验 · VR 实训系统";
            VRUIStyle.ApplyToRoot(mainCanvas != null ? mainCanvas.transform : transform);
            _flow = ServiceLocator.Get<ExperimentFlowController>();
            EnsureWorkflowControls();
            RefreshContainerCache();
            _presentationInitialized = true;
            PlayStateTransition(PresentationState.Idle);
        }

        private static bool IsXRDisplayActive()
        {
            if (Application.platform == RuntimePlatform.Android) return true;
            if (!XRSettings.isDeviceActive) return false;
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            for (int i = 0; i < displays.Count; i++)
                if (displays[i] != null && displays[i].running) return true;
            return false;
        }

        private void FollowActiveCamera()
        {
            if (mainPanel == null) mainPanel = gameObject;
            Camera camera = Camera.main;
            if (camera == null || mainPanel == null) return;
            Vector3 targetPosition = camera.transform.position + camera.transform.forward * cameraDistance + Vector3.up * cameraHeight;
            Quaternion targetRotation = Quaternion.LookRotation(camera.transform.position - mainPanel.transform.position, Vector3.up);
            float positionT = 1f - Mathf.Exp(-followPositionSpeed * Time.unscaledDeltaTime);
            float rotationT = 1f - Mathf.Exp(-followRotationSpeed * Time.unscaledDeltaTime);
            mainPanel.transform.position = Vector3.Lerp(mainPanel.transform.position, targetPosition, positionT);
            mainPanel.transform.rotation = Quaternion.Slerp(mainPanel.transform.rotation, targetRotation, rotationT);
        }

        private void SetupCanvas()
        {
            if (mainCanvas == null) return;
            mainCanvas.renderMode = RenderMode.WorldSpace;
            mainCanvas.transform.localScale = Vector3.one * 0.00195f;
            RectTransform rect = mainCanvas.GetComponent<RectTransform>();
            if (rect) rect.sizeDelta = new Vector2(1000f, 680f);
            if (_canvasGroup != null) _canvasGroup.alpha = 1f;
        }

        private void UpdateExperimentProgress()
        {
            if (_flow == null) _flow = ServiceLocator.Get<ExperimentFlowController>();
            if (_flow == null) return;

            float progress = _flow.GetProgress();
            ExperimentStepData step = _flow.GetCurrentStepData();
            _displayedProgress = Mathf.SmoothDamp(_displayedProgress, progress, ref _progressVelocity, 0.16f, 8f, Time.unscaledDeltaTime);
            _displayedScore = Mathf.SmoothDamp(_displayedScore, _flow.TotalScore, ref _scoreVelocity, 0.16f, 100f, Time.unscaledDeltaTime);

            if (progressBarFill)
            {
                progressBarFill.fillAmount = _displayedProgress;
                progressBarFill.color = Color.Lerp(accentColor, successColor, _displayedProgress);
            }

            SetTextIfChanged(progressPercentText, $"{_displayedProgress * 100f:F0}%", ref _lastPercentText);
            SetTextIfChanged(stepText, step != null ? step.title : "等待选择实验", ref _lastStepText);
            SetTextIfChanged(scoreValueText, $"{_displayedScore:F0}", ref _lastScoreText);
            SetTextIfChanged(experimentNameText, _flow.CurrentExperiment != null ? _flow.CurrentExperiment.displayName : "等待选择实验", ref _lastExperimentText);
            string status = step != null && _flow.ActiveSteps != null
                ? $"STEP {_flow.CurrentStepIndex + 1:00}  /  {_flow.ActiveSteps.Count:00}"
                : "SYSTEM READY";
            SetTextIfChanged(telemetryStatusText, status, ref _lastStatusText);
            if (_workflowControls != null)
            {
                bool active = _flow.IsExperimentActive;
                _workflowControls.SetActive(active);
                if (_inspectControl != null)
                {
                    ExperimentStepData current = _flow.GetCurrentStepData();
                    _inspectControl.gameObject.SetActive(active && current != null &&
                        string.Equals(current.requiredAction, "inspect", System.StringComparison.OrdinalIgnoreCase));
                }
                if (_hintControl != null) _hintControl.gameObject.SetActive(active);
                if (_resetControl != null) _resetControl.gameObject.SetActive(active);
                if (_menuControl != null) _menuControl.gameObject.SetActive(active);
            }
        }

        private void RefreshLiquidTelemetry()
        {
            if (_containers == null || _containers.Length == 0 || Time.unscaledTime >= _nextContainerScan)
            {
                RefreshContainerCache();
                _nextContainerScan = Time.unscaledTime + 2f;
            }

            LiquidContainer selected = null;
            float bestScore = float.MinValue;
            Camera camera = Camera.main;

            foreach (LiquidContainer container in _containers)
            {
                if (container == null) continue;
                float score = container.volume > 0.01f ? 2f : 0f;
                if (camera != null) score += Mathf.Clamp01(3.5f - Vector3.Distance(camera.transform.position, container.transform.position));
                if (score > bestScore)
                {
                    bestScore = score;
                    selected = container;
                }
            }

            if (selected != null) UpdateLiquidInfo(selected);
            else
            {
                if (liquidNameText) liquidNameText.text = "无活动样本";
                if (liquidVolumeText) liquidVolumeText.text = "VOLUME  -- / --  mL";
                if (liquidTempText) liquidTempText.text = "TEMP  -- °C";
                if (liquidColorPreview) liquidColorPreview.color = new Color(0.18f, 0.24f, 0.26f, 1f);
            }
        }

        private void RefreshContainerCache()
        {
            _containers = FindObjectsOfType<LiquidContainer>(true);
        }

        private static void SetTextIfChanged(TMP_Text text, string value, ref string previous)
        {
            if (text == null || previous == value) return;
            text.text = value;
            previous = value;
        }

        private void EnsureWorkflowControls()
        {
            if (!ChemVRRuntimeFreeze.RuntimeVisualBackfillsEnabled) return;
            if (_workflowControls != null || mainPanel == null) return;
            Transform host = mainCanvas != null ? mainCanvas.transform : mainPanel.transform;
            _workflowControls = new GameObject("VR Workflow Controls", typeof(RectTransform), typeof(Image));
            _workflowControls.transform.SetParent(host, false);
            RectTransform root = _workflowControls.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 0f);
            root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 24f);
            root.sizeDelta = new Vector2(820f, 70f);
            Image background = _workflowControls.GetComponent<Image>();
            background.sprite = VRUIStyle.RoundedRect;
            background.type = Image.Type.Sliced;
            background.color = new Color(0.015f, 0.04f, 0.08f, 0.92f);

            _inspectControl = CreateWorkflowButton("完成检查", new Vector2(-270f, 0f), CompleteInspection);
            _hintControl = CreateWorkflowButton("提示", new Vector2(-90f, 0f), RequestHint);
            _resetControl = CreateWorkflowButton("重置", new Vector2(90f, 0f), ResetExperiment);
            _menuControl = CreateWorkflowButton("返回选择", new Vector2(270f, 0f), ReturnToSelection);
            CanvasGroup controlsGroup = _workflowControls.AddComponent<CanvasGroup>();
            controlsGroup.interactable = true;
            controlsGroup.blocksRaycasts = true;
            UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster raycaster = mainCanvas != null
                ? mainCanvas.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>()
                : null;
            if (raycaster == null && mainCanvas != null)
                mainCanvas.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
            _workflowControls.SetActive(false);
        }

        private Button CreateWorkflowButton(string label, Vector2 position, UnityEngine.Events.UnityAction action)
        {
            GameObject go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_workflowControls.transform, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(156f, 42f);
            Image image = go.GetComponent<Image>();
            image.sprite = VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.color = VRUIStyle.GlassPanelSoft;
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            VRUIStyle.ApplyToButton(button);
            button.onClick.AddListener(action);
            GameObject textGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(go.transform, false);
            RectTransform textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            TextMeshProUGUI text = textGo.GetComponent<TextMeshProUGUI>();
            text.font = VRUIStyle.GetValidFontAsset();
            text.text = label;
            text.fontSize = 15f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return button;
        }

        private void CompleteInspection()
        {
            (_flow ??= ServiceLocator.Get<ExperimentFlowController>())?.CompleteInspectionStep();
        }

        private void RequestHint()
        {
            (_flow ??= ServiceLocator.Get<ExperimentFlowController>())?.RequestHint();
        }

        private void ResetExperiment()
        {
            (_flow ??= ServiceLocator.Get<ExperimentFlowController>())?.RestartExperiment();
        }

        private void ReturnToSelection()
        {
            (_flow ??= ServiceLocator.Get<ExperimentFlowController>())?.ShowSelectionPanel();
        }

        public void UpdateLiquidInfo(LiquidContainer container)
        {
            if (container == null) return;
            if (liquidNameText) liquidNameText.text = container.GetLiquidName();
            if (liquidVolumeText) liquidVolumeText.text = $"VOLUME  {container.volume:F1} / {container.maxVolume:F0}  mL";
            if (liquidTempText)
            {
                liquidTempText.text = $"TEMP  {container.temperature:F1} °C";
                liquidTempText.color = container.temperature > 60f ? dangerColor : container.temperature > 40f ? VRUIStyle.WarningText : VRUIStyle.SecondaryText;
            }
            if (liquidColorPreview) liquidColorPreview.color = container.liquidColor.a > 0.01f ? container.liquidColor : VRUIStyle.MutedText;
        }

        public void ShowWarning(string message)
        {
            // Showcase capture intentionally hides the full VR_LabUI and
            // renders a compact evidence overlay instead. Unity refuses to
            // start coroutines on an inactive MonoBehaviour, so treat hidden
            // presentation UI as a valid no-op rather than logging a runtime
            // error during a reaction callback.
            if (!isActiveAndEnabled) return;
            if (warningPanel)
            {
                warningPanel.SetActive(true);
                if (warningMessageText) warningMessageText.text = message;
                PlayStateTransition(PresentationState.Warning);
                if (_warningPulse != null) StopCoroutine(_warningPulse);
                _warningPulse = StartCoroutine(PulseWarning());
            }

            if (_hideWarning != null) StopCoroutine(_hideWarning);
            _hideWarning = StartCoroutine(HideDelay(warningPanel, 5f));
        }

        public void HideWarning()
        {
            if (warningPanel) warningPanel.SetActive(false);
            if (_warningPulse != null)
            {
                StopCoroutine(_warningPulse);
                _warningPulse = null;
            }
        }

        public void ShowInfo(string title, string message, string equation)
        {
            if (!isActiveAndEnabled) return;
            if (infoPanel)
            {
                infoPanel.SetActive(true);
                if (infoTitleText) infoTitleText.text = title;
                if (infoMessageText) infoMessageText.text = message;
                if (infoEquationText) infoEquationText.text = equation;
                PlayStateTransition(PresentationState.Success);
            }

            if (_hideInfo != null) StopCoroutine(_hideInfo);
            _hideInfo = StartCoroutine(HideDelay(infoPanel, 6f));
        }

        public void HideInfo() { if (infoPanel) infoPanel.SetActive(false); }
        public void ShowQAAnswer(string answer) { if (answerText) answerText.text = answer; if (statusText) statusText.text = ""; }
        public void ShowQAStatus(string status) { if (statusText) statusText.text = status; }

        public void PlayStateTransition(PresentationState nextState)
        {
            if (!isActiveAndEnabled) return;
            _state = nextState;
            if (_stateTransition != null) StopCoroutine(_stateTransition);
            _stateTransition = StartCoroutine(StateTransition());
        }

        private IEnumerator StateTransition()
        {
            if (_canvasGroup == null) yield break;
            float baseAlpha = _canvasGroup.alpha;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime * 5f;
                _canvasGroup.alpha = Mathf.Lerp(baseAlpha, 1f, t) + Mathf.Sin(t * Mathf.PI) * 0.06f;
                yield return null;
            }
            _canvasGroup.alpha = 1f;
            _stateTransition = null;
        }

        private IEnumerator PulseWarning()
        {
            while (warningIcon && warningIcon.gameObject.activeSelf)
            {
                float value = (Mathf.Sin(Time.unscaledTime * warningPulseSpeed) + 1f) * 0.5f;
                Color color = _state == PresentationState.Critical ? dangerColor : VRUIStyle.WarningText;
                color.a = Mathf.Lerp(0.45f, 1f, value);
                warningIcon.color = color;
                yield return null;
            }
        }

        private IEnumerator HideDelay(GameObject panel, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (panel) panel.SetActive(false);
        }

        public void AttachToCamera(Transform cameraTransform, float distance = 2f, float height = 0.5f)
        {
            if (mainPanel == null || cameraTransform == null) return;
            Vector3 target = cameraTransform.position + cameraTransform.forward * distance;
            target.y = cameraTransform.position.y + height;
            mainPanel.transform.position = target;
            mainPanel.transform.rotation = Quaternion.LookRotation(mainPanel.transform.position - cameraTransform.position);
        }

        public void TogglePanel(GameObject panel)
        {
            if (panel) panel.SetActive(!panel.activeSelf);
        }
    }
}
