using UnityEngine;
using ChemistryLab.Core;
using ChemistryLab.AI;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 氯气发生器（任务书 3.2）：发生器烧瓶（LiquidContainer，初始含高锰酸钾固体）。
    /// 当检测到倒入盐酸（onLiquidChanged → HydrochloricAcid）时：
    ///   - 通风橱门未开 → 本地 Critical 拦截（dangerType="氯气泄漏"）并上报；
    ///   - 橱门已开 → 播放氯气粒子（限橱内），并推进氯气制备步骤。
    /// </summary>
    [RequireComponent(typeof(LiquidContainer))]
    public class ChlorineGenerator : MonoBehaviour
    {
        [Tooltip("通风橱（未开拦截制氯）")]
        public ChlorineFumeHood hood;
        [Tooltip("氯气粒子（黄绿色，限定在橱内）")]
        public ParticleSystem chlorineParticles;
        [Tooltip("发生器位置（用于危险上报坐标）")]
        public Transform reportPosition;

        private LiquidContainer _flask;
        private bool _reactionStarted;

        void Awake()
        {
            _flask = GetComponent<LiquidContainer>();
            if (_flask != null) _flask.onLiquidChanged += OnFlaskChanged;
        }

        void OnDestroy()
        {
            if (_flask != null) _flask.onLiquidChanged -= OnFlaskChanged;
        }

        private void OnFlaskChanged(LiquidContainer container)
        {
            if (container.type != LiquidType.HydrochloricAcid) return;
            if (container.volume < 10f) return;

            Vector3 pos = reportPosition != null ? reportPosition.position : transform.position;

            if (hood != null && !hood.IsOpen)
            {
                // 本地 Critical 拦截：未开橱门制氯气 → 氯气泄漏
                _reactionStarted = false;
                var danger = ServiceLocator.Get<DangerWarningController>();
                if (danger != null)
                {
                    danger.TriggerDangerWarning(
                        DangerLevel.Critical,
                        "通风橱未开启！禁止直接制备氯气：氯气有毒，必须在通风橱内进行。",
                        pos,
                        "MnO2+4HCl(浓)->MnCl2+Cl2(g)+2H2O",
                        "氯气泄漏");
                }
                else
                {
                    Debug.LogError("[ChemVR][氯气] 未开通风橱制氯气被拦截（DangerWarningController 不可用）");
                }
                return;
            }

            // 橱门已开 → 生成氯气（黄绿色粒子限橱内）
            if (chlorineParticles != null && !chlorineParticles.isPlaying)
            {
                chlorineParticles.Play();
            }
            if (!_reactionStarted)
            {
                _reactionStarted = true;
                ServiceLocator.Get<ExperimentFlowController>()?.CheckAction("pour", LiquidType.HydrochloricAcid, LiquidType.PotassiumPermanganate);
            }
        }

        /// <summary>
        /// 供编辑器/调试：直接触发一次反应判定。
        /// </summary>
        public void ForceReactionCheck()
        {
            if (_flask != null) OnFlaskChanged(_flask);
        }
    }
}
