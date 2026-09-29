using System.Collections.Generic;
using UnityEngine;
using ChemistryLab.Core;
using UnityEngine.UI;
using TMPro;

namespace ChemistryLab
{
    /// <summary>
    /// 快捷实验环境搭建向导——自动配置场景中的器材组件
    /// </summary>
    public class LabSetupWizard : MonoBehaviour
    {
        [Header("Config")]
        [SerializeField] private AppConfig config;

        void Awake()
        {
            if (config == null) config = AppConfig.Load();
        }

        [ContextMenu("1. 一键安装实验系统")]
        public void SetupLabSystem()
        {
            var labManager = GameObject.Find("LabManager") ?? new GameObject("LabManager");

            EnsureGlobal<ServiceLocator>(labManager);
            EnsureGlobal<Visualizer>(labManager);
            EnsureGlobal<ExperimentMonitor>(labManager);
            EnsureGlobal<AI.AIQuestionAnswering>(labManager);
            EnsureGlobal<Interaction.VRHapticsManager>(labManager);
            EnsureGlobal<ExperimentFlowController>(labManager);
            EnsureGlobal<AI.DangerWarningController>(labManager);
            EnsureGlobal<AI.ComputerVisionRecognizer>(labManager);
            EnsureGlobal<AI.VoiceRecognitionManager>(labManager);
            EnsureGlobal<AI.AutonomousLearningSystem>(labManager);

            Debug.Log("<color=green><b> 系统逻辑初始化成功！</b></color>");
        }

        [ContextMenu("2. 一键生成 VR UI")]
        public void GenerateVRUI()
        {
            var labManager = GameObject.Find("LabManager");
            if (labManager == null) { Debug.LogError("请先执行第一步！"); return; }

            var uiObj = GameObject.Find("VR_LabUI") ?? new GameObject("VR_LabUI");
            var canvas = uiObj.GetComponent<Canvas>() ?? uiObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.transform.localScale = Vector3.one * 0.0018f;
            if (uiObj.GetComponent<CanvasScaler>() == null) uiObj.AddComponent<CanvasScaler>();
            if (uiObj.GetComponent<GraphicRaycaster>() == null) uiObj.AddComponent<GraphicRaycaster>();
            uiObj.GetComponent<RectTransform>().sizeDelta = new Vector2(1000, 680);
            var vrUI = uiObj.GetComponent<UI.VRWorldSpaceUI>() ?? uiObj.AddComponent<UI.VRWorldSpaceUI>();
            vrUI.mainPanel = uiObj;
            vrUI.mainCanvas = canvas;
            Debug.Log("<color=green><b> VR 世界空间 UI 已生成！</b></color>");
        }

        [ContextMenu("3. 自动配置场景器材")]
        public void AutoConfigEquipment()
        {
            // Imported laboratory assets are often assembled from hundreds of mesh
            // fragments. Turning every matching fragment into a rigidbody and a
            // liquid container creates unstable physics and lets the user grab
            // decorative furniture. The presentation station is the only physical
            // interaction surface, with purpose-built vessels and simple colliders.
            Interaction.RuntimeLabBuilder.BuildInteractiveLab();

            var containers = FindObjectsOfType<LiquidContainer>(true);
            Interaction.RuntimeLabBuilder.ConfigureExistingLabEquipment();

            int count = 0;
            foreach (var container in containers)
            {
                if (container == null) continue;
                count++;
            }

            Debug.Log($"<color=green><b> 已配置 {count} 个演示实验器材；环境模型保持为非交互展示对象。</b></color>");
        }

        [ContextMenu("5. 检查场景配置")]
        public void ValidateLabSetup()
        {
            var missing = new List<string>();
            CheckService<ServiceLocator>(missing, "ServiceLocator");
            CheckService<Visualizer>(missing, "Visualizer");
            CheckService<ExperimentMonitor>(missing, "ExperimentMonitor");
            CheckService<ExperimentFlowController>(missing, "ExperimentFlowController");
            CheckService<AI.DangerWarningController>(missing, "DangerWarningController");
            CheckService<AI.AIQuestionAnswering>(missing, "AIQuestionAnswering");
            CheckService<AI.ComputerVisionRecognizer>(missing, "ComputerVisionRecognizer");
            CheckService<AI.VoiceRecognitionManager>(missing, "VoiceRecognitionManager");
            CheckService<UI.VRWorldSpaceUI>(missing, "VRWorldSpaceUI");

            var flow = FindObjectOfType<ExperimentFlowController>();
            if (flow != null)
            {
                if (flow.guidancePanel == null) missing.Add("ExperimentFlowController.guidancePanel");
                if (flow.selectionPanel == null) missing.Add("ExperimentFlowController.selectionPanel");
                if (flow.completePanel == null) missing.Add("ExperimentFlowController.completePanel");
                if (flow.availableExperiments == null || flow.availableExperiments.Length == 0) missing.Add("ExperimentFlowController.availableExperiments");
            }

            if (missing.Count == 0)
            {
                Debug.Log("<color=green><b> 场景配置完整，可进入 VR 实验联调。</b></color>");
            }
            else
            {
                Debug.LogWarning("<color=yellow><b>场景配置缺少以下内容：</b></color>\n" + string.Join("\n", missing));
            }
        }

        private static void CheckService<T>(List<string> missing, string label) where T : Component
        {
            if (FindObjectOfType<T>() == null) missing.Add(label);
        }

        private static T EnsureGlobal<T>(GameObject host) where T : Component
        {
            var existing = FindObjectOfType<T>();
            if (existing != null) return existing;
            return host.AddComponent<T>();
        }

        private void AutoAssignLiquid(GameObject obj, LiquidContainer container)
        {
            var n = obj.name.ToLower();
            if (n.Contains("water")) { container.type = LiquidType.Water; container.volume = container.maxVolume * 0.6f; container.liquidColor = LiquidContainer.GetDefaultColor(LiquidType.Water); }
            else if (n.Contains("sulfuric") || n.Contains("h2so4")) { container.type = LiquidType.ConcentratedSulfuricAcid; container.volume = container.maxVolume * 0.4f; container.liquidColor = LiquidContainer.GetDefaultColor(LiquidType.ConcentratedSulfuricAcid); }
            else if (n.Contains("hydrochloric") || n.Contains("hcl")) { container.type = LiquidType.HydrochloricAcid; container.volume = container.maxVolume * 0.4f; container.liquidColor = LiquidContainer.GetDefaultColor(LiquidType.HydrochloricAcid); }
            else if (n.Contains("naoh") || n.Contains("sodium hydroxide")) { container.type = LiquidType.SodiumHydroxide; container.volume = container.maxVolume * 0.4f; container.liquidColor = LiquidContainer.GetDefaultColor(LiquidType.SodiumHydroxide); }
            else if (n.Contains("cuso4") || n.Contains("copper")) { container.type = LiquidType.CopperSulfate; container.volume = container.maxVolume * 0.3f; container.liquidColor = LiquidContainer.GetDefaultColor(LiquidType.CopperSulfate); }
            container.UpdateVisuals();
        }
    }
}
