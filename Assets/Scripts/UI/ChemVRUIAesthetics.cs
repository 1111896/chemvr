using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ChemistryLab.UI
{
    /// <summary>
    /// VR 手部菜单美学升级（国赛"美"维度，纯视觉层）：
    /// ① 面板半透明深蓝玻璃质感（统一色调）
    /// ② 面板青色发光边框（内建 UISprite 四边细条，数字实验室科技感）
    /// ③ 面板标题文字青色高亮
    /// 运行时遍历 VRHandMenu 的面板与 Canvas 图片，缺对象/缺内建 Sprite 全部安全跳过。
    /// </summary>
    public sealed class ChemVRUIAesthetics : MonoBehaviour
    {
        private static ChemVRUIAesthetics _instance;

        private static readonly Color PanelTint = new Color(0.055f, 0.09f, 0.14f, 0.88f);
        private static readonly Color BorderCyan = new Color(0.12f, 0.92f, 1f, 0.92f);
        private static readonly Color TitleCyan = new Color(0.45f, 0.95f, 1f, 1f);
        private const float BorderThickness = 3f;
        private const float BorderInset = 5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<ChemVRUIAesthetics>() != null) return;
            var host = new GameObject("ChemVR UI Aesthetics");
            DontDestroyOnLoad(host);
            host.AddComponent<ChemVRUIAesthetics>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void Start()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            var handMenu = FindObjectOfType<VRHandMenu>();
            if (handMenu == null) return;

            var styled = new List<RectTransform>();
            foreach (var panel in new[] { handMenu.mainMenuPanel, handMenu.experimentPanel, handMenu.qaPanel, handMenu.settingsPanel })
            {
                if (panel == null) continue;
                var rect = panel.GetComponent<RectTransform>();
                if (rect == null) continue;
                TintPanelBackground(rect);
                AddBorder(rect);
                StyleTitleText(rect);
                styled.Add(rect);
            }

            // Canvas 顶层统一微调（半透明玻璃氛围）
            var canvas = handMenu.GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                var cg = handMenu.GetComponent<CanvasGroup>();
                if (cg != null && Mathf.Approximately(cg.alpha, 0f))
                {
                    cg.alpha = 0f; // 保持菜单收起时的透明（打开动画由 VRHandMenu 控制）
                }
            }

            Debug.Log("[ChemVR][UI美] 手部菜单美学升级：面板 " + styled.Count + " 个");
        }

        private static void TintPanelBackground(RectTransform panel)
        {
            var image = panel.GetComponent<Image>();
            if (image == null || image.sprite != null) return; // 只处理纯色底板，避免误改带 sprite 的元素
            Color c = image.color;
            image.color = new Color(PanelTint.r, PanelTint.g, PanelTint.b,
                Mathf.Min(c.a, PanelTint.a) == 0f ? PanelTint.a : Mathf.Min(c.a, PanelTint.a));
        }

        private static void AddBorder(RectTransform panel)
        {
            Sprite uiSprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
            if (uiSprite == null) return;

            var borderRoot = new GameObject("ChemVR UI Border");
            borderRoot.transform.SetParent(panel, false);
            var rootRect = borderRoot.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = new Vector2(BorderInset, BorderInset);
            rootRect.offsetMax = new Vector2(-BorderInset, -BorderInset);

            CreateBorderEdge(borderRoot.transform, uiSprite, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, BorderThickness));
            CreateBorderEdge(borderRoot.transform, uiSprite, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, BorderThickness));
            CreateBorderEdge(borderRoot.transform, uiSprite, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(BorderThickness, 0f));
            CreateBorderEdge(borderRoot.transform, uiSprite, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(BorderThickness, 0f));
        }

        private static void CreateBorderEdge(Transform parent, Sprite sprite, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = BorderCyan;
        }

        private static void StyleTitleText(RectTransform panel)
        {
            foreach (var tmp in panel.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp == null) continue;
                string t = tmp.text;
                if (string.IsNullOrEmpty(t)) continue;
                if (t.Length <= 12 && (t.Contains("实验室") || t.Contains("实验") || t.Contains("Menu") ||
                                       t.Contains("菜单") || t.Contains("设置") || t.Contains("问答") ||
                                       t.Contains("安全")))
                {
                    tmp.color = TitleCyan;
                    tmp.fontStyle = FontStyles.Bold;
                }
            }
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
