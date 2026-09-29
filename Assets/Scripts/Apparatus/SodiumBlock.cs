using UnityEngine;
using ChemistryLab.Core;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 金属钠块（任务书 3.3）：仅可被镊子夹取（ToolRequiredGrabInteractable）。
    /// 被镊子夹起完成 pick 步骤（钠水实验 step1）；落入水槽由 WaterTrough 检测并触发反应。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class SodiumBlock : MonoBehaviour
    {
        [Tooltip("是否已被夹取过（step1 完成判定）")]
        public bool hasBeenPicked = false;

        [Tooltip("被夹取抬起高度阈值")]
        public float pickHeight = 0.08f;

        private Vector3 _grabStartPos;
        private bool _wasGrabbed;

        void OnEnable()
        {
            // 供 ToolRequiredGrabInteractable 持有者回调
        }

        void Update()
        {
            // 简化拾取判定：镊子通过 FixedJoint 夹持，钠块 y 高于拾取阈值即算夹起
            if (!hasBeenPicked && transform.position.y > pickHeight)
            {
                hasBeenPicked = true;
                Debug.Log("[ChemVR][钠块] 已用镊子取用金属钠");
                ServiceLocator.Get<ExperimentFlowController>()?.CheckAction("pick", null, null);
            }
        }
    }
}
