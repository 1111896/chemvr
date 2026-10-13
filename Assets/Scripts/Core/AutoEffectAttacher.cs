using UnityEngine;
using ChemistryLab.Apparatus;
using ChemistryLab.Chemistry;

namespace ChemistryLab.Core
{
    /// <summary>
    /// 实验特效自动挂载器：运行时扫描场景中的器材，
    /// 自动挂载对应的特效组件（酸稀释、酚酞、钠水、氯气等），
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

                // 含酸或水的容器 → 挂载酸稀释特效
                if (container.type == LiquidType.ConcentratedSulfuricAcid ||
                    container.type == LiquidType.Water ||
                    container.type == LiquidType.DiluteSulfuricAcid)
                {
                    if (container.GetComponent<AcidDilutionEffect>() == null)
                    {
                        container.gameObject.AddComponent<AcidDilutionEffect>();
                        count++;
                    }
                }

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

            // 扫描水槽 → 钠水反应特效已在 WaterTrough 中
            foreach (var trough in FindObjectsOfType<WaterTrough>(true))
            {
                // WaterTrough 已有增强版特效，无需额外挂载
            }

            // 扫描氯气发生器 → 氯气制备特效已在 ChlorineGenerator 中
            foreach (var gen in FindObjectsOfType<ChlorineGenerator>(true))
            {
                // ChlorineGenerator 已有增强版特效
            }

            Debug.Log($"[ChemVR][特效] 自动挂载 {count} 个特效组件");
        }
    }
}
