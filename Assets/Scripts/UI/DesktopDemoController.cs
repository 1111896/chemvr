using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using ChemistryLab;
using ChemistryLab.AI;
using ChemistryLab.Core;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Desktop-only lab HUD. It replaces the old floating demo panel with a
    /// clean two-panel layout: experiment/step list on the left, current step,
    /// score, progress and demo actions on the right. The 3D lab remains visible
    /// in the centre of the screen.
    /// </summary>
    public class DesktopDemoController : MonoBehaviour
    {
        private ExperimentFlowController _flow;
        private GameObject _canvasGo;
        private GameObject _leftPanel;
        private GameObject _rightPanel;
        private Image _rootBackdrop;
        private Color _rootBackdropColor;
        private bool _showcaseCaptureMode;
        private bool _captureStateApplied;
        private bool _panelsCollapsedByUser;
        private GameObject _collapseButton;
        private GameObject _expandButton;
        private TMP_Text _titleText;
        private TMP_Text _subtitleText;
        private TMP_Text _scoreValueText;
        private TMP_Text _leftScoreValueText;
        private TMP_Text _progressValueText;
        private TMP_Text _stepNumberText;
        private TMP_Text _stepTitleText;
        private TMP_Text _stepDescriptionText;
        private TMP_Text _stepGuideText;
        private TMP_Text _stepSuccessText;
        private TMP_Text _stepSafetyText;
        private TMP_Text _liquidStatusText;
        private TMP_Text _statusText;
        private Image _progressFill;
        private TextMeshProUGUI _startButtonText;
        private TMP_InputField _questionInput;
        private TMP_Text _qaAnswerText;
        private TMP_Text _voiceButtonText;
        private DangerWarningController _dangerController;
        private AIQuestionAnswering _qa;
        private VoiceRecognitionManager _voiceRecognition;
        private GameObject _dangerModal;
        private TMP_Text _dangerMessageText;
        private TMP_Text _dangerEquationText;
        private TMP_Text _dangerProceedButtonText;
        private DangerWarningEvent _shownDangerEvent;

        private Transform _experimentListRoot;
        private Transform _stepListRoot;
        private Transform _actionPanel;
        private readonly List<GameObject> _experimentButtons = new List<GameObject>();
        private readonly List<int> _coreExperimentIndices = new List<int>();
        private readonly List<StepRow> _stepRows = new List<StepRow>();
        private int _builtExperimentCount = -1;
        private int _lastActiveExperimentIndex = -1;
        private int _pendingExperimentIndex = -1;
        private float _nextRefreshTime;
        private bool _flowEventsSubscribed;
        private string _statusMessage = "";
        private bool _dangerEventsSubscribed;
        private GameObject _demoToolsPanel;
        private TMP_Text _demoToolsToggleText;
        private bool _demoToolsVisible;

        private class StepRow
        {
            public GameObject root;
            public Image background;
            public TMP_Text label;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreateInEditorPlayMode()
        {
#if UNITY_EDITOR
            if (FindObjectOfType<DesktopDemoController>() != null) return;
            var go = new GameObject("DesktopDemoController");
            go.AddComponent<DesktopDemoController>();
#endif
        }

        private void Start()
        {
            if (IsVRSceneConfigured())
            {
                enabled = false;
                return;
            }

            _flow = FindObjectOfType<ExperimentFlowController>();
            if (_flow == null)
            {
                Debug.LogError("[Desktop HUD] ExperimentFlowController not found.");
                return;
            }

            _flow.InitializeDefaultExperiments();
            EnsureDesktopEventSystem();
            BuildHud();
            SubscribeToFlowEvents();
            SubscribeToDangerEvents();
            SubscribeToQAEvents();
            SubscribeToVoiceEvents();
            RefreshAll();
        }

        private void OnDestroy()
        {
            SetShowcaseCaptureMode(false);
            UnsubscribeFromFlowEvents();
            UnsubscribeFromDangerEvents();
            UnsubscribeFromQAEvents();
            UnsubscribeFromVoiceEvents();
        }

        /// <summary>
        /// Leaves the critical-choice modal intact while clearing the wide
        /// desktop teaching panels for the competition-video camera. The
        /// regular HUD is restored as soon as the showcase ends.
        /// </summary>
        public void SetShowcaseCaptureMode(bool enabled)
        {
            if (_showcaseCaptureMode == enabled &&
                (enabled ? _captureStateApplied : !_captureStateApplied))
                return;

            _showcaseCaptureMode = enabled;
            // F8/F9 can be interrupted while a critical decision is visible.
            // The showcase controller resets the safety state before leaving
            // capture mode, but this desktop-only modal owns a separate canvas.
            // Clear it here so it cannot cover the next recording or normal HUD.
            if (!enabled) HideDangerModal();
            ApplyShowcaseCaptureMode();
        }

        private void ApplyShowcaseCaptureMode()
        {
            if (_showcaseCaptureMode)
            {
                // Start may run before the HUD has finished building. In that
                // case BuildHud calls this method again after creating it.
                if (_captureStateApplied || (_leftPanel == null && _rightPanel == null && _rootBackdrop == null))
                    return;
                _captureStateApplied = true;
            }
            else
            {
                if (!_captureStateApplied) return;
                _captureStateApplied = false;
            }
            ApplyPanelVisibility();
        }

        private void ApplyPanelVisibility()
        {
            bool panelsVisible = !_panelsCollapsedByUser && !_showcaseCaptureMode;

            if (_leftPanel != null) _leftPanel.SetActive(panelsVisible);
            if (_rightPanel != null) _rightPanel.SetActive(panelsVisible);
            if (_rootBackdrop != null)
            {
                Color backdrop = _rootBackdrop.color;
                backdrop.a = panelsVisible ? _rootBackdropColor.a : 0f;
                _rootBackdrop.color = backdrop;
            }
            if (_collapseButton != null) _collapseButton.SetActive(panelsVisible);
            // After a manual collapse the corner button is the only way back,
            // so it stays available outside showcase capture mode.
            if (_expandButton != null) _expandButton.SetActive(_panelsCollapsedByUser && !_showcaseCaptureMode);
        }

        public void CollapsePanels()
        {
            _panelsCollapsedByUser = true;
            ApplyPanelVisibility();
        }

        public void ExpandPanels()
        {
            _panelsCollapsedByUser = false;
            ApplyPanelVisibility();
        }

        private void Update()
        {
            if (_flow == null) return;
            if (Time.time < _nextRefreshTime) return;
            _nextRefreshTime = Time.time + 0.1f;
            RefreshDynamicState();
        }

        private void SubscribeToFlowEvents()
        {
            if (_flow == null || _flowEventsSubscribed) return;
            _flow.OnExperimentStarted += HandleExperimentStarted;
            _flow.OnStepStarted += HandleStepStarted;
            _flow.OnStepCompleted += HandleStepCompleted;
            _flow.OnExperimentCompleted += HandleExperimentCompleted;
            _flowEventsSubscribed = true;
        }

        private void UnsubscribeFromFlowEvents()
        {
            if (_flow == null || !_flowEventsSubscribed) return;
            _flow.OnExperimentStarted -= HandleExperimentStarted;
            _flow.OnStepStarted -= HandleStepStarted;
            _flow.OnStepCompleted -= HandleStepCompleted;
            _flow.OnExperimentCompleted -= HandleExperimentCompleted;
            _flowEventsSubscribed = false;
        }

        private void SubscribeToDangerEvents()
        {
            if (_dangerEventsSubscribed) return;
            _dangerController = ServiceLocator.Get<DangerWarningController>();
            if (_dangerController == null) _dangerController = FindObjectOfType<DangerWarningController>();
            if (_dangerController == null) return;
            _dangerController.OnDangerWarning += ShowDangerModal;
            _dangerController.OnStudentProceeded += HandleDangerDecisionResolved;
            _dangerController.OnStudentCancelled += HandleDangerDecisionResolved;
            _dangerEventsSubscribed = true;
        }

        private void UnsubscribeFromDangerEvents()
        {
            if (!_dangerEventsSubscribed || _dangerController == null) return;
            _dangerController.OnDangerWarning -= ShowDangerModal;
            _dangerController.OnStudentProceeded -= HandleDangerDecisionResolved;
            _dangerController.OnStudentCancelled -= HandleDangerDecisionResolved;
            _dangerEventsSubscribed = false;
        }

        private void SubscribeToQAEvents()
        {
            _qa = ServiceLocator.Get<AIQuestionAnswering>();
            if (_qa == null) _qa = FindObjectOfType<AIQuestionAnswering>();
            if (_qa == null) return;
            _qa.OnAnswerReceived += HandleQAAnswer;
        }

        private void UnsubscribeFromQAEvents()
        {
            if (_qa != null) _qa.OnAnswerReceived -= HandleQAAnswer;
        }

        private void HandleQAAnswer(string answer)
        {
            if (_qaAnswerText != null) _qaAnswerText.text = answer;
        }

        private void SubscribeToVoiceEvents()
        {
            _voiceRecognition = ServiceLocator.Get<VoiceRecognitionManager>();
            if (_voiceRecognition == null) _voiceRecognition = FindObjectOfType<VoiceRecognitionManager>();
            if (_voiceRecognition == null) return;
            _voiceRecognition.OnRecordingStarted += HandleVoiceRecordingStarted;
            _voiceRecognition.OnRecordingStopped += HandleVoiceRecordingStopped;
            _voiceRecognition.OnVoiceRecognized += HandleVoiceRecognized;
        }

        private void UnsubscribeFromVoiceEvents()
        {
            if (_voiceRecognition == null) return;
            _voiceRecognition.OnRecordingStarted -= HandleVoiceRecordingStarted;
            _voiceRecognition.OnRecordingStopped -= HandleVoiceRecordingStopped;
            _voiceRecognition.OnVoiceRecognized -= HandleVoiceRecognized;
        }

        private void HandleVoiceRecordingStarted()
        {
            if (_voiceButtonText != null) _voiceButtonText.text = "停止录音";
        }

        private void HandleVoiceRecordingStopped()
        {
            if (_voiceButtonText != null) _voiceButtonText.text = "语音";
        }

        private void HandleVoiceRecognized(VoiceRecognitionResult result)
        {
            if (result == null || _qaAnswerText == null || string.IsNullOrWhiteSpace(result.text)) return;
            if (result.commandType != VoiceCommandType.AskQuestion)
                _qaAnswerText.text = "语音识别：" + result.text;
        }

        private void HandleExperimentStarted(string experimentId) { RefreshAll(); }

        private void HandleStepStarted(int stepIndex)
        {
            SetStatus("\u6b65\u9aa4\u5df2\u5207\u6362");
            RefreshAll();
        }

        private void HandleStepCompleted(int stepIndex, float awarded)
        {
            SetStatus("\u6b65\u9aa4\u5b8c\u6210\uff0c\u5f97\u5206" + Mathf.RoundToInt(awarded).ToString() + " \u5206");
            RefreshAll();
        }

        private void HandleExperimentCompleted(string experimentId, float totalScore)
        {
            SetStatus("\u5b9e\u9a8c\u5b8c\u6210\uff0c\u5f97\u5206" + Mathf.RoundToInt(totalScore).ToString());
            RefreshAll();
        }

        private void EnsureDesktopEventSystem()
        {
            if (IsVRSceneConfigured()) return;
            if (EventSystem.current == null)
            {
                var eventGo = new GameObject("Desktop EventSystem");
                eventGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                eventGo.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                eventGo.AddComponent<StandaloneInputModule>();
#endif
            }
            else
            {
#if ENABLE_INPUT_SYSTEM
                if (EventSystem.current.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() == null)
                    EventSystem.current.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                var legacy = EventSystem.current.GetComponent<StandaloneInputModule>();
                if (legacy != null) legacy.enabled = false;
#else
                if (EventSystem.current.GetComponent<StandaloneInputModule>() == null)
                    EventSystem.current.gameObject.AddComponent<StandaloneInputModule>();
#endif
                var xr = EventSystem.current.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
                if (xr != null) xr.enabled = false;
            }
        }

        private static bool IsVRSceneConfigured()
        {
            // XR objects are intentionally present in the desktop scene too;
            // only an active runtime device should suppress the desktop HUD.
            // OpenXR 初始化失败时 isDeviceActive 可能仍为 true 但没有运行中的显示子系统，
            // 必须回退到桌面模式，否则桌面 HUD 不创建、界面点不了。
            if (!UnityEngine.XR.XRSettings.isDeviceActive) return false;
            var displaySubsystems = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
            UnityEngine.SubsystemManager.GetSubsystems(displaySubsystems);
            for (int i = 0; i < displaySubsystems.Count; i++)
            {
                if (displaySubsystems[i] != null && displaySubsystems[i].running) return true;
            }
            return false;
        }

        #region HUD construction

        private void BuildHud()
        {
            _canvasGo = new GameObject("DesktopLabHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasGo.transform.SetParent(transform, false);

            var canvas = _canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = _canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var root = CreateRect("HudRoot", _canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _rootBackdrop = root.gameObject.AddComponent<Image>();
            _rootBackdropColor = new Color(0.03f, 0.06f, 0.10f, 0.35f);
            _rootBackdrop.color = _rootBackdropColor;
            _rootBackdrop.raycastTarget = false;

            _leftPanel = BuildLeftPanel(root).gameObject;
            _rightPanel = BuildRightPanel(root).gameObject;
            BuildHudToggleControls(root);
            BuildDangerModal(root);

            VRUIStyle.ApplyToRoot(_canvasGo.transform);
            TMPFontSafety.ApplyToAllText();
            ApplyShowcaseCaptureMode();
        }

        private RectTransform BuildLeftPanel(RectTransform root)
        {
            var panel = CreatePanel("LeftPanel", root,
                new Vector2(0.012f, 0.045f), new Vector2(0.255f, 0.955f),
                Vector2.zero, Vector2.zero, new Color(0.055f, 0.10f, 0.17f, 0.97f));

            CreateText("LeftTitle", panel, "\u5b9e\u9a8c\u9009\u62e9", 28, TextAlignmentOptions.TopLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(-36f, 44f));

            _experimentListRoot = CreateListRoot(panel, "\u0045\u0078\u0070\u0065\u0072\u0069\u006d\u0065\u006e\u0074\u004c\u0069\u0073\u0074", new Vector2(18f, -74f), 350f, 260f);

            CreateText("StepsTitle", panel, "\u5b9e\u9a8c\u6b65\u9aa4", 22, TextAlignmentOptions.TopLeft, VRUIStyle.SecondaryText,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -348f), new Vector2(-36f, 36f));

            _stepListRoot = CreateListRoot(panel, "\u0053\u0074\u0065\u0070\u004c\u0069\u0073\u0074", new Vector2(18f, -392f), 350f, 300f);

            CreateText("ScoreCaption", panel, "\u5f53\u524d\u5f97\u5206", 18, TextAlignmentOptions.BottomLeft, VRUIStyle.MutedText,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 46f), new Vector2(-36f, 30f));

            _leftScoreValueText = CreateText("ScoreValue", panel, "0", 46, TextAlignmentOptions.BottomLeft, VRUIStyle.AccentBright,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 12f), new Vector2(-36f, 54f));

            BuildQuestionPanel(panel);
            return panel;
        }

        private RectTransform BuildRightPanel(RectTransform root)
        {
            var panel = CreatePanel("RightPanel", root,
                new Vector2(0.270f, 0.045f), new Vector2(0.988f, 0.955f),
                Vector2.zero, Vector2.zero, new Color(0.045f, 0.08f, 0.14f, 0.97f));

            _titleText = CreateText("ExperimentTitle", panel, "\u672a\u9009\u62e9\u5b9e\u9a8c", 34, TextAlignmentOptions.TopLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -16f), new Vector2(-24f, 44f));

            _subtitleText = CreateText("ExperimentSubtitle", panel, "\u8bf7\u5728\u5de6\u4fa7\u9009\u62e9\u5b9e\u9a8c\u540e\u5f00\u59cb", 20, TextAlignmentOptions.TopLeft, VRUIStyle.MutedText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -62f), new Vector2(-24f, 30f));

            _scoreValueText = CreateText("RightScoreValue", panel, "0", 52, TextAlignmentOptions.TopRight, VRUIStyle.AccentBright,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -18f), new Vector2(-24f, 58f));

            _stepNumberText = CreateText("StepNumber", panel, "\u6b65\u9aa4", 22, TextAlignmentOptions.TopLeft, VRUIStyle.WarningText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -112f), new Vector2(-24f, 34f));

            _stepTitleText = CreateText("StepTitle", panel, "\u8bf7\u9009\u62e9\u5b9e\u9a8c", 30, TextAlignmentOptions.TopLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -150f), new Vector2(-24f, 46f));

            _stepDescriptionText = CreateText("StepDescription", panel, "\u5b9e\u9a8c\u6b65\u9aa4\u8bf4\u660e\u4f1a\u663e\u793a\u5728\u8fd9\u91cc", 20, TextAlignmentOptions.TopLeft, VRUIStyle.SecondaryText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -198f), new Vector2(-24f, 64f));

            _stepGuideText = CreateText("StepGuide", panel, "\u64cd\u4f5c\u6307\u5bfc", 19, TextAlignmentOptions.TopLeft, VRUIStyle.SecondaryText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -262f), new Vector2(-24f, 84f));

            _stepSuccessText = CreateText("StepSuccess", panel, "\u5b8c\u6210\u6807\u51c6", 18, TextAlignmentOptions.TopLeft, VRUIStyle.MutedText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -350f), new Vector2(-24f, 54f));

            _stepSafetyText = CreateText("StepSafety", panel, "\u5b89\u5168\u63d0\u793a", 18, TextAlignmentOptions.TopLeft, VRUIStyle.WarningText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -410f), new Vector2(-24f, 48f));

            CreateText("ProgressCaption", panel, "\u5b9e\u9a8c\u8fdb\u5ea6", 18, TextAlignmentOptions.BottomLeft, VRUIStyle.MutedText,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 78f), new Vector2(-24f, 28f));

            var progressBackground = CreatePanel("ProgressBackground", panel,
                new Vector2(0f, 0f), new Vector2(0.72f, 0f), new Vector2(24f, 46f), new Vector2(0f, 58f), new Color(0.09f, 0.16f, 0.25f, 1f));
            var progressImage = progressBackground.GetComponent<Image>();
            progressImage.raycastTarget = false;

            _progressFill = CreateImage("ProgressFill", progressBackground.transform, VRUIStyle.AccentBright);
            SetRect(_progressFill.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;
            _progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _progressFill.raycastTarget = false;

            _progressValueText = CreateText("ProgressValue", progressBackground.transform, "0%", 18, TextAlignmentOptions.Center, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _liquidStatusText = CreateText("LiquidStatus", panel, "\u6db2\u4f53\u72b6\u6001\uff1a\u5c1a\u672a\u8bfb\u53d6", 18, TextAlignmentOptions.BottomLeft, VRUIStyle.SecondaryText,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 12f), new Vector2(-24f, 28f));

            _statusText = CreateText("StatusMessage", panel, "\u5c31\u7eea", 18, TextAlignmentOptions.BottomRight, VRUIStyle.MutedText,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 12f), new Vector2(-24f, 28f));

            BuildActionPanel(panel);
            return panel;
        }

        private void BuildActionPanel(RectTransform panel)
        {
            _actionPanel = CreateRect("ActionPanel", panel, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 16f), new Vector2(-24f, 138f));

            // 主操作区（只留最重要的）：提示 / 开始实验 / 重置实验 / 确认检查
            var hintButton = CreateButton("HintButton", _actionPanel, "提示",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(150f, 48f), OnHintClicked);
            var startButton = CreateButton("StartButton", _actionPanel, "开始实验",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(166f, 0f), new Vector2(220f, 48f), OnStartClicked);
            var restartButton = CreateButton("RestartButton", _actionPanel, "重置实验",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(402f, 0f), new Vector2(170f, 48f), OnRestartClicked);
            var inspectButton = CreateButton("InspectButton", _actionPanel, "确认检查",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(588f, 0f), new Vector2(200f, 48f), OnInspectClicked);

            var demoToggle = CreateButton("DemoToolsToggle", _actionPanel, "演示工具",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(804f, 0f), new Vector2(170f, 48f), OnToggleDemoTools);
            _demoToolsToggleText = demoToggle.GetComponentInChildren<TMP_Text>();
            VRUIStyle.ApplyToButton(demoToggle);

            // 演示工具（默认隐藏，需要展示时才展开）：
            // 自动演示：酸入水 / 水入酸（危险）/ 模拟搅拌 / 自动完成当前步骤
            _demoToolsPanel = CreateRect("DemoToolsPanel", _actionPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -56f), new Vector2(990f, 0f)).gameObject;
            _demoToolsPanel.SetActive(false);

            var safeButton = CreateButton("SafePourButton", _actionPanel, "自动演示：酸入水",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(300f, 50f), OnSafePourClicked);
            safeButton.transform.SetParent(_demoToolsPanel.transform, false);
            var dangerButton = CreateButton("DangerPourButton", _actionPanel, "水入酸（危险）",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(316f, 0f), new Vector2(230f, 50f), OnDangerPourClicked);
            dangerButton.transform.SetParent(_demoToolsPanel.transform, false);
            var stirButton = CreateButton("StirButton", _actionPanel, "模拟搅拌",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(562f, 0f), new Vector2(170f, 50f), OnStirClicked);
            stirButton.transform.SetParent(_demoToolsPanel.transform, false);
            var nextButton = CreateButton("NextButton", _actionPanel, "自动完成当前步骤",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(748f, 0f), new Vector2(230f, 50f), OnNextClicked);
            nextButton.transform.SetParent(_demoToolsPanel.transform, false);

            _startButtonText = startButton.GetComponentInChildren<TextMeshProUGUI>();
            VRUIStyle.ApplyToButton(hintButton);
            VRUIStyle.ApplyToButton(startButton);
            VRUIStyle.ApplyToButton(restartButton);
            VRUIStyle.ApplyToButton(inspectButton);
            VRUIStyle.ApplyToButton(safeButton);
            VRUIStyle.ApplyToButton(dangerButton);
            VRUIStyle.ApplyToButton(stirButton);
            VRUIStyle.ApplyToButton(nextButton);
        }

        private void OnToggleDemoTools()
        {
            if (_demoToolsPanel == null) return;
            _demoToolsVisible = !_demoToolsVisible;
            _demoToolsPanel.SetActive(_demoToolsVisible);
            if (_demoToolsToggleText != null)
                _demoToolsToggleText.text = _demoToolsVisible ? "收起演示" : "演示工具";
        }

        private void BuildQuestionPanel(RectTransform panel)
        {
            RectTransform qaPanel = CreatePanel("QAPanel", panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(18f, -696f), new Vector2(-36f, -406f),
                new Color(0.06f, 0.12f, 0.20f, 0.96f));

            CreateText("QATitle", qaPanel, "\u0041\u0049 \u5b9e\u9a8c\u52a9\u624b", 20, TextAlignmentOptions.TopLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -8f), new Vector2(-12f, 32f));

            _questionInput = CreateTextInput("QuestionInput", qaPanel, "\u8f93\u5165\u95ee\u9898...",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -78f), new Vector2(-12f, -36f));

            var askButton = CreateButton("AskButton", qaPanel, "\u63d0\u95ee",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -86f), new Vector2(168f, 40f), OnAskQuestion);
            var voiceButton = CreateButton("VoiceButton", qaPanel, "\u8bed\u97f3",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(196f, -86f), new Vector2(120f, 40f), OnVoiceQuestion);
            VRUIStyle.ApplyToButton(askButton);
            VRUIStyle.ApplyToButton(voiceButton);
            _voiceButtonText = voiceButton.GetComponentInChildren<TMP_Text>();

            _qaAnswerText = CreateText("QAAnswer", qaPanel, "\u7b54\u6848\u5c06\u663e\u793a\u5728\u8fd9\u91cc", 16, TextAlignmentOptions.TopLeft, VRUIStyle.SecondaryText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -278f), new Vector2(-12f, -138f));
        }

        private void BuildDangerModal(RectTransform root)
        {
            _dangerModal = CreatePanel("DangerModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0f, 0f, 0f, 0.72f)).gameObject;
            Image modalBg = _dangerModal.GetComponent<Image>();
            if (modalBg != null) modalBg.raycastTarget = true;

            RectTransform card = CreatePanel("DangerCard", _dangerModal.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-380f, -170f), new Vector2(380f, 170f),
                new Color(0.10f, 0.04f, 0.04f, 0.98f));

            CreateText("DangerTitle", card, "\u5371\u9669\u64cd\u4f5c\u8b66\u544a", 30, TextAlignmentOptions.Top, new Color(1f, 0.30f, 0.25f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -18f), new Vector2(-24f, 52f));

            _dangerMessageText = CreateText("DangerMessage", card, "", 22, TextAlignmentOptions.TopLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(32f, -76f), new Vector2(-32f, -132f));
            _dangerEquationText = CreateText("DangerEquation", card, "", 18, TextAlignmentOptions.TopLeft, new Color(1f, 0.75f, 0.55f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(32f, -142f), new Vector2(-32f, -192f));

            var proceed = CreateButton("DangerProceedButton", card, "\u6211\u5df2\u4e86\u89e3\u98ce\u9669\uff0c\u7ee7\u7eed\u4f53\u9a8c",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32f, 18f), new Vector2(350f, 66f), OnDangerProceed);
            var cancel = CreateButton("DangerCancelButton", card, "\u53d6\u6d88\u64cd\u4f5c",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-252f, 18f), new Vector2(220f, 66f), OnDangerCancel);
            VRUIStyle.ApplyToButton(proceed);
            VRUIStyle.ApplyToButton(cancel);
            _dangerProceedButtonText = proceed.GetComponentInChildren<TMP_Text>();
            _dangerModal.SetActive(false);
        }

        private void BuildHudToggleControls(RectTransform root)
        {
            var collapse = CreateButton("HudCollapseButton", root, "\u6536\u8d77\u9762\u677f",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -6f), new Vector2(150f, 36f), CollapsePanels);
            VRUIStyle.ApplyToButton(collapse);
            _collapseButton = collapse.gameObject;

            var expand = CreateButton("HudExpandButton", root, "\u5c55\u5f00\u9762\u677f",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -6f), new Vector2(150f, 36f), ExpandPanels);
            VRUIStyle.ApplyToButton(expand);
            _expandButton = expand.gameObject;
            _expandButton.SetActive(false);
        }

        private void ShowDangerModal(DangerWarningEvent dangerEvent)
        {
            if (dangerEvent == null) return;
            _shownDangerEvent = dangerEvent;
            if (_dangerModal != null) _dangerModal.SetActive(true);
            if (_dangerMessageText != null) _dangerMessageText.text = dangerEvent.message;
            if (_dangerEquationText != null) _dangerEquationText.text = string.IsNullOrEmpty(dangerEvent.chemicalEquation) ? "" : "\u53cd\u5e94: " + dangerEvent.chemicalEquation;
            if (_dangerProceedButtonText != null) _dangerProceedButtonText.text = "\u6211\u5df2\u4e86\u89e3\u98ce\u9669，\u7ee7\u7eed\u4f53\u9a8c";
        }

        private void HandleDangerDecisionResolved(DangerWarningEvent dangerEvent)
        {
            // F9 drives DangerWarningController directly to keep the backup
            // take deterministic. Subscribe to the controller outcome rather
            // than only the desktop button so the safety modal closes on both
            // recorded and user-driven decisions.
            if (_shownDangerEvent != null && dangerEvent != _shownDangerEvent) return;
            HideDangerModal();
        }

        private void HideDangerModal()
        {
            if (_dangerModal != null) _dangerModal.SetActive(false);
            _shownDangerEvent = null;
        }

        private void OnDangerProceed()
        {
            if (_dangerController == null) return;
            _dangerController.ConfirmProceed();
            if (_dangerController.IsAwaitingConfirmation())
            {
                if (_dangerProceedButtonText != null) _dangerProceedButtonText.text = "\u518d\u6b21\u786e\u8ba4\u6267\u884c";
                return;
            }
            HideDangerModal();
        }

        private void OnDangerCancel()
        {
            if (_dangerController != null) _dangerController.CancelOperation();
            HideDangerModal();
        }

        private void OnAskQuestion()
        {
            string question = _questionInput != null ? _questionInput.text.Trim() : "";
            if (string.IsNullOrEmpty(question)) return;
            if (_questionInput != null) _questionInput.text = "";
            if (_qaAnswerText != null) _qaAnswerText.text = "\u6b63\u5728\u601d\u8003...";
            if (_qa == null) _qa = ServiceLocator.Get<AIQuestionAnswering>();
            if (_qa == null) _qa = FindObjectOfType<AIQuestionAnswering>();
            _qa?.AskQuestion(question);
        }

        private void OnVoiceQuestion()
        {
            if (_qa == null) _qa = ServiceLocator.Get<AIQuestionAnswering>();
            if (_qa == null) _qa = FindObjectOfType<AIQuestionAnswering>();
            if (_voiceRecognition == null) _voiceRecognition = ServiceLocator.Get<VoiceRecognitionManager>();
            if (_voiceRecognition == null) _voiceRecognition = FindObjectOfType<VoiceRecognitionManager>();
            if (_voiceRecognition == null)
            {
                if (_qaAnswerText != null) _qaAnswerText.text = "语音识别服务不可用";
                return;
            }

            bool wasRecording = _voiceRecognition.IsRecording();
            if (_qaAnswerText != null)
                _qaAnswerText.text = wasRecording ? "正在识别..." : "请说出你的问题...";
            _voiceRecognition.ToggleRecording();
        }

        #endregion

        #region Refresh

        private void RefreshAll()
        {
            RefreshExperimentButtons();
            RefreshStepList();
            RefreshRightPanel();
        }

        private void RefreshDynamicState()
        {
            int experimentCount = _flow != null && _flow.availableExperiments != null ? _flow.availableExperiments.Length : 0;
            int activeIndex = GetActiveExperimentIndex();
            if (activeIndex != _lastActiveExperimentIndex || experimentCount != _builtExperimentCount)
            {
                _lastActiveExperimentIndex = activeIndex;
                RefreshExperimentButtons();
                RefreshStepList();
            }

            RefreshRightPanel();
        }

        private int GetActiveExperimentIndex()
        {
            if (_flow == null || _flow.availableExperiments == null || _flow.CurrentExperiment == null)
            {
                return -1;
            }

            int sourceIndex = Array.IndexOf(_flow.availableExperiments, _flow.CurrentExperiment);
            return _coreExperimentIndices.IndexOf(sourceIndex);
        }

        private void RebuildCoreExperimentIndices()
        {
            _coreExperimentIndices.Clear();
            if (_flow == null || _flow.availableExperiments == null) return;

            string[] ids = { "exp_acid_dilution", "exp_chlorine_preparation", "exp_sodium_water" };
            for (int i = 0; i < ids.Length; i++)
            {
                for (int e = 0; e < _flow.availableExperiments.Length; e++)
                {
                    if (_flow.availableExperiments[e] != null && _flow.availableExperiments[e].id == ids[i])
                    {
                        _coreExperimentIndices.Add(e);
                        break;
                    }
                }
            }
        }

        private void RefreshExperimentButtons()
        {
            if (_flow == null || _flow.availableExperiments == null || _experimentListRoot == null) return;
            RebuildCoreExperimentIndices();

            int count = _coreExperimentIndices.Count;
            if (count != _builtExperimentCount)
            {
                for (int i = 0; i < _experimentButtons.Count; i++)
                {
                    if (_experimentButtons[i] != null) Destroy(_experimentButtons[i]);
                }
                _experimentButtons.Clear();

                for (int i = 0; i < count; i++)
                {
                    int index = _coreExperimentIndices[i];
                    ExperimentDefinition experiment = _flow.availableExperiments[index];
                    Button button = CreateButton("ExperimentButton" + i, _experimentListRoot, experiment.displayName,
                        new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -i * 48f), new Vector2(348f, 44f), () => SelectExperiment(index));
                    VRUIStyle.ApplyToButton(button);
                    _experimentButtons.Add(button.gameObject);
                }

                _builtExperimentCount = count;
            }

            int activeIndex = GetActiveExperimentIndex();
            for (int i = 0; i < _experimentButtons.Count; i++ )
            {
                if (_experimentButtons[i] == null) continue;
                Button button = _experimentButtons[i].GetComponent<Button>();
                if (button == null) continue;

                bool active = i == activeIndex;
                ColorBlock colors = button.colors;
                colors.normalColor = active ? VRUIStyle.Accent : new Color(0.10f, 0.20f, 0.32f, 1f);
                colors.highlightedColor = active ? VRUIStyle.AccentBright : new Color(0.20f, 0.34f, 0.52f, 1f);
                colors.pressedColor = active ? VRUIStyle.AccentPressed : new Color(0.08f, 0.15f, 0.26f, 1f);
                colors.selectedColor = colors.highlightedColor;
                button.colors = colors;

                var image = button.GetComponent<Image>();
                if (image != null) image.color = colors.normalColor;

                var label = button.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null) label.color = Color.white;
            }
        }

        private void RefreshStepList()
        {
            if (_flow == null || _stepListRoot == null) return;

            List<ExperimentStepData> steps = _flow.ActiveSteps;
            if (steps == null || steps.Count == 0)
            {
                for (int i = 0; i < _stepRows.Count; i++)
                {
                    if (_stepRows[i] != null && _stepRows[i].root != null) _stepRows[i].root.SetActive(false);
                }
                return;
            }

            while (_stepRows.Count < steps.Count)
            {
                int index = _stepRows.Count;
                GameObject rowGo = new GameObject("StepRow" + index, typeof(RectTransform), typeof(Image));
                rowGo.transform.SetParent(_stepListRoot, false);
                SetRect(rowGo.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -index * 44f), new Vector2(348f, 40f));

                var rowImage = rowGo.GetComponent<Image>();
                rowImage.sprite = VRUIStyle.RoundedRect;
                rowImage.type = Image.Type.Sliced;
                rowImage.raycastTarget = false;

                var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelGo.transform.SetParent(rowGo.transform, false);
                var label = labelGo.GetComponent<TextMeshProUGUI>();
                label.fontSize = 18;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.raycastTarget = false;
                label.margin = new Vector4(14f, 0f, 8f, 0f);
                SetRect(labelGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f));

                _stepRows.Add(new StepRow { root = rowGo, background = rowImage, label = label });
            }

            for (int i = 0; i < _stepRows.Count; i++)
            {
                StepRow row = _stepRows[i];
                if (row == null || row.root == null) continue;

                bool visible = i < steps.Count;
                row.root.SetActive(visible);
                if (!visible) continue;

                ExperimentStepData step = steps[i];
                string state = step.status == StepStatus.Completed ? "\u5df2\u5b8c\u6210" :
                    step.status == StepStatus.InProgress ? "\u8fdb\u884c\u4e2d" :
                    step.status == StepStatus.Skipped ? "\u5df2\u8df3\u8fc7" : "\u672a\u5f00\u59cb";
                row.label.text = (i + 1) + ". " + step.title + "  -  " + state;

                Color bgColor;
                Color textColor;
                if (step.status == StepStatus.Completed)
                {
                    bgColor = new Color(0.09f, 0.35f, 0.22f, 0.85f);
                    textColor = new Color(0.75f, 1f, 0.82f, 1f);
                }
                else if (step.status == StepStatus.InProgress)
                {
                    bgColor = new Color(0.10f, 0.30f, 0.58f, 0.95f);
                    textColor = Color.white;
                }
                else if (step.status == StepStatus.Skipped)
                {
                    bgColor = new Color(0.24f, 0.24f, 0.26f, 0.85f);
                    textColor = new Color(0.80f, 0.82f, 0.86f, 1f);
                }
                else
                {
                    bgColor = new Color(0.08f, 0.14f, 0.22f, 0.80f);
                    textColor = new Color(0.72f, 0.80f, 0.90f, 1f);
                }

                row.background.color = bgColor;
                row.label.color = textColor;
            }
        }

        private void RefreshRightPanel()
        {
            if (_flow == null) return;

            if (_scoreValueText != null) _scoreValueText.text = Mathf.RoundToInt(_flow.TotalScore).ToString();
            if (_leftScoreValueText != null) _leftScoreValueText.text = Mathf.RoundToInt(_flow.TotalScore).ToString();
            if (_progressFill != null) _progressFill.fillAmount = _flow.GetProgress();
            if (_progressValueText != null) _progressValueText.text = Mathf.RoundToInt(_flow.GetProgress() * 100f) + "%";

            if (_startButtonText != null)
            {
                _startButtonText.text = _flow.IsExperimentActive ? "\u91cd\u65b0\u5f00\u59cb" : "\u5f00\u59cb\u5b9e\u9a8c";
            }

            if (!_flow.IsExperimentActive && _pendingExperimentIndex >= 0 && _flow.availableExperiments != null && _pendingExperimentIndex < _flow.availableExperiments.Length)
            {
                ExperimentDefinition preview = _flow.availableExperiments[_pendingExperimentIndex];
                if (_titleText != null) _titleText.text = preview.displayName;
                if (_subtitleText != null) _subtitleText.text = preview.category + " / " + preview.difficulty + " / " + preview.estimatedMinutes + " 分钟";
                if (_stepNumberText != null) _stepNumberText.text = "实验预览 · " + (preview.steps != null ? preview.steps.Length : 0) + " 个步骤";
                if (_stepTitleText != null) _stepTitleText.text = "实验简介";
                if (_stepDescriptionText != null) _stepDescriptionText.text = preview.description;
                if (_stepGuideText != null) _stepGuideText.text = "所需器材：" + string.Join("、", System.Array.ConvertAll(preview.requiredReagents ?? System.Array.Empty<LiquidType>(), LiquidContainer.GetLiquidName));
                if (_stepSuccessText != null) _stepSuccessText.text = "完成后将显示得分、步骤记录与用时总结";
                if (_stepSafetyText != null) _stepSafetyText.text = preview.difficulty == "高危" || preview.difficulty == "困难" ? "安全等级：高危，实验开始后必须遵守安全确认" : "安全等级：常规，请按步骤操作";
                if (_statusText != null) _statusText.text = "已选择 · 点击开始实验";
                return;
            }

            if (_flow.CurrentExperiment == null)
            {
                if (_titleText != null) _titleText.text = "\u672a\u9009\u62e9\u5b9e\u9a8c";
                if (_subtitleText != null) _subtitleText.text = "\u8bf7\u5728\u5de6\u4fa7\u9009\u62e9\u5b9e\u9a8c\u540e\u5f00\u59cb";
                if (_stepNumberText != null) _stepNumberText.text = "\u6b65\u9aa4";
                if (_stepTitleText != null) _stepTitleText.text = "\u8bf7\u9009\u62e9\u5b9e\u9a8c";
                if (_stepDescriptionText != null) _stepDescriptionText.text = "\u5b9e\u9a8c\u6b65\u9aa4\u8bf4\u660e\u4f1a\u663e\u793a\u5728\u8fd9\u91cc";
                if (_stepGuideText != null) _stepGuideText.text = "\u64cd\u4f5c\u6307\u5bfc";
                if (_stepSuccessText != null) _stepSuccessText.text = "\u5b8c\u6210\u6807\u51c6";
                if (_stepSafetyText != null) _stepSafetyText.text = "\u5b89\u5168\u63d0\u793a";
                if (_liquidStatusText != null) _liquidStatusText.text = "\u6db2\u4f53\u72b6\u6001\uff1a\u5c1a\u672a\u8bfb\u53d6";
                if (_statusText != null) _statusText.text = "\u5c31\u7eea";
                return;
            }

            ExperimentDefinition experiment = _flow.CurrentExperiment;
            ExperimentStepData step = _flow.GetCurrentStepData();

            if (_titleText != null) _titleText.text = experiment.displayName;
            if (_subtitleText != null) _subtitleText.text = experiment.category + "  /  " + experiment.difficulty + "  /  " + experiment.estimatedMinutes + " \u5206\u949f";

            if (!_flow.IsExperimentActive)
            {
                if (_stepNumberText != null) _stepNumberText.text = "\u5b8c\u6210";
                if (_stepTitleText != null) _stepTitleText.text = "\u5b9e\u9a8c\u5df2\u5b8c\u6210";
                if (_stepDescriptionText != null) _stepDescriptionText.text = "\u5f97\u5206\u5df2\u8bb0\u5f55\uff0c\u53ef\u70b9\u51fb\u91cd\u7f6e\u5b9e\u9a8c\u91cd\u65b0\u5f00\u59cb";
                if (_stepGuideText != null) _stepGuideText.text = "\u5b9e\u9a8c\u5df2\u5b8c\u6210";
                if (_stepSuccessText != null) _stepSuccessText.text = "\u5b8c\u6210\u6807\u51c6\uff1a\u5b8c\u6210\u5168\u90e8\u6b65\u9aa4";
                if (_stepSafetyText != null) _stepSafetyText.text = "\u5b89\u5168\u63d0\u793a\uff1a\u5b9e\u9a8c\u7ed3\u675f";
            }
            else if (step != null)
            {
                if (_stepNumberText != null) _stepNumberText.text = "\u6b65\u9aa4" + (_flow.CurrentStepIndex + 1) + "/" + _flow.ActiveSteps.Count;
                if (_stepTitleText != null) _stepTitleText.text = step.title;
                if (_stepDescriptionText != null) _stepDescriptionText.text = step.description;
                if (_stepGuideText != null) _stepGuideText.text = string.IsNullOrEmpty(step.detailedGuide) ? step.description : step.detailedGuide;
                if (_stepSuccessText != null) _stepSuccessText.text = string.IsNullOrEmpty(step.successCriteria) ? "\u5b8c\u6210\u6807\u51c6\uff1a\u6309\u6b65\u9aa4\u5b8c\u6210\u64cd\u4f5c" : "\u5b8c\u6210\u6807\u51c6\uff1a" + step.successCriteria;
                if (_stepSafetyText != null) _stepSafetyText.text = string.IsNullOrEmpty(step.safetyNote) ? "\u5b89\u5168\u63d0\u793a\uff1a\u8bf7\u6309\u6807\u51c6\u5b9e\u9a8c\u6d41\u7a0b\u64cd\u4f5c" : "\u5b89\u5168\u63d0\u793a\uff1a" + step.safetyNote;
            }

            if (_liquidStatusText != null) _liquidStatusText.text = BuildLiquidStatus();
            if (_statusText != null && string.IsNullOrEmpty(_statusMessage))
            {
                _statusText.text = _flow.IsExperimentActive ? "\u6b63\u5728\u5b9e\u9a8c" : "\u672a\u5f00\u59cb";
            }
        }

        private string BuildLiquidStatus()
        {
            LiquidContainer acid = FindContainerByType(LiquidType.ConcentratedSulfuricAcid);
            LiquidContainer water = FindContainerByType(LiquidType.Water);
            LiquidContainer product = FindContainerByType(LiquidType.DiluteSulfuricAcid);

            var parts = new List<string>();
            if (acid != null) parts.Add("\u6d53\u786b\u9178: " + Mathf.RoundToInt(acid.volume) + "ml");
            if (water != null) parts.Add("\u6c34: " + Mathf.RoundToInt(water.volume) + "ml");
            if (product != null) parts.Add("\u7a00\u786b\u9178: " + Mathf.RoundToInt(product.volume) + "ml");

            return parts.Count > 0 ? "\u6db2\u4f53\u72b6\u6001\uff1a" + string.Join("    ", parts) : "\u6db2\u4f53\u72b6\u6001\uff1a\u6b63\u5728\u8bfb\u53d6";
        }

        private static LiquidContainer FindContainerByType(LiquidType type)
        {
            LiquidContainer[] containers = FindObjectsOfType<LiquidContainer>(true);
            for (int i = 0; i < containers.Length; i++)
            {
                if (containers[i] != null && containers[i].type == type) return containers[i];
            }
            return null;
        }

        #endregion

        #region Actions

        private void SelectExperiment(int index)
        {
            if (_flow == null || _flow.availableExperiments == null || index < 0 || index >= _flow.availableExperiments.Length) return;
            if (_flow.IsExperimentActive)
            {
                SetStatus("当前实验进行中，请先完成或重置后再切换");
                return;
            }

            _pendingExperimentIndex = index;
            SetStatus("实验已选择，请查看详情后开始");
            RefreshAll();
        }

        private void OnStartClicked()
        {
            if (_flow == null) return;
            if (!_flow.IsExperimentActive)
            {
                if (_pendingExperimentIndex >= 0)
                {
                    _flow.SelectExperiment(_pendingExperimentIndex);
                    _pendingExperimentIndex = -1;
                    _lastActiveExperimentIndex = GetActiveExperimentIndex();
                }
                else if (_flow.CurrentExperiment != null)
                {
                    _flow.RestartExperiment();
                }
                else
                {
                    SetStatus("请先选择一个实验并查看详情");
                }
            }
            else if (_flow.CurrentExperiment != null)
            {
                _flow.RestartExperiment();
            }
            RefreshAll();
        }

        private void OnNextClicked()
        {
            OnAutoStepClicked();
        }

        private void OnHintClicked()
        {
            if (_flow == null || !_flow.IsExperimentActive) return;
            _flow.RequestHint();
            RefreshAll();
        }

        private void OnInspectClicked()
        {
            if (!EnsureExperimentActive()) return;
            _flow.CheckAction("inspect", null, null);
            SetStatus("\u5df2\u5b8c\u6210\u68c0\u67e5\u6b65\u9aa4");
            RefreshAll();
        }

        private void OnStirClicked()
        {
            if (!EnsureExperimentActive()) return;
            _flow.CheckAction("stir", null, null);
            SetStatus("\u5df2\u5c1d\u8bd5\u5b8c\u6210\u6405\u62cc\u64cd\u4f5c");
            RefreshAll();
        }

        private void OnSafePourClicked()
        {
            if (!EnsureExperimentActive()) return;
            StartCoroutine(RunPourDemoRoutine(true));
        }

        private void OnDangerPourClicked()
        {
            if (!EnsureExperimentActive()) return;
            StartCoroutine(RunPourDemoRoutine(false));
        }

        private void OnAutoStepClicked()
        {
            if (!EnsureExperimentActive()) return;
            ExperimentStepData step = _flow.GetCurrentStepData();
            if (step == null) return;

            if (step.requiredAction == "inspect")
            {
                _flow.CheckAction("inspect", null, null);
                SetStatus("\u5df2\u81ea\u52a8\u5b8c\u6210\u68c0\u67e5");
            }
            else if (step.requiredAction == "stir")
            {
                _flow.CheckAction("stir", null, null);
                SetStatus("\u5df2\u81ea\u52a8\u5b8c\u6210\u6405\u62cc");
            }
            else if (step.requiredAction == "pour")
            {
                LiquidType source = step.requiredLiquidA ?? LiquidType.Water;
                LiquidType target = step.requiredLiquidB ?? LiquidType.None;
                SetStatus("\u6b63\u5728\u81ea\u52a8\u5012\u6db2...");
                StartCoroutine(AutoPourStepRoutine(source, target));
            }
            RefreshAll();
        }

        private IEnumerator AutoPourStepRoutine(LiquidType source, LiquidType target)
        {
            AutoPourDemo.PlayPour(source, target);
            yield return new WaitForSecondsRealtime(2.2f);
            SetStatus("\u81ea\u52a8\u5012\u6db2\u5b8c\u6210");
            RefreshAll();
        }


        private void OnRestartClicked()
        {
            if (_flow == null || _flow.CurrentExperiment == null) return;
            _flow.RestartExperiment();
            RefreshAll();
        }

        private bool EnsureExperimentActive()
        {
            if (_flow == null) return false;
            if (_flow.IsExperimentActive) return true;
            if (_flow.availableExperiments == null || _flow.availableExperiments.Length == 0) return false;
            SelectExperiment(0);
            return _flow.IsExperimentActive;
        }

        private IEnumerator RunPourDemoRoutine(bool acidIntoWater)
        {
            if (acidIntoWater)
            {
                while (_flow != null && _flow.IsExperimentActive && _flow.CurrentStepIndex >= 0 && _flow.CurrentStepIndex < 2)
                {
                    _flow.CompleteCurrentStep(100f);
                    yield return new WaitForSecondsRealtime(0.12f);
                }
                if (_flow != null) _flow.CheckAction("pour", LiquidType.ConcentratedSulfuricAcid, LiquidType.Water);
                AutoPourDemo.PlaySafeAcidIntoWater();
            }
            else
            {
                AutoPourDemo.PlayDangerWaterIntoAcid();
            }

            SetStatus(acidIntoWater ? "\u6b63\u5728\u6f14\u793a\uff1a\u9178\u5165\u6c34" : "\u6b63\u5728\u6f14\u793a\uff1a\u6c34\u5165\u9178\uff08\u5371\u9669\uff09");
            yield return new WaitForSecondsRealtime(1.1f);
            RefreshAll();
        }

        private void SetStatus(string message)
        {
            _statusMessage = message ?? "";
            if (_statusText != null) _statusText.text = _statusMessage;
        }

        #endregion

        #region Helpers

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            SetRect(rect, anchorMin, anchorMax, offsetMin, offsetMax);
            return rect;
        }

        private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (rect == null) return;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static RectTransform CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            VRUIStyle.ApplyToPanel(image);
            return rect;
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            var rect = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            return image;
        }

        private static Transform CreateListRoot(RectTransform panel, string name, Vector2 position, float width, float height)
        {
            var rect = CreateRect(name, panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(position.x, position.y), new Vector2(position.x + width, position.y + height));
            rect.pivot = new Vector2(0f, 1f);
            return rect;
        }

        private static TMP_Text CreateText(string name, Transform parent, string content, float fontSize, TextAlignmentOptions alignment, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            SetRect(rect, anchorMin, anchorMax, offsetMin, offsetMax);

            var text = go.GetComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            VRUIStyle.ApplyToText(text);
            return text;
        }

        private static TMP_InputField CreateTextInput(string name, Transform parent, string placeholder,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            SetRect(rect, anchorMin, anchorMax, offsetMin, offsetMax);

            var image = go.GetComponent<Image>();
            image.sprite = VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.08f, 0.16f, 0.27f, 1f);

            var input = go.GetComponent<TMP_InputField>();
            input.image = image;
            input.targetGraphic = image;

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(go.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            SetRect(textRect, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f));
            var text = textGo.GetComponent<TextMeshProUGUI>();
            text.fontSize = 18;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            VRUIStyle.ApplyToText(text);
            input.textComponent = text;
            input.textViewport = rect;

            var placeholderGo = new GameObject("Placeholder", typeof(RectTransform), typeof(TextMeshProUGUI));
            placeholderGo.transform.SetParent(go.transform, false);
            var phRect = placeholderGo.GetComponent<RectTransform>();
            SetRect(phRect, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f));
            var ph = placeholderGo.GetComponent<TextMeshProUGUI>();
            ph.text = placeholder;
            ph.fontSize = 18;
            ph.fontStyle = FontStyles.Italic;
            ph.color = new Color(0.65f, 0.75f, 0.85f, 0.65f);
            ph.alignment = TextAlignmentOptions.MidlineLeft;
            ph.raycastTarget = false;
            VRUIStyle.ApplyToText(ph);
            input.placeholder = ph;

            return input;
        }

        private static Button CreateButton(string name, Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = anchorMin;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            var image = go.GetComponent<Image>();
            image.sprite = VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(go.transform, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            SetRect(labelRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var text = labelGo.GetComponent<TextMeshProUGUI>();
            text.text = label;
            text.fontSize = 19;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            VRUIStyle.ApplyToText(text);

            return button;
        }

        #endregion
    }
}
