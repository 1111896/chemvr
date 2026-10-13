using System;
using System.Collections.Generic;
using UnityEngine;
using ChemistryLab;
using ChemistryLab.Core;
using ChemistryLab.Stations;

namespace ChemistryLab.UI
{
    /// <summary>
    /// 实验场景裁剪：选中实验后只保留该实验需要的器皿/试剂/通风橱，
    /// 其余隐藏；切换/重置实验自动恢复。桌面 Play 与 VR 通用。
    /// 安全器材、助教、氛围对象永远保留（不参与裁剪）。
    /// </summary>
    public class ChemVRExperimentStage : MonoBehaviour
    {
        private ExperimentFlowController _flow;
        private bool _subscribed;
        private bool _hasSelectionOverride;
        private bool _hasAppliedStage;
        private string _selectedExperimentId = "";
        private string _appliedExperimentId = "";

        // 玻璃器皿关键词分组（ChemVR Glassware * 对象名匹配）
        private static readonly string[] GlassGroups =
        {
            "Erlenmeyer", "Test Tube", "Round", "Funnel", "Cylinder",
            "Beaker", "Florence", "Burette", "Dish"
        };

        // 通风橱关键词（对象名匹配）
        private static readonly string[] HoodKeywords = { "hood", "fume", "vent", "chimney", "通风", "橱" };

        // 钠块等固体对象关键词
        private static readonly string[] SodiumKeywords = { "sodium", "na metal", "钠" };

