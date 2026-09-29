using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemistryLab.Interaction
{
    /// <summary>
    /// Minimal hand-only selection bridge. It listens to the XR Hands joint stream,
    /// detects a thumb/index pinch, and forwards the edge to an existing XR ray.
    /// Controller input remains owned by the XRRayInteractor and is not changed here.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HandPinchInteractor : MonoBehaviour
    {
        [Header("Hand Tracking")]
        [SerializeField] XRHandTrackingEvents m_HandTrackingEvents;
        [SerializeField] Handedness m_Handedness = Handedness.Right;

        [Header("Ray Selection")]
        [SerializeField] XRRayInteractor m_RayInteractor;

        [Header("Pinch Thresholds")]
        [SerializeField, Min(0.005f)] float m_PinchEnterDistance = 0.025f;
        [SerializeField, Min(0.005f)] float m_PinchExitDistance = 0.04f;

        readonly List<IXRInteractable> m_ValidTargets = new List<IXRInteractable>();
        IXRSelectInteractable m_SelectedByPinch;
        bool m_IsPinching;
        bool m_HasWarnedAboutSetup;

        /// <summary>Whether this hand is currently inside the pinch hysteresis window.</summary>
        public bool isPinching => m_IsPinching;

        /// <summary>The hand stream consumed by this component.</summary>
        public XRHandTrackingEvents handTrackingEvents
        {
            get => m_HandTrackingEvents;
            set
            {
                if (m_HandTrackingEvents == value)
                    return;
                Unsubscribe();
                m_HandTrackingEvents = value;
                Subscribe();
            }
        }

        /// <summary>The existing controller ray used as the selection interactor.</summary>
        public XRRayInteractor rayInteractor
        {
            get => m_RayInteractor;
            set => m_RayInteractor = value;
        }

        public Handedness handedness
        {
            get => m_Handedness;
            set => m_Handedness = value;
        }

        public void Configure(XRHandTrackingEvents trackingEvents, Handedness hand, XRRayInteractor ray)
        {
            handTrackingEvents = trackingEvents;
            handedness = hand;
            rayInteractor = ray;
            Subscribe();
        }

        void Awake()
        {
            if (m_HandTrackingEvents == null)
                m_HandTrackingEvents = GetComponent<XRHandTrackingEvents>();

            Subscribe();
        }

        void OnEnable()
        {
            Subscribe();
        }

        void OnDisable()
        {
            Unsubscribe();
            EndPinchSelection();
        }

        void OnDestroy()
        {
            Unsubscribe();
            EndPinchSelection();
        }

        void Subscribe()
        {
            if (m_HandTrackingEvents == null)
                return;

            m_HandTrackingEvents.jointsUpdated.RemoveListener(OnJointsUpdated);
            m_HandTrackingEvents.jointsUpdated.AddListener(OnJointsUpdated);
            m_HandTrackingEvents.trackingLost.RemoveListener(OnTrackingLost);
            m_HandTrackingEvents.trackingLost.AddListener(OnTrackingLost);
        }

        void Unsubscribe()
        {
            if (m_HandTrackingEvents == null)
                return;

            m_HandTrackingEvents.jointsUpdated.RemoveListener(OnJointsUpdated);
            m_HandTrackingEvents.trackingLost.RemoveListener(OnTrackingLost);
        }

        void OnTrackingLost()
        {
            m_IsPinching = false;
            EndPinchSelection();
        }

        void OnJointsUpdated(XRHandJointsUpdatedEventArgs args)
        {
            if (args == null || args.hand.handedness != m_Handedness || !args.hand.isTracked)
                return;

            var thumb = args.hand.GetJoint(XRHandJointID.ThumbTip);
            var index = args.hand.GetJoint(XRHandJointID.IndexTip);
            if (!thumb.TryGetPose(out var thumbPose) || !index.TryGetPose(out var indexPose))
            {
                if (m_IsPinching)
                {
                    m_IsPinching = false;
                    EndPinchSelection();
                }
                return;
            }

            var distance = Vector3.Distance(thumbPose.position, indexPose.position);
            var nextPinching = m_IsPinching
                ? distance <= Mathf.Max(m_PinchExitDistance, m_PinchEnterDistance)
                : distance <= m_PinchEnterDistance;

            if (nextPinching == m_IsPinching)
                return;

            m_IsPinching = nextPinching;
            if (m_IsPinching)
                BeginPinchSelection();
            else
                EndPinchSelection();
        }

        void BeginPinchSelection()
        {
            if (m_RayInteractor == null)
            {
                WarnSetupOnce("未绑定 XRRayInteractor，pinch 仅记录状态，不执行选择。");
                return;
            }

            var manager = m_RayInteractor.interactionManager;
            if (manager == null)
            {
                WarnSetupOnce("XRRayInteractor 未找到 XRInteractionManager，pinch 仅记录状态。");
                return;
            }

            if (TryClickWorldSpaceUi())
                return;

            m_RayInteractor.GetValidTargets(m_ValidTargets);
            for (var i = 0; i < m_ValidTargets.Count; i++)
            {
                var selectable = m_ValidTargets[i] as IXRSelectInteractable;
                if (selectable == null || m_RayInteractor.IsSelecting(selectable) || !manager.CanSelect(m_RayInteractor, selectable))
                    continue;

                manager.SelectEnter(m_RayInteractor, selectable);
                if (m_RayInteractor.IsSelecting(selectable))
                {
                    m_SelectedByPinch = selectable;
                    Debug.Log("[ChemVR][HandPinch] " + m_Handedness + " pinch SelectEnter: " + selectable.transform.name);
                }
                return;
            }

            Debug.Log("[ChemVR][HandPinch] " + m_Handedness + " pinch，当前射线无可选择目标。");
        }

        private bool TryClickWorldSpaceUi()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null || !m_RayInteractor.TryGetCurrentUIRaycastResult(out var hit) || hit.gameObject == null)
                return false;

            var pointer = new PointerEventData(eventSystem)
            {
                button = PointerEventData.InputButton.Left,
                position = hit.screenPosition,
                pressPosition = hit.screenPosition,
                pointerCurrentRaycast = hit,
                pointerPressRaycast = hit,
                pointerEnter = hit.gameObject
            };

            // XRUIInputModule handles controller press actions. A tracked-hand pinch
            // has no InputAction, so forward the equivalent UI click at the same hit.
            GameObject clickHandler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject);
            if (clickHandler == null)
                return false;

            pointer.pointerPress = clickHandler;
            pointer.rawPointerPress = hit.gameObject;
            ExecuteEvents.Execute(clickHandler, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(clickHandler, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(clickHandler, pointer, ExecuteEvents.pointerClickHandler);
            Debug.Log("[ChemVR][HandPinch] " + m_Handedness + " pinch UI click: " + clickHandler.name);
            return true;
        }

        void EndPinchSelection()
        {
            if (m_SelectedByPinch == null)
                return;

            var manager = m_RayInteractor != null ? m_RayInteractor.interactionManager : null;
            var shouldRelease = manager != null && m_RayInteractor.IsSelecting(m_SelectedByPinch)
                // If a controller select is still held, leave that selection untouched.
                && !m_RayInteractor.isSelectActive;
            if (shouldRelease)
                manager.SelectExit(m_RayInteractor, m_SelectedByPinch);

            m_SelectedByPinch = null;
        }

        void WarnSetupOnce(string message)
        {
            if (m_HasWarnedAboutSetup)
                return;
            m_HasWarnedAboutSetup = true;
            Debug.LogWarning("[ChemVR][HandPinch] " + message, this);
        }
    }
}
