using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using ChemistryLab.Core;
using ChemistryLab.Apparatus;

namespace ChemistryLab
{
    /// <summary>
    /// 统一的实验流程控制器——整合实验引导、学习模式、评分系统
    /// </summary>
    public class ExperimentFlowController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private AppConfig config;
        [Tooltip("Keeps the teacher console tied to an active VR session while a learner is reading a warning or asking AI a question.")]
        [SerializeField, Min(5f)] private float progressHeartbeatSeconds = 15f;

        [Header("Experiment Definitions")]
        public ExperimentDefinition[] availableExperiments;

        [Header("Step Guidance UI")]
        public GameObject guidancePanel;
        public TMP_Text stepNumberText;
        public TMP_Text stepTitleText;
        public TMP_Text stepDescriptionText;
        public TMP_Text stepDetailedGuideText;
        public TMP_Text stepSafetyNoteText;
        public GameObject safetyNoteContainer;
        public TMP_Text stepSuccessCriteriaText;
        public TMP_Text stepProgressText;
        public Image stepProgressBar;
        public Button hintButton;
        public Button nextStepButton;
        public Button skipButton;

        [Header("Experiment Selection UI")]
        public GameObject selectionPanel;
        public Transform selectionButtonContainer;
        public GameObject experimentButtonPrefab;

        [Header("Complete UI")]
        public GameObject completePanel;
        public TMP_Text completeTitleText;
        public TMP_Text completeScoreText;
        public TMP_Text completeSummaryText;
        public Button restartButton;
        public Button backToMenuButton;

        [Header("Floating Indicator")]
        public GameObject floatingIndicator;
        public TMP_Text indicatorText;

        [Header("Learning Mode")]
        public TMP_Text modeText;
        public GameObject skipButtonObj;
        public GameObject hintButtonObj;

        // State
        public ExperimentDefinition CurrentExperiment { get; private set; }
        public List<ExperimentStepData> ActiveSteps { get; private set; }
        public int CurrentStepIndex { get; private set; } = -1;
        public bool IsExperimentActive { get; private set; }
        public LearningMode CurrentLearningMode { get; private set; } = LearningMode.Guided;
        public float TotalScore { get; set; }
        public float MaxScore { get; private set; } = 100f;

        private int _currentStepHintLevel;
        private int _hintsUsed;
        private Coroutine _autoHintCoroutine;
        private Coroutine _pulseCoroutine;
        private float _sessionStartTime;
        private float _activeTotalWeight = 100f;
        private float _nextProgressHeartbeatTime;
        private string _telemetryRunId;
        private bool _progressBackendUnavailable;
        private bool _progressBackendWarningLogged;
        private float _nextProgressRetryTime;
        private bool _scoreSubmissionStarted;
        private bool _scoreBackendWarningLogged;
        private ApparatusManager _apparatusManager;
        private int _selectionPageIndex;
        private const int SelectionPageSize = 4;

        /// <summary>
        /// Identifies one continuous learner run in cross-device telemetry.
        /// The value is regenerated on a fresh experiment selection and before
        /// a deliberate showcase replay, so the teacher console never needs to
        /// guess which historical records belong to the current recording.
        /// </summary>
        public string CurrentTelemetryRunId => _telemetryRunId;

        // Events
        public event Action<string> OnExperimentStarted;
        public event Action<int> OnStepStarted;
        public event Action<int, float> OnStepCompleted;
        public event Action<string, float> OnExperimentCompleted;
        public event Action<LearningMode> OnLearningModeChanged;
        public event Action<int> OnHintRequested;

        void Awake()
        {
            ServiceLocator.Register(this);
        }

        void Start()
        {
            if (config == null) config = AppConfig.Load();
            CurrentLearningMode = config.defaultLearningMode;
            MaxScore = 100f;

            InitializeDefaultExperiments();
            SetupButtonListeners();
            UI.ReactionVisualDirector.OnTelemetryChanged += HandleReactionTelemetry;
            ShowSelectionPanel();
        }

        private void Update()
        {
            if (!IsExperimentActive || CurrentExperiment == null) return;
            if (Time.unscaledTime < _nextProgressHeartbeatTime) return;

            _nextProgressHeartbeatTime = Time.unscaledTime + Mathf.Max(5f, progressHeartbeatSeconds);
            UploadProgress("IN_PROGRESS");
        }

        void OnDestroy()
        {
            UI.ReactionVisualDirector.OnTelemetryChanged -= HandleReactionTelemetry;
            ServiceLocator.Unregister<ExperimentFlowController>();
        }

        private void HandleReactionTelemetry(UI.ReactionTelemetrySnapshot snapshot)
        {
            if (snapshot == null || !IsExperimentActive || CurrentExperiment == null) return;
            UploadProgress("REACTION_" + (snapshot.reactionId ?? "UPDATE"));
        }

        #region Initialization

