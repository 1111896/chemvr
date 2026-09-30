using System;
using System.Collections.Generic;
using UnityEngine;
using ChemistryLab;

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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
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
            ApplyStage();
        }

        private void HandleExperimentEnded(string experimentId, float totalScore)
        {
            ApplyStage();
        }

        public void Refresh()
        {
            ApplyStage();
        }

        private void ApplyStage()
        {
            if (_flow == null) return;
            string id = _flow.CurrentExperiment != null ? _flow.CurrentExperiment.id : "";
            if (id == _appliedExperimentId) return;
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
            switch (id)
            {
                case "exp_acid_dilution":
                    rules.keepGlass.Add("Beaker");
                    rules.keepGlass.Add("Cylinder");
                    rules.keepLiquids.Add(LiquidType.Water);
                    rules.keepLiquids.Add(LiquidType.ConcentratedSulfuricAcid);
                    rules.keepLiquids.Add(LiquidType.SodiumHydroxide);
                    rules.keepHood = false;
                    break;

                case "exp_chlorine_preparation":
                    rules.keepGlass.Add("Round");      // 圆底烧瓶（氯气发生）
                    rules.keepGlass.Add("Erlenmeyer"); // 锥形瓶（尾气吸收）
                    rules.keepLiquids.Add(LiquidType.HydrochloricAcid);
                    rules.keepLiquids.Add(LiquidType.PotassiumPermanganate);
                    rules.keepLiquids.Add(LiquidType.ManganeseDioxide);
                    rules.keepNameKeywords.Add("kmno4");
                    rules.keepNameKeywords.Add("高锰");
                    rules.keepHood = true;
                    break;

                case "exp_sodium_water":
                    rules.keepGlass.Add("Beaker");
                    rules.keepLiquids.Add(LiquidType.Water);
                    rules.keepNameKeywords.Add("sodium");
                    rules.keepNameKeywords.Add("na metal");
                    rules.keepNameKeywords.Add("钠");
                    rules.keepHood = false;
                    break;

                default:
                    // 未选中/未知：全部显示
                    rules.keepAll = true;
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
                if (go.activeSelf != keep) go.SetActive(keep);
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
                if (c.gameObject.activeSelf != keep) c.gameObject.SetActive(keep);
            }

            // 通风橱（只裁剪、不显示时隐藏；保留时不动）
            foreach (GameObject go in all)
            {
                if (go == null || go.name.StartsWith("ChemVR Glassware ")) continue;
                if (IsInStation(go.transform)) continue;
                if (go.GetComponent<LiquidContainer>() != null) continue;
                if (!MatchesKeyword(go.name, HoodKeywords)) continue;
                _managed.Add(go);
                if (go.activeSelf != rules.keepHood) go.SetActive(rules.keepHood);
            }
        }

        private void ApplyStationStage(string experimentId)
        {
            // 导师实验站联动：选中实验 → 该站高亮，其它站器材隐藏（导师立绘保留）
            foreach (ChemistryLab.Stations.ChemVRStationRef station in
                     UnityEngine.Object.FindObjectsOfType<ChemistryLab.Stations.ChemVRStationRef>(true))
            {
                if (station == null) continue;
                bool isCurrent = station.experimentId == experimentId;
                station.SetHighlight(isCurrent);
                foreach (GameObject prop in station.props)
                {
                    if (prop == null) continue;
                    bool keep = string.IsNullOrEmpty(experimentId) || isCurrent;
                    if (prop.activeSelf != keep) prop.SetActive(keep);
                }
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
