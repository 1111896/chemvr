using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using ChemistryLab.Core;

namespace ChemistryLab.Interaction
{
    public class StirringRod : MonoBehaviour
    {
        [Header("Stir Settings")]
        public float stirSpeedThreshold = 0.5f;
        public float stirDetectionRadius = 0.15f;
        public float maxStirSpeed = 5f;
        public float stirHapticAmplitude = 0.1f;
        public float stirHapticDuration = 0.05f;

        private Vector3 _lastPos;
        private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable _grab;
        private XRRayInteractor _ctrl;
        private readonly HashSet<LiquidContainer> _stirred = new();
        private readonly Collider[] _overlapResults = new Collider[16];
        private bool _desktopGrabbed;

        void Start()
        {
            _grab = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (_grab != null) _grab.selectEntered.AddListener(OnGrab);
            if (_grab != null) _grab.selectExited.AddListener(OnRelease);
            _lastPos = transform.position;
        }

        private void OnGrab(SelectEnterEventArgs args)
        {
            _ctrl = args.interactorObject.transform.GetComponent<XRRayInteractor>();
            if (_ctrl == null && args.interactorObject.transform.parent != null)
                _ctrl = args.interactorObject.transform.parent.GetComponent<XRRayInteractor>();
        }

        private void OnRelease(SelectExitEventArgs args) { _ctrl = null; _stirred.Clear(); }

        public void BeginDesktopGrab()
        {
            _ctrl = null;
            _desktopGrabbed = true;
        }

        public void EndDesktopGrab()
        {
            _desktopGrabbed = false;
            _stirred.Clear();
        }

        /// <summary>
        /// Performs one clearly visible desktop teaching stroke without
        /// pretending that a different step was completed. The caller passes
        /// the current receiving liquid so the same monitor and flow checks
        /// as the physical rod path are used.
        /// </summary>
        public bool TryDesktopStir(LiquidContainer container)
        {
            if (container == null || container.volume <= 0f) return false;
            float speed = Mathf.Clamp(stirSpeedThreshold + 0.35f, 0.8f, maxStirSpeed);
            container.OnStir(speed);
            ServiceLocator.Get<ExperimentMonitor>()?.CheckStirAction(container, speed);
            return true;
        }

        void Update()
        {
            if (_grab == null) _grab = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (_grab == null || (!_grab.isSelected && !_desktopGrabbed))
            {
                _lastPos = transform.position;
                return;
            }
            float speed = Time.deltaTime > 0f
                ? Mathf.Min((transform.position - _lastPos).magnitude / Time.deltaTime, maxStirSpeed)
                : 0f;
            if (speed > stirSpeedThreshold)
            {
                int hitCount = Physics.OverlapSphereNonAlloc(transform.position, stirDetectionRadius, _overlapResults);
                for (int i = 0; i < hitCount; i++)
                {
                    Collider col = _overlapResults[i];
                    if (col == null) continue;
                    var container = col.GetComponentInParent<LiquidContainer>();
                    if (container != null && container.volume > 0)
                    {
                        container.OnStir(speed);
                        if (_stirred.Add(container))
                        {
                            _ctrl?.SendHapticImpulse(stirHapticAmplitude * (speed / maxStirSpeed), stirHapticDuration);
                            ServiceLocator.Get<ExperimentMonitor>()?.CheckStirAction(container, speed);
                        }
                    }
                    _overlapResults[i] = null;
                }
            }
            _lastPos = transform.position;
        }

        void OnDestroy()
        {
            if (_grab != null) { _grab.selectEntered.RemoveListener(OnGrab); _grab.selectExited.RemoveListener(OnRelease); }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, stirDetectionRadius);
        }
    }
}