        public void InitializeDefaultExperiments()
        {
            if (availableExperiments != null && availableExperiments.Length > 0) return;

            availableExperiments = new ExperimentDefinition[]
            {
                new ExperimentDefinition
                {
                    id = "exp_acid_dilution",
                    displayName = "酸稀释与中和反应",
                    description = "学习浓硫酸的正确稀释方法，并进行酸碱中和反应实验",
                    difficulty = "中等",
                    category = "酸碱反应",
                    estimatedMinutes = 25,
                    themeColor = new Color(0.2f, 0.6f, 1f),
                    requiredReagents = new LiquidType[] { LiquidType.Water, LiquidType.ConcentratedSulfuricAcid, LiquidType.SodiumHydroxide },
                    steps = new ExperimentStepData[]
                    {
                        new() { stepIndex = 0, title = "检查实验器材", description = "确认所有器材齐全且完好", detailedGuide = "检查：烧杯2个、量筒、玻璃棒、浓硫酸瓶、蒸馏水瓶、温度计", safetyNote = "检查器材时注意玻璃边缘是否锋利", successCriteria = "所有器材确认齐全", requiredAction = "inspect", scoreWeight = 5f },
                        new() { stepIndex = 1, title = "量取蒸馏水", description = "用量筒量取50mL蒸馏水倒入烧杯", detailedGuide = "视线与液面最低处齐平读数，缓慢倒入蒸馏水至50mL刻度线", requiredAction = "pour", requiredLiquidA = LiquidType.Water, requiredLiquidB = LiquidType.None, expectedVolumeMl = 50f, volumeToleranceMl = 5f, scoreWeight = 10f },
                        new() { stepIndex = 2, title = "稀释浓硫酸", description = "将浓硫酸沿烧杯壁缓慢倒入水中", detailedGuide = "关键步骤：必须将浓硫酸沿玻璃棒缓慢倒入水中，边倒边搅拌。切勿水入酸！", safetyNote = "安全须知：必须酸入水！切勿水入酸！否则会导致酸液飞溅！", successCriteria = "正确操作酸入水", requiredAction = "pour", requiredLiquidA = LiquidType.ConcentratedSulfuricAcid, requiredLiquidB = LiquidType.Water, isDangerous = true, dangerType = "acid_splash", scoreWeight = 20f },
                        new() { stepIndex = 3, title = "搅拌散热", description = "用玻璃棒轻轻搅拌使热量均匀散开", detailedGuide = "沿同一方向缓慢搅拌，帮助热量散开", requiredAction = "stir", requiredLiquidB = LiquidType.DiluteSulfuricAcid, scoreWeight = 10f },
                        new() { stepIndex = 4, title = "加入氢氧化钠", description = "向稀硫酸中逐滴加入氢氧化钠溶液", detailedGuide = "逐滴加入NaOH溶液，观察温度变化和反应现象", requiredAction = "pour", requiredLiquidA = LiquidType.SodiumHydroxide, requiredLiquidB = LiquidType.DiluteSulfuricAcid, scoreWeight = 20f },
                        new() { stepIndex = 5, title = "记录实验结果", description = "记录温度变化、溶液颜色等实验数据", detailedGuide = "测量最终溶液温度和pH值，记录所有观察到的现象", requiredAction = "inspect", scoreWeight = 10f }
                    }
                },
                new ExperimentDefinition
                {
                    id = "exp_neutralization",
                    displayName = "酸碱中和滴定",
                    description = "用已知浓度的酸滴定未知浓度的碱，学习滴定操作",
                    difficulty = "中等",
                    category = "酸碱反应",
                    estimatedMinutes = 30,
                    themeColor = new Color(0.8f, 0.4f, 0.8f),
                    requiredReagents = new LiquidType[] { LiquidType.HydrochloricAcid, LiquidType.SodiumHydroxide, LiquidType.Phenolphthalein },
                    steps = new ExperimentStepData[]
                    {
                        new() { stepIndex = 0, title = "准备滴定装置", description = "安装滴定管并检查是否漏液", detailedGuide = "将酸式滴定管固定在铁架台上，检查活塞是否灵活，用水试漏", requiredAction = "inspect", scoreWeight = 5f },
                        new() { stepIndex = 1, title = "加入指示剂", description = "向锥形瓶中的碱液滴加2-3滴酚酞", detailedGuide = "碱液加酚酞后变为红色", requiredAction = "pour", requiredLiquidA = LiquidType.Phenolphthalein, scoreWeight = 5f },
                        new() { stepIndex = 2, title = "滴定操作", description = "逐滴加入盐酸并不断振荡锥形瓶", detailedGuide = "左手控制活塞，右手振荡锥形瓶，观察颜色变化。接近终点时放慢速度", requiredAction = "pour", requiredLiquidA = LiquidType.HydrochloricAcid, requiredLiquidB = LiquidType.SodiumHydroxide, scoreWeight = 25f },
                        new() { stepIndex = 3, title = "判断终点", description = "溶液红色恰好褪去且半分钟内不变色即为终点", detailedGuide = "最后一滴使红色刚好褪去，半分钟内不恢复红色", requiredAction = "inspect", scoreWeight = 15f },
                        new() { stepIndex = 4, title = "记录数据", description = "记录消耗盐酸的体积并计算碱液浓度", detailedGuide = "重复滴定2-3次取平均值", requiredAction = "inspect", scoreWeight = 10f }
                    }
                },
                new ExperimentDefinition
                {
                    id = "exp_precipitation",
                    displayName = "沉淀反应实验",
                    description = "观察硫酸铜与氢氧化钠的沉淀反应，学习沉淀的生成与性质",
                    difficulty = "简单",
                    category = "沉淀反应",
                    estimatedMinutes = 15,
                    themeColor = new Color(0.1f, 0.5f, 1f),
                    requiredReagents = new LiquidType[] { LiquidType.CopperSulfate, LiquidType.SodiumHydroxide },
                    steps = new ExperimentStepData[]
                    {
                        new() { stepIndex = 0, title = "取硫酸铜溶液", description = "取5mL硫酸铜溶液于试管中", detailedGuide = "用滴管吸取约5mL蓝色CuSO4溶液", requiredAction = "pour", requiredLiquidA = LiquidType.CopperSulfate, scoreWeight = 5f },
                        new() { stepIndex = 1, title = "滴加氢氧化钠", description = "逐滴加入NaOH溶液并振荡", detailedGuide = "一边滴加一边振荡试管，观察蓝色絮状沉淀的生成", requiredAction = "pour", requiredLiquidA = LiquidType.SodiumHydroxide, requiredLiquidB = LiquidType.CopperSulfate, scoreWeight = 15f },
                        new() { stepIndex = 2, title = "观察记录", description = "观察沉淀颜色和形态，记录反应方程式", detailedGuide = "CuSO4 + 2NaOH -> Cu(OH)2(s) + Na2SO4，蓝色絮状沉淀", requiredAction = "inspect", scoreWeight = 10f }
                    }
                },
                new ExperimentDefinition
                {
                    id = "exp_gas_generation",
                    displayName = "二氧化碳制取与检验",
                    description = "通过碳酸盐与盐酸反应制取二氧化碳，观察气泡并完成气体验纯",
                    difficulty = "中等",
                    category = "气体制备",
                    estimatedMinutes = 20,
                    themeColor = new Color(0.22f, 0.78f, 0.72f),
                    requiredReagents = new LiquidType[] { LiquidType.HydrochloricAcid, LiquidType.SodiumCarbonate },
                    steps = new ExperimentStepData[]
                    {
                        new() { stepIndex = 0, title = "检查气体装置", description = "检查发生器、导管与集气瓶的气密性", detailedGuide = "连接发生器与导管，先检查气密性，再开始加药品", safetyNote = "装置未检漏前不得加入药品", requiredAction = "inspect", scoreWeight = 10f },
                        new() { stepIndex = 1, title = "加入碳酸钠", description = "向发生器中加入碳酸钠固体", detailedGuide = "固体应一次加入，避免堵塞导管", requiredAction = "pour", requiredLiquidA = LiquidType.SodiumCarbonate, scoreWeight = 15f },
                        new() { stepIndex = 2, title = "滴加盐酸", description = "缓慢滴加盐酸并收集二氧化碳", detailedGuide = "控制反应速率，观察连续气泡并用排空气法收集", requiredAction = "pour", requiredLiquidA = LiquidType.HydrochloricAcid, requiredLiquidB = LiquidType.SodiumCarbonate, scoreWeight = 25f },
                        new() { stepIndex = 3, title = "检验气体", description = "用澄清石灰水检验生成的气体", detailedGuide = "气体通入石灰水后出现浑浊，记录现象与方程式", requiredAction = "inspect", scoreWeight = 10f }
                    }
                },
                new ExperimentDefinition
                {
                    id = "exp_catalyst_decomposition",
                    displayName = "过氧化氢催化分解",
                    description = "观察二氧化锰催化过氧化氢分解，理解催化剂的作用",
                    difficulty = "中等",
                    category = "催化反应",
                    estimatedMinutes = 18,
                    themeColor = new Color(0.55f, 0.82f, 0.34f),
                    requiredReagents = new LiquidType[] { LiquidType.HydrogenPeroxide, LiquidType.ManganeseDioxide },
                    steps = new ExperimentStepData[]
                    {
                        new() { stepIndex = 0, title = "准备过氧化氢", description = "量取过氧化氢溶液并确认反应容器", detailedGuide = "确认容器干燥、导管畅通，记录初始状态", requiredAction = "inspect", scoreWeight = 10f },
                        new() { stepIndex = 1, title = "加入二氧化锰", description = "向过氧化氢中加入少量二氧化锰", detailedGuide = "加入催化剂后立即观察气泡速率变化", requiredAction = "pour", requiredLiquidA = LiquidType.ManganeseDioxide, requiredLiquidB = LiquidType.HydrogenPeroxide, scoreWeight = 25f },
                        new() { stepIndex = 2, title = "收集氧气", description = "观察大量气泡并收集生成的氧气", detailedGuide = "用带火星木条检验，记录催化分解现象", requiredAction = "inspect", scoreWeight = 20f }
                    }
                },
                new ExperimentDefinition
                {
                    id = "exp_chlorine_preparation",
                    displayName = "氯气制备与尾气处理",
                    description = "在虚拟通风橱中模拟氯气制备，重点训练密闭、通风与尾气吸收",
                    difficulty = "高危",
                    category = "有毒气体",
                    estimatedMinutes = 30,
                    themeColor = new Color(0.82f, 0.68f, 0.22f),
                    requiredReagents = new LiquidType[] { LiquidType.PotassiumPermanganate, LiquidType.HydrochloricAcid, LiquidType.SodiumHydroxide },
                    steps = new ExperimentStepData[]
                    {
                        new() { stepIndex = 0, title = "开启通风橱", description = "确认通风橱运行并检查导管连接", detailedGuide = "先开启通风，再检查发生器、洗气瓶和尾气吸收瓶", safetyNote = "未开启通风橱不得进行有毒气体实验", requiredAction = "openDoor", scoreWeight = 10f },
                        new() { stepIndex = 1, title = "装入高锰酸钾", description = "将高锰酸钾装入发生器", detailedGuide = "保持发生器干燥，避免药品洒落", requiredAction = "scoop", scoreWeight = 15f },
                        new() { stepIndex = 2, title = "滴加盐酸制氯气", description = "缓慢滴加盐酸并观察黄绿色气体生成", detailedGuide = "水浴或缓慢滴加控制速率，系统会监测密闭与尾气路径", safetyNote = "有毒气体风险：确认后才可体验泄漏后果", successCriteria = "完成风险确认并保持尾气吸收", requiredAction = "pour", requiredLiquidA = LiquidType.HydrochloricAcid, isDangerous = true, dangerType = "toxic_gas_release", scoreWeight = 30f },
                        new() { stepIndex = 3, title = "尾气吸收", description = "将尾气导入氢氧化钠吸收液", detailedGuide = "确认导管末端浸入吸收液，完成闭环处理", requiredAction = "pour", requiredLiquidA = LiquidType.SodiumHydroxide, scoreWeight = 20f }
                    }
                },
                new ExperimentDefinition
                {
                    id = "exp_sodium_water",
                    displayName = "钠与水反应（高危）",
                    description = "在虚拟环境中观察钠与水的剧烈反应，并理解隔离与应急处置",
                    difficulty = "高危",
                    category = "活泼金属",
                    estimatedMinutes = 16,
                    themeColor = new Color(0.92f, 0.32f, 0.18f),
                    requiredReagents = new LiquidType[] { LiquidType.SodiumMetal, LiquidType.Water },
                    steps = new ExperimentStepData[]
                    {
                        new() { stepIndex = 0, title = "准备水槽", description = "在安全距离放置水槽并检查防护罩", detailedGuide = "确认防护罩、镊子和少量水均已准备", safetyNote = "金属钠不得用手直接接触", requiredAction = "inspect", scoreWeight = 10f },
                        new() { stepIndex = 1, title = "取用金属钠", description = "用镊子取一小块金属钠", detailedGuide = "保持钠表面新鲜，取用后立即盖好试剂瓶", safetyNote = "钠遇水剧烈反应，AI 将监测距离与顺序", requiredAction = "pick", scoreWeight = 15f },
                        new() { stepIndex = 2, title = "投入水中", description = "将金属钠投入水槽并观察反应", detailedGuide = "系统会先拦截风险，再由学生二次确认是否体验虚拟后果", safetyNote = "高危：可能放热、熔化、燃烧并产生氢气", requiredAction = "pick", isDangerous = true, dangerType = "sodium_water", scoreWeight = 35f },
                        new() { stepIndex = 3, title = "记录现象", description = "记录浮、熔、游、响等现象", detailedGuide = "观察温度曲线与气泡变化，完成安全复盘", requiredAction = "inspect", scoreWeight = 15f }
                    }
                },
                new ExperimentDefinition
                {
                    id = "exp_flame_test",
                    displayName = "焰色反应",
                    description = "通过程序化火焰与光谱提示识别常见金属元素",
                    difficulty = "简单",
                    category = "金属检验",
                    estimatedMinutes = 12,
                    themeColor = new Color(0.94f, 0.50f, 0.14f),
                    requiredReagents = new LiquidType[] { LiquidType.SodiumChloride, LiquidType.CopperSulfate, LiquidType.Ethanol },
                    steps = new ExperimentStepData[]
                    {
                        new() { stepIndex = 0, title = "清洁铂丝", description = "用盐酸清洁铂丝并灼烧至无色", detailedGuide = "先清洁再取样，避免前一个样品干扰颜色", requiredAction = "inspect", scoreWeight = 10f },
                        new() { stepIndex = 1, title = "蘸取样品", description = "分别蘸取待测盐溶液", detailedGuide = "每次只取一种样品并记录样品编号", requiredAction = "pour", requiredLiquidA = LiquidType.SodiumChloride, scoreWeight = 15f },
                        new() { stepIndex = 2, title = "观察火焰颜色", description = "将样品置于酒精灯火焰中观察焰色", detailedGuide = "钠呈黄色、铜呈绿色，系统显示对应光谱卡片", requiredAction = "inspect", scoreWeight = 20f },
                        new() { stepIndex = 3, title = "完成鉴别记录", description = "根据颜色与光谱结果判断金属元素", detailedGuide = "提交观察结果并完成实验复盘", requiredAction = "inspect", scoreWeight = 10f }
                    }
                }
            };
        }