        private readonly List<GameObject> _managed = new List<GameObject>();
        private readonly Dictionary<GameObject, bool> _visibilityBeforeStage = new Dictionary<GameObject, bool>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.RuntimeSceneFallbacksEnabled) return;
            if (FindObjectOfType<ChemVRExperimentStage>() != null) return;
            var go = new GameObject("ChemVRExperimentStage");
            go.AddComponent<ChemVRExperimentStage>();
        }

        private void Start()
        {
            Subscribe();
            ApplyStage();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _flow = FindObjectOfType<ExperimentFlowController>();
            if (_flow == null) return;
            _flow.OnExperimentStarted += HandleExperimentStarted;
            _flow.OnExperimentCompleted += HandleExperimentEnded;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || _flow == null) return;
            _flow.OnExperimentStarted -= HandleExperimentStarted;
            _flow.OnExperimentCompleted -= HandleExperimentEnded;
            _subscribed = false;
        }

        private void HandleExperimentStarted(string experimentId)
        {
            _hasSelectionOverride = true;
            _selectedExperimentId = experimentId ?? "";
            _hasAppliedStage = false;
            ApplyStage();
        }

        private void HandleExperimentEnded(string experimentId, float totalScore)
        {
            _hasAppliedStage = false;
            ApplyStage();
        }

        public void SetSelectedExperiment(string experimentId)
        {
            _hasSelectionOverride = true;
            _selectedExperimentId = experimentId ?? "";
            if (_flow == null) _flow = FindObjectOfType<ExperimentFlowController>();
            _hasAppliedStage = false;
            ApplyStage();
        }

        public void Refresh()
        {
            _hasAppliedStage = false;
            ApplyStage();
        }

        private void ApplyStage()
        {
            if (_flow == null) _flow = FindObjectOfType<ExperimentFlowController>();
            string id = _hasSelectionOverride ? _selectedExperimentId :
                (_flow != null && _flow.CurrentExperiment != null ? _flow.CurrentExperiment.id : "");

            // 选择面板阶段、重置阶段以及实验完成后都必须保留完整实验室。
            // 旧逻辑在 id 为空时仍按裁剪规则执行（keepAll 默认 false），
            // 会把全部站点和器材隐藏，导致相机只剩墙柜且无法传送/抓取。
            bool experimentActive = _flow != null && _flow.IsExperimentActive &&
                _flow.CurrentExperiment != null && !string.IsNullOrEmpty(id);
            if (!experimentActive)
            {
                if (_hasAppliedStage) RestoreManagedVisibility();
                _hasAppliedStage = true;
                _appliedExperimentId = "";
                ApplyStationStage("");
                return;
            }

            if (_hasAppliedStage && id == _appliedExperimentId) return;
            if (_hasAppliedStage) RestoreManagedVisibility();
            _hasAppliedStage = true;
            _appliedExperimentId = id;

            StageRules rules = ResolveRules(id);
            ApplyRules(rules);
            ApplyStationStage(id);
        }

        private class StageRules
        {
            public bool keepAll;
            public HashSet<string> keepGlass = new HashSet<string>();
            public HashSet<LiquidType> keepLiquids = new HashSet<LiquidType>();
            public HashSet<string> keepNameKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public bool keepHood;
        }

        private StageRules ResolveRules(string id)
        {
            var rules = new StageRules();
            ExperimentDefinition definition = null;
            if (_flow != null && _flow.availableExperiments != null)
            {
                foreach (ExperimentDefinition candidate in _flow.availableExperiments)
                    if (candidate != null && candidate.id == id) { definition = candidate; break; }
            }
            if (definition != null && definition.requiredReagents != null)
                foreach (LiquidType reagent in definition.requiredReagents) rules.keepLiquids.Add(reagent);

            switch (id)
            {
                case "exp_acid_dilution":
                    rules.keepGlass.UnionWith(new[] { "Beaker", "Cylinder" });
                    break;
                case "exp_neutralization":
                    rules.keepGlass.UnionWith(new[] { "Burette", "Erlenmeyer", "Cylinder" });
                    break;
                case "exp_precipitation":
                    rules.keepGlass.UnionWith(new[] { "Test Tube", "Beaker" });
                    break;
                case "exp_gas_generation":
                    rules.keepGlass.UnionWith(new[] { "Round", "Erlenmeyer" });
                    break;
                case "exp_catalyst_decomposition":
                    rules.keepGlass.UnionWith(new[] { "Test Tube", "Cylinder", "Erlenmeyer" });
                    break;
                case "exp_chlorine_preparation":
                    rules.keepGlass.UnionWith(new[] { "Round", "Erlenmeyer" });
                    rules.keepHood = true;
                    break;
                case "exp_sodium_water":
                    rules.keepGlass.UnionWith(new[] { "Beaker", "Dish" });
                    rules.keepNameKeywords.UnionWith(new[] { "sodium", "na metal", "钠" });
                    break;
                case "exp_flame_test":
                    rules.keepGlass.UnionWith(new[] { "Dish", "Test Tube" });
                    break;
            }
            return rules;
        }

        private void ApplyRules(StageRules rules)
        {
            _managed.Clear();
            if (rules.keepAll)
            {
                ShowAllManaged();
                return;
            }

            // 玻璃器皿
            GameObject[] all = UnityEngine.Object.FindObjectsOfType<GameObject>(true);
            foreach (GameObject go in all)
            {
                if (go == null || !go.name.StartsWith("ChemVR Glassware ")) continue;
                if (IsInStation(go.transform)) continue; // 站台器材由站台联动控制
                _managed.Add(go);
                bool keep = false;
                foreach (string group in GlassGroups)
                {
                    if (go.name.Contains(group)) { keep = rules.keepGlass.Contains(group); break; }
                }
                SetManagedActive(go, keep);
            }

            // 试剂容器（LiquidContainer）
            LiquidContainer[] containers = UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true);
            foreach (LiquidContainer c in containers)
            {
                if (c == null || c.gameObject == null) continue;
                if (IsInStation(c.transform)) continue; // 站台试剂瓶由站台联动控制
                if (c.gameObject.name.StartsWith("ChemVR Glassware ")) continue; // 器皿由上面统一裁剪
                _managed.Add(c.gameObject);
                bool keep = rules.keepLiquids.Contains(c.type) || MatchesKeyword(c.gameObject.name, rules.keepNameKeywords);
                SetManagedActive(c.gameObject, keep);
            }

            // 通风橱（只裁剪、不显示时隐藏；保留时不动）
            foreach (GameObject go in all)
            {
                if (go == null || go.name.StartsWith("ChemVR Glassware ")) continue;
                if (IsInStation(go.transform)) continue;
                if (go.GetComponent<LiquidContainer>() != null) continue;
                if (!MatchesKeyword(go.name, HoodKeywords)) continue;
                _managed.Add(go);
                SetManagedActive(go, rules.keepHood);
            }
        }

        private void ApplyStationStage(string experimentId)
        {
            foreach (ChemVRStationRef station in UnityEngine.Object.FindObjectsOfType<ChemVRStationRef>(true))
            {
                if (station == null) continue;
                bool isCurrent = !string.IsNullOrEmpty(experimentId) && station.experimentId == experimentId;
                // 保留所有站点和其传送/交互承载，只用铭牌与平台发光表达当前实验。
                // 禁用其它站点会连带关闭可移动区域，造成“选完实验后啥也动不了”。
                station.SetHighlight(isCurrent);
            }
        }

        private void ShowAllManaged()
        {
            // 恢复所有被裁剪对象（未选实验时桌面保持完整）
            GameObject[] all = UnityEngine.Object.FindObjectsOfType<GameObject>(true);
            foreach (GameObject go in all)
            {
                if (go == null) continue;
                if (IsInStation(go.transform)) continue; // 站台由 ApplyStationStage 控制
                if (go.name.StartsWith("ChemVR Glassware ") ||
                    (go.GetComponent<LiquidContainer>() != null) ||
                    MatchesKeyword(go.name, HoodKeywords))
                {
                    if (!go.activeSelf) go.SetActive(true);
                }
            }
        }

        /// <summary>恢复本次裁剪前所有受管对象的可见性</summary>
        private void RestoreManagedVisibility()
        {
            foreach (var kvp in _visibilityBeforeStage)
            {
                if (kvp.Key != null && kvp.Key.activeSelf != kvp.Value)
                    kvp.Key.SetActive(kvp.Value);
            }
            _visibilityBeforeStage.Clear();
            _managed.Clear();
        }

        /// <summary>设置受管对象激活状态，并记录裁剪前的原始状态</summary>
        private void SetManagedActive(GameObject go, bool active)
        {
            if (go == null) return;
            if (!_visibilityBeforeStage.ContainsKey(go))
                _visibilityBeforeStage[go] = go.activeSelf;
            if (go.activeSelf != active) go.SetActive(active);
        }

        private static bool IsInStation(Transform t)
        {
            return t != null && t.GetComponentInParent<ChemistryLab.Stations.ChemVRStationRef>() != null;
        }

        private static bool MatchesKeyword(string name, System.Collections.Generic.IEnumerable<string> keywords)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (string k in keywords)
            {
                if (name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }
    }
}
