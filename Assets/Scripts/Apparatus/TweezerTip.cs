using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 镊子尖端（任务书 3.4 TweezerTip）：钠块进入尖端 trigger 时在钠块与镊子间
    /// 建立 FixedJoint（镊子被手持时）；镊子松开（selectExited）即销毁 joint 释放钠块。
    /// 避坑：Release 时销毁 joint 并恢复钠块 Rigidbody 参数，否则钠块跟着镊子飞。
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class TweezerTip : MonoBehaviour
    {
        [Tooltip("镊子根部（XRGrabInteractable 所在对象，持有 Rigidbody）")]
        public Transform tweezerRoot;
        [Tooltip("钠块标签")]
        public string sodiumTag = "SodiumBlock";

        private XRGrabInteractable _tweezerGrab;
        private FixedJoint _activeJoint;
        private Rigidbody _grabbedBody;

        void Awake()
        {
            var col = GetComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.02f;

            if (tweezerRoot == null) tweezerRoot = transform.root;
            _tweezerGrab = tweezerRoot.GetComponentInParent<XRGrabInteractable>();
            if (_tweezerGrab != null)
            {
                _tweezerGrab.selectExited.AddListener(args => ReleaseIfHeld(args.interactorObject));
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (_activeJoint != null) return;
            if (!other.CompareTag(sodiumTag)) return;
            if (_tweezerGrab != null && !_tweezerGrab.isSelected) return; // 镊子必须被手持

            var rb = other.attachedRigidbody;
            if (rb == null) return;

            var rootRb = _tweezerGrab != null
                ? _tweezerGrab.GetComponent<Rigidbody>()
                : (tweezerRoot != null ? tweezerRoot.GetComponent<Rigidbody>() : null);
            if (rootRb == null) rootRb = GetComponentInParent<Rigidbody>();
            if (rootRb == null) return;

            var joint = gameObject.AddComponent<FixedJoint>();
            joint.connectedBody = rb;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = Vector3.zero;
            joint.connectedAnchor = other.transform.InverseTransformPoint(transform.position);

            _activeJoint = joint;
            _grabbedBody = rb;
            Debug.Log("[ChemVR][镊子] 已夹取钠块");
        }

        void OnTriggerExit(Collider other)
        {
            if (_activeJoint == null) return;
            if (_grabbedBody == null) return;
            if (other.attachedRigidbody == _grabbedBody)
            {
                ReleaseNow();
            }
        }

        private void ReleaseIfHeld(IXRSelectInteractor interactor)
        {
            // 镊子被松开：释放钠块（joint 销毁，钠块恢复自由落体）
            ReleaseNow();
        }

        public void ReleaseNow()
        {
            if (_activeJoint != null)
            {
                Destroy(_activeJoint);
                _activeJoint = null;
            }
            if (_grabbedBody != null)
            {
                _grabbedBody.WakeUp();
                _grabbedBody = null;
            }
        }

        void OnDestroy()
        {
            ReleaseNow();
        }
    }
}
