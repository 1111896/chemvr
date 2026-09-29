using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using ChemistryLab.Core;

namespace ChemistryLab.Interaction
{
    public class VRHapticsManager : MonoBehaviour
    {
        [Header("Haptic Settings")]
        public float grabAmplitude = 0.3f;
        public float grabDuration = 0.1f;
        public float pourAmplitude = 0.15f;
        public float pourDuration = 0.2f;
        public float dangerAmplitude = 1f;
        public float dangerDuration = 0.5f;
        public float reactionAmplitude = 0.5f;
        public float reactionDuration = 0.3f;

        private readonly List<XRRayInteractor> _controllers = new();
        private Coroutine _criticalPattern;

        void Awake() { ServiceLocator.Register(this); }
        void OnDestroy() => ServiceLocator.Unregister<VRHapticsManager>();
        void Start() => FindControllers();

        private void FindControllers()
        {
            _controllers.Clear();
            foreach (var ctrl in FindObjectsOfType<XRRayInteractor>())
                _controllers.Add(ctrl);
        }

        public void SendGrabHaptic(XRRayInteractor ctrl) { ctrl?.SendHapticImpulse(grabAmplitude, grabDuration); }
        public void SendPourHaptic(XRRayInteractor ctrl) { ctrl?.SendHapticImpulse(pourAmplitude, pourDuration); }
        public void SendReactionHaptic() { SendReactionHaptic(Vector3.zero); }

        /// <summary>
        /// 任务 7：反应触觉按控制器到事件源距离衰减（1 - d/1.5m，钳制 0–1），左右手独立路由。
        /// </summary>
        public void SendReactionHaptic(Vector3 sourcePosition)
        {
            if (_controllers.Count == 0) FindControllers();
            foreach (var c in _controllers)
            {
                if (c == null) continue;
                float d = Vector3.Distance(c.transform.position, sourcePosition);
                float gain = Mathf.Clamp01(1f - d / 1.5f);
                if (gain > 0.02f) c.SendHapticImpulse(reactionAmplitude * gain, reactionDuration * (0.4f + 0.6f * gain));
            }
        }

        public void SendDangerHaptic()
        {
            if (_controllers.Count == 0) FindControllers();
            foreach (var c in _controllers) c?.SendHapticImpulse(dangerAmplitude, dangerDuration);
        }

        /// <summary>
        /// 任务 7：分级危险触觉。L1 单击 0.15s；L2 双击（间隔 0.18s）；L3 三击 + 0.6s 长振。
        /// </summary>
        public void SendLevelHaptic(int level)
        {
            if (_controllers.Count == 0) FindControllers();
            if (_criticalPattern != null) StopCoroutine(_criticalPattern);
            _criticalPattern = StartCoroutine(LevelPattern(level));
        }

        private IEnumerator LevelPattern(int level)
        {
            if (level <= 0) level = 1;
            int pulses = level;
            float strength = level == 3 ? dangerAmplitude * 0.85f : dangerAmplitude * 0.6f;
            for (int i = 0; i < pulses; i++)
            {
                foreach (var controller in _controllers)
                    controller?.SendHapticImpulse(Mathf.Clamp01(strength), 0.15f);
                yield return new WaitForSecondsRealtime(0.18f);
            }
            if (level >= 3)
            {
                // L3 长振：连续 0.6s
                float elapsed = 0f;
                while (elapsed < 0.6f)
                {
                    foreach (var controller in _controllers)
                        controller?.SendHapticImpulse(Mathf.Clamp01(dangerAmplitude), Time.unscaledDeltaTime);
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            _criticalPattern = null;
        }

        /// <summary>
        /// 任务 7：倾倒连续触觉。幅度 = 当前流速/maxPourSpeed × 0.3。
        /// </summary>
        public void SendPouringHaptic(XRRayInteractor ctrl, float normalizedSpeed)
        {
            ctrl?.SendHapticImpulse(Mathf.Clamp01(normalizedSpeed * 0.3f), 0.02f);
        }

        /// <summary>
        /// 任务 7：接触反馈。向当前持握该器材的控制器发脉冲，幅度 = 碰撞强度映射。
        /// </summary>
        public void SendCollisionHaptic(XRRayInteractor ctrl, float intensity)
        {
            ctrl?.SendHapticImpulse(Mathf.Clamp01(grabAmplitude * 0.5f + intensity * 0.6f), 0.06f);
        }

        /// <summary>
        /// A short double pulse is easier to distinguish from grab and pour
        /// feedback in a headset. The later long pulse still marks the
        /// learner's confirmed transition into the simulated consequence.
        /// </summary>
        public void SendCriticalWarningPattern()
        {
            if (_criticalPattern != null) StopCoroutine(_criticalPattern);
            _criticalPattern = StartCoroutine(CriticalWarningPattern());
        }

        public void SendContinuousHaptic(XRRayInteractor ctrl, float amp, float dur)
        {
            if (ctrl != null) StartCoroutine(ContinuousHaptic(ctrl, amp, dur));
        }

        private IEnumerator ContinuousHaptic(XRRayInteractor ctrl, float amp, float dur)
        {
            float elapsed = 0f;
            while (elapsed < dur && ctrl != null) { ctrl.SendHapticImpulse(amp, Time.unscaledDeltaTime); elapsed += Time.unscaledDeltaTime; yield return null; }
        }

        private IEnumerator CriticalWarningPattern()
        {
            // 任务 7：Critical 走 L3 三击 + 长振（保持公开方法签名兼容）
            if (_criticalPattern != null) StopCoroutine(_criticalPattern);
            _criticalPattern = StartCoroutine(LevelPattern(3));
            yield break;
        }
    }
}
