using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using ChemistryLab.Core;

namespace ChemistryLab.Audio
{
    /// <summary>
    /// 任务 5.3：玻璃器材碰撞声。OnCollisionEnter 按相对速度（钳制 0.2–3）
    /// 映射音量，0.08s 冷却，播放 GlassClink。
    /// </summary>
    public class CollisionSound : MonoBehaviour
    {
        private AudioManager _audioManager;
        private float _lastSoundTime;

        void Start()
        {
            _audioManager = ServiceLocator.Get<AudioManager>();
            if (_audioManager == null) _audioManager = FindObjectOfType<AudioManager>();
        }

        void OnCollisionEnter(Collision collision)
        {
            if (_audioManager == null) return;
            float magnitude = collision.relativeVelocity.magnitude;
            if (magnitude < 0.2f) return;
            if (Time.time - _lastSoundTime < 0.08f) return;

            _lastSoundTime = Time.time;
            float clamped = Mathf.Clamp(magnitude, 0.2f, 3f);
            _audioManager.PlayOneShot(Sfx.GlassClink, transform.position, clamped / 3f);

            // 任务 7：接触反馈——向当前持握该器材的控制器发脉冲（幅度=碰撞速度映射）
            var grab = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            XRRayInteractor holder = null;
            if (grab != null && grab.interactorsSelecting.Count > 0)
            {
                var holderTransform = grab.interactorsSelecting[0].transform;
                holder = holderTransform.GetComponent<XRRayInteractor>();
                if (holder == null) holder = holderTransform.GetComponentInParent<XRRayInteractor>();
            }
            ServiceLocator.Get<ChemistryLab.Interaction.VRHapticsManager>()?.SendCollisionHaptic(holder, clamped / 3f);
        }
    }
}
