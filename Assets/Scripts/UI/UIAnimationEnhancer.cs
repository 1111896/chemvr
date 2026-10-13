using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;

namespace ChemistryLab.UI
{
    /// <summary>
    /// UI动画增强器：为所有UI面板添加淡入淡出、按钮悬停缩放、
    /// 步骤切换滑动动画、数字滚动效果、进度条平滑过渡。
    /// 纯视觉层，不影响UI功能。
    /// </summary>
    public class UIAnimationEnhancer : MonoBehaviour
    {
        private static UIAnimationEnhancer _instance;
        private readonly List<CanvasGroup> _animatedPanels = new List<CanvasGroup>();
        private bool _enhanced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<UIAnimationEnhancer>() != null) return;
            var go = new GameObject("UIAnimationEnhancer");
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

            // 为所有Canvas添加CanvasGroup（用于淡入淡出）
            foreach (var canvas in FindObjectsOfType<Canvas>(true))
            {
                if (canvas == null) continue;
                var cg = canvas.GetComponent<CanvasGroup>();
                if (cg == null)
                {
                    cg = canvas.gameObject.AddComponent<CanvasGroup>();
                    cg.alpha = 0f;
                    StartCoroutine(FadeInPanel(cg, 0.5f));
                    _animatedPanels.Add(cg);
                    panelCount++;
                }
            }

            // 为所有按钮添加悬停动效
            foreach (var button in FindObjectsOfType<Button>(true))
            {
                if (button == null) continue;
                EnhanceButton(button);
                buttonCount++;
            }

            // 为所有TMP_Text添加打字机效果（仅标题）
            foreach (var text in FindObjectsOfType<TMP_Text>(true))
            {
                if (text == null) continue;
                if (text.name.ToLower().Contains("title") || text.name.ToLower().Contains("标题"))
                {
                    StartCoroutine(TypewriterEffect(text));
                }
            }

            Debug.Log($"[ChemVR][UI动画] 已增强 {panelCount} 个面板、{buttonCount} 个按钮");
        }

        private void EnhanceButton(Button button)
        {
            var animator = button.gameObject.AddComponent<ButtonHoverAnimator>();
            animator.normalScale = Vector3.one;
            animator.hoverScale = new Vector3(1.08f, 1.08f, 1.08f);
            animator.pressScale = new Vector3(0.95f, 0.95f, 0.95f);
            animator.transitionSpeed = 8f;
        }

        private IEnumerator FadeInPanel(CanvasGroup cg, float duration)
        {
            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                if (cg != null) cg.alpha = timer / duration;
                yield return null;
            }
            if (cg != null) cg.alpha = 1f;
        }

        private IEnumerator TypewriterEffect(TMP_Text text)
        {
            if (text == null) yield break;
            string fullText = text.text;
            text.text = "";

            for (int i = 0; i < fullText.Length; i++)
            {
                text.text = fullText.Substring(0, i + 1);
                yield return new WaitForSecondsRealtime(0.03f);
            }
        }

        /// <summary>面板切换动画：淡出当前面板，淡入新面板</summary>
        public static IEnumerator SwitchPanel(GameObject from, GameObject to, float duration = 0.3f)
        {
            if (from != null)
            {
                var cgFrom = from.GetComponent<CanvasGroup>();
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

            if (to != null)
            {
                to.SetActive(true);
                var cgTo = to.GetComponent<CanvasGroup>();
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

        /// <summary>数字滚动动画</summary>
        public static IEnumerator AnimateNumber(TMP_Text text, float from, float to, float duration, string format = "F0")
        {
            if (text == null) yield break;
            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float t = timer / duration;
                float value = Mathf.Lerp(from, to, t);
                text.text = value.ToString(format);
                yield return null;
            }
            text.text = to.ToString(format);
        }

        /// <summary>进度条平滑填充</summary>
        public static IEnumerator AnimateProgressBar(Image bar, float from, float to, float duration)
        {
            if (bar == null) yield break;
            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float t = timer / duration;
                bar.fillAmount = Mathf.Lerp(from, to, t);
                yield return null;
            }
            bar.fillAmount = to;
        }
    }

    /// <summary>
    /// 按钮悬停动画器：悬停放大、按下缩小、平滑过渡。
    /// </summary>
    public class ButtonHoverAnimator : MonoBehaviour
    {
        public Vector3 normalScale = Vector3.one;
        public Vector3 hoverScale = new Vector3(1.1f, 1.1f, 1.1f);
        public Vector3 pressScale = new Vector3(0.95f, 0.95f, 0.95f);
        public float transitionSpeed = 10f;

        private Button _button;
        private bool _isHovering;
        private bool _isPressed;

        void Awake()
        {
            _button = GetComponent<Button>();
            if (_button != null)
            {
                _button.onClick.AddListener(OnClick);
            }
        }

        void OnMouseEnter() { _isHovering = true; }
        void OnMouseExit() { _isHovering = false; }
        void OnMouseDown() { _isPressed = true; }
        void OnMouseUp() { _isPressed = false; }

        void Update()
        {
            Vector3 target = normalScale;
            if (_isPressed) target = pressScale;
            else if (_isHovering) target = hoverScale;

            transform.localScale = Vector3.Lerp(transform.localScale, target, Time.unscaledDeltaTime * transitionSpeed);
        }

        private void OnClick()
        {
            // 点击时的额外反馈可以在这里加
        }

        void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(OnClick);
        }
    }
}
