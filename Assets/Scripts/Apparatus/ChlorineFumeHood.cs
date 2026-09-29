using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using ChemistryLab.Core;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 通风橱（任务书 3.2）：滑动玻璃门 + 门把手（XRSimpleInteractable 拉动开关门）。
    /// 门打开完成 openDoor 步骤（氯气实验 step0）；未开橱门制氯气由 ChlorineGenerator 拦截。
    /// </summary>
    public class ChlorineFumeHood : MonoBehaviour
    {
        [Tooltip("滑动门 Transform")]
        public Transform slidingDoor;
        [Tooltip("门闭合 Y")]
        public float closedY = 0.05f;
        [Tooltip("门开启 Y")]
        public float openY = 0.85f;
        [Tooltip("开门速度")]
        public float doorSpeed = 1.2f;

        public bool IsOpen { get; private set; }

        private bool _targetOpen;

        void Awake()
        {
            _targetOpen = IsOpen;
            if (slidingDoor != null)
            {
                var local = slidingDoor.localPosition;
                local.y = IsOpen ? openY : closedY;
                slidingDoor.localPosition = local;
            }
        }

        void Update()
        {
            if (slidingDoor == null) return;
            float targetY = _targetOpen ? openY : closedY;
            var local = slidingDoor.localPosition;
            float nextY = Mathf.MoveTowards(local.y, targetY, doorSpeed * Time.deltaTime);
            local.y = nextY;
            slidingDoor.localPosition = local;

            bool nowOpen = nextY > (closedY + openY) * 0.5f;
            if (nowOpen != IsOpen)
            {
                IsOpen = nowOpen;
                if (IsOpen)
                {
                    Debug.Log("[ChemVR][通风橱] 橱门已打开");
                    ServiceLocator.Get<ExperimentFlowController>()?.CheckAction("openDoor", null, null);
                }
            }
        }

        /// <summary>
        /// 门把手交互：抓取把手切换开/关。
        /// </summary>
        public void ToggleDoor()
        {
            _targetOpen = !_targetOpen;
        }
    }
}
