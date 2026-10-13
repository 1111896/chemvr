using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace ChemistryLab.UI
{
    /// <summary>
    /// UI视觉美化器：为现有UI面板添加发光边框、渐变背景、
    /// 按钮发光效果，提升科技感。自动扫描场景中的Canvas并美化。
    /// </summary>
    public class UIVisualEnhancer : MonoBehaviour
    {
        private static UIVisualEnhancer _instance;
        private bool _applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<UIVisualEnhancer>() != null) return;
            var go = new GameObject("UIVisualEnhancer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<UIVisualEnhancer>();
            _instance.Invoke(nameof(Apply), 2f);
        }

        private void Apply()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_applied) return;
            _applied = true;

            int panelsEnhanced = 0, buttonsEnhanced = 0;

            // 扫描所有面板（Image组件作为背景的）
            var images = FindObjectsOfType<Image>(true);
            foreach (var img in images)
            {
                if (img == null || img.gameObject == null) continue;
                var name = img.name.ToLower();

                // 面板背景 → 渐变+发光边框
                bool isPanel = name.Contains("panel") || name.Contains("background") || name.Contains("hud") ||
                               name.Contains("menu") || name.Contains("dialog") || name.Contains("card");
                if (isPanel && img.rectTransform.rect.width > 100)
                {
                    EnhancePanel(img);
                    panelsEnhanced++;
                }

                // 按钮 → 发光效果
                var button = img.GetComponent<Button>();
                if (button != null)
                {
                    EnhanceButton(img, button);
                    buttonsEnhanced++;
                }
            }

            Debug.Log($"[ChemVR][UI美化] 面板{panelsEnhanced}个，按钮{buttonsEnhanced}个已美化");
        }

        private void EnhancePanel(Image panel)
        {
            // 1. 深色半透明渐变背景
            panel.color = new Color(0.03f, 0.07f, 0.12f, 0.88f);

            // 2. 添加发光边框（4条边）
            var borderGo = new GameObject("GlowBorder", typeof(RectTransform));
            borderGo.transform.SetParent(panel.transform, false);
            var borderRect = borderGo.GetComponent<RectTransform>();
            borderRect.anchorMin = Vector2.zero;
            borderRect.anchorMax = Vector2.one;
            borderRect.offsetMin = Vector2.zero;
            borderRect.offsetMax = Vector2.zero;

            var borderImg = borderGo.AddComponent<Image>();
            borderImg.sprite = CreateGlowBorderSprite();
            borderImg.type = Image.Type.Sliced;
            borderImg.fillCenter = false;
            borderImg.color = new Color(0.2f, 0.7f, 1f, 0.8f);
            borderImg.raycastTarget = false;

            // 3. 外发光层（更大、更模糊感）
            var outerGlowGo = new GameObject("OuterGlow", typeof(RectTransform));
            outerGlowGo.transform.SetParent(panel.transform, false);
            var outerRect = outerGlowGo.GetComponent<RectTransform>();
            outerRect.anchorMin = Vector2.zero;
            outerRect.anchorMax = Vector2.one;
            outerRect.offsetMin = new Vector2(-8, -8);
            outerRect.offsetMax = new Vector2(8, 8);
            outerRect.SetAsFirstSibling();

            var outerImg = outerGlowGo.AddComponent<Image>();
            outerImg.sprite = CreateGlowBorderSprite();
            outerImg.type = Image.Type.Sliced;
            outerImg.fillCenter = false;
            outerImg.color = new Color(0.1f, 0.5f, 0.9f, 0.3f);
            outerImg.raycastTarget = false;

            // 4. 顶部高光线
            var topLineGo = new GameObject("TopHighlight", typeof(RectTransform));
            topLineGo.transform.SetParent(panel.transform, false);
            var topRect = topLineGo.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.sizeDelta = new Vector2(-20f, 2f);
            topRect.anchoredPosition = new Vector2(0f, -2f);

            var topImg = topLineGo.AddComponent<Image>();
            topImg.sprite = CreateGradientLineSprite();
            topImg.type = Image.Type.Sliced;
            topImg.color = new Color(0.4f, 0.85f, 1f, 0.9f);
            topImg.raycastTarget = false;
        }

        private void EnhanceButton(Image btnImg, Button button)
        {
            // 按钮基础色：深蓝
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.08f, 0.25f, 0.45f, 0.9f);
            colors.highlightedColor = new Color(0.15f, 0.45f, 0.7f, 1f);
            colors.pressedColor = new Color(0.05f, 0.15f, 0.3f, 1f);
            colors.selectedColor = new Color(0.15f, 0.45f, 0.7f, 1f);
            button.colors = colors;

            // 按钮边框发光
            var borderGo = new GameObject("BtnGlow", typeof(RectTransform));
            borderGo.transform.SetParent(btnImg.transform, false);
            var br = borderGo.GetComponent<RectTransform>();
            br.anchorMin = Vector2.zero;
            br.anchorMax = Vector2.one;
            br.offsetMin = Vector2.zero;
            br.offsetMax = Vector2.zero;

            var bImg = borderGo.AddComponent<Image>();
            bImg.sprite = CreateGlowBorderSprite();
            bImg.type = Image.Type.Sliced;
            bImg.fillCenter = false;
            bImg.color = new Color(0.3f, 0.75f, 1f, 0.5f);
            bImg.raycastTarget = false;
        }

        // ========== 程序化生成发光边框Sprite ==========
        private Sprite CreateGlowBorderSprite()
        {
            int size = 32;
            int border = 8;
            var tex = new Texture2D(size, size);
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 距离最近边的距离
                    int dx = Mathf.Min(x, size - 1 - x);
                    int dy = Mathf.Min(y, size - 1 - y);
                    int d = Mathf.Min(dx, dy);

                    float alpha;
                    if (d < border)
                    {
                        // 边框区域：内亮外渐隐
                        float t = (float)d / border;
                        alpha = Mathf.Lerp(0.15f, 1f, t);
                    }
                    else
                    {
                        alpha = 0f;
                    }
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;

            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // ========== 渐变高光线Sprite ==========
        private Sprite CreateGradientLineSprite()
        {
            int w = 64, h = 4;
            var tex = new Texture2D(w, h);
            var pixels = new Color[w * h];

            for (int x = 0; x < w; x++)
            {
                float alpha = Mathf.Sin((float)x / w * Mathf.PI); // 两端透明中间亮
                for (int y = 0; y < h; y++)
                    pixels[y * w + x] = new Color(1f, 1f, 1f, alpha);
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
