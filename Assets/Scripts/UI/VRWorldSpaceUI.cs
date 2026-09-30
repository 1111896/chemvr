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
            if (!IsXRDisplayActive())
            {
                if (mainCanvas != null) mainCanvas.gameObject.SetActive(false);
                else if (mainPanel != null) mainPanel.SetActive(false);
                enabled = false;
                return;
            }

            SetupCanvas();
            HideWarning();
            HideInfo();
            if (headerTitle) headerTitle.text = "CHEMVR LAB";
            if (headerSubtitle) headerSubtitle.text = "精密化学实验 · VR 实训系统";
            VRUIStyle.ApplyToRoot(mainCanvas != null ? mainCanvas.transform : transform);
            _flow = ServiceLocator.Get<ExperimentFlowController>();
            RefreshContainerCache();
            PlayStateTransition(PresentationState.Idle);
        }

        private void Update()
        {
            if (followCamera) FollowActiveCamera();
            UpdateWorkflowNavigation();
            UpdateExperimentProgress();
            if (Time.unscaledTime >= _nextLiquidRefresh)
            {
                _nextLiquidRefresh = Time.unscaledTime + 0.5f;
                RefreshLiquidTelemetry();
            }
        }

        private static bool IsXRDisplayActive()
        {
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
