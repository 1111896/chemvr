using UnityEngine;
using ChemistryLab.Chemistry;

namespace ChemistryLab.Core
{
    /// <summary>
    /// 实验特效自动挂载器：运行时扫描场景中的器材，
    /// 自动挂载旧器材的指示剂组件，
    /// 无需在编辑器中手动配置。
    /// </summary>
    public class AutoEffectAttacher : MonoBehaviour
    {
        private static AutoEffectAttacher _instance;
        private bool _attached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<AutoEffectAttacher>() != null) return;
            var go = new GameObject("AutoEffectAttacher");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AutoEffectAttacher>();
            _instance.Invoke(nameof(AttachAll), 1f); // 等场景初始化完成
        }

        private void AttachAll()
        {
            if (_attached) return;
            _attached = true;

            int count = 0;

            // 扫描所有 LiquidContainer
            foreach (var container in FindObjectsOfType<LiquidContainer>(true))
            {
                if (container == null) continue;

                // 含碱的容器 → 挂载酚酞指示剂
                if (container.type == LiquidType.SodiumHydroxide)
                {
                    if (container.GetComponent<PhenolphthaleinIndicator>() == null)
                    {
                        container.gameObject.AddComponent<PhenolphthaleinIndicator>();
                        count++;
                    }
                }
            }

            Debug.Log($"[ChemVR][特效] 自动挂载 {count} 个特效组件");
        }
    }
}
