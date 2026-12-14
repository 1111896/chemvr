using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemistryLab.UI
{
    public enum VRUIIconKind
    {
        Circle,
        Triangle,
        Check,
        Book,
        Warning,
        Microphone,
        Info
    }

    /// <summary>Shared button roles used by the runtime UI factory.</summary>
    public enum ButtonStyle
    {
        Default,
        Primary,
        Danger,
        Secondary
    }

    /// <summary>
    /// Shared, idempotent visual tokens and styling helpers for world-space UI.
    /// Business logic and serialized scene references remain outside this class.
    /// </summary>
    public static class VRUIStyle
    {
        private const int StyleVersion = UIStyledStamp.CurrentVersion;
        private static Sprite _roundedRect;
        private static readonly Dictionary<VRUIIconKind, Sprite> _icons = new Dictionary<VRUIIconKind, Sprite>();
        private static TMP_FontAsset _cachedFont;
        private static bool _fontChecked;

        public static readonly Color PrimaryText = new Color(0.96f, 0.98f, 0.97f, 1f);
        public static readonly Color SecondaryText = new Color(0.78f, 0.86f, 0.86f, 1f);
        public static readonly Color MutedText = new Color(0.50f, 0.60f, 0.62f, 1f);
        public static readonly Color WarningText = new Color(1f, 0.70f, 0.24f, 1f);
        public static readonly Color DangerText = new Color(1f, 0.34f, 0.28f, 1f);
        public static readonly Color Accent = new Color(0.08f, 0.62f, 0.68f, 1f);
        public static readonly Color AccentBright = new Color(0.38f, 0.92f, 0.86f, 1f);
        public static readonly Color AccentPressed = new Color(0.04f, 0.30f, 0.34f, 1f);
        public static readonly Color Success = new Color(0.28f, 0.88f, 0.62f, 1f);
        public static readonly Color Danger = new Color(0.76f, 0.12f, 0.10f, 1f);
        public static readonly Color DangerBright = new Color(1f, 0.26f, 0.20f, 1f);
        public static readonly Color Disabled = new Color(0.24f, 0.30f, 0.34f, 0.65f);
        public static readonly Color GlassPanel = new Color(0.055f, 0.105f, 0.125f, 0.91f);
        public static readonly Color GlassPanelRaised = new Color(0.08f, 0.16f, 0.18f, 0.96f);
        public static readonly Color GlassPanelSoft = new Color(0.10f, 0.19f, 0.20f, 0.82f);
        public static readonly Color Hairline = new Color(0.30f, 0.82f, 0.78f, 0.48f);

        public static Sprite RoundedRect
        {
            get
            {
                EnsureSprites();
                return _roundedRect;
            }
        }

        public static Sprite GetIcon(VRUIIconKind kind)
        {
            EnsureSprites();
            _icons.TryGetValue(kind, out Sprite sprite);
            return sprite;
        }

        /// <summary>
        /// Resolves the project's existing TMP font without modifying global
        /// fallback configuration or selecting LiberationSans for Chinese text.
        /// </summary>
        public static TMP_FontAsset GetValidFontAsset()
        {
            if (_fontChecked) return _cachedFont;
            _fontChecked = true;

            List<TMP_FontAsset> candidates = new List<TMP_FontAsset>();
            try
            {
                AddFontCandidate(candidates, TMP_Settings.defaultFontAsset);
                List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
                if (fallbacks != null)
                {
                    for (int i = 0; i < fallbacks.Count; i++)
                        AddFontCandidate(candidates, fallbacks[i]);
                }

                TMP_FontAsset[] loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                Array.Sort(loaded, CompareFontNames);
                for (int i = 0; i < loaded.Length; i++)
                    AddFontCandidate(candidates, loaded[i]);
            }
            catch
            {
                _fontChecked = false;
            }

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    TMP_FontAsset candidate = candidates[i];
                    if (candidate == null || IsLiberationSans(candidate)) continue;
                    if (pass == 0 && !IsChineseFontName(candidate.name)) continue;
                    _cachedFont = candidate;
                    return _cachedFont;
                }
            }

            _fontChecked = false;
            return null;
        }

        private static int CompareFontNames(TMP_FontAsset left, TMP_FontAsset right)
        {
            string a = left == null ? string.Empty : left.name;
            string b = right == null ? string.Empty : right.name;
            int aPriority = IsChineseFontName(a) ? 0 : 1;
            int bPriority = IsChineseFontName(b) ? 0 : 1;
            int priority = aPriority.CompareTo(bPriority);
            return priority != 0 ? priority : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static void AddFontCandidate(List<TMP_FontAsset> candidates, TMP_FontAsset font)
        {
            if (font != null && HasAtlas(font) && !candidates.Contains(font))
                candidates.Add(font);
        }

        private static bool IsChineseFontName(string name)
        {
            return !string.IsNullOrEmpty(name) &&
                   (name.IndexOf("Noto", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("SC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("CJK", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("中文", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool IsLiberationSans(TMP_FontAsset font)
        {
            return font != null && font.name.IndexOf("LiberationSans", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool HasAtlas(TMP_FontAsset font)
        {
            try
            {
                return font != null && font.atlasTextures != null &&
                       font.atlasTextures.Length > 0 && font.atlasTextures[0] != null;
            }
            catch
            {
                return false;
            }
        }

        public static void ApplyAll()
        {
            EnsureSprites();
            Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null) ApplyToRoot(canvases[i].transform);
            }
        }

        /// <summary>Applies the shared style pass without duplicating helper components.</summary>
        public static void ApplyToRoot(Transform root)
        {
            if (root == null) return;
            EnsureSprites();

            UIStyledStamp stamp = root.GetComponent<UIStyledStamp>();
            if (stamp == null) stamp = root.gameObject.AddComponent<UIStyledStamp>();
            stamp.version = StyleVersion;

            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++) ApplyToText(texts[i]);

            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++) ApplyToButton(buttons[i]);

            Image[] images = root.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                Image image = images[i];
                if (image == null) continue;
                if (IsPanelImage(image)) ApplyToPanel(image);
                ApplyIconIfNeeded(image);
                if (image.name.IndexOf("ProgressFill", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    image.type = Image.Type.Filled;
                    image.fillMethod = Image.FillMethod.Horizontal;
                    image.fillOrigin = 0;
                }
            }
        }

        public static void ApplyToText(TMP_Text text)
        {
            if (text == null) return;

            TMP_FontAsset validFont = GetValidFontAsset();
            if (validFont != null && (text.font == null || !HasAtlas(text.font) || IsLiberationSans(text.font)))
                text.font = validFont;

            text.color = ResolveTextColor(text);
            text.lineSpacing = 1.08f;
            text.enableWordWrapping = true;
            text.richText = true;
            text.overflowMode = TextOverflowModes.Ellipsis;

            Shadow shadow = text.GetComponent<Shadow>();
            if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0.02f, 0.03f, 0.72f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        public static void ApplyToButton(Button button)
        {
            ApplyToButton(button, ResolveButtonStyle(button));
        }

        /// <summary>Applies a button role while keeping target Image color white.</summary>
        public static void ApplyToButton(Button button, ButtonStyle style)
        {
            if (button == null) return;

            GetButtonColors(style, out Color normal, out Color highlighted, out Color pressed);
            ColorBlock colors = button.colors;
            colors.normalColor = normal;
            colors.highlightedColor = highlighted;
            colors.pressedColor = pressed;
            colors.selectedColor = highlighted;
            colors.disabledColor = Disabled;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.12f;
            button.colors = colors;
            button.transition = Selectable.Transition.ColorTint;

            Image image = button.targetGraphic as Image;
            if (image == null) image = button.GetComponent<Image>();
            if (image == null) return;
            button.targetGraphic = image;
            if (image.sprite == null) image.sprite = RoundedRect;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
            image.color = Color.white;

            Shadow shadow = image.GetComponent<Shadow>();
            if (shadow == null) shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0.02f, 0.03f, 0.68f);
            shadow.effectDistance = new Vector2(3f, -3f);
            Outline outline = image.GetComponent<Outline>();
            if (outline == null) outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = style == ButtonStyle.Danger
                ? new Color(1f, 0.25f, 0.18f, 0.46f)
                : new Color(0.28f, 0.92f, 0.96f, 0.32f);
            outline.effectDistance = new Vector2(1f, -1f);
        }

        public static void ApplyToPanel(Image image)
        {
            if (image == null) return;
            UISemantic semantic = image.GetComponent<UISemantic>();
            bool elevated = semantic != null && semantic.panelRole == PanelRole.Elevated;
            string imageName = image.name ?? string.Empty;
            elevated |= imageName.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        imageName.IndexOf("Critical", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        imageName.IndexOf("Complete", StringComparison.OrdinalIgnoreCase) >= 0;

            if (image.sprite == null)
            {
                image.sprite = RoundedRect;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1f;
            }
            if (image.color == Color.white)
                image.color = elevated ? GlassPanelRaised : GlassPanel;

            Shadow shadow = image.GetComponent<Shadow>();
            if (shadow == null)
            {
                shadow = image.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0.02f, 0.03f, 0.78f);
                shadow.effectDistance = new Vector2(5f, -5f);
            }
            Outline outline = image.GetComponent<Outline>();
            if (outline == null)
            {
                outline = image.gameObject.AddComponent<Outline>();
                outline.effectColor = elevated ? new Color(0.30f, 0.90f, 0.92f, 0.5f) : Hairline;
                outline.effectDistance = new Vector2(1f, -1f);
            }
        }

        /// <summary>
        /// Creates a styled runtime button with stable anchors and a non-raycast
        /// TMP label. Callers remain responsible for wiring business actions.
        /// </summary>
        public static Button CreateButton(
            Transform parent,
            string name,
            string label,
            ButtonStyle style,
            Vector2 size,
            Vector2 position)
        {
            if (parent == null) return null;
            GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            UISemantic semantic = buttonObject.AddComponent<UISemantic>();
            semantic.buttonStyle = style;
            Image image = buttonObject.GetComponent<Image>();
            image.sprite = RoundedRect;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            ApplyToButton(button, style);
            TMP_Text labelText = CreateLabel(buttonObject.transform, "Label", label, size, Vector2.zero, 14f);
            if (labelText != null) labelText.color = PrimaryText;
            return button;
        }

        /// <summary>Creates a styled, non-interactive TMP label under a parent.</summary>
        public static TMP_Text CreateLabel(
            Transform parent,
            string name,
            string value,
            Vector2 size,
            Vector2 position,
            float fontSize = 14f)
        {
            if (parent == null) return null;
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = GetValidFontAsset();
            text.text = value ?? string.Empty;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = PrimaryText;
            text.raycastTarget = false;
            ApplyToText(text);
            return text;
        }

        private static void GetButtonColors(ButtonStyle style, out Color normal, out Color highlighted, out Color pressed)
        {
            switch (style)
            {
                case ButtonStyle.Primary:
                    normal = Accent;
                    highlighted = AccentBright;
                    pressed = AccentPressed;
                    break;
                case ButtonStyle.Danger:
                    normal = Danger;
                    highlighted = DangerBright;
                    pressed = new Color(0.48f, 0.05f, 0.04f, 1f);
                    break;
                case ButtonStyle.Secondary:
                    normal = new Color(0.08f, 0.16f, 0.18f, 1f);
                    highlighted = new Color(0.18f, 0.34f, 0.36f, 1f);
                    pressed = new Color(0.04f, 0.10f, 0.12f, 1f);
                    break;
                default:
                    normal = new Color(0.11f, 0.20f, 0.22f, 1f);
                    highlighted = new Color(0.20f, 0.43f, 0.46f, 1f);
                    pressed = new Color(0.05f, 0.12f, 0.14f, 1f);
                    break;
            }
        }

        private static ButtonStyle ResolveButtonStyle(Button button)
        {
            UISemantic semantic = button != null ? button.GetComponent<UISemantic>() : null;
            if (semantic != null)
                return semantic.buttonStyle;

            string name = button == null ? string.Empty : button.name ?? string.Empty;
            if (ContainsAny(name, "Restart", "重做", "Cancel", "取消", "Critical", "危险", "紧急停止"))
                return ButtonStyle.Danger;
            if (ContainsAny(name, "Next", "下一步", "Start", "开始", "Proceed", "确认", "继续"))
                return ButtonStyle.Primary;
            if (ContainsAny(name, "Back", "返回", "上一页", "提示", "设置"))
                return ButtonStyle.Secondary;
            return ButtonStyle.Default;
        }

        private static void ApplyIconIfNeeded(Image image)
        {
            if (image == null || image.sprite != null) return;
            string imageName = image.name ?? string.Empty;
            UISemantic semantic = image.GetComponent<UISemantic>();
            VRUIIconKind? kind = semantic != null ? ToIconKind(semantic.iconKind) : null;
            Color iconColor = SecondaryText;

            if (!kind.HasValue && (imageName.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   imageName.IndexOf("Critical", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                kind = VRUIIconKind.Triangle;
                iconColor = DangerText;
            }
            else if (!kind.HasValue && (imageName.IndexOf("Hint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        imageName.IndexOf("Info", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                kind = VRUIIconKind.Info;
                iconColor = AccentBright;
            }
            else if (!kind.HasValue && (imageName.IndexOf("Microphone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        imageName.IndexOf("Mic", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                kind = VRUIIconKind.Microphone;
            }
            else if (!kind.HasValue && (imageName.IndexOf("Success", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        imageName.IndexOf("Check", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                kind = VRUIIconKind.Check;
                iconColor = new Color(0.35f, 0.85f, 0.45f, 1f);
            }

            if (!kind.HasValue) return;
            Sprite sprite = GetIcon(kind.Value);
            if (sprite == null) return;
            image.sprite = sprite;
            image.color = iconColor;
        }

        private static VRUIIconKind? ToIconKind(IconKind kind)
        {
            switch (kind)
            {
                case IconKind.Circle: return VRUIIconKind.Circle;
                case IconKind.Triangle: return VRUIIconKind.Triangle;
                case IconKind.Check: return VRUIIconKind.Check;
                case IconKind.Book: return VRUIIconKind.Book;
                case IconKind.Warning: return VRUIIconKind.Warning;
                case IconKind.Microphone: return VRUIIconKind.Microphone;
                case IconKind.Info: return VRUIIconKind.Info;
                default: return null;
            }
        }

        private static Color ResolveTextColor(TMP_Text text)
        {
            UISemantic semantic = text.GetComponent<UISemantic>();
            if (semantic != null && semantic.textRole != TextRole.None)
            {
                switch (semantic.textRole)
                {
                    case TextRole.Title: return PrimaryText;
                    case TextRole.Body: return SecondaryText;
                    case TextRole.Label: return SecondaryText;
                    case TextRole.Value: return AccentBright;
                    case TextRole.Accent: return AccentBright;
                    case TextRole.Warning: return WarningText;
                    case TextRole.Danger: return DangerText;
                }
            }

            string objectName = (text.name ?? string.Empty).ToLowerInvariant();
            string parentName = text.transform.parent != null
                ? (text.transform.parent.name ?? string.Empty).ToLowerInvariant()
                : string.Empty;
            string fullName = objectName + " " + parentName;
            if (fullName.Contains("title") || fullName.Contains("header") || fullName.Contains("stepnumber"))
                return PrimaryText;
            if (fullName.Contains("warning") || fullName.Contains("critical") || fullName.Contains("safety"))
                return WarningText;
            if (fullName.Contains("description") || fullName.Contains("guide") || fullName.Contains("message") ||
                fullName.Contains("summary") || fullName.Contains("criteria"))
                return SecondaryText;
            if (fullName.Contains("score") || fullName.Contains("percent") || fullName.Contains("step"))
                return AccentBright;
            // Runtime-created showcase text does not always carry a semantic
            // component. Keep that text readable by default; muted gray is
            // reserved for explicitly secondary telemetry.
            return SecondaryText;
        }

        private static bool IsPanelImage(Image image)
        {
            if (image.GetComponent<Button>() != null) return false;
            string imageName = image.name ?? string.Empty;
            string parentName = image.transform.parent != null ? image.transform.parent.name ?? string.Empty : string.Empty;
            if (imageName.IndexOf("ProgressFill", StringComparison.OrdinalIgnoreCase) >= 0 ||
                imageName.IndexOf("Fill", StringComparison.OrdinalIgnoreCase) >= 0 ||
                imageName.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                imageName.IndexOf("Stripe", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            return imageName.IndexOf("Panel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   imageName.IndexOf("Background", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   imageName.IndexOf("Card", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   parentName.IndexOf("Panel", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ContainsAny(string value, params string[] keywords)
        {
            for (int i = 0; i < keywords.Length; i++)
            {
                if (!string.IsNullOrEmpty(keywords[i]) &&
                    value.IndexOf(keywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static void EnsureSprites()
        {
            if (_roundedRect != null) return;
            _roundedRect = CreateRoundedRectSprite();
            _icons[VRUIIconKind.Circle] = CreateCircleSprite();
            _icons[VRUIIconKind.Triangle] = CreateTriangleSprite();
            _icons[VRUIIconKind.Check] = CreateCheckSprite();
            _icons[VRUIIconKind.Book] = CreateBookSprite();
            _icons[VRUIIconKind.Microphone] = CreateMicrophoneSprite();
            _icons[VRUIIconKind.Info] = CreateInfoSprite();
            _icons[VRUIIconKind.Warning] = _icons[VRUIIconKind.Triangle];
        }

        private static Texture2D CreateTexture(int width, int height, string name)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = name;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        private static Sprite CreateRoundedRectSprite()
        {
            int size = 128;
            int radius = 22;
            Texture2D texture = CreateTexture(size, size, "VRUIRoundedRect");
            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = x < radius ? radius : (x >= size - radius ? size - 1 - radius : x);
                    float cy = y < radius ? radius : (y >= size - radius ? size - 1 - radius : y);
                    float dx = x - cx;
                    float dy = y - cy;
                    texture.SetPixel(x, y, dx * dx + dy * dy <= radius * radius ? Color.white : clear);
                }
            }
            texture.Apply();
            Vector4 border = new Vector4(radius, radius, radius, radius);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, border);
        }

        private static Sprite CreateCircleSprite()
        {
            int size = 64;
            Texture2D texture = CreateTexture(size, size, "VRUICircle");
            Color clear = new Color(1f, 1f, 1f, 0f);
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            float radius = size * 0.46f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - center.x;
                    float dy = y + 0.5f - center.y;
                    texture.SetPixel(x, y, dx * dx + dy * dy <= radius * radius ? Color.white : clear);
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        private static Sprite CreateTriangleSprite()
        {
            int size = 64;
            Texture2D texture = CreateTexture(size, size, "VRUITriangle");
            Color clear = new Color(1f, 1f, 1f, 0f);
            Vector2 a = new Vector2(size * 0.5f, size * 0.88f);
            Vector2 b = new Vector2(size * 0.12f, size * 0.14f);
            Vector2 c = new Vector2(size * 0.88f, size * 0.14f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, y, PointInTriangle(new Vector2(x + 0.5f, y + 0.5f), a, b, c) ? Color.white : clear);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        private static Sprite CreateCheckSprite()
        {
            int size = 64;
            Texture2D texture = CreateTexture(size, size, "VRUICheck");
            Color clear = new Color(1f, 1f, 1f, 0f);
            Vector2 p0 = new Vector2(16, 30);
            Vector2 p1 = new Vector2(28, 46);
            Vector2 p2 = new Vector2(50, 18);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float distance = Mathf.Min(DistanceToSegment(p, p0, p1), DistanceToSegment(p, p1, p2));
                    texture.SetPixel(x, y, distance <= 6f ? Color.white : clear);
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        private static Sprite CreateBookSprite()
        {
            int size = 64;
            Texture2D texture = CreateTexture(size, size, "VRUIBook");
            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool inside = x >= 10 && x < 54 && y >= 8 && y < 56;
                    bool spine = x >= 30 && x < 34;
                    texture.SetPixel(x, y, inside && !spine ? Color.white : clear);
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        private static Sprite CreateMicrophoneSprite()
        {
            int size = 64;
            Texture2D texture = CreateTexture(size, size, "VRUIMicrophone");
            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    bool capsule = Mathf.Abs(p.x - 32f) <= 8f && p.y >= 20f && p.y <= 49f;
                    bool arc = DistanceToSegment(p, new Vector2(15f, 26f), new Vector2(15f, 20f)) <= 3f ||
                               DistanceToSegment(p, new Vector2(15f, 20f), new Vector2(32f, 12f)) <= 3f ||
                               DistanceToSegment(p, new Vector2(32f, 12f), new Vector2(49f, 20f)) <= 3f ||
                               DistanceToSegment(p, new Vector2(49f, 20f), new Vector2(49f, 26f)) <= 3f;
                    bool stem = Mathf.Abs(p.x - 32f) <= 3f && p.y >= 6f && p.y <= 17f;
                    texture.SetPixel(x, y, capsule || arc || stem ? Color.white : clear);
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        private static Sprite CreateInfoSprite()
        {
            int size = 64;
            Texture2D texture = CreateTexture(size, size, "VRUIInfo");
            Color clear = new Color(1f, 1f, 1f, 0f);
            Vector2 center = new Vector2(32f, 32f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    bool ring = Mathf.Abs(Vector2.Distance(p, center) - 24f) <= 3f;
                    bool stem = Mathf.Abs(p.x - 32f) <= 3f && p.y >= 18f && p.y <= 41f;
                    bool dot = Vector2.Distance(p, new Vector2(32f, 47f)) <= 3.5f;
                    texture.SetPixel(x, y, ring || stem || dot ? Color.white : clear);
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Sign(p, a, b);
            float d2 = Sign(p, b, c);
            float d3 = Sign(p, c, a);
            bool hasNeg = d1 < 0 || d2 < 0 || d3 < 0;
            bool hasPos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(hasNeg && hasPos);
        }

        private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            if (lengthSq <= 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq);
            return Vector2.Distance(p, a + t * ab);
        }
    }
}
