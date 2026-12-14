using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ChemistryLab.AI;
using ChemistryLab.Core;

namespace ChemistryLab.UI
{
    /// <summary>
    /// VR 世界空间数字大屏（Data Wall）。
    /// 运行时自动在实验室后墙构建一块实时数据看板，把当前实验的步骤进度、
    /// 反应实时变量、AI 安全监控与统一事件时间线可视化为深色科技风大屏，
    /// 供学生与评委在 VR 内直接观看。危险事件触发时整屏红色脉冲。
    /// 依赖 ServiceLocator 中的 ExperimentFlowController / ExperimentMonitor /
    /// DangerWarningController / AIQuestionAnswering 与 ReactionVisualDirector
    /// 的静态遥测快照，不绑定任何场景预设，任何场景启动即可自动装配。
    /// </summary>
    public sealed class VRDataWall : MonoBehaviour
    {
        [Header("Placement")]
        [Tooltip("大屏在实验桌后方的偏移（相对交互实验桌中心）")]
        public Vector3 wallOffset = new Vector3(2.20f, 1.05f, 0.85f);
        [Tooltip("大屏面朝 -Z（面向学生/评委）")]
        public bool faceNegativeZ = true;
        [Tooltip("允许大屏跟随主相机轻微转动（演示模式更利于评委观看）")]
        public bool subtleLookAt = true;

        [Header("Appearance")]
        public Vector2 boardSize = new Vector2(3.5f, 1.95f);
        public Color panelColor = VRUIStyle.GlassPanel;
        public Color borderColor = VRUIStyle.Hairline;
        public Color accentColor = VRUIStyle.AccentBright;
        public Color dangerColor = VRUIStyle.DangerBright;
        public Color successColor = VRUIStyle.Success;
        [Range(0.1f, 2f)] public float dangerPulseSpeed = 1.4f;

        [Header("Data")]
        [Range(0.05f, 2f)] public float refreshInterval = 0.25f;
        [Range(2, 10)] public int timelineCapacity = 6;

        private Canvas _canvas;
        private RectTransform _board;
        private Image _boardImage;
        private Outline _boardOutline;
        private Vector3 _wallPosition = Vector3.zero;
        private float _nextRefresh;

        // Header
        private TMP_Text _headerTitle;
        private TMP_Text _headerMeta;
        private TMP_Text _headerRun;

        // Step panel
        private TMP_Text _stepTitle;
        private TMP_Text _stepIndex;
        private TMP_Text _stepScore;
        private Image _stepRingFill;
        private Image _stepBarFill;
        private TMP_Text _stepPercent;

        // Telemetry panel
        private readonly List<GaugeRow> _gauges = new List<GaugeRow>();
        private TMP_Text _activeOperation;
        private TMP_Text _reactionEquation;
        private TMP_Text _focusedObject;

        // AI panel
        private TMP_Text _aiStateTitle;
        private TMP_Text _aiStateDetail;
        private TMP_Text _aiLevel;
        private TMP_Text _aiDecision;
        private Image _aiPanelImage;
        private Transform _timelineRoot;

        private readonly Queue<TimelineEntry> _timeline = new Queue<TimelineEntry>();
        private float _dangerLevel;
        private bool _isCritical;
        private float _pulsePhase;
        private float _lastReactionEventTime;
        private CanvasGroup _canvasGroup;
        private VRWorldSpaceUI _worldUI;
        private float _displayedAlpha = 1f;

        private ExperimentFlowController _flow;
        private ExperimentMonitor _monitor;
        private DangerWarningController _danger;
        private AIQuestionAnswering _qa;
        private string _lastDecisionText = "";
        private float _lastDecisionTime = -999f;

        private struct GaugeRow
        {
            public string label;
            public Image fill;
            public TMP_Text value;
            public Color color;
        }

        private struct TimelineEntry
        {
            public string source;
            public string text;
            public Color color;
            public GameObject row;
        }

        private void Awake()
        {
            ServiceLocator.Register(this);
        }

        private void Start()
        {
            BuildWall();
            WireEvents();
            RefreshData(true);
        }

        private void OnDestroy()
        {
            UnwireEvents();
            ServiceLocator.Unregister<VRDataWall>();
        }

        private void Update()
        {
            if (_board == null) return;

            if (Time.unscaledTime - _nextRefresh >= refreshInterval)
            {
                _nextRefresh = Time.unscaledTime;
                RefreshData(false);
            }

            UpdateVisibility();
            PulseDanger();
        }

        /* ================= 装配 ================= */

