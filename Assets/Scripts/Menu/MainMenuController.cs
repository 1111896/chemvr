using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ChemistryLab.Core;

namespace ChemistryLab.Menu
{
    /// <summary>
    /// 主菜单控制器——实验选择界面
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("Header")]
        public TMP_Text titleText;
        public TMP_Text subtitleText;
        public TMP_Text versionText;

        [Header("Experiment Cards")]
        public Transform cardContainer;
        public GameObject cardPrefab;
        public ExperimentDefinition[] experiments;

        [Header("Learning Mode")]
        public TMP_Dropdown modeDropdown;
        public TMP_Text modeDescription;

        [Header("Panels")]
        public GameObject mainPanel;
        public GameObject experimentDetailPanel;
        public TMP_Text detailTitle;
        public TMP_Text detailDescription;
        public TMP_Text detailDifficulty;
        public TMP_Text detailTime;
        public TMP_Text detailSteps;
        public TMP_Text detailSafety;
        public Button startExperimentButton;
        public Button backButton;

        [Header("Style")]
        public Color easyColor = new(0.2f, 0.8f, 0.3f);
        public Color mediumColor = new(1f, 0.7f, 0.2f);
        public Color hardColor = new(1f, 0.2f, 0.2f);

        private ExperimentDefinition _selectedExperiment;
        private readonly List<GameObject> _cardObjects = new();

        void Start()
        {
            InitializeExperiments();
            PopulateCards();

            if (titleText) titleText.text = "ChemVR 化学虚拟实验室";
            if (subtitleText) subtitleText.text = "沉浸式虚拟现实化学实验教学系统";
            if (versionText) versionText.text = "v2.0";

            SetupModeDropdown();
            if (experimentDetailPanel) experimentDetailPanel.SetActive(false);
        }

        private void InitializeExperiments()
        {
            if (experiments != null && experiments.Length > 0) return;

            experiments = new ExperimentDefinition[]
            {
                new()
                {
                    id = "exp_acid_dilution", displayName = "酸稀释与中和反应",
                    description = "学习浓硫酸的正确稀释方法，掌握酸碱中和反应原理，体验真实的实验室操作流程",
                    difficulty = "中等", category = "酸碱反应", estimatedMinutes = 25,
                    themeColor = new Color(0.2f, 0.6f, 1f),
                    requiredReagents = new LiquidType[] { LiquidType.Water, LiquidType.ConcentratedSulfuricAcid, LiquidType.SodiumHydroxide }
                },
                new()
                {
                    id = "exp_neutralization", displayName = "酸碱中和滴定",
                    description = "用已知浓度的酸滴定未知浓度的碱溶液，掌握滴定操作规范，判断反应终点",
                    difficulty = "中等", category = "酸碱反应", estimatedMinutes = 30,
                    themeColor = new Color(0.8f, 0.4f, 0.8f),
                    requiredReagents = new LiquidType[] { LiquidType.HydrochloricAcid, LiquidType.SodiumHydroxide, LiquidType.Phenolphthalein }
                },
                new()
                {
                    id = "exp_precipitation", displayName = "沉淀反应实验",
                    description = "观察硫酸铜与氢氧化钠的沉淀生成，了解复分解反应条件和沉淀颜色判断",
                    difficulty = "简单", category = "沉淀反应", estimatedMinutes = 15,
                    themeColor = new Color(0.1f, 0.5f, 1f),
                    requiredReagents = new LiquidType[] { LiquidType.CopperSulfate, LiquidType.SodiumHydroxide }
                },
                new()
                {
                    id = "exp_gas_generation", displayName = "二氧化碳制取",
                    description = "用碳酸钠与盐酸反应制取CO2，学习气体发生装置和收集方法",
                    difficulty = "简单", category = "气体制备", estimatedMinutes = 20,
                    themeColor = new Color(0.3f, 0.8f, 0.6f),
                    requiredReagents = new LiquidType[] { LiquidType.HydrochloricAcid, LiquidType.SodiumCarbonate }
                },
                new()
                {
                    id = "exp_catalyst_decomposition", displayName = "催化剂分解实验",
                    description = "观察MnO2催化H2O2分解，理解催化剂概念——改变反应速率但本身不变",
                    difficulty = "简单", category = "催化反应", estimatedMinutes = 15,
                    themeColor = new Color(0.5f, 0.7f, 0.2f),
                    requiredReagents = new LiquidType[] { LiquidType.HydrogenPeroxide, LiquidType.ManganeseDioxide }
                },
                new()
                {
                    id = "exp_sodium_water", displayName = "钠与水的反应",
                    description = "观察金属钠与水的剧烈反应——浮、熔、游、响、红五步现象",
                    difficulty = "困难", category = "碱金属", estimatedMinutes = 20,
                    themeColor = new Color(1f, 0.3f, 0.1f),
                    requiredReagents = new LiquidType[] { LiquidType.Water, LiquidType.SodiumMetal }
                },
                new()
                {
                    id = "exp_chlorine_preparation", displayName = "氯气制备",
                    description = "MnO2与浓盐酸加热制Cl2——高危实验，须在通风橱中进行",
                    difficulty = "困难", category = "气体制备", estimatedMinutes = 35,
                    themeColor = new Color(0.9f, 0.2f, 0.4f),
                    requiredReagents = new LiquidType[] { LiquidType.HydrochloricAcid, LiquidType.ManganeseDioxide, LiquidType.SodiumHydroxide }
                },
                new()
                {
                    id = "exp_flame_test", displayName = "焰色反应",
                    description = "观察Na(黄)、K(紫)、Cu(绿)、Sr(红)等金属离子的特征焰色",
                    difficulty = "简单", category = "物质检验", estimatedMinutes = 15,
                    themeColor = new Color(1f, 0.6f, 0.1f),
                    requiredReagents = new LiquidType[] { LiquidType.SodiumChloride, LiquidType.CopperSulfate }
                }
            };
        }

        private void PopulateCards()
        {
            foreach (var obj in _cardObjects) Destroy(obj);
            _cardObjects.Clear();

            foreach (var exp in experiments)
            {
                var card = Instantiate(cardPrefab, cardContainer);
                _cardObjects.Add(card);

                // 设置卡片颜色条
                var stripe = card.transform.Find("ColorStripe")?.GetComponent<Image>();
                if (stripe) stripe.color = exp.themeColor;

                // 设置文本
                var nameText = card.transform.Find("NameText")?.GetComponent<TMP_Text>();
                if (nameText) nameText.text = exp.displayName;

                var diffText = card.transform.Find("DifficultyBadge/DiffText")?.GetComponent<TMP_Text>();
                var diffBg = card.transform.Find("DifficultyBadge")?.GetComponent<Image>();
                if (diffText)
                {
                    diffText.text = exp.difficulty;
                    if (diffBg)
                    {
                        diffBg.color = exp.difficulty switch
                        {
                            "简单" => easyColor, "中等" => mediumColor, "困难" => hardColor, _ => Color.gray
                        };
                    }
                }

                var descText = card.transform.Find("DescText")?.GetComponent<TMP_Text>();
                if (descText)
                {
                    string shortDesc = exp.description.Length > 40
                        ? exp.description[..40] + "..."
                        : exp.description;
                    descText.text = shortDesc;
                }

                var catText = card.transform.Find("CategoryText")?.GetComponent<TMP_Text>();
                if (catText) catText.text = $"{exp.category}  ·  {exp.estimatedMinutes}分钟";

                var btn = card.GetComponent<Button>();
                if (btn)
                {
                    var expCopy = exp;
                    btn.onClick.AddListener(() => ShowExperimentDetail(expCopy));
                }
            }
        }

        private void ShowExperimentDetail(ExperimentDefinition exp)
        {
            _selectedExperiment = exp;
            if (mainPanel) mainPanel.SetActive(false);
            if (experimentDetailPanel) experimentDetailPanel.SetActive(true);

            if (detailTitle) { detailTitle.text = exp.displayName; detailTitle.color = exp.themeColor; }
            if (detailDescription) detailDescription.text = exp.description;
            if (detailDifficulty) detailDifficulty.text = $"难度：{exp.difficulty}";
            if (detailTime) detailTime.text = $"预计时长：{exp.estimatedMinutes} 分钟";
            if (detailSafety)
            {
                bool hasDanger = exp.difficulty == "困难";
                detailSafety.text = hasDanger ? "安全提示：本实验包含高危操作，请严格遵循安全指引" : "本实验风险较低，适合基础练习";
                detailSafety.color = hasDanger ? hardColor : easyColor;
            }

            if (startExperimentButton)
            {
                startExperimentButton.onClick.RemoveAllListeners();
                startExperimentButton.onClick.AddListener(StartExperiment);
            }
        }

        public void StartExperiment()
        {
            if (_selectedExperiment == null) return;

            ExperimentBridge.CurrentExperimentId = _selectedExperiment.id;
            ExperimentBridge.SelectedMode = modeDropdown != null
                ? (Core.LearningMode)modeDropdown.value
                : Core.LearningMode.Guided;

            var transition = FindObjectOfType<SceneTransitionManager>();
            if (transition != null)
                transition.LoadScene("SampleScene");
            else
                UnityEngine.SceneManagement.SceneManager.LoadScene("SampleScene");
        }

        public void BackToMenu()
        {
            if (experimentDetailPanel) experimentDetailPanel.SetActive(false);
            if (mainPanel) mainPanel.SetActive(true);
            _selectedExperiment = null;
        }

        private void SetupModeDropdown()
        {
            if (modeDropdown == null) return;

            modeDropdown.ClearOptions();
            modeDropdown.AddOptions(new List<string> { "引导模式 (推荐)", "半自主模式", "全自主模式" });
            modeDropdown.onValueChanged.AddListener(OnModeChanged);
            OnModeChanged(0);
        }

        private void OnModeChanged(int index)
        {
            if (modeDescription == null) return;
            modeDescription.text = index switch
            {
                0 => "系统逐步引导操作，适合初学者",
                1 => "可自由操作，出现问题时会提示",
                2 => "完全自由探索，仅在危险时干预",
                _ => ""
            };
        }
    }
}
