using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ChemistryLab.AI;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Pointer-driven push-to-talk control. It works with desktop UI and the
    /// XR UI input module, and always releases the microphone when disabled.
    /// </summary>
    public sealed class VoiceHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public VoiceRecognitionManager voice;

        private bool _pressed;
        private Button _button;

        private void Awake()
        {
            _button = GetComponent<Button>();
            if (voice == null) voice = ChemistryLab.Core.ServiceLocator.Get<VoiceRecognitionManager>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_button != null && !_button.interactable) return;
            if (_pressed) return;
            _pressed = true;
            (voice ?? ChemistryLab.Core.ServiceLocator.Get<VoiceRecognitionManager>())?.BeginVoiceHold();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Release();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Release();
        }

        private void OnDisable()
        {
            Release();
        }

        private void Release()
        {
            if (!_pressed) return;
            _pressed = false;
            (voice ?? ChemistryLab.Core.ServiceLocator.Get<VoiceRecognitionManager>())?.EndVoiceHold();
        }
    }
}