        private void BuildWall()
        {
            if (_board != null) return;

            LocateAnchor();

            var go = new GameObject("ChemVR Data Wall", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            go.transform.position = _wallPosition;
            if (faceNegativeZ) go.transform.rotation = Quaternion.LookRotation(Vector3.back);

            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvasGroup = go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>();
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 12f;

            _board = go.GetComponent<RectTransform>();
            _board.sizeDelta = boardSize;
            _board.localScale = Vector3.one;

            // 主背景
            _boardImage = CreatePanel("WallBackground", _board, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, boardSize);
            _boardImage.color = panelColor;
            _boardImage.sprite = VRUIStyle.RoundedRect;
            _boardImage.type = Image.Type.Sliced;
            _boardImage.pixelsPerUnitMultiplier = 1f;
            _boardOutline = _boardImage.gameObject.GetComponent<Outline>() ?? _boardImage.gameObject.AddComponent<Outline>();
            _boardOutline.effectColor = borderColor;
            _boardOutline.effectDistance = new Vector2(2f, -2f);

            BuildHeader();
            AddTopLightBar();
            BuildStepPanel();
            BuildTelemetryPanel();
            BuildAiPanel();

            VRUIStyle.ApplyToRoot(_board);
            _board.gameObject.SetActive(true);
            Debug.Log("[VRDataWall] 数字大屏已构建于 " + _wallPosition);
        }

        private void LocateAnchor()
        {
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            Vector3 center = table != null ? table.transform.position : new Vector3(0f, 0.8f, 1.45f);
            _wallPosition = center + wallOffset;
        }

        private void BuildHeader()
        {
            RectTransform header = CreateRect("Header", _board, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(-40f, -26f), new Vector2(-(boardSize.x * 0.5f - 40f), 108f));
            header.offsetMin = new Vector2(40f, -(boardSize.y - 108f));
            header.offsetMax = new Vector2(-40f, -26f);

            var mark = CreateText("DataWallMark", header, 44f, new Vector2(30f, -26f), new Vector2(480f, 52f), TextAlignmentOptions.Left);
            mark.text = "ChemVR · 数字实验大屏";
            mark.color = accentColor;
            mark.fontStyle = FontStyles.Bold;
            AddGlow(mark.gameObject, new Color(0.1f, 0.72f, 0.82f, 0.5f));

            _headerTitle = CreateText("DataWallTitle", header, 52f, new Vector2(30f, -86f), new Vector2(1500f, 60f), TextAlignmentOptions.Left);
            _headerTitle.text = "等待选择实验";
            _headerTitle.color = VRUIStyle.PrimaryText;
            _headerTitle.fontStyle = FontStyles.Bold;

            _headerMeta = CreateText("DataWallMeta", header, 28f, new Vector2(30f, -150f), new Vector2(1500f, 40f), TextAlignmentOptions.Left);
            _headerMeta.text = "引导模式 · 学生 -- · 步骤 --/--";
            _headerMeta.color = VRUIStyle.MutedText;

            _headerRun = CreateText("DataWallRun", header, 24f, new Vector2(1640f, -60f), new Vector2(600f, 36f), TextAlignmentOptions.Right);
            _headerRun.text = "RUN --";
            _headerRun.color = VRUIStyle.SecondaryText;
        }

        private void BuildStepPanel()
        {
            RectTransform panel = CreatePanel("StepPanel", _board, new Vector2(0f, 0f), new Vector2(0.30f, 1f), new Vector2(0f, 0f), new Vector2(40f, 150f), new Vector2(-20f, -34f)).rectTransform;
            panel.anchorMin = new Vector2(0f, 0f);
            panel.anchorMax = new Vector2(0.30f, 1f);
            panel.offsetMin = new Vector2(40f, 150f);
            panel.offsetMax = new Vector2(-20f, -34f);

            var sectionTitle = CreateText("StepSectionTitle", panel, 30f, new Vector2(30f, -30f), new Vector2(600f, 42f), TextAlignmentOptions.Left);
            sectionTitle.text = "实验进度";
            sectionTitle.color = accentColor;
            sectionTitle.fontStyle = FontStyles.Bold;
            AddSectionBadge(sectionTitle, accentColor);

            // 环形进度（扇形）
            RectTransform ring = CreateRect("StepRing", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(120f, -170f), new Vector2(300f, 300f));
            var ringBack = ring.gameObject.AddComponent<Image>();
            ringBack.sprite = VRUIStyle.GetIcon(VRUIIconKind.Circle);
            ringBack.color = new Color(0.08f, 0.20f, 0.24f, 0.85f);

            var ringFillGo = new GameObject("StepRingFill", typeof(RectTransform), typeof(Image));
            ringFillGo.transform.SetParent(ring, false);
            var ringFillRect = ringFillGo.GetComponent<RectTransform>();
            ringFillRect.anchorMin = Vector2.zero; ringFillRect.anchorMax = Vector2.one;
            ringFillRect.offsetMin = Vector2.zero; ringFillRect.offsetMax = Vector2.zero;
            _stepRingFill = ringFillGo.GetComponent<Image>();
            _stepRingFill.sprite = VRUIStyle.GetIcon(VRUIIconKind.Circle);
            _stepRingFill.type = Image.Type.Filled;
            _stepRingFill.fillMethod = Image.FillMethod.Radial360;
            _stepRingFill.fillOrigin = 0;
            _stepRingFill.fillAmount = 0f;
            _stepRingFill.color = accentColor;

            _stepPercent = CreateText("StepPercent", ring, 64f, new Vector2(150f, -78f), new Vector2(300f, 76f), TextAlignmentOptions.Center);
            _stepPercent.text = "0%";
            _stepPercent.color = VRUIStyle.PrimaryText;
            _stepPercent.fontStyle = FontStyles.Bold;

            // 步骤标题与索引
            _stepTitle = CreateText("StepTitle", panel, 30f, new Vector2(30f, -520f), new Vector2(640f, 44f), TextAlignmentOptions.Left);
            _stepTitle.text = "准备开始";
            _stepTitle.color = VRUIStyle.PrimaryText;
            _stepTitle.fontStyle = FontStyles.Bold;

            _stepIndex = CreateText("StepIndex", panel, 26f, new Vector2(30f, -580f), new Vector2(640f, 38f), TextAlignmentOptions.Left);
            _stepIndex.text = "步骤 -- / --";
            _stepIndex.color = VRUIStyle.SecondaryText;

            // 进度条
            RectTransform track = CreatePanel("StepTrack", panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(30f, -660f), new Vector2(-30f, -36f)).rectTransform;
            track.anchorMin = new Vector2(0f, 1f);
            track.anchorMax = new Vector2(1f, 1f);
            track.offsetMin = new Vector2(30f, -694f);
            track.offsetMax = new Vector2(-30f, -660f);
            var trackImage = track.GetComponent<Image>();
            trackImage.color = new Color(0.05f, 0.12f, 0.15f, 0.9f);

            var fillGo = new GameObject("StepBarFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(track, false);
            var fillRect = fillGo.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero; fillRect.offsetMax = Vector2.zero;
            _stepBarFill = fillGo.GetComponent<Image>();
            _stepBarFill.sprite = VRUIStyle.RoundedRect;
            _stepBarFill.type = Image.Type.Filled;
            _stepBarFill.fillMethod = Image.FillMethod.Horizontal;
            _stepBarFill.fillAmount = 0f;
            _stepBarFill.color = accentColor;

            _stepScore = CreateText("StepScore", panel, 34f, new Vector2(30f, -740f), new Vector2(640f, 46f), TextAlignmentOptions.Left);
            _stepScore.text = "总分 0 / 100";
            _stepScore.color = successColor;
            _stepScore.fontStyle = FontStyles.Bold;
        }

        private void BuildTelemetryPanel()
        {
            RectTransform panel = CreatePanel("TelemetryPanel", _board, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).rectTransform;
            panel.anchorMin = new Vector2(0.30f, 0f);
            panel.anchorMax = new Vector2(0.70f, 1f);
            panel.offsetMin = new Vector2(20f, 150f);
            panel.offsetMax = new Vector2(-20f, -34f);

            var sectionTitle = CreateText("TelemetrySectionTitle", panel, 30f, new Vector2(30f, -30f), new Vector2(700f, 42f), TextAlignmentOptions.Left);
            sectionTitle.text = "反应实时变量";
            sectionTitle.color = accentColor;
            sectionTitle.fontStyle = FontStyles.Bold;
            AddSectionBadge(sectionTitle, accentColor);

            // 五个仪表
            AddGauge(panel, 0, "温度", "℃", accentColor);
            AddGauge(panel, 1, "pH", "", new Color(0.33f, 0.94f, 1f, 1f));
            AddGauge(panel, 2, "气流", "", successColor);
            AddGauge(panel, 3, "沉淀量", "%", new Color(0.96f, 0.76f, 0.30f, 1f));
            AddGauge(panel, 4, "反应进度", "%", new Color(0.78f, 0.60f, 1f, 1f));

            _activeOperation = CreateText("ActiveOperation", panel, 27f, new Vector2(30f, -700f), new Vector2(720f, 40f), TextAlignmentOptions.Left);
            _activeOperation.text = "当前操作：--";
            _activeOperation.color = VRUIStyle.SecondaryText;

            _focusedObject = CreateText("FocusedObject", panel, 24f, new Vector2(30f, -748f), new Vector2(720f, 36f), TextAlignmentOptions.Left);
            _focusedObject.text = "聚焦器材：--";
            _focusedObject.color = VRUIStyle.MutedText;

            _reactionEquation = CreateText("ReactionEquation", panel, 24f, new Vector2(30f, -796f), new Vector2(720f, 36f), TextAlignmentOptions.Left);
            _reactionEquation.text = "方程式：--";
            _reactionEquation.color = new Color(0.60f, 0.85f, 0.95f, 1f);
        }

        private void AddGauge(RectTransform panel, int index, string label, string unit, Color color)
        {
            float top = -120f;
            float rowHeight = 108f;
            float y = -(top + index * rowHeight);

            var labelText = CreateText("GaugeLabel_" + label, panel, 24f, new Vector2(30f, y), new Vector2(140f, 34f), TextAlignmentOptions.Left);
            labelText.text = label;
            labelText.color = VRUIStyle.MutedText;

            var valueText = CreateText("GaugeValue_" + label, panel, 30f, new Vector2(560f, y - 4f), new Vector2(150f, 38f), TextAlignmentOptions.Right);
            valueText.text = "--" + unit;
            valueText.color = color;
            valueText.fontStyle = FontStyles.Bold;
            valueText.alignment = TextAlignmentOptions.Right;

            RectTransform track = CreateRect("GaugeTrack_" + label, panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(190f, y - 8f), new Vector2(-30f, -40f));
            track.anchorMin = new Vector2(0f, 1f);
            track.anchorMax = new Vector2(1f, 1f);
            track.offsetMin = new Vector2(190f, y - 42f);
            track.offsetMax = new Vector2(-30f, y - 8f);
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.sprite = VRUIStyle.RoundedRect;
            trackImage.type = Image.Type.Sliced;
            trackImage.color = new Color(0.05f, 0.12f, 0.15f, 0.9f);

            var fillGo = new GameObject("GaugeFill_" + label, typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(track, false);
            var fillRect = fillGo.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero; fillRect.offsetMax = Vector2.zero;
            var fill = fillGo.GetComponent<Image>();
            fill.sprite = VRUIStyle.RoundedRect;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            fill.color = color;
            if (fillGo.GetComponent<Shadow>() == null)
            {
                var glow = fillGo.AddComponent<Shadow>();
                glow.effectColor = new Color(color.r, color.g, color.b, 0.45f);
                glow.effectDistance = new Vector2(0f, 0f);
            }

            _gauges.Add(new GaugeRow { label = label, fill = fill, value = valueText, color = color });
        }

        private void BuildAiPanel()
        {
            RectTransform panel = CreatePanel("AiPanel", _board, Vector2.zero, Vector2.one, new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero).rectTransform;
            panel.anchorMin = new Vector2(0.70f, 0f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.offsetMin = new Vector2(20f, 150f);
            panel.offsetMax = new Vector2(-40f, -34f);
            _aiPanelImage = panel.GetComponent<Image>();

            var sectionTitle = CreateText("AiSectionTitle", panel, 30f, new Vector2(30f, -30f), new Vector2(600f, 42f), TextAlignmentOptions.Left);
            sectionTitle.text = "AI 安全监控";
            sectionTitle.color = successColor;
            sectionTitle.fontStyle = FontStyles.Bold;
            AddSectionBadge(sectionTitle, successColor);

            _aiStateTitle = CreateText("AiStateTitle", panel, 32f, new Vector2(30f, -100f), new Vector2(620f, 46f), TextAlignmentOptions.Left);
            _aiStateTitle.text = "● 持续监测中";
            _aiStateTitle.color = successColor;
            _aiStateTitle.fontStyle = FontStyles.Bold;

            _aiStateDetail = CreateText("AiStateDetail", panel, 25f, new Vector2(30f, -156f), new Vector2(620f, 38f), TextAlignmentOptions.Left);
            _aiStateDetail.text = "暂无风险事件";
            _aiStateDetail.color = VRUIStyle.SecondaryText;

            _aiLevel = CreateText("AiLevel", panel, 28f, new Vector2(30f, -212f), new Vector2(620f, 40f), TextAlignmentOptions.Left);
            _aiLevel.text = "风险等级 0 / 3";
            _aiLevel.color = VRUIStyle.MutedText;

            _aiDecision = CreateText("AiDecision", panel, 28f, new Vector2(30f, -268f), new Vector2(620f, 40f), TextAlignmentOptions.Left);
            _aiDecision.text = "学生决策：--";
            _aiDecision.color = VRUIStyle.WarningText;

            RectTransform divider = CreatePanel("AiDivider", panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(30f, -330f), new Vector2(-30f, -36f)).rectTransform;
            divider.anchorMin = new Vector2(0f, 1f);
            divider.anchorMax = new Vector2(1f, 1f);
            divider.offsetMin = new Vector2(30f, -332f);
            divider.offsetMax = new Vector2(-30f, -330f);
            divider.GetComponent<Image>().color = new Color(0.25f, 0.80f, 0.84f, 0.18f);

            var timelineTitle = CreateText("TimelineTitle", panel, 26f, new Vector2(30f, -368f), new Vector2(600f, 38f), TextAlignmentOptions.Left);
            timelineTitle.text = "实时事件";
            timelineTitle.color = accentColor;
            timelineTitle.fontStyle = FontStyles.Bold;

            var timelineGo = new GameObject("TimelineRoot", typeof(RectTransform));
            timelineGo.transform.SetParent(panel, false);
            var timelineRect = timelineGo.GetComponent<RectTransform>();
            timelineRect.anchorMin = new Vector2(0f, 0f);
            timelineRect.anchorMax = new Vector2(1f, 1f);
            timelineRect.offsetMin = new Vector2(30f, 20f);
            timelineRect.offsetMax = new Vector2(-30f, -420f);
            _timelineRoot = timelineGo.transform;

            var empty = CreateText("TimelineEmpty", _timelineRoot, 24f, new Vector2(0f, 0f), new Vector2(600f, 36f), TextAlignmentOptions.Left);
            empty.text = "等待事件上报…";
            empty.color = VRUIStyle.MutedText;
        }

        /* ================= 事件 ================= */

        private void WireEvents()
        {
            _worldUI = ServiceLocator.Get<VRWorldSpaceUI>();
            _flow = ServiceLocator.Get<ExperimentFlowController>();
            _monitor = ServiceLocator.Get<ExperimentMonitor>();
            _danger = ServiceLocator.Get<DangerWarningController>();
            _qa = ServiceLocator.Get<AIQuestionAnswering>();

            if (_flow != null)
            {
                _flow.OnStepStarted += HandleStepStarted;
                _flow.OnStepCompleted += HandleStepCompleted;
                _flow.OnExperimentCompleted += HandleExperimentCompleted;
            }
            if (_danger != null)
            {
                _danger.OnDangerWarning += HandleDangerWarning;
                _danger.OnStudentProceeded += HandleStudentDecision;
                _danger.OnStudentCancelled += HandleStudentDecision;
            }
            if (_qa != null) _qa.OnAnswerReceived += HandleAnswer;
            ReactionVisualDirector.OnTelemetryChanged += HandleTelemetry;
        }

        private void UnwireEvents()
        {
            if (_flow != null)
            {
                _flow.OnStepStarted -= HandleStepStarted;
                _flow.OnStepCompleted -= HandleStepCompleted;
                _flow.OnExperimentCompleted -= HandleExperimentCompleted;
            }
            if (_danger != null)
            {
                _danger.OnDangerWarning -= HandleDangerWarning;
                _danger.OnStudentProceeded -= HandleStudentDecision;
                _danger.OnStudentCancelled -= HandleStudentDecision;
            }
            if (_qa != null) _qa.OnAnswerReceived -= HandleAnswer;
            ReactionVisualDirector.OnTelemetryChanged -= HandleTelemetry;
        }

        private void HandleStepStarted(int stepIndex)
        {
            string title = _flow != null && _flow.ActiveSteps != null && stepIndex >= 0 && stepIndex < _flow.ActiveSteps.Count
                ? _flow.ActiveSteps[stepIndex].title : "步骤 " + (stepIndex + 1);
            PushTimeline("VR", "步骤 " + (stepIndex + 1) + " · " + title, accentColor);
        }

        private void HandleStepCompleted(int stepIndex, float score)
        {
            PushTimeline("VR", "步骤 " + (stepIndex + 1) + " 完成" + (score > 0 ? " · +" + score.ToString("0") + "分" : ""), successColor);
        }

        private void HandleExperimentCompleted(string experimentId, float score)
        {
            PushTimeline("VR", "实验完成 · 总分 " + score.ToString("0") + " / " + (_flow != null ? _flow.MaxScore.ToString("0") : "100"), successColor);
        }

        private void HandleDangerWarning(DangerWarningEvent dangerEvent)
        {
            if (dangerEvent == null) return;
            _dangerLevel = Mathf.Max(_dangerLevel, (float)dangerEvent.level);
            _isCritical = dangerEvent.level == DangerLevel.Critical;
            string levelText = dangerEvent.level == DangerLevel.Critical ? "高危" : dangerEvent.level == DangerLevel.Warning ? "警告" : "提示";
            PushTimeline("AI", "AI 拦截 · " + levelText + " · " + dangerEvent.message, dangerColor);
        }

        private void HandleStudentDecision(DangerWarningEvent dangerEvent)
        {
            if (dangerEvent == null) return;
            _lastDecisionText = dangerEvent.studentConfirmedProceed ? "已确认继续 · 模拟危险后果" : "已取消危险操作";
            _lastDecisionTime = Time.unscaledTime;
            PushTimeline("AI", dangerEvent.studentConfirmedProceed ? "学生确认继续 · 模拟后果" : "学生取消危险操作", dangerEvent.studentConfirmedProceed ? VRUIStyle.WarningText : successColor);
        }

        private void HandleAnswer(string answer)
        {
            if (string.IsNullOrWhiteSpace(answer)) return;
            string compact = answer.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (compact.Length > 34) compact = compact.Substring(0, 34) + "…";
            PushTimeline("QA", "AI 答疑 · " + compact, new Color(0.78f, 0.60f, 1f, 1f));
        }

        private void HandleTelemetry(ReactionTelemetrySnapshot snapshot)
        {
            if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.reactionId)) return;
            if (Time.unscaledTime - _lastReactionEventTime < 1.2f) return;
            _lastReactionEventTime = Time.unscaledTime;
            PushTimeline("VR", "反应 · " + snapshot.reactionTitle, accentColor);
        }

        private void PushTimeline(string source, string text, Color color)
        {
            if (_timelineRoot == null) return;

            var row = new GameObject("Timeline_" + source, typeof(RectTransform));
            row.transform.SetParent(_timelineRoot, false);
            var rect = row.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            float yTop = -(_timeline.Count * 52f);
            rect.offsetMin = new Vector2(0f, yTop - 52f);
            rect.offsetMax = new Vector2(0f, yTop);

            var dot = CreateText("Dot", row.transform, 30f, new Vector2(0f, -6f), new Vector2(24f, 24f), TextAlignmentOptions.Center);
            dot.text = "●";
            dot.color = color;
            dot.rectTransform.anchorMin = new Vector2(0f, 1f);
            dot.rectTransform.anchorMax = new Vector2(0f, 1f);
            dot.rectTransform.pivot = new Vector2(0f, 1f);
            dot.rectTransform.offsetMin = new Vector2(0f, 0f);
            dot.rectTransform.offsetMax = new Vector2(24f, -24f);

            var label = CreateText("Label", row.transform, 24f, new Vector2(36f, -4f), new Vector2(560f, 30f), TextAlignmentOptions.Left);
            label.text = text;
            label.color = VRUIStyle.SecondaryText;
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(0f, 1f);
            label.rectTransform.pivot = new Vector2(0f, 1f);
            label.rectTransform.offsetMin = new Vector2(36f, 0f);
            label.rectTransform.offsetMax = new Vector2(36f + 560f, -30f);

            var entry = new TimelineEntry { source = source, text = text, color = color, row = row };
            _timeline.Enqueue(entry);
            while (_timeline.Count > timelineCapacity)
            {
                TimelineEntry old = _timeline.Dequeue();
                if (old.row != null) Destroy(old.row);
            }

            // 重新排列
            int index = 0;
            foreach (TimelineEntry e in _timeline)
            {
                if (e.row != null)
                {
                    var r = e.row.GetComponent<RectTransform>();
                    r.offsetMin = new Vector2(0f, -(index * 52f) - 52f);
                    r.offsetMax = new Vector2(0f, -(index * 52f));
                }
                index++;
            }

            var emptyText = _timelineRoot.Find("TimelineEmpty");
            if (emptyText != null) Destroy(emptyText.gameObject);
        }

        /* ================= 数据刷新 ================= */

        private void RefreshData(bool force)
        {
            if (_board == null) return;
            RefreshStepPanel();
            RefreshTelemetry();
            RefreshAiPanel();
            RefreshHeader();
        }

        private void RefreshHeader()
        {
            bool active = _flow != null && _flow.IsExperimentActive && _flow.CurrentExperiment != null;
            string experimentName = active ? _flow.CurrentExperiment.displayName : "等待选择实验";
            if (_headerTitle != null)
            {
                _headerTitle.text = experimentName;
                _headerTitle.color = active ? VRUIStyle.PrimaryText : VRUIStyle.MutedText;
            }
            if (_headerMeta != null)
            {
                string mode = _flow != null ? _flow.CurrentLearningMode.ToString() : "Guided";
                string student = _monitor != null && !string.IsNullOrWhiteSpace(_monitor.studentId) ? _monitor.studentId : "--";
                string steps = active ? (_flow.CurrentStepIndex + 1) + " / " + (_flow.ActiveSteps != null ? _flow.ActiveSteps.Count : 0) : "-- / --";
                _headerMeta.text = mode + "模式 · 学生 " + student + " · 步骤 " + steps;
            }
            if (_headerRun != null)
            {
                string run = _flow != null && !string.IsNullOrWhiteSpace(_flow.CurrentTelemetryRunId)
                    ? _flow.CurrentTelemetryRunId : "--";
                _headerRun.text = run.Length > 22 ? "RUN " + run.Substring(0, 22) : "RUN " + run;
            }
        }

        private void RefreshStepPanel()
        {
            bool active = _flow != null && _flow.IsExperimentActive && _flow.CurrentExperiment != null;
            float progress = _monitor != null ? Mathf.Clamp01(_monitor.GetProgress()) : 0f;

            if (!active)
            {
                if (_stepTitle != null) _stepTitle.text = "准备开始";
                if (_stepIndex != null) _stepIndex.text = "步骤 -- / --";
                if (_stepPercent != null) _stepPercent.text = "0%";
                SetFill(_stepRingFill, 0f, accentColor);
                SetFill(_stepBarFill, 0f, accentColor);
                if (_stepScore != null) _stepScore.text = "总分 0 / 100";
                return;
            }

            int index = _flow.CurrentStepIndex;
            int total = _flow.ActiveSteps != null ? _flow.ActiveSteps.Count : 0;
            string title = _flow.ActiveSteps != null && index >= 0 && index < _flow.ActiveSteps.Count
                ? _flow.ActiveSteps[index].title : "--";

            if (_stepTitle != null) _stepTitle.text = title;
            if (_stepIndex != null) _stepIndex.text = "步骤 " + (index + 1) + " / " + total;
            if (_stepPercent != null) _stepPercent.text = Mathf.RoundToInt(progress * 100f) + "%";
            SetFill(_stepRingFill, progress, accentColor);
            SetFill(_stepBarFill, progress, accentColor);

            if (_stepScore != null)
            {
                float score = _flow.TotalScore;
                float max = _flow.MaxScore > 0f ? _flow.MaxScore : 100f;
                _stepScore.text = "总分 " + score.ToString("0") + " / " + max.ToString("0");
            }
        }

        private void RefreshTelemetry()
        {
            var telemetry = ReactionVisualDirector.CurrentTelemetry;
            bool hasData = telemetry != null && !string.IsNullOrWhiteSpace(telemetry.reactionId);

            float temperature = hasData ? telemetry.temperature : 0f;
            float ph = hasData ? telemetry.ph : 0f;
            float gas = hasData ? telemetry.gasFlow : 0f;
            float precip = hasData ? telemetry.precipitateAmount : 0f;
            float reactionProgress = hasData ? telemetry.reactionProgress : 0f;

            SetGauge(0, hasData ? temperature.ToString("0.0") + "℃" : "--", hasData ? Mathf.InverseLerp(20f, 100f, temperature) : 0f, temperature >= 70f ? dangerColor : accentColor);
            SetGauge(1, hasData ? ph.ToString("0.0") : "--", hasData ? Mathf.InverseLerp(0f, 14f, ph) : 0f, new Color(0.33f, 0.94f, 1f, 1f));
            SetGauge(2, hasData ? gas.ToString("0.00") : "--", hasData ? Mathf.Clamp01(gas * 5f) : 0f, successColor);
            SetGauge(3, hasData ? Mathf.RoundToInt(precip * 100f) + "%" : "--", hasData ? Mathf.Clamp01(precip) : 0f, new Color(0.96f, 0.76f, 0.30f, 1f));
            SetGauge(4, hasData ? Mathf.RoundToInt(reactionProgress * 100f) + "%" : "--", hasData ? Mathf.Clamp01(reactionProgress) : 0f, new Color(0.78f, 0.60f, 1f, 1f));

            if (_activeOperation != null)
                _activeOperation.text = hasData && !string.IsNullOrWhiteSpace(telemetry.operation) ? "当前操作：" + telemetry.operation : "当前操作：--";
            if (_focusedObject != null)
                _focusedObject.text = hasData && !string.IsNullOrWhiteSpace(telemetry.focusedObject) ? "聚焦器材：" + telemetry.focusedObject : "聚焦器材：--";
            if (_reactionEquation != null)
                _reactionEquation.text = hasData && !string.IsNullOrWhiteSpace(telemetry.equation) ? "方程式：" + telemetry.equation : "方程式：--";
        }

        private void RefreshAiPanel()
        {
            bool activeDanger = _danger != null && _danger.IsAwaitingConfirmation();
            float level = _dangerLevel;

            if (_aiStateTitle != null)
            {
                if (_isCritical || level >= 3f)
                {
                    _aiStateTitle.text = "⚠ 高危操作 · 已拦截";
                    _aiStateTitle.color = dangerColor;
                }
                else if (level >= 2f)
                {
                    _aiStateTitle.text = "⚠ 危险操作 · 等待决策";
                    _aiStateTitle.color = VRUIStyle.WarningText;
                }
                else if (activeDanger)
                {
                    _aiStateTitle.text = "⚠ 风险确认中";
                    _aiStateTitle.color = VRUIStyle.WarningText;
                }
                else
                {
                    _aiStateTitle.text = "● 持续监测中";
                    _aiStateTitle.color = successColor;
                }
            }

            if (_aiStateDetail != null)
            {
                var current = _danger != null ? _danger.GetCurrentDangerEvent() : null;
                string warning = (level >= 1f || activeDanger) && current != null ? current.message : null;
                _aiStateDetail.text = string.IsNullOrWhiteSpace(warning) ? "暂无风险事件" : warning;
            }

            if (_aiLevel != null)
            {
                _aiLevel.text = "风险等级 " + Mathf.RoundToInt(level) + " / 3";
                _aiLevel.color = level >= 3f ? dangerColor : level >= 2f ? VRUIStyle.WarningText : VRUIStyle.MutedText;
            }

            if (_aiDecision != null)
            {
                bool recent = Time.unscaledTime - _lastDecisionTime < 30f;
                string decision = !string.IsNullOrWhiteSpace(_lastDecisionText) && recent ? _lastDecisionText : null;
                _aiDecision.text = string.IsNullOrWhiteSpace(decision) ? "学生决策：--" : "学生决策：" + decision;
            }
        }

        private void SetGauge(int index, string valueText, float amount, Color color)
        {
            if (index < 0 || index >= _gauges.Count) return;
            GaugeRow row = _gauges[index];
            if (row.value != null) row.value.text = valueText;
            SetFill(row.fill, amount, color);
        }

        private void SetFill(Image image, float amount, Color color)
        {
            if (image == null) return;
            image.fillAmount = Mathf.Clamp01(amount);
            image.color = color;
        }

        /* ================= 可见性控制（不挡主菜单与 AI 助手） ================= */

        /// <summary>
        /// 主菜单阶段（未选择实验）大屏完全隐藏，避免挡住"请选择实验"；
        /// AI 问答面板激活时大屏淡出为近透明，避免与 AI 助手抢视觉；
        /// 危险事件期间强制全亮，保证安全提示始终可见。
        /// </summary>
        private void UpdateVisibility()
        {
            if (_canvasGroup == null) return;

            bool noExperiment = _flow == null || !_flow.IsExperimentActive;
            bool qaVisible = _worldUI != null && _worldUI.qaPanel != null && _worldUI.qaPanel.activeInHierarchy;

            float target = 1f;
            if (_isCritical || _dangerLevel >= 2f) target = 1f;
            else if (noExperiment) target = 0f;
            else if (qaVisible) target = 0.10f;

            _displayedAlpha = Mathf.Lerp(_displayedAlpha, target, Time.unscaledDeltaTime * 5f);
            if (Mathf.Abs(_displayedAlpha - target) < 0.01f) _displayedAlpha = target;
            _canvasGroup.alpha = _displayedAlpha;
        }

        /// <summary> 大屏顶部青色科技光带 </summary>
        private void AddTopLightBar()
        {
            RectTransform bar = CreateRect("TopLightBar", _board, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.offsetMin = new Vector2(40f, -12f);
            bar.offsetMax = new Vector2(-40f, -7f);
            var img = bar.gameObject.AddComponent<Image>();
            img.color = new Color(0.25f, 0.85f, 0.9f, 0.5f);
            var glow = bar.gameObject.AddComponent<Shadow>();
            glow.effectColor = new Color(0.10f, 0.72f, 0.82f, 0.65f);
            glow.effectDistance = Vector2.zero;
        }

        /// <summary> 板块标题左侧发光竖条装饰 </summary>
        private void AddSectionBadge(TMP_Text title, Color color)
        {
            if (title == null) return;
            RectTransform badge = CreateRect("Badge_" + title.name, title.rectTransform.parent as RectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            badge.offsetMin = new Vector2(16f, -32f);
            badge.offsetMax = new Vector2(23f, -5f);
            var img = badge.gameObject.AddComponent<Image>();
            img.color = color;
            var glow = badge.gameObject.AddComponent<Shadow>();
            glow.effectColor = new Color(color.r, color.g, color.b, 0.7f);
            glow.effectDistance = Vector2.zero;
        }

        private void PulseDanger()
        {
            if (_boardOutline == null) return;

            if (_isCritical || _dangerLevel >= 2f)
            {
                _pulsePhase += Time.unscaledDeltaTime * dangerPulseSpeed;
                float pulse = (Mathf.Sin(_pulsePhase * 6f) + 1f) * 0.5f;
                float intensity = 0.35f + pulse * 0.45f;
                Color pulseColor = Color.Lerp(borderColor, dangerColor, intensity);
                _boardOutline.effectColor = pulseColor;
                if (_aiPanelImage != null)
                {
                    _aiPanelImage.color = Color.Lerp(panelColor, new Color(0.42f, 0.10f, 0.09f, 0.85f), pulse * 0.6f);
                }
            }
            else
            {
                _boardOutline.effectColor = borderColor;
                if (_aiPanelImage != null) _aiPanelImage.color = panelColor;
            }

            if (subtleLookAt && Camera.main != null)
            {
                Vector3 toCamera = Camera.main.transform.position - _board.position;
                toCamera.y = 0f;
                if (toCamera.sqrMagnitude > 0.001f)
                {
                    Quaternion target = Quaternion.LookRotation(-toCamera.normalized, Vector3.up);
                    _board.rotation = Quaternion.Slerp(_board.rotation, target, Time.unscaledDeltaTime * 2.5f);
                }
            }
        }

        /* ================= UI 工具 ================= */

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            return rect;
        }

        private Image CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.sprite = VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
            image.color = panelColor;
            return image;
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

        private static void AddGlow(GameObject target, Color color)
        {
            if (target == null) return;
            Shadow shadow = target.GetComponent<Shadow>();
            if (shadow == null) shadow = target.AddComponent<Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = Vector2.zero;
        }
    }
}