        private void SetupButtonListeners()
        {
            if (hintButton != null) hintButton.onClick.AddListener(RequestHint);
            if (nextStepButton != null) nextStepButton.onClick.AddListener(ManualNextStep);
            if (skipButton != null) skipButton.onClick.AddListener(SkipStep);
            if (restartButton != null) restartButton.onClick.AddListener(RestartExperiment);
            if (backToMenuButton != null) backToMenuButton.onClick.AddListener(ShowSelectionPanel);
        }

        #endregion

        #region Experiment Selection

        private void ShowOnlyPage(GameObject page)
        {
            GameObject uiRoot = page != null ? page.transform.root.gameObject : null;
            if (uiRoot != null)
            {
                string[] auxiliaryPages = { "QAPanel", "VoicePanel" };
                foreach (string pageName in auxiliaryPages)
                {
                    Transform auxiliary = uiRoot.transform.Find(pageName);
                    if (auxiliary != null) auxiliary.gameObject.SetActive(false);
                }
            }

            if (selectionPanel != null) selectionPanel.SetActive(selectionPanel == page);
            if (guidancePanel != null) guidancePanel.SetActive(guidancePanel == page);
            if (completePanel != null) completePanel.SetActive(completePanel == page);
            if (page != null) page.SetActive(true);
        }

