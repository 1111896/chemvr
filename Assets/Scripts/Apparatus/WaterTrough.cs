using UnityEngine;
using ChemistryLab.Core;
using ChemistryLab.AI;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 水槽（任务书 3.3）：钠块落入水槽（trigger）→ 完成"投入水中"步骤（pick 动作链），
    /// 并播放简化的钠水反应视觉（发光小球 + 橙黄闪光 + 气泡粒子）。
    /// 危险闭环：投入即视为在受控安全观察条件下进行（防护挡板就位）。
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class WaterTrough : MonoBehaviour
    {
        [Tooltip("钠块标签")]
        public string sodiumTag = "SodiumBlock";
        [Tooltip("反应视觉（粒子/光）")]
        public ParticleSystem reactionVFX;
        [Tooltip("是否已触发反应（防重复计分）")]
        public bool reactionTriggered = false;

        private BoxCollider _trigger;
        private DangerWarningController _danger;
        private DangerWarningEvent _pendingEvent;
        private Rigidbody _pendingSodium;
        private Vector3 _safePosition;

        void Awake()
        {
            _trigger = GetComponent<BoxCollider>();
            _trigger.isTrigger = true;
            _danger = ServiceLocator.Get<DangerWarningController>();
            if (_danger == null) _danger = FindObjectOfType<DangerWarningController>();
            if (_danger != null)
            {
                _danger.OnStudentProceeded += HandleDangerProceeded;
                _danger.OnStudentCancelled += HandleDangerCancelled;
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (reactionTriggered || _pendingEvent != null) return;
            if (!other.CompareTag(sodiumTag)) return;

            _pendingSodium = other.attachedRigidbody;
            _safePosition = transform.position + transform.right * 0.55f + Vector3.up * 0.15f;
            if (_danger == null)
            {
                Debug.LogError("[ChemVR][钠水] 危险确认组件未就绪，已阻止反应");
                ReturnSodiumToSafePosition();
                return;
            }

            _danger.TriggerDangerWarning(
                DangerLevel.Critical,
                "金属钠投入水中会剧烈放热并产生氢气。请确认防护罩已就位，并决定是否继续虚拟实验。",
                transform.position,
                "2Na + 2H2O → 2NaOH + H2↑ + 热量",
                "sodium_water");
            _pendingEvent = _danger.GetCurrentDangerEvent();
        }

        private void HandleDangerProceeded(DangerWarningEvent dangerEvent)
        {
            if (_pendingEvent == null || dangerEvent != _pendingEvent) return;
            _pendingEvent = null;
            reactionTriggered = true;
            Debug.Log("[ChemVR][钠水] 已确认安全风险，开始虚拟反应");
            if (reactionVFX != null) reactionVFX.Play();
            ServiceLocator.Get<ExperimentFlowController>()?.CheckAction("pick", null, null);
            _pendingSodium = null;
        }

        private void HandleDangerCancelled(DangerWarningEvent dangerEvent)
        {
            if (_pendingEvent == null || dangerEvent != _pendingEvent) return;
            _pendingEvent = null;
            ReturnSodiumToSafePosition();
        }

        private void ReturnSodiumToSafePosition()
        {
            if (_pendingSodium == null) return;
            if (!_pendingSodium.isKinematic)
            {
                _pendingSodium.velocity = Vector3.zero;
                _pendingSodium.angularVelocity = Vector3.zero;
            }
            _pendingSodium.isKinematic = true;
            _pendingSodium.transform.position = _safePosition;
            _pendingSodium = null;
        }

        void OnDestroy()
        {
            if (_danger != null)
            {
                _danger.OnStudentProceeded -= HandleDangerProceeded;
                _danger.OnStudentCancelled -= HandleDangerCancelled;
            }
        }
    }
}
