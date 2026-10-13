using UnityEngine;
using ChemistryLab;
using ChemistryLab.AI;
using ChemistryLab.Core;
using ChemistryLab.VFX;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// VFX事件桥接器：监听实验流程事件，自动触发对应的视觉特效。
    /// 危险操作 → 屏幕红色警告+震动；实验完成 → 庆祝彩带+闪光；
    /// 反应进行 → 粒子爆发+灯光联动。
    /// </summary>
    public class VFXEventBridge : MonoBehaviour
    {
        private static VFXEventBridge _instance;
        private ExperimentFlowController _flow;
        private DangerWarningController _danger;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<VFXEventBridge>() != null) return;
            var go = new GameObject("VFXEventBridge");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<VFXEventBridge>();
            _instance.Invoke(nameof(Connect), 1.5f);
        }

        private void Connect()
        {
            _flow = FindObjectOfType<ExperimentFlowController>();
            _danger = FindObjectOfType<DangerWarningController>();

            if (_flow != null)
            {
                _flow.OnExperimentCompleted += HandleExperimentCompleted;
                _flow.OnStepCompleted += HandleStepCompleted;
                Debug.Log("[ChemVR][VFX桥接] 已连接实验流程事件");
            }

            if (_danger != null)
            {
                _danger.OnDangerWarning += HandleDangerWarning;
                Debug.Log("[ChemVR][VFX桥接] 已连接危险警告事件");
            }
        }

        private void HandleExperimentCompleted(string experimentId, float score)
        {
            // 实验完成 → 庆祝效果
            AdvancedReactionVFX.Celebrate();
            Debug.Log($"[ChemVR][VFX] 实验完成！得分: {score}，触发庆祝特效");
        }

        private void HandleStepCompleted(int stepIndex, float score)
        {
            // 关键步骤完成 → 轻微震动+闪光
            if (stepIndex > 0)
            {
                AdvancedReactionVFX.Shake(0.1f, 0.015f);
            }
        }

        private void HandleDangerWarning(DangerWarningEvent dangerEvent)
        {
            // 危险操作 → 屏幕红色警告+震动
            AdvancedReactionVFX.DangerWarning(1.5f);
            AdvancedReactionVFX.Shake(0.3f, 0.04f);

            // 根据危险类型触发不同颜色的反应爆发
            Color dangerColor = dangerEvent.level switch
            {
                DangerLevel.Critical => new Color(1f, 0.2f, 0.1f), // 红色
                DangerLevel.Warning => new Color(1f, 0.6f, 0.1f), // 橙色
                DangerLevel.Hint => new Color(1f, 0.9f, 0.3f), // 黄色提示
                _ => new Color(0.5f, 0.8f, 1f) // 蓝色
            };

            AdvancedReactionVFX.ReactionBurst(
                dangerEvent.dangerPosition != Vector3.zero ? dangerEvent.dangerPosition : Vector3.zero,
                dangerColor,
                1.2f
            );

            Debug.Log($"[ChemVR][VFX] 危险警告: {dangerEvent.message}，触发红色警告特效");
        }

        void OnDestroy()
        {
            if (_flow != null)
            {
                _flow.OnExperimentCompleted -= HandleExperimentCompleted;
                _flow.OnStepCompleted -= HandleStepCompleted;
            }
            if (_danger != null)
            {
                _danger.OnDangerWarning -= HandleDangerWarning;
            }
        }
    }
}