        public void ShowSelectionPanel()
        {
            Time.timeScale = 1f;
            IsExperimentActive = false;
            _selectionPageIndex = 0;
            ShowOnlyPage(selectionPanel);
            EnsurePageNavigation();
            PopulateSelectionButtons();
        }

        public void ShowQAPage()
        {
            GameObject uiRoot = selectionPanel != null ? selectionPanel.transform.root.gameObject : null;
            if (uiRoot == null) return;
            if (selectionPanel != null) selectionPanel.SetActive(false);
            if (guidancePanel != null) guidancePanel.SetActive(false);
            if (completePanel != null) completePanel.SetActive(false);
            Transform qa = uiRoot.transform.Find("QAPanel");
            if (qa != null) qa.gameObject.SetActive(true);
            Transform voice = uiRoot.transform.Find("VoicePanel");
            if (voice != null) voice.gameObject.SetActive(true);
        }

        private void PopulateSelectionButtons()
        {
            if (selectionButtonContainer == null || experimentButtonPrefab == null) return;
            foreach (Transform child in selectionButtonContainer)
                Destroy(child.gameObject);

            if (availableExperiments == null || availableExperiments.Length == 0) return;
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(availableExperiments.Length / (float)SelectionPageSize));
            _selectionPageIndex = Mathf.Clamp(_selectionPageIndex, 0, totalPages - 1);
            int start = _selectionPageIndex * SelectionPageSize;
            int count = Mathf.Min(SelectionPageSize, availableExperiments.Length - start);

