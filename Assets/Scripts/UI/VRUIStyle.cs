using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ChemistryLab.UI
{
    public enum VRUIIconKind
    {
        Circle,
        Triangle,
        Check,
        Book,
        Warning
    }

    public static class VRUIStyle
    {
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

        public static TMP_FontAsset GetValidFontAsset()
        {
            if (_fontChecked) return _cachedFont;
            _fontChecked = true;

            try
            {
                if (TMP_Settings.defaultFontAsset != null && HasAtlas(TMP_Settings.defaultFontAsset))
                {
                    _cachedFont = TMP_Settings.defaultFontAsset;
                    return _cachedFont;
                }
            }
            catch
            {
                _cachedFont = null;
            }

            try
            {
                TMP_FontAsset[] all = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                foreach (TMP_FontAsset font in all)
                {
                    if (font != null && HasAtlas(font))
                    {
                        _cachedFont = font;
                        break;
                    }
                }
            }
            catch
            {
                _cachedFont = null;
            }

            return _cachedFont;
        }

        private static bool HasAtlas(TMP_FontAsset font)
        {
            try
            {
                return font != null && font.atlasTextures != null && font.atlasTextures.Length > 0 && font.atlasTextures[0] != null;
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
            foreach (Canvas canvas in canvases)
            {
                if (canvas != null) ApplyToRoot(canvas.transform);
            }
        }

        public static void ApplyToRoot(Transform root)
        {
            if (root == null) return;
            EnsureSprites();

            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            foreach (TMP_Text text in texts) ApplyToText(text);

            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            foreach (Button button in buttons) ApplyToButton(button);

            Image[] images = root.GetComponentsInChildren<Image>(true);
            foreach (Image image in images)
            {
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
            if (validFont != null)
            {
                bool needReplace = false;
                try
                {
                    needReplace = text.font == null || !HasAtlas(text.font);
                }
                catch
                {
                    needReplace = true;
                }
                if (needReplace) text.font = validFont;
            }

            text.color = ResolveTextColor(text);
            text.lineSpacing = 1.08f;
            text.enableWordWrapping = true;
            text.richText = true;
            text.overflowMode = TextOverflowModes.Ellipsis;

            Shadow shadow = text.GetComponent<Shadow>();
            if (shadow == null)
            {
                shadow = text.gameObject.AddComponent<Shadow>();
            }
            shadow.effectColor = new Color(0f, 0.02f, 0.03f, 0.72f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        public static void ApplyToButton(Button button)
        {
            if (button == null) return;

            string buttonName = button.name ?? string.Empty;
            bool isPrimary = ContainsAny(buttonName, "Next", "下一步", "Start", "开始", "Proceed", "确认", "继续");
            bool isDanger = ContainsAny(buttonName, "Restart", "重做", "Cancel", "取消", "Critical", "危险", "Back", "返回");

            Color normal = isDanger ? Danger : isPrimary ? Accent : new Color(0.11f, 0.20f, 0.22f, 1f);
            Color highlighted = isDanger ? DangerBright : isPrimary ? AccentBright : new Color(0.20f, 0.43f, 0.46f, 1f);
            Color pressed = isDanger ? new Color(0.48f, 0.05f, 0.04f, 1f) : isPrimary ? AccentPressed : new Color(0.05f, 0.12f, 0.14f, 1f);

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
            if (image != null)
            {
                if (image.sprite == null) image.sprite = RoundedRect;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1f;
                image.color = normal;
                if (image.GetComponent<Shadow>() == null)
                {
                    Shadow shadow = image.gameObject.AddComponent<Shadow>();
                    shadow.effectColor = new Color(0f, 0.02f, 0.03f, 0.68f);
                    shadow.effectDistance = new Vector2(3f, -3f);
                }
                Outline outline = image.GetComponent<Outline>() ?? image.gameObject.AddComponent<Outline>();
                outline.effectColor = isDanger ? new Color(1f, 0.25f, 0.18f, 0.46f) : new Color(0.28f, 0.92f, 0.96f, 0.32f);
                outline.effectDistance = new Vector2(1f, -1f);
            }
        }

        public static void ApplyToPanel(Image image)
        {
            if (image == null) return;
            image.sprite = RoundedRect;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
            string imageName = image.name ?? string.Empty;
            bool elevated = imageName.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            imageName.IndexOf("Critical", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            imageName.IndexOf("Complete", StringComparison.OrdinalIgnoreCase) >= 0;
            image.color = elevated ? GlassPanelRaised : GlassPanel;

            if (image.GetComponent<Shadow>() == null)
            {
                Shadow shadow = image.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0.02f, 0.03f, 0.78f);
                shadow.effectDistance = new Vector2(5f, -5f);
            }
            Outline outline = image.GetComponent<Outline>() ?? image.gameObject.AddComponent<Outline>();
            outline.effectColor = elevated ? new Color(0.30f, 0.90f, 0.92f, 0.5f) : Hairline;
            outline.effectDistance = new Vector2(1f, -1f);
        }

        private static void ApplyIconIfNeeded(Image image)
        {
            string imageName = image.name ?? string.Empty;
            VRUIIconKind? kind = null;

            if (imageName.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0 ||
                imageName.IndexOf("Critical", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                kind = VRUIIconKind.Triangle;
                image.color = DangerText;
            }
            else if (imageName.IndexOf("Hint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     imageName.IndexOf("Info", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                kind = VRUIIconKind.Circle;
                image.color = AccentBright;
            }
            else if (imageName.IndexOf("Microphone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     imageName.IndexOf("Mic", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                kind = VRUIIconKind.Book;
                image.color = SecondaryText;
            }
            else if (imageName.IndexOf("Success", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     imageName.IndexOf("Check", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                kind = VRUIIconKind.Check;
                image.color = new Color(0.35f, 0.85f, 0.45f, 1f);
            }

            if (kind.HasValue && image.sprite == null)
            {
                Sprite sprite = GetIcon(kind.Value);
                if (sprite != null) image.sprite = sprite;
            }
        }

        private static Color ResolveTextColor(TMP_Text text)
        {
            string objectName = (text.name ?? string.Empty).ToLowerInvariant();
            string parentName = text.transform.parent != null ? (text.transform.parent.name ?? string.Empty).ToLowerInvariant() : string.Empty;
            string fullName = objectName + " " + parentName;

            if (fullName.Contains("title") || fullName.Contains("header") || fullName.Contains("stepnumber"))
                return PrimaryText;
            if (fullName.Contains("warning") || fullName.Contains("critical") || fullName.Contains("safety"))
                return WarningText;
            if (fullName.Contains("description") || fullName.Contains("guide") || fullName.Contains("message") || fullName.Contains("summary") || fullName.Contains("criteria"))
                return SecondaryText;
            if (fullName.Contains("score") || fullName.Contains("percent") || fullName.Contains("step"))
                return AccentBright;

            return MutedText;
        }

        private static bool IsPanelImage(Image image)
        {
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
            foreach (string keyword in keywords)
            {
                if (!string.IsNullOrEmpty(keyword) && value.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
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
        }

        private static Sprite CreateRoundedRectSprite()
        {
            int size = 128;
            int radius = 22;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "VRUIRoundedRect";
            Color clear = new Color(1f, 1f, 1f, 0f);
            Color white = Color.white;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x;
                    float py = y;
                    float cx = px < radius ? radius : (px >= size - radius ? size - 1 - radius : px);
                    float cy = py < radius ? radius : (py >= size - radius ? size - 1 - radius : py);
                    float dx = px - cx;
                    float dy = py - cy;
                    texture.SetPixel(x, y, (dx * dx + dy * dy <= radius * radius) ? white : clear);
                }
            }

            texture.Apply();
            Vector4 border = new Vector4(radius, radius, radius, radius);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static Sprite CreateCircleSprite()
        {
            int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "VRUICircle";
            Color clear = new Color(1f, 1f, 1f, 0f);
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            float radius = size * 0.46f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - center.x;
                    float dy = y + 0.5f - center.y;
                    texture.SetPixel(x, y, (dx * dx + dy * dy <= radius * radius) ? Color.white : clear);
                }
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        private static Sprite CreateTriangleSprite()
        {
            int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "VRUITriangle";
            Color clear = new Color(1f, 1f, 1f, 0f);
            Vector2 a = new Vector2(size * 0.5f, size * 0.88f);
            Vector2 b = new Vector2(size * 0.12f, size * 0.14f);
            Vector2 c = new Vector2(size * 0.88f, size * 0.14f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    texture.SetPixel(x, y, PointInTriangle(p, a, b, c) ? Color.white : clear);
                }
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.zero);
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

        private static Sprite CreateCheckSprite()
        {
            int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "VRUICheck";
            Color clear = new Color(1f, 1f, 1f, 0f);
            Vector2 p0 = new Vector2(16, 30);
            Vector2 p1 = new Vector2(28, 46);
            Vector2 p2 = new Vector2(50, 18);
            float thickness = 6f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(DistanceToSegment(p, p0, p1), DistanceToSegment(p, p1, p2));
                    texture.SetPixel(x, y, d <= thickness ? Color.white : clear);
                }
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            if (lengthSq <= 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq);
            Vector2 projection = a + t * ab;
            return Vector2.Distance(p, projection);
        }

        private static Sprite CreateBookSprite()
        {
            int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "VRUIBook";
            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inside = x >= 10 && x < 54 && y >= 8 && y < 56;
                    bool spine = x >= 30 && x < 34;
                    texture.SetPixel(x, y, inside && !spine ? Color.white : clear);
                }
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }
    }
}
