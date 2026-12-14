using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Optional visual-only UI animation pass. It never takes ownership of
    /// CanvasGroups already controlled by authored UI components.
    /// </summary>
    public class UIAnimationEnhancer : MonoBehaviour
    {
        private static UIAnimationEnhancer _instance;
        private readonly List<CanvasGroup> _animatedPanels = new List<CanvasGroup>();
        private readonly HashSet<int> _typewriterStarted = new HashSet<int>();
        private bool _enhanced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<UIAnimationEnhancer>() != null) return;
            GameObject go = new GameObject("UIAnimationEnhancer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<UIAnimationEnhancer>();
            _instance.Invoke(nameof(EnhanceAll), 1.5f);
        }

        private void EnhanceAll()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_enhanced) return;
            _enhanced = true;

            int panelCount = 0;
            int buttonCount = 0;
            Canvas[] canvases = FindObjectsOfType<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas canvas = canvases[i];
                if (canvas == null || IsExternallyControlled(canvas.transform)) continue;
                if (canvas.GetComponent<CanvasGroup>() != null) continue;

                CanvasGroup group = canvas.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                _animatedPanels.Add(group);
                StartCoroutine(FadeInPanel(group, 0.5f));
                panelCount++;
            }

            Button[] buttons = FindObjectsOfType<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                UISemantic semantic = buttons[i].GetComponent<UISemantic>();
                if (semantic == null || semantic.enableHoverScale)
                {
                    EnhanceButton(buttons[i]);
                    buttonCount++;
                }
            }

            TMP_Text[] texts = FindObjectsOfType<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text text = texts[i];
                UISemantic semantic = text != null ? text.GetComponent<UISemantic>() : null;
                if (text == null || semantic == null || !semantic.enableTypewriter) continue;
                if (_typewriterStarted.Add(text.GetInstanceID()))
                    StartCoroutine(TypewriterEffect(text));
            }

            Debug.Log($"[ChemVR][UI动画] 已增强 {panelCount} 个面板、{buttonCount} 个按钮");
        }

        private static bool IsExternallyControlled(Transform canvasTransform)
        {
            return canvasTransform.GetComponentInParent<VRHandMenu>() != null ||
                   canvasTransform.GetComponentInParent<VRWorldSpaceUI>() != null;
        }

        private void EnhanceButton(Button button)
        {
            ButtonHoverAnimator animator = button.GetComponent<ButtonHoverAnimator>();
            if (animator == null) animator = button.gameObject.AddComponent<ButtonHoverAnimator>();
            animator.normalScale = Vector3.one;
            animator.hoverScale = new Vector3(1.05f, 1.05f, 1.05f);
            animator.pressScale = new Vector3(0.95f, 0.95f, 0.95f);
            animator.transitionSpeed = 8f;
        }

        private IEnumerator FadeInPanel(CanvasGroup group, float duration)
        {
            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                if (group != null) group.alpha = Mathf.Clamp01(timer / duration);
                yield return null;
            }
            if (group != null) group.alpha = 1f;
        }

        private IEnumerator TypewriterEffect(TMP_Text text)
        {
            if (text == null || string.IsNullOrEmpty(text.text)) yield break;
            string original = text.text;
            text.ForceMeshUpdate();
            int characterCount = text.textInfo.characterCount;
            if (characterCount <= 0) yield break;

            text.maxVisibleCharacters = 0;
            for (int i = 1; i <= characterCount; i++)
            {
                if (text == null) yield break;
                if (text.text != original)
                {
                    text.maxVisibleCharacters = int.MaxValue;
                    yield break;
                }
                text.maxVisibleCharacters = i;
                yield return new WaitForSecondsRealtime(0.03f);
            }

            if (text != null && text.text == original)
                text.maxVisibleCharacters = int.MaxValue;
        }

        /// <summary>面板切换动画：淡出当前面板，淡入新面板。</summary>
        public static IEnumerator SwitchPanel(GameObject from, GameObject to, float duration = 0.3f)
        {
            if (from != null && IsExternallyControlled(from.transform))
            {
                from.SetActive(false);
            }
            else if (from != null)
            {
                CanvasGroup cgFrom = from.GetComponent<CanvasGroup>();
                if (cgFrom == null) cgFrom = from.AddComponent<CanvasGroup>();
                float timer = 0f;
                while (timer < duration)
                {
                    timer += Time.unscaledDeltaTime;
                    cgFrom.alpha = 1f - timer / duration;
                    yield return null;
                }
                from.SetActive(false);
                cgFrom.alpha = 1f;
            }

            if (to != null && IsExternallyControlled(to.transform))
            {
                to.SetActive(true);
            }
            else if (to != null)
            {
                to.SetActive(true);
                CanvasGroup cgTo = to.GetComponent<CanvasGroup>();
                if (cgTo == null) cgTo = to.AddComponent<CanvasGroup>();
                cgTo.alpha = 0f;
                float timer = 0f;
                while (timer < duration)
                {
                    timer += Time.unscaledDeltaTime;
                    cgTo.alpha = timer / duration;
                    yield return null;
                }
                cgTo.alpha = 1f;
            }
        }

        /// <summary>数字滚动动画。</summary>
        public static IEnumerator AnimateNumber(TMP_Text text, float from, float to, float duration, string format = "F0")
        {
            if (text == null) yield break;
            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float t = timer / duration;
                text.text = Mathf.Lerp(from, to, t).ToString(format);
                yield return null;
            }
            text.text = to.ToString(format);
        }

        /// <summary>进度条平滑填充。</summary>
        public static IEnumerator AnimateProgressBar(Image bar, float from, float to, float duration)
        {
            if (bar == null) yield break;
            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                bar.fillAmount = Mathf.Lerp(from, to, timer / duration);
                yield return null;
            }
            bar.fillAmount = to;
        }
    }

    /// <summary>UGUI/XR pointer-aware hover and press scale animation.</summary>
    public class ButtonHoverAnimator : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        public Vector3 normalScale = Vector3.one;
        public Vector3 hoverScale = new Vector3(1.05f, 1.05f, 1.05f);
        public Vector3 pressScale = new Vector3(0.95f, 0.95f, 0.95f);
        public float transitionSpeed = 10f;

        private bool _isHovering;
        private bool _isPressed;

        public void OnPointerEnter(PointerEventData eventData) => _isHovering = true;
        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovering = false;
            _isPressed = false;
        }

        public void OnPointerDown(PointerEventData eventData) => _isPressed = true;
        public void OnPointerUp(PointerEventData eventData) => _isPressed = false;

        private void Update()
        {
            Vector3 target = _isPressed ? pressScale : _isHovering ? hoverScale : normalScale;
            transform.localScale = Vector3.Lerp(transform.localScale, target,
                Time.unscaledDeltaTime * transitionSpeed);
        }
    }
}
