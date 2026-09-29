using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ChemistryLab.Menu
{
    /// <summary>
    /// 场景过渡管理器——带淡入淡出效果的场景切换
    /// </summary>
    public class SceneTransitionManager : MonoBehaviour
    {
        public static SceneTransitionManager Instance { get; private set; }

        [Header("Fade Settings")]
        public Image fadeOverlay;
        public float fadeDuration = 0.5f;
        public Color fadeColor = Color.black;

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (fadeOverlay != null) fadeOverlay.gameObject.SetActive(false);
        }

        public void LoadScene(string sceneName)
        {
            StartCoroutine(Transition(sceneName));
        }

        /// <summary>
        /// 从主菜单加载实验场景
        /// </summary>
        public void LoadExperiment(string experimentId, string displayName)
        {
            ExperimentBridge.CurrentExperimentId = experimentId;
            ExperimentBridge.CurrentDisplayName = displayName;
            StartCoroutine(Transition("SampleScene"));
        }

        private IEnumerator Transition(string sceneName)
        {
            if (fadeOverlay != null)
            {
                fadeOverlay.gameObject.SetActive(true);
                fadeOverlay.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, 0f);
                float t = 0;
                while (t < fadeDuration)
                {
                    t += Time.unscaledDeltaTime;
                    float a = Mathf.Clamp01(t / fadeDuration);
                    fadeOverlay.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, a);
                    yield return null;
                }
            }

            var op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneName);
            while (!op.isDone) yield return null;

            if (fadeOverlay != null)
            {
                float t = 0;
                while (t < fadeDuration)
                {
                    t += Time.unscaledDeltaTime;
                    float a = 1f - Mathf.Clamp01(t / fadeDuration);
                    fadeOverlay.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, a);
                    yield return null;
                }
                fadeOverlay.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// 场景间数据传递桥梁
    /// </summary>
    public static class ExperimentBridge
    {
        public static string CurrentExperimentId;
        public static string CurrentDisplayName;
        public static Core.LearningMode SelectedMode = Core.LearningMode.Guided;
    }
}
