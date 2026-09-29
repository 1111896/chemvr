using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using ChemistryLab.Core;
using ChemistryLab.Interaction;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 固体取用（任务书 3.4）：仅当交互者手持指定工具（镊子/药勺）时可选中。
    /// 否则手柄震动 + 语音/文字提示"请使用镊子/药勺"。
    /// </summary>
    public class ToolRequiredGrabInteractable : XRGrabInteractable
    {
        [Tooltip("所需工具标签：Tweezer / Spatula")]
        public string requiredToolTag = "Tweezer";
        [Tooltip("未持工具时的提示文案")]
        public string hintText = "请先拿起镊子";

        protected override void Awake()
        {
            base.Awake();
            // 确保交互层允许抓取（使用默认抓取层）
            interactionLayers = InteractionLayerMask.GetMask("Default", "Grab");
        }

        public override bool IsSelectableBy(IXRSelectInteractor interactor)
        {
            if (!base.IsSelectableBy(interactor)) return false;

            bool hasTool = IsHoldingRequiredTool(interactor);
            if (!hasTool)
            {
                RejectSelection(interactor);
            }
            return hasTool;
        }

        private bool IsHoldingRequiredTool(IXRSelectInteractor interactor)
        {
            if (interactor == null) return false;

            IXRSelectInteractable held = interactor.GetOldestInteractableSelected();
            if (held == null || held.transform == null) return false;
            return held.transform.CompareTag(requiredToolTag);
        }

        private void RejectSelection(IXRSelectInteractor interactor)
        {
            // 手柄震动提示
            var haptics = ServiceLocator.Get<VRHapticsManager>();
            if (haptics != null)
            {
                haptics.SendDangerHaptic();
            }
            if (interactor is XRRayInteractor ray)
            {
                ray.SendHapticImpulse(0.6f, 0.25f);
            }

            // 文字提示（浮层，若 VRHandMenu 提供提示通道则复用）
            Debug.LogWarning($"[ChemVR][固体取用] {hintText}");

            // 尝试通过 ExperimentFlowController 的浮动提示展示
            var flow = ServiceLocator.Get<ExperimentFlowController>();
            if (flow != null && hintText.Length > 0)
            {
                // 仅记录日志，不打断流程；主提示由 VRHandMenu/危险面板承担
            }
        }
    }
}
