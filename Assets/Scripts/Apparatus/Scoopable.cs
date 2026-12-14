using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using ChemistryLab.Core;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 药勺（任务书 3.4 Scoopable 简化版）：勺入粉末瓶 trigger 自动装填（勺头粉末量），
    /// 倾勺入目标容器按克数转移并触发 scoop 步骤；固体只走 scoop，不进液体管线。
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class Scoopable : MonoBehaviour
    {
        [Tooltip("药勺根部（XRGrabInteractable 所在对象）")]
        public Transform spoonRoot;
        [Tooltip("勺头当前粉末克数")]
        public float powderAmount = 0f;
        [Tooltip("单次最大装填克数")]
        public float maxScoop = 3f;
        public SolidSubstance scoopedSubstance = SolidSubstance.None;

        private SphereCollider _tipCollider;
        private bool _spoonSelected;

        public void BeginDesktopGrab()
        {
            _spoonSelected = true;
        }

        public void EndDesktopGrab()
        {
            _spoonSelected = false;
        }

        /// <summary>
        /// Completes the solid-transfer interaction from the desktop HUD when
        /// the learner is demonstrating a station without a VR controller.
        /// The same source/sink data and flow check are used as the physical
        /// trigger path; this is not a score-only shortcut.
        /// </summary>
        public bool TryDesktopTransfer()
        {
            SolidSource source = FindObjectOfType<SolidSource>();
            SolidSink sink = FindObjectOfType<SolidSink>();
            if (source == null || sink == null || source.amount <= 0f ||
                source.substance == SolidSubstance.None)
                return false;

            float take = Mathf.Min(maxScoop, source.amount);
            source.amount -= take;
            powderAmount = take;
            scoopedSubstance = source.substance;
            sink.AddSolid(scoopedSubstance, powderAmount);

            Debug.Log($"[ChemVR][药勺] 桌面演示转移 {powderAmount:F1}g {scoopedSubstance}");
            ServiceLocator.Get<ExperimentFlowController>()?.CheckAction("scoop", null, null);
            powderAmount = 0f;
            scoopedSubstance = SolidSubstance.None;
            return true;
        }

        void Awake()
        {
            _tipCollider = GetComponent<SphereCollider>();
            _tipCollider.isTrigger = true;
            _tipCollider.radius = 0.02f;

            if (spoonRoot == null) spoonRoot = transform.root;
            var grab = spoonRoot.GetComponentInParent<XRGrabInteractable>();
            if (grab != null)
            {
                grab.selectEntered.AddListener(_ => _spoonSelected = true);
                grab.selectExited.AddListener(_ => _spoonSelected = false);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (!_spoonSelected) return;

            // 粉末瓶（固体源）
            var source = other.GetComponentInParent<SolidSource>();
            if (source != null && source.substance != SolidSubstance.None && source.amount > 0f && powderAmount <= 0f)
            {
                float take = Mathf.Min(maxScoop, source.amount);
                source.amount -= take;
                powderAmount = take;
                scoopedSubstance = source.substance;
                Debug.Log($"[ChemVR][药勺] 装填 {take:F1}g {scoopedSubstance}");
                return;
            }

            // 目标容器：倒入固体 → 克数转移 + 完成 scoop 步骤
            var sink = other.GetComponentInParent<SolidSink>();
            if (sink != null && powderAmount > 0f)
            {
                sink.AddSolid(scoopedSubstance, powderAmount);
                Debug.Log($"[ChemVR][药勺] 转移 {powderAmount:F1}g {scoopedSubstance} → {sink.name}");
                var flow = ServiceLocator.Get<ExperimentFlowController>();
                flow?.CheckAction("scoop", null, null);
                powderAmount = 0f;
                scoopedSubstance = SolidSubstance.None;
            }
        }
    }
}
