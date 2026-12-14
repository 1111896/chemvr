using UnityEngine;
using ChemistryLab.Core;
using ChemistryLab.AI;
using System.Collections;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// Starts the virtual trough animation only after the safety confirmation.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class WaterTrough : MonoBehaviour
    {
        [Tooltip("钠块标签")]
        public string sodiumTag = "SodiumBlock";
        [Tooltip("反应粒子系统（可选，没有则用程序化特效）")]
        public ParticleSystem reactionVFX;
        [Tooltip("水面Transform（用于沸腾动画）")]
        public Transform waterSurface;
        [Tooltip("是否已触发反应")]
        public bool reactionTriggered = false;

        [Header("反应参数")]
        public float reactionDuration = 8f;
        public float meltSpeed = 0.3f;
        public float bubbleRate = 30f;
        public float flameIntensity = 2f;

        private BoxCollider _trigger;
        private DangerWarningController _danger;
        private DangerWarningEvent _pendingEvent;
        private Rigidbody _pendingSodium;
        private Vector3 _safePosition;
        private GameObject _sodiumInstance;
        private ParticleSystem _bubbles;
        private Vector3 _surface;
        private float _travelRadius;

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
            _sodiumInstance = other.gameObject;
            _safePosition = transform.position + transform.right * 0.55f + Vector3.up * 0.15f;
            TriggerSodiumWarning();
        }

        /// <summary>
        /// Desktop HUD entry point. It arms the same danger confirmation as a
        /// physical drop, without requiring a headset, controller or a second
        /// runtime object.
        /// </summary>
        public bool RequestDesktopDrop()
        {
            if (reactionTriggered || _pendingEvent != null) return false;
            SodiumBlock sodium = FindObjectOfType<SodiumBlock>();
            if (sodium == null) return false;

            _pendingSodium = sodium.GetComponent<Rigidbody>();
            _sodiumInstance = sodium.gameObject;
            _safePosition = transform.position + transform.right * 0.55f + Vector3.up * 0.15f;
            TriggerSodiumWarning();
            return _pendingEvent != null;
        }

        private void TriggerSodiumWarning()
        {
            if (_danger == null)
            {
                Debug.LogError("[ChemVR][钠水] 危险确认组件未就绪，已阻止反应");
                ReturnSodiumToSafePosition();
                return;
            }

            DangerWarningEvent previous = _danger.GetCurrentDangerEvent();
            _danger.TriggerDangerWarning(
                DangerLevel.Critical,
                "金属钠投入水中会剧烈放热并产生氢气。请确认防护罩已就位，并决定是否继续虚拟实验。",
                transform.position,
                "2Na + 2H2O → 2NaOH + H2↑ + 热量",
                "sodium_water");
            DangerWarningEvent warning = _danger.GetCurrentDangerEvent();
            if (warning != null && warning != previous && _danger.IsAwaitingConfirmation())
                _pendingEvent = warning;
            else
                ReturnSodiumToSafePosition();
        }

        private void HandleDangerProceeded(DangerWarningEvent dangerEvent)
        {
            if (_pendingEvent == null || dangerEvent != _pendingEvent) return;
            _pendingEvent = null;
            reactionTriggered = true;
            if (_sodiumInstance != null)
            {
                if (_pendingSodium != null)
                {
                    _pendingSodium.velocity = Vector3.zero;
                    _pendingSodium.angularVelocity = Vector3.zero;
                    _pendingSodium.isKinematic = true;
                    _pendingSodium.useGravity = false;
                }
                ResolveSurface();
                _sodiumInstance.transform.position = _surface;
            }
            Debug.Log("[ChemVR][钠水] 已确认安全风险，开始虚拟反应");
            StartCoroutine(PlayReaction());
            ServiceLocator.Get<ExperimentFlowController>()?.CheckAction("pick", null, null);
        }

        private void HandleDangerCancelled(DangerWarningEvent dangerEvent)
        {
            if (_pendingEvent == null || dangerEvent != _pendingEvent) return;
            _pendingEvent = null;
            ReturnSodiumToSafePosition();
        }

        private IEnumerator PlayReaction()
        {
            if (_sodiumInstance == null) yield break;
            Transform piece = _sodiumInstance.transform;
            Vector3 initialScale = piece.localScale;
            float duration = Mathf.Clamp(reactionDuration, 1f, 10f);
            if (reactionVFX != null) reactionVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _bubbles = UI.ReactionVisualDirector.PlayTroughBubbles(piece, duration, Mathf.Clamp(bubbleRate, 6f, 34f));
            float timer = 0f;
            while (timer < duration && piece != null)
            {
                timer += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(timer / duration);
                float drift = _travelRadius * Mathf.Sin(progress * Mathf.PI);
                float size = Mathf.Pow(1f - progress, Mathf.Lerp(0.65f, 1.65f, Mathf.Clamp01(meltSpeed)));
                piece.localScale = initialScale * Mathf.Max(0.08f, size);
                piece.position = _surface + transform.right * (Mathf.Sin(timer * 3.8f) * drift)
                    + transform.forward * (Mathf.Sin(timer * 5.1f) * drift * 0.72f);
                if (_bubbles != null)
                {
                    _bubbles.transform.position = piece.position - Vector3.up * 0.022f;
                    var emission = _bubbles.emission;
                    emission.rateOverTime = Mathf.Clamp(bubbleRate, 6f, 34f) * (1f - progress);
                }
                yield return null;
            }

            if (piece != null) piece.gameObject.SetActive(false);
            StopBubbleEmission();
            Debug.Log("[ChemVR][钠水] 反应完成，钠完全消耗");
        }

        private void ResolveSurface()
        {
            Transform surface = waterSurface != null ? waterSurface : transform.Find("TroughWater");
            var renderer = surface != null ? surface.GetComponent<Renderer>() : null;
            Bounds bounds = renderer != null ? renderer.bounds : _trigger.bounds;
            _surface = new Vector3(bounds.center.x, bounds.max.y + 0.004f, bounds.center.z);
            _travelRadius = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.40f, 0.012f, 0.13f);
        }

        private void StopBubbleEmission()
        {
            if (_bubbles != null) _bubbles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            _bubbles = null;
        }

        private void OnDisable() => StopBubbleEmission();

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
            StopBubbleEmission();
            if (_danger != null)
            {
                _danger.OnStudentProceeded -= HandleDangerProceeded;
                _danger.OnStudentCancelled -= HandleDangerCancelled;
            }
        }
    }
}