            for (int e = start; e < start + count; e++)
            {
                var exp = availableExperiments[e];
                var btn = Instantiate(experimentButtonPrefab, selectionButtonContainer);
                btn.SetActive(true);
                var texts = btn.GetComponentsInChildren<TMP_Text>();
                if (texts.Length > 0) texts[0].text = exp.displayName;
                if (texts.Length > 1) texts[1].text = exp.description;
                if (texts.Length > 2) texts[2].text = string.IsNullOrEmpty(exp.difficulty) ? "难度  ·  标准" : $"难度  ·  {exp.difficulty}";
                if (texts.Length > 3) texts[3].text = string.IsNullOrEmpty(exp.category) ? "CHEMISTRY" : exp.category.ToUpperInvariant();

                UnityEngine.UI.Image stripe = btn.transform.Find("ColorStripe")?.GetComponent<UnityEngine.UI.Image>();
                if (stripe != null) stripe.color = exp.themeColor == default ? ChemistryLab.UI.VRUIStyle.Accent : exp.themeColor;

                UnityEngine.UI.Button cardButton = btn.GetComponent<UnityEngine.UI.Button>();
                if (cardButton != null)
                {
                    UnityEngine.UI.ColorBlock colors = cardButton.colors;
                    Color cardAccent = exp.themeColor == default ? ChemistryLab.UI.VRUIStyle.Accent : exp.themeColor;
                    colors.normalColor = ChemistryLab.UI.VRUIStyle.GlassPanelSoft;
                    colors.highlightedColor = Color.Lerp(ChemistryLab.UI.VRUIStyle.GlassPanelSoft, cardAccent, 0.28f);
                    colors.pressedColor = Color.Lerp(ChemistryLab.UI.VRUIStyle.GlassPanelSoft, cardAccent, 0.55f);
                    cardButton.colors = colors;
                }
                var button = btn.GetComponent<Button>();
                if (button != null)
                {
                    var expCopy = exp;
                    button.onClick.AddListener(() => SelectExperiment(expCopy));
                }
            }
            RefreshPageNavigation(totalPages);
        }

        private void GoToPage(int delta)
        {
            if (availableExperiments == null || availableExperiments.Length == 0) return;
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(availableExperiments.Length / (float)SelectionPageSize));
            _selectionPageIndex = Mathf.Clamp(_selectionPageIndex + delta, 0, totalPages - 1);
            PopulateSelectionButtons();
        }

        private void RefreshPageNavigation(int totalPages)
        {
            if (selectionPanel == null) return;
            Button prev = selectionPanel.transform.Find("PagePrevButton")?.GetComponent<Button>();
            Button next = selectionPanel.transform.Find("PageNextButton")?.GetComponent<Button>();
            TMP_Text indicator = selectionPanel.transform.Find("PageIndicator")?.GetComponent<TMP_Text>();
            if (prev != null) prev.gameObject.SetActive(totalPages > 1 && _selectionPageIndex > 0);
            if (next != null) next.gameObject.SetActive(totalPages > 1 && _selectionPageIndex < totalPages - 1);
            if (indicator != null) indicator.text = totalPages > 1 ? $"第 {_selectionPageIndex + 1}/{totalPages} 页" : "";
        }

        /// <summary>
        /// 运行时在实验选择面板底部创建"上一页/下一页"翻页按钮与页码指示。
        /// 只在不存在时创建一次，样式沿用 VRUIStyle，不依赖场景静态布局。
        /// </summary>
        private void EnsurePageNavigation()
        {
            if (selectionPanel == null) return;
            if (selectionPanel.transform.Find("PagePrevButton") != null) return;

            GameObject prev = CreatePageButton("PagePrevButton", new Vector2(-110f, -10f), "上一页");
            prev.GetComponent<Button>().onClick.AddListener(() => GoToPage(-1));
            GameObject next = CreatePageButton("PageNextButton", new Vector2(110f, -10f), "下一页");
            next.GetComponent<Button>().onClick.AddListener(() => GoToPage(1));

            GameObject indicatorObject = new GameObject("PageIndicator", typeof(RectTransform), typeof(TextMeshProUGUI));
            indicatorObject.transform.SetParent(selectionPanel.transform, false);
            RectTransform indicatorRect = indicatorObject.GetComponent<RectTransform>();
            indicatorRect.anchorMin = new Vector2(0.5f, 0f);
            indicatorRect.anchorMax = new Vector2(0.5f, 0f);
            indicatorRect.anchoredPosition = new Vector2(0f, -10f);
            indicatorRect.sizeDelta = new Vector2(140f, 30f);
            TextMeshProUGUI indicator = indicatorObject.GetComponent<TextMeshProUGUI>();
            indicator.font = ChemistryLab.UI.VRUIStyle.GetValidFontAsset();
            indicator.fontSize = 13f;
            indicator.alignment = TextAlignmentOptions.Center;
            indicator.color = new Color(1f, 1f, 1f, 0.85f);
            indicator.raycastTarget = false;
        }

        private GameObject CreatePageButton(string name, Vector2 anchoredPosition, string labelText)
        {
            GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            buttonObject.transform.SetParent(selectionPanel.transform, false);
            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0f);
            buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.anchoredPosition = anchoredPosition;
            buttonRect.sizeDelta = new Vector2(120f, 36f);

            Image image = buttonObject.GetComponent<Image>();
            image.sprite = ChemistryLab.UI.VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.color = ChemistryLab.UI.VRUIStyle.Accent;

            Outline outline = buttonObject.GetComponent<Outline>();
            outline.effectColor = ChemistryLab.UI.VRUIStyle.AccentBright;
            outline.effectDistance = new Vector2(1f, -1f);

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.82f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.48f, 0.82f, 0.86f, 1f);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;

            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(buttonObject.transform, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.font = ChemistryLab.UI.VRUIStyle.GetValidFontAsset();
            label.text = labelText;
            label.fontSize = 14f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            return buttonObject;
        }

        public void SelectExperiment(ExperimentDefinition experiment)
        {
            Time.timeScale = 1f;
            CurrentExperiment = experiment;
            ActiveSteps = new List<ExperimentStepData>(experiment.steps);
            foreach (ExperimentStepData step in ActiveSteps)
            {
                if (step == null) continue;
                step.status = StepStatus.NotStarted;
                step.timeStarted = 0f;
                step.timeCompleted = 0f;
                step.hintLevel = 0;
            }
            float totalWeight = 0f;
            foreach (var step in experiment.steps) totalWeight += step.scoreWeight;
            _activeTotalWeight = Mathf.Max(1f, totalWeight);
            CurrentStepIndex = 0;
            TotalScore = 0;
            _currentStepHintLevel = 0;
            _hintsUsed = 0;
            _scoreSubmissionStarted = false;
            _scoreBackendWarningLogged = false;
            _sessionStartTime = Time.time;
            BeginTelemetryRun();
            ServiceLocator.Get<ExperimentMonitor>()?.ResetDangerCount();

            _apparatusManager = ServiceLocator.Get<ApparatusManager>();
            if (_apparatusManager == null) _apparatusManager = FindObjectOfType<ApparatusManager>();

            IsExperimentActive = true;
            Debug.Log($"[ChemVR][VR] Experiment selected: id={experiment.id}, steps={ActiveSteps.Count}", this);
            _nextProgressHeartbeatTime = Time.unscaledTime + Mathf.Max(5f, progressHeartbeatSeconds);
            ShowOnlyPage(guidancePanel);

            UpdateLearningModeUI();
            _apparatusManager?.LoadLayout(experiment.id);
            ShowCurrentStep();
            OnExperimentStarted?.Invoke(experiment.id);

        }

        public void SelectExperiment(int index)
        {
            if (index >= 0 && index < availableExperiments.Length)
                SelectExperiment(availableExperiments[index]);
        }

        public void CompleteInspectionStep()
        {
            if (!IsExperimentActive || CurrentStepIndex < 0 || CurrentStepIndex >= ActiveSteps.Count) return;
            var step = ActiveSteps[CurrentStepIndex];
            if (step != null && step.requiredAction == "inspect" && step.status != StepStatus.Completed)
            {
                CompleteCurrentStep(100f);
            }
        }

        #endregion

        #region Step Flow

        private void ShowCurrentStep()
        {
            if (ActiveSteps == null || CurrentStepIndex < 0 || CurrentStepIndex >= ActiveSteps.Count) return;

            var step = ActiveSteps[CurrentStepIndex];
            step.status = StepStatus.InProgress;
            step.timeStarted = Time.time;
            _currentStepHintLevel = step.hintLevel;

            ShowOnlyPage(guidancePanel);
            _apparatusManager?.ActiveController?.UnlockForStep(step);
            EnableAuthoredInteractionSurface();

            if (stepNumberText != null) stepNumberText.text = $"步骤 {CurrentStepIndex + 1}/{ActiveSteps.Count}";
            if (stepTitleText != null) stepTitleText.text = step.title;
            if (stepDescriptionText != null) stepDescriptionText.text = step.description;
            if (stepDetailedGuideText != null) stepDetailedGuideText.text = step.detailedGuide;

            bool hasSafetyNote = !string.IsNullOrEmpty(step.safetyNote);
            if (safetyNoteContainer != null) safetyNoteContainer.SetActive(hasSafetyNote);
            if (stepSafetyNoteText != null && hasSafetyNote) stepSafetyNoteText.text = step.safetyNote;

            if (stepSuccessCriteriaText != null)
                stepSuccessCriteriaText.text = $"完成标准：{step.successCriteria}";

            UpdateProgressUI();
            UploadProgress("IN_PROGRESS");
            OnStepStarted?.Invoke(CurrentStepIndex);
            Debug.Log($"[ChemVR][VR] Step shown: {_flowSafeExperimentId()} index={CurrentStepIndex} action={step.requiredAction}", this);

            if (CurrentLearningMode != LearningMode.FullyAutonomous)
            {
                if (_autoHintCoroutine != null) StopCoroutine(_autoHintCoroutine);
                _autoHintCoroutine = StartCoroutine(AutoHintSequence(step));
            }
        }

        private static void EnableAuthoredInteractionSurface()
        {
            // Freeze mode forbids adding fallback components, but existing
            // authored interactables must remain usable for the real lab flow.
            foreach (XRGrabInteractable grab in FindObjectsOfType<XRGrabInteractable>(true))
            {
                if (grab != null && grab.gameObject.activeInHierarchy)
                    grab.enabled = true;
            }
        }

        private string _flowSafeExperimentId()
        {
            return CurrentExperiment != null ? CurrentExperiment.id : "none";
        }

        public void CompleteCurrentStep(float score)
        {
            if (!IsExperimentActive || CurrentStepIndex < 0 || CurrentStepIndex >= ActiveSteps.Count) return;
            var step = ActiveSteps[CurrentStepIndex];
            if (step.status == StepStatus.Completed) return;

            if (CurrentExperiment != null && CurrentExperiment.id == "exp_flame_test" &&
                step.title != null && step.title.Contains("观察火焰"))
            {
                UI.ReactionVisualDirector.PlayFlameTest("钠样品");
            }

            step.status = StepStatus.Completed;
            step.timeCompleted = Time.time;
            float awarded = score * step.scoreWeight / _activeTotalWeight;
            TotalScore = Mathf.Min(MaxScore, TotalScore + awarded);

            OnStepCompleted?.Invoke(CurrentStepIndex, awarded);

            string msg = awarded >= 15 ? "完美操作！" : awarded >= 8 ? "完成！" : "步骤完成";
            ShowFloatingMessage($"{msg} +{awarded:F0}分");

            CurrentStepIndex++;

            if (CurrentStepIndex < ActiveSteps.Count)
                ShowCurrentStep();
            else
                CompleteExperiment();
        }

        public void ManualNextStep()
        {
            if (CurrentLearningMode != LearningMode.FullyAutonomous)
            {
                ShowFloatingMessage("请完成当前真实操作后再进入下一步");
                return;
            }

            if (CurrentStepIndex >= 0 && CurrentStepIndex < ActiveSteps.Count)
                CompleteCurrentStep(100f);
        }

        public void SkipStep()
        {
            if (CurrentLearningMode == LearningMode.Guided) return;
            if (!IsExperimentActive || CurrentStepIndex < 0 || CurrentStepIndex >= ActiveSteps.Count) return;

            ActiveSteps[CurrentStepIndex].status = StepStatus.Skipped;
            ActiveSteps[CurrentStepIndex].timeCompleted = Time.time;
            CurrentStepIndex++;
            ShowFloatingMessage("步骤已跳过");

            if (CurrentStepIndex < ActiveSteps.Count) ShowCurrentStep();
            else CompleteExperiment();
        }

        private void CompleteExperiment()
        {
            Time.timeScale = 1f;
            IsExperimentActive = false;
            _nextProgressHeartbeatTime = 0f;
            _apparatusManager?.ActiveController?.LockAllEquipment();
            if (floatingIndicator != null) floatingIndicator.SetActive(false);
            ShowOnlyPage(completePanel);

            int completed = ActiveSteps.FindAll(s => s.status == StepStatus.Completed).Count;
            float duration = Time.time - _sessionStartTime;

            if (completeTitleText != null)
                completeTitleText.text = $"实验完成：{CurrentExperiment.displayName}";
            if (completeScoreText != null)
                completeScoreText.text = $"最终得分：{TotalScore:F0} / {MaxScore:F0}";
            if (completeSummaryText != null)
            {
                completeSummaryText.text = $"完成步骤：{completed}/{ActiveSteps.Count}\n" +
                    $"总分：{TotalScore:F0}\n用时：{duration:F0}秒\n使用提示：{_hintsUsed}次";
            }

            OnExperimentCompleted?.Invoke(CurrentExperiment.id, TotalScore);
            ShowFloatingMessage($"实验完成！得分：{TotalScore:F0}");

            // 上报最终进度，再提交成绩
            UploadProgress("COMPLETED", 100f);
            SubmitSessionResult();
        }

        public void RestartExperiment()
        {
            if (CurrentExperiment != null)
                SelectExperiment(CurrentExperiment);
        }

        #endregion

        #region Learning Modes

        public void SetLearningMode(int modeIndex)
        {
            var mode = (LearningMode)modeIndex;
            if (CurrentLearningMode == mode) return;
            CurrentLearningMode = mode;
            UpdateLearningModeUI();
            if (IsExperimentActive) ShowCurrentStep();
            OnLearningModeChanged?.Invoke(mode);
        }

        public void SetLearningMode(LearningMode mode)
        {
            if (CurrentLearningMode == mode) return;
            CurrentLearningMode = mode;
            UpdateLearningModeUI();
            if (IsExperimentActive) ShowCurrentStep();
            OnLearningModeChanged?.Invoke(mode);
        }

        private void UpdateLearningModeUI()
        {
            if (modeText != null)
            {
                modeText.text = CurrentLearningMode switch
                {
                    LearningMode.Guided => "引导模式",
                    LearningMode.SemiAutonomous => "半自主模式",
                    LearningMode.FullyAutonomous => "全自主模式",
                    _ => ""
                };
            }
            if (skipButtonObj != null)
                skipButtonObj.SetActive(CurrentLearningMode != LearningMode.Guided);
            if (hintButtonObj != null)
                hintButtonObj.SetActive(CurrentLearningMode != LearningMode.FullyAutonomous);
        }

        public void RequestHint()
        {
            if (!IsExperimentActive)
            {
                ShowFloatingMessage("请先开始实验");
                return;
            }

            if (_currentStepHintLevel >= 3)
            {
                ShowFloatingMessage("当前步骤已显示全部提示");
                return;
            }

            _currentStepHintLevel++;
            _hintsUsed++;
            var step = GetCurrentStepData();
            if (step != null) step.hintLevel = _currentStepHintLevel;
            OnHintRequested?.Invoke(_currentStepHintLevel);

            string hint = _currentStepHintLevel switch
            {
                1 => $"提示：{(!string.IsNullOrWhiteSpace(step?.successCriteria) ? step.successCriteria : step?.description)}",
                2 => $"操作方法：{(!string.IsNullOrWhiteSpace(step?.detailedGuide) ? step.detailedGuide : step?.description)}",
                3 => !string.IsNullOrWhiteSpace(step?.safetyNote)
                    ? $"安全注意：{step.safetyNote}"
                    : "请核对操作对象、方向和完成标准，再继续操作。",
                _ => string.Empty
            };
            ShowFloatingMessage(hint);

            UI.VRWorldSpaceUI vrUi = ServiceLocator.Get<UI.VRWorldSpaceUI>();
            vrUi?.ShowInfo("操作提示", hint, string.Empty);
        }

        private IEnumerator AutoHintSequence(ExperimentStepData step)
        {
            var cfg = config ?? AppConfig.Load();
            yield return new WaitForSeconds(cfg.hintDelay);

            if (step.status == StepStatus.InProgress && step.hintLevel == 0)
            {
                if (CurrentLearningMode == LearningMode.Guided)
                    RequestHint();
                else if (CurrentLearningMode == LearningMode.SemiAutonomous)
                    ShowFloatingMessage("需要提示吗？可以说“给我提示”或点击提示按钮");
            }

            yield return new WaitForSeconds(Mathf.Max(0f, cfg.detailedHintDelay - cfg.hintDelay));

            if (step.status == StepStatus.InProgress && step.hintLevel < 2)
            {
                if (CurrentLearningMode == LearningMode.Guided)
                    RequestHint();
                else if (CurrentLearningMode == LearningMode.SemiAutonomous)
                    ShowFloatingMessage("还需要帮助吗？可随时请求提示或切换到引导模式");
            }
        }

        #endregion

        #region Action Checking

        public void CheckAction(string action, LiquidType? liquidA, LiquidType? liquidB)
        {
            if (!IsExperimentActive || CurrentStepIndex < 0 || CurrentStepIndex >= ActiveSteps.Count) return;

            var step = ActiveSteps[CurrentStepIndex];
            if (step.status == StepStatus.Completed) return;
            if (step.requiredAction != action)
            {
                ShowFloatingMessage($"当前步骤需要：{step.requiredAction}，不能执行“{action}”");
                return;
            }

            // Multi-liquid steps are direction-sensitive (e.g. acid into water).
            // Single-liquid steps only require the poured source liquid to match.
            bool matchA = !step.requiredLiquidA.HasValue || step.requiredLiquidA.Value == liquidA;
            bool matchB = !step.requiredLiquidB.HasValue || step.requiredLiquidB.Value == liquidB;

            if (matchA && matchB)
            {
                CompleteCurrentStep(100f);
                return;
            }

            ShowFloatingMessage("操作对象或方向不正确，请按当前步骤提示重新操作");
        }

        #endregion

        #region UI Helpers

        private void UpdateProgressUI()
        {
            if (ActiveSteps == null || ActiveSteps.Count == 0) return;
            float progress = (float)CurrentStepIndex / ActiveSteps.Count;
            if (stepProgressBar != null) stepProgressBar.fillAmount = progress;
            if (stepProgressText != null) stepProgressText.text = $"实验进度 {progress * 100:F0}%";
        }

        private void ShowFloatingMessage(string message)
        {
            if (floatingIndicator != null)
            {
                floatingIndicator.SetActive(true);
                if (indicatorText != null) indicatorText.text = message;
                if (_pulseCoroutine != null) StopCoroutine(_pulseCoroutine);
                _pulseCoroutine = StartCoroutine(PulseAndFade());
            }

        }

        private IEnumerator PulseAndFade()
        {
            yield return new WaitForSeconds(4f);
            if (floatingIndicator != null) floatingIndicator.SetActive(false);
            _pulseCoroutine = null;
        }

        #endregion

        #region Backend Submission

        private void UploadProgress(string status, float? progressOverride = null)
        {
            if (CurrentExperiment == null || (_progressBackendUnavailable && Time.unscaledTime < _nextProgressRetryTime)) return;
            float progress = progressOverride ?? GetProgress() * 100f;
            StartCoroutine(UploadProgressCoroutine(status, Mathf.Clamp(progress, 0f, 100f)));
        }

        /// <summary>
        /// Publishes the current presentation beat without changing learner
        /// progress. This keeps the teacher console aligned with the optional
        /// F8/F9 showcase while leaving ordinary classroom progress untouched.
        /// </summary>
        public void ReportShowcaseStage(string stage)
        {
            if (!IsExperimentActive || CurrentExperiment == null || string.IsNullOrWhiteSpace(stage)) return;

            string normalized = stage.Trim().ToUpperInvariant();
            if (!normalized.StartsWith("SHOWCASE_", StringComparison.Ordinal)) return;
            UploadProgress(normalized);
        }

        /// <summary>
        /// Starts a new telemetry boundary without resetting the current
        /// experiment state. This is used by the explicit F8/F9 presentation
        /// modes where a presenter may replay the same experiment several
        /// times while keeping each teacher-console evidence chain isolated.
        /// </summary>
        public string BeginTelemetryRun()
        {
            _telemetryRunId = $"VR-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}".Substring(0, 29);
            return _telemetryRunId;
        }

        private IEnumerator UploadProgressCoroutine(string status, float progress)
        {
            var cfg = config ?? AppConfig.Load();
            int totalSteps = Mathf.Max(1, ActiveSteps?.Count ?? 1);
            int currentStep = status == "COMPLETED"
                ? totalSteps
                : Mathf.Clamp(CurrentStepIndex + 1, 1, totalSteps);

            var payload = new ExperimentProgressPayload
            {
                studentId = cfg.studentId,
                experimentId = CurrentExperiment.id,
                runId = CurrentTelemetryRunId,
                experimentName = CurrentExperiment.displayName,
                currentStep = currentStep,
                totalSteps = totalSteps,
                progress = progress,
                score = TotalScore,
                status = status
            };
            var reaction = UI.ReactionVisualDirector.GetTelemetry();
            if (reaction != null)
            {
                payload.focusedObject = reaction.focusedObject;
                payload.operation = reaction.operation;
                payload.reaction = reaction.reactionTitle;
                payload.equation = reaction.equation;
                payload.chartProfile = reaction.chartProfile;
                payload.temperature = reaction.temperature;
                payload.ph = reaction.ph;
                payload.gasFlow = reaction.gasFlow;
                payload.precipitateAmount = reaction.precipitateAmount;
                payload.reactionProgress = reaction.reactionProgress;
            }
            string jsonData = JsonUtility.ToJson(payload);

            using (var www = UnityEngine.Networking.UnityWebRequest.Post(cfg.ProgressUrl, jsonData, "application/json"))
            {
                www.timeout = (int)cfg.webRequestTimeout;
                yield return www.SendWebRequest();
                if (www.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    _progressBackendUnavailable = false;
                    _progressBackendWarningLogged = false;
                }
                else
                {
                    _progressBackendUnavailable = true;
                    _nextProgressRetryTime = Time.unscaledTime + 30f;
                    if (!_progressBackendWarningLogged)
                    {
                        _progressBackendWarningLogged = true;
                        Debug.Log("[ChemVR][Network] 进度后台暂不可用，已暂停上传并继续本地实验: " + www.error);
                    }
                }
            }
        }

        private void SubmitSessionResult()
        {
            if (_scoreSubmissionStarted) return;
            _scoreSubmissionStarted = true;
            StartCoroutine(SubmitCoroutine());
        }

        private IEnumerator SubmitCoroutine()
        {
            var cfg = config ?? AppConfig.Load();
            int completed = ActiveSteps.FindAll(s => s.status == StepStatus.Completed).Count;
            var monitor = ServiceLocator.Get<ExperimentMonitor>();
            int dangerCount = monitor != null ? monitor.DangerEventCount : 0;
            int durationSeconds = Mathf.RoundToInt(Time.time - _sessionStartTime);

            var payload = new ScoreSubmissionPayload
            {
                studentId = cfg.studentId,
                experimentId = CurrentExperiment.id,
                runId = CurrentTelemetryRunId,
                score = Mathf.RoundToInt(TotalScore),
                maxScore = Mathf.RoundToInt(MaxScore),
                completedSteps = completed,
                totalSteps = ActiveSteps.Count,
                dangerCount = dangerCount,
                durationSeconds = durationSeconds,
                details = $"mode={CurrentLearningMode},hintsUsed={_hintsUsed}"
            };
            string jsonData = JsonUtility.ToJson(payload);

            using (var www = UnityEngine.Networking.UnityWebRequest.Post(cfg.SubmitScoreUrl, jsonData, "application/json"))
            {
                www.timeout = (int)cfg.webRequestTimeout;
                yield return www.SendWebRequest();
                if (www.result != UnityEngine.Networking.UnityWebRequest.Result.Success && !_scoreBackendWarningLogged)
                {
                    _scoreBackendWarningLogged = true;
                    Debug.Log("[ChemVR][Network] 成绩后台暂不可用，结果已保留在本地: " + www.error);
                }
            }
        }

        #endregion

        #region Public API

        public ExperimentStepData GetCurrentStepData()
        {
            if (CurrentStepIndex >= 0 && CurrentStepIndex < ActiveSteps?.Count)
                return ActiveSteps[CurrentStepIndex];
            return null;
        }

        public float GetProgress()
        {
            if (ActiveSteps == null || ActiveSteps.Count == 0) return 0f;
            return (float)CurrentStepIndex / ActiveSteps.Count;
        }

        #endregion
    }
}
