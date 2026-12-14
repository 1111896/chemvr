using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using ChemistryLab;
using ChemistryLab.Apparatus;
using ChemistryLab.AI;
using ChemistryLab.Core;
using ChemistryLab.Interaction;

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
        private GameObject _mainPanel;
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
        private TMP_Text _progressValueText;
        private TMP_Text _stepNumberText;
        private TMP_Text _stepTitleText;
        private TMP_Text _stepDescriptionText;
        private TMP_Text _stepGuideText;
        private TMP_Text _stepSuccessText;
        private TMP_Text _stepSafetyText;
        private TMP_Text _liquidStatusText;
        private TMP_Text _statusText;
        private TMP_Text _statusTitleText;
        private GameObject _statusPanel;
        private Image _progressFill;
        private TextMeshProUGUI _startButtonText;
        private TMP_InputField _questionInput;
        private TMP_Text _qaAnswerText;
        private TMP_Text _qaSourceText;
        private ScrollRect _qaAnswerScroll;
        private Button _askButton;
        private TMP_Text _voiceButtonText;
        private DangerWarningController _dangerController;
        private AIQuestionAnswering _qa;
        private VoiceRecognitionManager _voiceRecognition;
        private GameObject _dangerModal;
        private TMP_Text _dangerMessageText;
        private TMP_Text _dangerEquationText;
        private TMP_Text _dangerProceedButtonText;
        private DangerWarningEvent _shownDangerEvent;
        private GameObject _qaArea;
        private GameObject _qaToggle;
        private bool _qaExpanded;

        private Transform _experimentListRoot;
        private Transform _selectionListRoot;
        private Transform _stepListRoot;
        private Transform _actionPanel;
        private Button _inspectActionButton;
        private Button _stirActionButton;
        private Button _autoStepActionButton;
        private Button _safePourActionButton;
        private Button _dangerPourActionButton;
        private Button _demoActionButton;
        private Button _skipActionButton;
        private Button _modeActionButton;
        private TMP_Text _modeActionButtonText;
        private GameObject _selectionPanel;
        private Button _backToSelectionButton;
        private readonly List<GameObject> _experimentButtons = new List<GameObject>();
        private readonly List<int> _coreExperimentIndices = new List<int>();
        private readonly List<StepRow> _stepRows = new List<StepRow>();
        private bool _selectionVisible = true;
        private Camera _desktopCamera;
        private Vector3 _menuCameraPosition;
        private Quaternion _menuCameraRotation;
        private float _menuCameraFieldOfView = 60f;
        private bool _hasMenuCameraPose;
        private int _builtExperimentCount = -1;
        private int _lastActiveExperimentIndex = -1;
        private int _pendingExperimentIndex = -1;
        private float _nextRefreshTime;
        private bool _flowEventsSubscribed;
        private string _statusMessage = "";
        private bool _dangerEventsSubscribed;
        private bool _runtimeLogSubscribed;
        private string _pendingDesktopDangerAction;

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
            _desktopCamera = Camera.main;
            if (_desktopCamera != null)
            {
                _menuCameraPosition = _desktopCamera.transform.position;
                _menuCameraRotation = _desktopCamera.transform.rotation;
                _menuCameraFieldOfView = _desktopCamera.fieldOfView;
                _hasMenuCameraPose = true;
            }
            var mouseController = FindObjectOfType<DesktopMouseLabController>();
            // 选择面板不应锁死桌面观察机位；用户仍需用 WASD/右键检查实验台。
            if (mouseController != null) mouseController.SetCameraMotionLocked(false);

            EnsureDesktopEventSystem();
            BuildHud();
            OpenDefaultAcidDilution();
            SubscribeToFlowEvents();
            SubscribeToDangerEvents();
            SubscribeToQAEvents();
            SubscribeToVoiceEvents();
            SubscribeToRuntimeLogs();
            _selectionVisible = !_flow.IsExperimentActive;
            RefreshAll();
            ApplyPanelVisibility();
        }

        private void OnDestroy()
        {
            SetShowcaseCaptureMode(false);
            UnsubscribeFromFlowEvents();
            UnsubscribeFromDangerEvents();
            UnsubscribeFromQAEvents();
            UnsubscribeFromVoiceEvents();
            UnsubscribeFromRuntimeLogs();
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
                if (_captureStateApplied || (_mainPanel == null && _rootBackdrop == null))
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
            bool showExperimentHud = panelsVisible && !_selectionVisible;

            if (_mainPanel != null) _mainPanel.SetActive(showExperimentHud);
            if (_selectionPanel != null) _selectionPanel.SetActive(panelsVisible && _selectionVisible);
            if (_rootBackdrop != null)
            {
                Color backdrop = _rootBackdrop.color;
                backdrop.a = showExperimentHud ? _rootBackdropColor.a : 0f;
                _rootBackdrop.color = backdrop;
            }
            if (_collapseButton != null) _collapseButton.SetActive(showExperimentHud);
            if (_backToSelectionButton != null)
                _backToSelectionButton.gameObject.SetActive(showExperimentHud && (_flow == null || !_flow.IsExperimentActive));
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
            _qa.OnAnswerStatusChanged += HandleQAStatus;
        }

        private void UnsubscribeFromQAEvents()
        {
            if (_qa == null) return;
            _qa.OnAnswerReceived -= HandleQAAnswer;
            _qa.OnAnswerStatusChanged -= HandleQAStatus;
        }

        private void HandleQAAnswer(string answer)
        {
            if (_qaAnswerText != null) _qaAnswerText.text = answer;
            if (_qaAnswerScroll != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_qaAnswerScroll.content);
                _qaAnswerScroll.verticalNormalizedPosition = 1f;
            }
        }

        private void HandleQAStatus(string status)
        {
            if (_qaSourceText != null) _qaSourceText.text = status;
            if (_askButton != null) _askButton.interactable = _qa == null || !_qa.IsAsking;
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

        private void SubscribeToRuntimeLogs()
        {
            if (_runtimeLogSubscribed) return;
            Application.logMessageReceived += HandleRuntimeLog;
            _runtimeLogSubscribed = true;
        }

        private void UnsubscribeFromRuntimeLogs()
        {
            if (!_runtimeLogSubscribed) return;
            Application.logMessageReceived -= HandleRuntimeLog;
            _runtimeLogSubscribed = false;
        }

        /// <summary>
        /// Important runtime feedback used to be visible only in the Unity
        /// Console. Mirror the small set of learner-facing messages into the
        /// HUD while keeping the panel non-blocking and leaving effects/UI
        /// events untouched.
        /// </summary>
        private void HandleRuntimeLog(string condition, string stackTrace, LogType type)
        {
            string message = condition ?? string.Empty;
            if (string.IsNullOrWhiteSpace(message)) return;

            bool learnerFacing = message.IndexOf("[ChemVR]", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 message.IndexOf("[TTS]", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 message.IndexOf("[VoiceFeedbackTTS]", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 message.IndexOf("AutoPourDemo", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!learnerFacing) return;

            string display = message;
            if (message.IndexOf("Curl error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                message.IndexOf("后端不可用", StringComparison.OrdinalIgnoreCase) >= 0 ||
                message.IndexOf("Request timeout", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                display = "语音服务暂时不可用，已保留屏幕文字提示";
            }
            else
            {
                display = display.Replace("[ChemVR]", string.Empty)
                                 .Replace("[TTS]", string.Empty)
                                 .Replace("[VoiceFeedbackTTS]", string.Empty)
                                 .Trim();
                if (display.Length > 92) display = display.Substring(0, 92) + "…";
            }

            if (type == LogType.Error || type == LogType.Exception)
                display = "运行提示：" + display;
            ShowExternalMessage(display);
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

        private void HandleExperimentStarted(string experimentId)
        {
            _selectionVisible = false;
            _panelsCollapsedByUser = false;
            SnapToStation(experimentId);
            ApplyPanelVisibility();
            RefreshAll();
        }

        private void HandleStepStarted(int stepIndex)
        {
            ExperimentStepData step = _flow != null ? _flow.GetCurrentStepData() : null;
            SetStatus(step != null ? "步骤 " + (stepIndex + 1) + "：" + step.title : "步骤已切换");
            RefreshAll();
        }

        private void HandleStepCompleted(int stepIndex, float awarded)
        {
            SetStatus("\u6b65\u9aa4\u5b8c\u6210\uff0c\u5f97\u5206" + Mathf.RoundToInt(awarded).ToString() + " \u5206");
            RefreshAll();
        }

        private void HandleExperimentCompleted(string experimentId, float totalScore)
        {
            SetStatus("实验完成，得分" + Mathf.RoundToInt(totalScore).ToString());
            RefreshAll();
            ApplyPanelVisibility();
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

            var root = CreateRect("UiRoot", _canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _rootBackdrop = root.gameObject.AddComponent<Image>();
            _rootBackdropColor = new Color(0.03f, 0.06f, 0.10f, 0.35f);
            _rootBackdrop.color = _rootBackdropColor;
            _rootBackdrop.raycastTarget = false;

            // One selection page and one focused experiment page share this Canvas.
            _mainPanel = BuildSinglePanel(root).gameObject;
            if (_experimentListRoot != null) _experimentListRoot.gameObject.SetActive(false);
            BuildSelectionPanel(root);
            BuildHudToggleControls(root);
            BuildDangerModal(root);

            VRUIStyle.ApplyToRoot(_canvasGo.transform);
            // ApplyToRoot 会把全屏背景改成半透明 GlassPanel；选择界面需要干净、不透明的深色底，
            // 彻底遮挡 3D（含通风橱发光条），让卡片成为视觉焦点。
            ForceFullScreen(root);
            if (_selectionPanel != null)
            {
                ForceFullScreen(_selectionPanel.transform as RectTransform);
                var bgImg = _selectionPanel.GetComponent<Image>();
                bgImg.sprite = null;
                bgImg.type = Image.Type.Simple;
                bgImg.color = new Color(0.014f, 0.030f, 0.058f, 1f);
            }
            TMPFontSafety.ApplyToAllText();
            ApplyShowcaseCaptureMode();
            ApplyPanelVisibility();
        }

        private void BuildSelectionPanel(RectTransform root)
        {
            // 半透明背景：让 3D 实验室隐约可见，保持沉浸感（而非整屏不透明遮挡）
            _selectionPanel = CreatePanel("ExperimentSelectionPage", root, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Color(0.012f, 0.028f, 0.052f, 0.72f)).gameObject;
            var backdropImage = _selectionPanel.GetComponent<Image>();
            backdropImage.raycastTarget = true;
            backdropImage.sprite = null;
            backdropImage.type = Image.Type.Simple;

            // 顶部压暗渐变条（承托标题）
            var topShade = CreatePanel("TopShade", _selectionPanel.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -170f), new Vector2(0f, 0f),
                new Color(0f, 0f, 0f, 0.32f));
            topShade.GetComponent<Image>().sprite = null; topShade.GetComponent<Image>().type = Image.Type.Simple;

            CreateText("SelectionTitle", _selectionPanel.transform, "选择本次化学实验", 40,
                TextAlignmentOptions.Center, Color.white, new Vector2(0.08f, 1f), new Vector2(0.92f, 1f),
                new Vector2(0f, -40f), new Vector2(0f, -104f));
            var titleText = _selectionPanel.transform.Find("SelectionTitle").GetComponent<TMP_Text>();
            if (titleText != null) titleText.fontStyle = FontStyles.Bold;

            CreateText("SelectionSubtitle", _selectionPanel.transform, "选择后将切换到对应实验台固定视角", 20,
                TextAlignmentOptions.Center, VRUIStyle.SecondaryText, new Vector2(0.08f, 1f), new Vector2(0.92f, 1f),
                new Vector2(0f, -106f), new Vector2(0f, -142f));

            ExperimentDefinition[] experiments = _flow != null ? _flow.availableExperiments : null;
            var entranceGroups = new List<CanvasGroup>();
            var entranceRects = new List<RectTransform>();
            if (experiments != null)
            {
                const int columns = 4;
                const float cardWidth = 312f;
                const float cardHeight = 262f;
                const float gapX = 24f;
                const float gapY = 24f;
                float totalWidth = columns * cardWidth + (columns - 1) * gapX;
                float startX = -totalWidth / 2f + cardWidth / 2f;
                float startY = -182f;
                for (int i = 0; i < experiments.Length; i++)
                {
                    ExperimentDefinition experiment = experiments[i];
                    if (experiment == null) continue;
                    int index = i;
                    int row = i / columns;
                    int col = i % columns;
                    // 以顶部中心为锚，整体水平居中
                    Vector2 position = new Vector2(startX + col * (cardWidth + gapX),
                        startY - row * (cardHeight + gapY));
                    RectTransform card = BuildExperimentCard(_selectionPanel.transform, position,
                        new Vector2(cardWidth, cardHeight), experiment, () => ChooseExperiment(index));
                    var cg = card.GetComponent<CanvasGroup>();
                    entranceGroups.Add(cg);
                    entranceRects.Add(card);
                }
            }

            // 底部提示
            CreateText("SelectionHint", _selectionPanel.transform, "选中实验后，可点击桌边导师开始或选择逐步带做", 17,
                TextAlignmentOptions.Center, VRUIStyle.MutedText, new Vector2(0.05f, 0f), new Vector2(0.95f, 0f),
                new Vector2(0f, 24f), new Vector2(0f, 56f));

            StartCoroutine(PlayCardEntrance(entranceGroups, entranceRects));
        }

        /// <summary>
        /// 构建一张分层实验卡片，使用 VerticalLayoutGroup 自动堆叠内容（健壮、不错位）。
        /// </summary>
        private RectTransform BuildExperimentCard(Transform parent, Vector2 position, Vector2 size,
            ExperimentDefinition experiment, Action onClick)
        {
            Color accent = GetExperimentAccent(experiment);
            bool highRisk = IsHighRisk(experiment);

            var go = new GameObject("ExperimentCard_" + experiment.id, typeof(RectTransform), typeof(Image),
                typeof(Button), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            var bg = go.GetComponent<Image>();
            bg.sprite = VRUIStyle.RoundedRect;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = true;
            bg.color = new Color(0.05f, 0.10f, 0.17f, 0.98f);

            var button = go.GetComponent<Button>();
            button.targetGraphic = bg;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.85f, 0.92f, 1f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.12f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            // 左侧彩色等级条（卡片直接子对象，不进入布局 Content）
            var stripGo = new GameObject("AccentStrip", typeof(RectTransform), typeof(Image));
            stripGo.transform.SetParent(go.transform, false);
            var stripRect = stripGo.GetComponent<RectTransform>();
            stripRect.anchorMin = Vector2.zero; stripRect.anchorMax = new Vector2(0, 1);
            stripRect.offsetMin = new Vector2(0, 12); stripRect.offsetMax = new Vector2(6, -12);
            var stripImg = stripGo.GetComponent<Image>();
            stripImg.sprite = null; stripImg.type = Image.Type.Simple;
            stripImg.raycastTarget = false; stripImg.color = accent;

            // Content 容器（承载布局，隔离装饰对象）
            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(go.transform, false);
            var contentRect = contentGo.GetComponent<RectTransform>();
            contentRect.anchorMin = Vector2.zero; contentRect.anchorMax = Vector2.one;
            contentRect.offsetMin = new Vector2(8, 6); contentRect.offsetMax = new Vector2(-8, -6);

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 10, 10, 10);
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // ① 标题行（水平：标题 + 弹性 + 高危角标）
            var headerGo = new GameObject("HeaderRow", typeof(RectTransform));
            headerGo.transform.SetParent(contentGo.transform, false);
            var headerHlg = headerGo.AddComponent<HorizontalLayoutGroup>();
            headerHlg.spacing = 8; headerHlg.childAlignment = TextAnchor.MiddleLeft;
            headerHlg.childControlWidth = true; headerHlg.childControlHeight = true;
            headerHlg.childForceExpandWidth = false; headerHlg.childForceExpandHeight = false;
            headerGo.AddComponent<LayoutElement>().preferredHeight = 34;

            var heading = CreateText("CardHeading", headerGo.transform, experiment.displayName, 22f,
                TextAlignmentOptions.MidlineLeft, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            heading.fontStyle = FontStyles.Bold;
            var headingLE = heading.gameObject.AddComponent<LayoutElement>();
            headingLE.flexibleWidth = 1; headingLE.preferredHeight = 32;

            if (highRisk)
            {
                var badgeGo = new GameObject("RiskBadge", typeof(RectTransform), typeof(Image));
                badgeGo.transform.SetParent(headerGo.transform, false);
                var badgeImg = badgeGo.GetComponent<Image>();
                badgeImg.sprite = VRUIStyle.RoundedRect; badgeImg.type = Image.Type.Sliced;
                badgeImg.raycastTarget = false; badgeImg.color = new Color(accent.r, accent.g, accent.b, 0.2f);
                var badgeLE = badgeGo.AddComponent<LayoutElement>();
                badgeLE.preferredWidth = 58; badgeLE.preferredHeight = 28;
                var badgeText = CreateText("RiskBadgeText", badgeGo.transform, "高危", 15f,
                    TextAlignmentOptions.Center, accent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                badgeText.fontStyle = FontStyles.Bold;
            }

            // ② 标签行
            Color metaColor = highRisk ? accent : VRUIStyle.SecondaryText;
            string meta = experiment.category + "  ·  " + experiment.difficulty + "  ·  " + experiment.estimatedMinutes + "分钟";
            var metaText = CreateText("CardMetaLine", contentGo.transform, meta, 15f,
                TextAlignmentOptions.MidlineLeft, metaColor, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            metaText.gameObject.AddComponent<LayoutElement>().preferredHeight = 24;

            // ③ 分隔线
            var divGo = new GameObject("Divider", typeof(RectTransform), typeof(Image));
            divGo.transform.SetParent(contentGo.transform, false);
            var divImg = divGo.GetComponent<Image>();
            divImg.sprite = null; divImg.type = Image.Type.Simple;
            divImg.raycastTarget = false; divImg.color = new Color(1f, 1f, 1f, 0.13f);
            divGo.AddComponent<LayoutElement>().preferredHeight = 1;

            // ④ 描述（占满剩余高度）
            var desc = CreateText("CardDesc", contentGo.transform, experiment.description, 15f,
                TextAlignmentOptions.TopLeft, VRUIStyle.SecondaryText,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            desc.enableWordWrapping = true;
            desc.overflowMode = TextOverflowModes.Ellipsis;
            var descLE = desc.gameObject.AddComponent<LayoutElement>();
            descLE.flexibleHeight = 1; descLE.preferredHeight = 90;

            var trigger = go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(e => rect.localScale = new Vector3(1.04f, 1.04f, 1f));
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(e => rect.localScale = Vector3.one);
            trigger.triggers.Add(enter);
            trigger.triggers.Add(exit);

            return rect;
        }

        private static bool IsHighRisk(ExperimentDefinition experiment)
        {
            if (experiment == null) return false;
            string d = experiment.difficulty ?? "";
            string c = experiment.category ?? "";
            return d.Contains("高危") || c.Contains("有毒") || c.Contains("活泼金属");
        }

        private static Color GetExperimentAccent(ExperimentDefinition experiment)
        {
            if (experiment != null)
            {
                Color tc = experiment.themeColor;
                if (tc != Color.white && tc.maxColorComponent > 0.01f && (tc.r + tc.g + tc.b) > 0.05f)
                {
                    return tc;
                }
                if (IsHighRisk(experiment)) return VRUIStyle.DangerBright;
                if ((experiment.difficulty ?? "").Contains("简单")) return VRUIStyle.Success;
            }
            return VRUIStyle.Accent;
        }

        /// <summary>卡片依次淡入的入场动画。</summary>
        private IEnumerator PlayCardEntrance(List<CanvasGroup> groups, List<RectTransform> rects)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                groups[i].alpha = 0f;
                rects[i].localScale = Vector3.one * 0.94f;
            }
            for (int i = 0; i < groups.Count; i++)
            {
                StartCoroutine(AnimateOneCard(groups[i], rects[i]));
                yield return new WaitForSecondsRealtime(0.05f);
            }
        }

        private IEnumerator AnimateOneCard(CanvasGroup cg, RectTransform rect)
        {
            float duration = 0.26f;
            float t = 0f;
            Vector3 startScale = Vector3.one * 0.94f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                cg.alpha = ease;
                rect.localScale = Vector3.Lerp(startScale, Vector3.one, ease);
                yield return null;
            }
            cg.alpha = 1f;
            rect.localScale = Vector3.one;
        }

        private RectTransform BuildSinglePanel(RectTransform root)
        {
            var panel = CreatePanel("MainPanel", root,
                new Vector2(0.74f, 0.03f), new Vector2(0.99f, 0.97f),
                Vector2.zero, Vector2.zero, new Color(0.05f, 0.09f, 0.15f, 0.97f));

            // ① 顶部：实验标题 + 得分
            _titleText = CreateText("ExperimentTitle", panel, "\u672a\u9009\u62e9\u5b9e\u9a8c", 30, TextAlignmentOptions.TopLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -14f), new Vector2(-150f, 44f));

            _scoreValueText = CreateText("ScoreValue", panel, "0", 36, TextAlignmentOptions.TopRight, VRUIStyle.AccentBright,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -12f), new Vector2(-18f, 50f));

            _subtitleText = CreateText("ExperimentSubtitle", panel, "\u8bf7\u5728\u4e0b\u65b9\u9009\u62e9\u5b9e\u9a8c", 16, TextAlignmentOptions.TopLeft, VRUIStyle.MutedText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -52f), new Vector2(-18f, 24f));

            // ② 实验选择（四列两行，给八个实验留出稳定空间）
            _experimentListRoot = CreateRect("ExperimentList", panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -84f), new Vector2(-14f, -164f));

            // ③ 步骤进度条
            var progressBackground = CreatePanel("ProgressBackground", panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -178f), new Vector2(-18f, -154f), new Color(0.09f, 0.16f, 0.25f, 1f));
            _progressFill = CreateImage("ProgressFill", progressBackground.transform, VRUIStyle.AccentBright);
            SetRect(_progressFill.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;
            _progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _progressFill.raycastTarget = false;

            _progressValueText = CreateText("ProgressValue", progressBackground.transform, "0%", 16, TextAlignmentOptions.Center, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // ④ 当前步骤卡
            _stepNumberText = CreateText("StepNumber", panel, "\u6b65\u9aa4", 18, TextAlignmentOptions.TopLeft, VRUIStyle.WarningText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -210f), new Vector2(-18f, 26f));

            _stepTitleText = CreateText("StepTitle", panel, "\u8bf7\u9009\u62e9\u5b9e\u9a8c", 26, TextAlignmentOptions.TopLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -240f), new Vector2(-18f, 44f));

            _stepDescriptionText = CreateText("StepDescription", panel, "\u5b9e\u9a8c\u6b65\u9aa4\u8bf4\u660e\u4f1a\u663e\u793a\u5728\u8fd9\u91cc", 17, TextAlignmentOptions.TopLeft, VRUIStyle.SecondaryText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -284f), new Vector2(-18f, 42f));

            _stepGuideText = CreateText("StepGuide", panel, "\u64cd\u4f5c\u6307\u5bfc", 16, TextAlignmentOptions.TopLeft, VRUIStyle.SecondaryText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -326f), new Vector2(-18f, 52f));

            _stepSafetyText = CreateText("StepSafety", panel, "\u5b89\u5168\u63d0\u793a", 16, TextAlignmentOptions.TopLeft, VRUIStyle.WarningText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -380f), new Vector2(-18f, 44f));

            _stepSuccessText = CreateText("StepSuccess", panel, "\u5b8c\u6210\u6807\u51c6", 15, TextAlignmentOptions.TopLeft, VRUIStyle.MutedText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -430f), new Vector2(-18f, 26f));

            // ⑤ 步骤列表（紧凑）
            CreateText("StepsTitle", panel, "\u5b9e\u9a8c\u6b65\u9aa4", 18, TextAlignmentOptions.TopLeft, VRUIStyle.SecondaryText,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -462f), new Vector2(-18f, 28f));
            _stepListRoot = CreateListRoot(panel, "StepList", new Vector2(16f, -494f), 350f, 180f);

            _liquidStatusText = null;

            // ⑥ 底部操作排：通用步骤操作与酸稀释安全演示
            BuildActionPanel(panel);

            // ⑦ AI 助手（可折叠）
            BuildQuestionPanel(panel);

            _statusPanel = CreatePanel("StatusPanel", panel,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(14f, 202f), new Vector2(-14f, 256f),
                new Color(0.07f, 0.13f, 0.20f, 0.98f)).gameObject;
            Image statusBackground = _statusPanel.GetComponent<Image>();
            if (statusBackground != null) statusBackground.raycastTarget = false;
            CanvasGroup statusGroup = _statusPanel.AddComponent<CanvasGroup>();
            statusGroup.interactable = false;
            statusGroup.blocksRaycasts = false;

            _statusTitleText = CreateText("StatusTitle", _statusPanel.transform, "实验反馈", 13,
                TextAlignmentOptions.MidlineLeft, VRUIStyle.AccentBright,
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(10f, 0f), new Vector2(88f, 0f));
            _statusText = CreateText("StatusMessage", _statusPanel.transform, "就绪｜左键抓取，滚轮调整距离，R倾倒，F复位，右键观察", 13,
                TextAlignmentOptions.MidlineLeft, VRUIStyle.SecondaryText,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(94f, 3f), new Vector2(-10f, -3f));
            _statusText.enableWordWrapping = true;
            _statusText.maxVisibleLines = 2;
            _statusText.overflowMode = TextOverflowModes.Truncate;

            return panel;
        }

        private void BuildActionPanel(RectTransform panel)
        {
            _actionPanel = CreateRect("ActionPanel", panel, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 16f), new Vector2(-14f, 186f));

            // 四列三行：流程控制、真实操作提示和学习模式都集中在桌面 HUD。
            var hintButton = CreateButton("HintButton", _actionPanel, "提示",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 134f), new Vector2(72f, 36f), OnHintClicked);
            var startButton = CreateButton("StartButton", _actionPanel, "开始实验",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(78f, 134f), new Vector2(88f, 36f), OnStartClicked);
            var restartButton = CreateButton("RestartButton", _actionPanel, "重置实验",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(172f, 134f), new Vector2(82f, 36f), OnRestartClicked);
            _demoActionButton = CreateButton("DemoButton", _actionPanel, "自动演示",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(258f, 134f), new Vector2(94f, 36f), OnDemoClicked);
            var explainButton = CreateButton("ExplainButton", _actionPanel, "讲解步骤",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 94f), new Vector2(82f, 36f), OnExplainCurrentStepClicked);
            _inspectActionButton = CreateButton("InspectButton", _actionPanel, "确认检查",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(88f, 94f), new Vector2(88f, 36f), OnInspectClicked);
            _stirActionButton = CreateButton("StirButton", _actionPanel, "搅拌",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(182f, 94f), new Vector2(68f, 36f), OnStirClicked);
            _skipActionButton = CreateButton("SkipButton", _actionPanel, "跳过步骤",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(256f, 94f), new Vector2(96f, 36f), OnSkipClicked);
            _autoStepActionButton = CreateButton("AutoStepButton", _actionPanel, "执行当前步",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 54f), new Vector2(96f, 36f), OnAutoStepClicked);
            _modeActionButton = CreateButton("ModeButton", _actionPanel, "模式：引导",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(100f, 54f), new Vector2(96f, 36f), OnModeClicked);
            _safePourActionButton = CreateButton("SafePourButton", _actionPanel, "安全倒液",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(200f, 54f), new Vector2(84f, 36f), OnSafePourClicked);
            _dangerPourActionButton = CreateButton("DangerPourButton", _actionPanel, "危险演示",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(288f, 54f), new Vector2(84f, 36f), OnDangerPourClicked);

            _startButtonText = startButton.GetComponentInChildren<TextMeshProUGUI>();
            _modeActionButtonText = _modeActionButton.GetComponentInChildren<TMP_Text>();
            VRUIStyle.ApplyToButton(hintButton);
            VRUIStyle.ApplyToButton(startButton);
            VRUIStyle.ApplyToButton(restartButton);
            VRUIStyle.ApplyToButton(_demoActionButton);
            VRUIStyle.ApplyToButton(explainButton);
            VRUIStyle.ApplyToButton(_inspectActionButton);
            VRUIStyle.ApplyToButton(_stirActionButton);
            VRUIStyle.ApplyToButton(_skipActionButton);
            VRUIStyle.ApplyToButton(_autoStepActionButton);
            VRUIStyle.ApplyToButton(_modeActionButton);
            VRUIStyle.ApplyToButton(_safePourActionButton);
            VRUIStyle.ApplyToButton(_dangerPourActionButton);

            Button[] compactButtons =
            {
                hintButton, startButton, restartButton, _demoActionButton, explainButton,
                _inspectActionButton, _stirActionButton, _skipActionButton,
                _autoStepActionButton, _modeActionButton, _safePourActionButton, _dangerPourActionButton
            };
            for (int i = 0; i < compactButtons.Length; i++)
            {
                TMP_Text text = compactButtons[i] != null ? compactButtons[i].GetComponentInChildren<TMP_Text>() : null;
                if (text != null) text.fontSize = 13f;
            }
            RefreshActionButtons();
        }

        private void OnDemoClicked()
        {
            if (ChemVRDemoDirector.Instance == null) return;
            if (_flow != null && _flow.CurrentExperiment != null &&
                !string.Equals(_flow.CurrentExperiment.id, "exp_acid_dilution", StringComparison.Ordinal))
            {
                SetStatus("自动演示当前用于浓硫酸稀释；其他实验请使用“讲解步骤”和“执行当前步”");
                return;
            }
            if (ChemVRDemoDirector.Instance.IsDemoActive)
            {
                ChemVRDemoDirector.Instance.StopDemo();
                SetStatus("已退出自动演示，恢复自由视角");
            }
            else
            {
                ChemVRDemoDirector.Instance.StartDemo();
                SetStatus("自动演示进行中：固定机位，正在按步骤执行实验...");
            }
            RefreshAll();
        }

        private void BuildQuestionPanel(RectTransform panel)
        {
            // 折叠标题栏（默认收起，点击展开问答区）
            _qaToggle = CreateButton("QAToggle", panel, "AI 实验助手  ▾",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 264f), new Vector2(-28f, 48f), ToggleQa).gameObject;
            VRUIStyle.ApplyToButton(_qaToggle.GetComponent<Button>());

            _qaArea = CreatePanel("QAArea", panel,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(14f, 312f), new Vector2(-14f, 96f),
                new Color(0.06f, 0.12f, 0.20f, 0.96f)).gameObject;

            _questionInput = CreateTextInput("QuestionInput", _qaArea.transform, "\u8f93\u5165\u95ee\u9898...",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -78f), new Vector2(-12f, -36f));

            var askButton = CreateButton("AskButton", _qaArea.transform, "\u63d0\u95ee",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -86f), new Vector2(150f, 36f), OnAskQuestion);
            var voiceButton = CreateButton("VoiceButton", _qaArea.transform, "\u8bed\u97f3",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(176f, -86f), new Vector2(110f, 36f), OnVoiceQuestion);
            VRUIStyle.ApplyToButton(askButton);
            _askButton = askButton;
            VRUIStyle.ApplyToButton(voiceButton);
            _voiceButtonText = voiceButton.GetComponentInChildren<TMP_Text>();

            _qaSourceText = CreateText("QAAnswerSource", _qaArea.transform, "", 13, TextAlignmentOptions.MidlineLeft,
                VRUIStyle.AccentBright, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(12f, -153f), new Vector2(-12f, -125f));
            _qaSourceText.overflowMode = TextOverflowModes.Ellipsis;
            _qaSourceText.enableWordWrapping = false;

            var viewport = CreateRect("QAAnswerViewport", _qaArea.transform, Vector2.zero, Vector2.one,
                new Vector2(12f, 12f), new Vector2(-12f, -155f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var hitArea = viewport.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            _qaAnswerScroll = viewport.gameObject.AddComponent<ScrollRect>();
            _qaAnswerScroll.viewport = viewport;
            _qaAnswerScroll.horizontal = false;
            _qaAnswerScroll.movementType = ScrollRect.MovementType.Clamped;
            _qaAnswerScroll.scrollSensitivity = 20f;
            _qaAnswerText = CreateText("QAAnswer", viewport, "", 15,
                TextAlignmentOptions.TopLeft, VRUIStyle.SecondaryText, new Vector2(0f, 1f),
                Vector2.one, new Vector2(0f, -24f), Vector2.zero);
            _qaAnswerText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _qaAnswerText.richText = false;
            _qaAnswerText.enableWordWrapping = true;
            _qaAnswerText.overflowMode = TextOverflowModes.Overflow;
            var fitter = _qaAnswerText.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _qaAnswerScroll.content = _qaAnswerText.rectTransform;

            _qaArea.SetActive(false);
        }

        private void ToggleQa()
        {
            _qaExpanded = !_qaExpanded;
            if (_qaArea != null) _qaArea.SetActive(_qaExpanded);
            if (_qaToggle != null)
            {
                var label = _qaToggle.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = _qaExpanded ? "AI 实验助手  ▴" : "AI 实验助手  ▾";
            }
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
            _backToSelectionButton = CreateButton("BackToSelectionButton", root, "实验列表",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -8f), new Vector2(150f, 40f), BackToSelection);
            VRUIStyle.ApplyToButton(_backToSelectionButton);
            _backToSelectionButton.gameObject.SetActive(false);

            var collapse = CreateButton("HudCollapseButton", root, "收起面板",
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
            if (_dangerModal != null)
            {
                _dangerModal.SetActive(true);
                _dangerModal.transform.SetAsLastSibling();
            }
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

            if (dangerEvent != null && dangerEvent.studentConfirmedProceed &&
                !string.IsNullOrEmpty(_pendingDesktopDangerAction))
            {
                string action = _pendingDesktopDangerAction;
                _pendingDesktopDangerAction = null;
                if (action == "pick")
                {
                    _flow?.CheckAction("pick", null, null);
                    SetStatus("已确认风险，完成金属钠投入步骤");
                    RefreshAll();
                }
                else if (action == "water_trough")
                {
                    SetStatus("已确认风险，开始观察金属钠与水的反应");
                    RefreshAll();
                }
            }
            else if (dangerEvent != null && dangerEvent.studentCancelled)
            {
                _pendingDesktopDangerAction = null;
                SetStatus("已取消危险操作，实验流程保持安全");
            }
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
            if (_qa == null) _qa = ServiceLocator.Get<AIQuestionAnswering>();
            if (_qa == null) _qa = FindObjectOfType<AIQuestionAnswering>();
            if (_qa == null || _qa.IsAsking) return;
            if (_questionInput != null) _questionInput.text = "";
            if (_qaAnswerText != null) _qaAnswerText.text = "";
            _qa.AskQuestion(question);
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

            // 桌面演示需要覆盖完整的实验目录。保持数组原顺序，
            // 这样实验卡片、工位导航和评分记录使用同一索引。
            for (int e = 0; e < _flow.availableExperiments.Length; e++)
            {
                if (_flow.availableExperiments[e] != null)
                    _coreExperimentIndices.Add(e);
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

                const int columns = 4;
                const float buttonWidth = 88f;
                const float buttonHeight = 36f;
                const float gap = 4f;
                for (int i = 0; i < count; i++)
                {
                    int index = _coreExperimentIndices[i];
                    ExperimentDefinition experiment = _flow.availableExperiments[index];
                    int row = i / columns;
                    int column = i % columns;
                    Button button = CreateButton("ExperimentButton" + i, _experimentListRoot, experiment.displayName,
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(column * (buttonWidth + gap), -row * (buttonHeight + gap)),
                        new Vector2(buttonWidth, buttonHeight), () => SelectExperiment(index));
                    var label = button.GetComponentInChildren<TMP_Text>();
                    if (label != null)
                    {
                        label.fontSize = 11;
                        label.enableWordWrapping = true;
                        label.maxVisibleLines = 2;
                    }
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
                GameObject rowGo = new GameObject("StepRow" + index, typeof(RectTransform), typeof(Image), typeof(Button));
                rowGo.transform.SetParent(_stepListRoot, false);
                SetRect(rowGo.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -index * 44f), new Vector2(348f, 40f));

                var rowImage = rowGo.GetComponent<Image>();
                rowImage.sprite = VRUIStyle.RoundedRect;
                rowImage.type = Image.Type.Sliced;
                rowImage.raycastTarget = true;

                var rowButton = rowGo.GetComponent<Button>();
                rowButton.targetGraphic = rowImage;
                rowButton.transition = Selectable.Transition.None;
                rowButton.navigation = new Navigation { mode = Navigation.Mode.None };
                rowButton.onClick.AddListener(() => OnStepRowClicked(index));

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

        private void OnStepRowClicked(int stepIndex)
        {
            if (_flow == null || _flow.ActiveSteps == null ||
                stepIndex < 0 || stepIndex >= _flow.ActiveSteps.Count)
                return;

            if (!_flow.IsExperimentActive)
            {
                SetStatus("请先点击开始实验");
                return;
            }

            ExperimentStepData step = _flow.ActiveSteps[stepIndex];
            if (stepIndex != _flow.CurrentStepIndex)
            {
                SetStatus(stepIndex < _flow.CurrentStepIndex
                    ? "该步骤已完成，当前不能回看操作流程"
                    : "请先完成当前步骤，实验流程不会跳步");
                return;
            }

            if (step == null) return;
            string guide = string.IsNullOrWhiteSpace(step.detailedGuide)
                ? step.description
                : step.detailedGuide;
            ExplainStep(step, guide);
        }

        private void OnExplainCurrentStepClicked()
        {
            if (!EnsureExperimentActive()) return;
            ExperimentStepData step = _flow.GetCurrentStepData();
            if (step == null) return;
            ExplainStep(step, string.IsNullOrWhiteSpace(step.detailedGuide) ? step.description : step.detailedGuide);
        }

        private void ExplainStep(ExperimentStepData step, string guide)
        {
            if (step == null) return;
            SetStatus("正在讲解当前步骤：" + step.title);

            if (_flow != null && _flow.CurrentExperiment != null &&
                _flow.CurrentExperiment.id == "exp_acid_dilution")
            {
                ChemVRAcidDilutionMentor3D mentor = FindObjectOfType<ChemVRAcidDilutionMentor3D>();
                if (mentor != null)
                {
                    mentor.ExplainCurrentStep();
                    return;
                }
            }

            // 其他实验没有绑定专属导师时，仍把完整讲解留在桌面 HUD，
            // 避免用户只能在 Console 里看到步骤内容。
            ShowExternalMessage(step.title + "：" + guide);
            Debug.Log("[Desktop HUD] 当前步骤：" + step.title + "。" + guide, this);
        }

        private void RefreshRightPanel()
        {
            if (_flow == null) return;
            RefreshActionButtons();

            if (_scoreValueText != null) _scoreValueText.text = Mathf.RoundToInt(_flow.TotalScore).ToString();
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

        private void RefreshActionButtons()
        {
            ExperimentStepData step = _flow != null && _flow.IsExperimentActive
                ? _flow.GetCurrentStepData()
                : null;
            string action = step != null ? step.requiredAction : string.Empty;
            bool isAcidDilution = _flow != null && _flow.CurrentExperiment != null &&
                string.Equals(_flow.CurrentExperiment.id, "exp_acid_dilution", StringComparison.Ordinal);

            if (_inspectActionButton != null) _inspectActionButton.interactable = step != null && action == "inspect";
            if (_stirActionButton != null) _stirActionButton.interactable = step != null && action == "stir";
            if (_autoStepActionButton != null) _autoStepActionButton.interactable = step != null;
            if (_skipActionButton != null)
                _skipActionButton.interactable = step != null && _flow.CurrentLearningMode != LearningMode.Guided;
            if (_modeActionButton != null)
                _modeActionButton.interactable = _flow != null;
            if (_modeActionButtonText != null)
                _modeActionButtonText.text = "模式：" + GetLearningModeName(_flow != null ? _flow.CurrentLearningMode : LearningMode.Guided);
            if (_demoActionButton != null)
            {
                _demoActionButton.interactable = isAcidDilution && _flow != null && _flow.IsExperimentActive;
            }
            if (_safePourActionButton != null) _safePourActionButton.gameObject.SetActive(isAcidDilution);
            if (_dangerPourActionButton != null) _dangerPourActionButton.gameObject.SetActive(isAcidDilution);
            if (_safePourActionButton != null)
                _safePourActionButton.interactable = step != null && action == "pour" && isAcidDilution &&
                    step.requiredLiquidA == LiquidType.ConcentratedSulfuricAcid &&
                    step.requiredLiquidB == LiquidType.Water;
            if (_dangerPourActionButton != null)
                _dangerPourActionButton.interactable = step != null && action == "pour" && isAcidDilution &&
                    step.requiredLiquidA == LiquidType.ConcentratedSulfuricAcid &&
                    step.requiredLiquidB == LiquidType.Water;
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
            ExperimentFlowController flow = FindObjectOfType<ExperimentFlowController>();
            string experimentId = flow != null && flow.CurrentExperiment != null
                ? flow.CurrentExperiment.id
                : string.Empty;
            ChemistryLab.Stations.ChemVRStationRef station = string.IsNullOrEmpty(experimentId)
                ? null
                : ChemistryLab.Stations.ChemVRStationRef.FindStation(experimentId);
            if (station != null)
            {
                LiquidContainer[] stationContainers = station.GetComponentsInChildren<LiquidContainer>(true);
                for (int i = 0; i < stationContainers.Length; i++)
                {
                    LiquidContainer candidate = stationContainers[i];
                    if (candidate != null && candidate.type == type &&
                        candidate.gameObject.activeInHierarchy && candidate.volume > 0.01f)
                        return candidate;
                }
            }

            LiquidContainer[] containers = FindObjectsOfType<LiquidContainer>(true);
            LiquidContainer activeFallback = null;
            for (int i = 0; i < containers.Length; i++)
            {
                LiquidContainer candidate = containers[i];
                if (candidate == null || candidate.type != type) continue;
                if (candidate.gameObject.activeInHierarchy && candidate.volume > 0.01f)
                    return candidate;
                if (activeFallback == null && candidate.gameObject.activeInHierarchy)
                    activeFallback = candidate;
            }
            return activeFallback;
        }

        #endregion

        #region Actions

        private void ChooseExperiment(int index)
        {
            if (_flow == null || _flow.availableExperiments == null || index < 0 || index >= _flow.availableExperiments.Length) return;
            if (_flow.IsExperimentActive) return;

            _pendingExperimentIndex = index;
            _selectionVisible = false;
            _panelsCollapsedByUser = false;
            ExperimentDefinition experiment = _flow.availableExperiments[index];
            FindObjectOfType<ChemVRExperimentStage>()?.SetSelectedExperiment(experiment.id);
            SnapToStation(experiment.id);
            ApplyPanelVisibility();
            RefreshAll();
        }

        private void BackToSelection()
        {
            if (_flow != null && _flow.IsExperimentActive)
            {
                SetStatus("请先完成当前实验，再返回实验列表");
                return;
            }

            _pendingExperimentIndex = -1;
            _selectionVisible = true;
            FindObjectOfType<ChemVRExperimentStage>()?.SetSelectedExperiment(string.Empty);
            if (_desktopCamera != null && _hasMenuCameraPose)
            {
                _desktopCamera.transform.SetPositionAndRotation(_menuCameraPosition, _menuCameraRotation);
                _desktopCamera.fieldOfView = _menuCameraFieldOfView;
            }
            ApplyPanelVisibility();
        }

        private void OpenDefaultAcidDilution()
        {
            if (_flow == null || _flow.IsExperimentActive || _flow.availableExperiments == null) return;

            for (int i = 0; i < _flow.availableExperiments.Length; i++)
            {
                ExperimentDefinition experiment = _flow.availableExperiments[i];
                if (experiment == null || !string.Equals(experiment.id, "exp_acid_dilution", StringComparison.OrdinalIgnoreCase))
                    continue;

                _pendingExperimentIndex = i;
                _selectionVisible = false;
                _panelsCollapsedByUser = false;
                FindObjectOfType<ChemVRExperimentStage>()?.SetSelectedExperiment(experiment.id);
                SnapToStation(experiment.id);
                return;
            }
        }

        private void SnapToStation(string experimentId)
        {
            if (_desktopCamera == null) _desktopCamera = Camera.main;
            if (_desktopCamera == null) return;
            ChemistryLab.Stations.ChemVRStationRef station = ChemistryLab.Stations.ChemVRStationRef.FindStation(experimentId);
            if (station == null || station.focusPoint == null) return;

            Vector3 focus = station.focusPoint.position;
            bool acidDilution = string.Equals(experimentId, "exp_acid_dilution", StringComparison.OrdinalIgnoreCase);
            Vector3 forward = station.transform.forward;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            Vector3 cameraPosition = focus + forward.normalized * (acidDilution ? 3.15f : 2.8f) +
                Vector3.up * (acidDilution ? 1.12f : 1.25f);
            _desktopCamera.transform.SetPositionAndRotation(cameraPosition,
                Quaternion.LookRotation(focus + Vector3.up * 0.12f - cameraPosition, Vector3.up));
            _desktopCamera.fieldOfView = acidDilution ? 52f : _menuCameraFieldOfView;
            // 吸附到站点只设置初始观察角度，随后恢复自由观察。
            FindObjectOfType<DesktopMouseLabController>()?.SetCameraMotionLocked(false);
        }

        private void SelectExperiment(int index)
        {
            if (_flow == null || _flow.availableExperiments == null || index < 0 || index >= _flow.availableExperiments.Length) return;
            if (_flow.IsExperimentActive)
            {
                SetStatus("当前实验进行中，请先完成或重置后再切换");
                return;
            }

            _pendingExperimentIndex = index;
            ExperimentDefinition experiment = _flow.availableExperiments[index];
            if (experiment != null)
            {
                FindObjectOfType<ChemVRExperimentStage>()?.SetSelectedExperiment(experiment.id);
                SnapToStation(experiment.id);
            }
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
            if (_flow == null || !_flow.IsExperimentActive)
            {
                SetStatus("请先开始实验");
                return;
            }

            int previousHintLevel = _flow.GetCurrentStepData()?.hintLevel ?? 0;
            _flow.RequestHint();
            int currentHintLevel = _flow.GetCurrentStepData()?.hintLevel ?? previousHintLevel;
            if (currentHintLevel > previousHintLevel)
                SetStatus("已显示当前步骤提示");
            else
                SetStatus("当前步骤已显示全部提示");
            RefreshAll();
        }

        private void OnSkipClicked()
        {
            if (!EnsureExperimentActive()) return;
            if (_flow.CurrentLearningMode == LearningMode.Guided)
            {
                SetStatus("当前为引导模式，不能跳过步骤；点击“模式”可切换");
                return;
            }

            _flow.SkipStep();
            SetStatus("已跳过当前步骤，该步骤不计分");
            RefreshAll();
        }

        private void OnModeClicked()
        {
            if (_flow == null) return;
            LearningMode next = _flow.CurrentLearningMode switch
            {
                LearningMode.Guided => LearningMode.SemiAutonomous,
                LearningMode.SemiAutonomous => LearningMode.FullyAutonomous,
                _ => LearningMode.Guided
            };
            _flow.SetLearningMode(next);
            SetStatus("已切换为" + GetLearningModeName(next) + "，请按当前步骤继续");
            RefreshAll();
        }

        private static string GetLearningModeName(LearningMode mode)
        {
            return mode switch
            {
                LearningMode.Guided => "引导模式",
                LearningMode.SemiAutonomous => "半自主模式",
                LearningMode.FullyAutonomous => "全自主模式",
                _ => "引导模式"
            };
        }

        private void OnInspectClicked()
        {
            if (!EnsureExperimentActive()) return;
            ExperimentStepData step = _flow.GetCurrentStepData();
            if (step == null || step.requiredAction != "inspect")
            {
                _flow.CheckAction("inspect", null, null);
                return;
            }
            _flow.CheckAction("inspect", null, null);
            SetStatus("\u5df2\u5c1d\u8bd5\u5b8c\u6210\u68c0\u67e5\u6b65\u9aa4");
            RefreshAll();
        }

        private void OnStirClicked()
        {
            if (!EnsureExperimentActive()) return;
            ExperimentStepData step = _flow.GetCurrentStepData();
            if (step == null || step.requiredAction != "stir")
            {
                _flow.CheckAction("stir", null, null);
                return;
            }

            LiquidContainer target = step.requiredLiquidB.HasValue
                ? FindContainerByType(step.requiredLiquidB.Value)
                : FindContainerByType(LiquidType.DiluteSulfuricAcid);
            StirringRod rod = FindCurrentStationComponent<StirringRod>();
            if (rod != null && rod.TryDesktopStir(target))
            {
                SetStatus("已完成桌面搅拌演示，正在刷新散热效果");
            }
            else if (target != null)
            {
                target.OnStir(1.1f);
                _flow.CheckAction("stir", null, target.type);
                SetStatus("已完成桌面搅拌演示");
            }
            else
            {
                SetStatus("未找到可搅拌液体，请先完成前一步倒液");
            }
            RefreshAll();
        }

        private void OnSafePourClicked()
        {
            if (!EnsureExperimentActive()) return;
            if (_flow.CurrentExperiment == null || _flow.CurrentExperiment.id != "exp_acid_dilution")
            {
                SetStatus("安全倒液演示仅用于浓硫酸稀释；其他实验请使用“自动完成”或鼠标操作");
                return;
            }
            ExperimentStepData step = _flow.GetCurrentStepData();
            if (step == null || step.requiredAction != "pour" ||
                !step.requiredLiquidA.HasValue || step.requiredLiquidA.Value != LiquidType.ConcentratedSulfuricAcid ||
                !step.requiredLiquidB.HasValue || step.requiredLiquidB.Value != LiquidType.Water)
            {
                SetStatus("请先完成检查和量取蒸馏水，再演示“酸入水”");
                return;
            }
            StartCoroutine(RunPourDemoRoutine(true));
        }

        private void OnDangerPourClicked()
        {
            if (!EnsureExperimentActive()) return;
            if (_flow.CurrentExperiment == null || _flow.CurrentExperiment.id != "exp_acid_dilution")
            {
                SetStatus("危险演示仅用于浓硫酸稀释，其他实验仍由原安全拦截控制");
                return;
            }
            ExperimentStepData step = _flow.GetCurrentStepData();
            if (step == null || step.requiredAction != "pour" ||
                !step.requiredLiquidA.HasValue || step.requiredLiquidA.Value != LiquidType.ConcentratedSulfuricAcid ||
                !step.requiredLiquidB.HasValue || step.requiredLiquidB.Value != LiquidType.Water)
            {
                SetStatus("请先完成检查和量取蒸馏水，再演示危险方向");
                return;
            }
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
                OnStirClicked();
            }
            else if (step.requiredAction == "pour")
            {
                LiquidType source = step.requiredLiquidA ?? LiquidType.Water;
                LiquidType target = ResolveDesktopTargetType(step);
                SetStatus("\u6b63\u5728\u81ea\u52a8\u5012\u6db2...");
                StartCoroutine(AutoPourStepRoutine(source, target, step));
            }
            else if (step.requiredAction == "openDoor")
            {
                ChlorineFumeHood hood = FindObjectOfType<ChlorineFumeHood>();
                if (hood != null)
                {
                    hood.ToggleDoor();
                    SetStatus("正在打开通风橱，等待门到位...");
                }
                else
                {
                    // Some authored desktop scenes contain the fume-hood
                    // geometry but not the optional interaction script. The
                    // safety step itself is still real, so complete only this
                    // non-dangerous preparation action and keep the later
                    // chlorine pour behind its existing warning gate.
                    _flow.CheckAction("openDoor", null, null);
                    SetStatus("桌面演示已开启通风橱，接下来可装入高锰酸钾");
                }
            }
            else if (step.requiredAction == "scoop")
            {
                Scoopable scoop = FindCurrentStationComponent<Scoopable>();
                if (scoop != null && scoop.TryDesktopTransfer())
                {
                    SetStatus("已完成桌面加固体演示，继续下一步");
                }
                else
                {
                    // Keep the step usable in scenes that only author the
                    // generator and reagent meshes. No liquid or danger state
                    // is altered by this fallback.
                    _flow.CheckAction("scoop", null, null);
                    SetStatus("桌面演示已完成高锰酸钾装填");
                }
            }
            else if (step.requiredAction == "pick")
            {
                if (step.isDangerous)
                {
                    TriggerDesktopSodiumDanger();
                }
                else
                {
                    SodiumBlock sodium = FindCurrentStationComponent<SodiumBlock>();
                    if (sodium != null)
                    {
                        sodium.DesktopPick();
                        SetStatus("已完成金属钠取用，下一步将先弹出危险确认");
                    }
                    else
                    {
                        _flow.CheckAction("pick", null, null);
                        SetStatus("桌面演示已完成金属钠取用");
                    }
                }
            }
            RefreshAll();
        }

        private void TriggerDesktopSodiumDanger()
        {
            if (_dangerController == null)
                SubscribeToDangerEvents();

            if (_dangerController == null)
            {
                SetStatus("危险确认组件未就绪，已阻止金属钠入水");
                return;
            }

            WaterTrough trough = FindCurrentStationComponent<WaterTrough>();
            if (trough != null && trough.RequestDesktopDrop())
            {
                _pendingDesktopDangerAction = "water_trough";
                SetStatus("已触发危险确认：确认后将播放钠与水反应");
                return;
            }

            _pendingDesktopDangerAction = "pick";
            _dangerController.TriggerDangerWarning(
                DangerLevel.Critical,
                "金属钠投入水中会剧烈放热并产生氢气。请确认防护罩已就位，并决定是否继续虚拟实验。",
                FindCurrentStationPosition(),
                "2Na + 2H2O → 2NaOH + H2↑ + 热量",
                "sodium_water");
            SetStatus("已触发危险确认：确认后才会投入金属钠");
        }

        private Vector3 FindCurrentStationPosition()
        {
            string experimentId = _flow != null && _flow.CurrentExperiment != null
                ? _flow.CurrentExperiment.id
                : string.Empty;
            ChemistryLab.Stations.ChemVRStationRef station = string.IsNullOrEmpty(experimentId)
                ? null
                : ChemistryLab.Stations.ChemVRStationRef.FindStation(experimentId);
            if (station != null && station.focusPoint != null)
                return station.focusPoint.position;
            return _desktopCamera != null ? _desktopCamera.transform.position : Vector3.zero;
        }

        private T FindCurrentStationComponent<T>() where T : Component
        {
            string experimentId = _flow != null && _flow.CurrentExperiment != null
                ? _flow.CurrentExperiment.id
                : string.Empty;
            ChemistryLab.Stations.ChemVRStationRef station = string.IsNullOrEmpty(experimentId)
                ? null
                : ChemistryLab.Stations.ChemVRStationRef.FindStation(experimentId);
            if (station != null)
            {
                T component = station.GetComponentInChildren<T>(true);
                if (component != null) return component;
            }
            return FindObjectOfType<T>();
        }

        private IEnumerator AutoPourStepRoutine(LiquidType source, LiquidType target, ExperimentStepData step)
        {
            bool success = false;
            bool finished = false;
            bool hasSource = FindContainerByType(source) != null;
            bool hasTarget = target == LiquidType.None || FindContainerByType(target) != null;

            if (!hasSource || !hasTarget)
            {
                SetStatus("当前工位未找到匹配的试剂或接收器，步骤未计分；请检查工位器材并手动操作");
                yield break;
            }

            yield return AutoPourDemo.PlayPourAndWait(source, target, result =>
            {
                success = result;
                finished = true;
            });
            if (!finished || !success)
            {
                SetStatus("倒液未完成，请检查器材方向或处理安全弹窗");
                RefreshAll();
                yield break;
            }

            SetStatus("\u81ea\u52a8倒液完成");
            RefreshAll();
        }

        private LiquidType ResolveDesktopTargetType(ExperimentStepData step)
        {
            if (step == null) return LiquidType.None;
            if (step.requiredLiquidB.HasValue && step.requiredLiquidB.Value != LiquidType.None)
                return step.requiredLiquidB.Value;

            // A few authored steps describe the receiver in prose rather than
            // in requiredLiquidB. Resolve only those known workflows so the
            // existing reaction, warning, and VFX paths still run.
            string experimentId = _flow != null && _flow.CurrentExperiment != null
                ? _flow.CurrentExperiment.id
                : string.Empty;
            if (experimentId == "exp_neutralization" &&
                step.requiredLiquidA == LiquidType.Phenolphthalein)
                return LiquidType.SodiumHydroxide;
            if (experimentId == "exp_chlorine_preparation" &&
                step.requiredLiquidA == LiquidType.HydrochloricAcid)
                return LiquidType.PotassiumPermanganate;

            return LiquidType.None;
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
            SetStatus("请先选择实验并点击“开始实验”");
            return false;
        }

        private IEnumerator RunPourDemoRoutine(bool acidIntoWater)
        {
            if (acidIntoWater)
            {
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
            if (_statusTitleText != null) _statusTitleText.text = "实验反馈";
        }

        public void ShowMentorStatus(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            _statusMessage = message.Trim();
            if (_statusTitleText != null) _statusTitleText.text = "小蓝导师";
            if (_statusText != null) _statusText.text = _statusMessage;
        }

        public void ShowExternalMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            SetStatus(message.Trim());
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

        /// <summary>强制 RectTransform 相对父级铺满全屏（抵消任何运行时对锚点/尺寸的篡改）。</summary>
        private static void ForceFullScreen(RectTransform rect)
        {
            if (rect == null) return;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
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
