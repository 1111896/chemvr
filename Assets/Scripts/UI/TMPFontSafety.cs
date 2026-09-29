using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Runtime TMP font repair. The project has a damaged Chinese SDF atlas that
    /// maps common characters to the wrong glyphs. This component creates a fresh
    /// Chinese font asset from the Windows system font and applies it to every
    /// TMP_Text in the scene, including text created later by desktop UI scripts.
    /// </summary>
    public class TMPFontSafety : MonoBehaviour
    {
        private static TMP_FontAsset _safeFont;
        private static bool _fontCreationAttempted;
        private float _nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (Object.FindObjectOfType<TMPFontSafety>() != null) return;
            var go = new GameObject("TMPFontSafety");
            go.AddComponent<TMPFontSafety>();
        }

        private void OnEnable() => ApplyToAllText();

        private void Update()
        {
            if (Time.time < _nextScanTime) return;
            _nextScanTime = Time.time + 0.5f;
            ApplyToAllText();
        }

        public static TMP_FontAsset GetSafeFont()
        {
            if (_safeFont != null) return _safeFont;
            if (_fontCreationAttempted) return null;
            _fontCreationAttempted = true;

            List<TMP_FontAsset> configuredFallbacks = TMP_Settings.fallbackFontAssets;
            if (configuredFallbacks != null)
            {
                TMP_FontAsset projectFont = configuredFallbacks.Find(IsUsable);
                if (projectFont != null)
                {
                    _safeFont = projectFont;
                    return projectFont;
                }
            }

            TMP_FontAsset loadedProjectFont = null;
            foreach (TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font != null && font.name == "NotoSansSC-Regular SDF" && IsUsable(font))
                {
                    loadedProjectFont = font;
                    break;
                }
            }
            if (loadedProjectFont != null)
            {
                _safeFont = loadedProjectFont;
                RegisterRuntimeFallback(loadedProjectFont);
                return loadedProjectFont;
            }

            // Clear any damaged fallback font assets before text rendering touches them.
            try
            {
                List<TMP_FontAsset> fallbackFonts = TMP_Settings.fallbackFontAssets;
                if (fallbackFonts != null) fallbackFonts.Clear();
            }
            catch
            {
                // TMP_Settings can be unavailable in very early startup; ignore and retry later.
            }

            // Runtime OS font synthesis is intentionally disabled. Some Unity
            // versions report every installed CJK font as unloadable even when
            // the project already contains a valid dynamic SDF asset.
            return null;
        }

        public static void RepairAllFontAssets()
        {
            TMP_FontAsset[] fontAssets = Object.FindObjectsOfType<TMP_FontAsset>(true);
            for (int i = 0; i < fontAssets.Length; i++)
            {
                TMP_FontAsset fontAsset = fontAssets[i];
                if (fontAsset == null) continue;
                if (fontAsset.atlasTextures == null || fontAsset.atlasTextures.Length == 0 || fontAsset.atlasTextures[0] == null)
                    continue;

                List<TMP_FontAsset> fallbacks = fontAsset.fallbackFontAssetTable;
                if (fallbacks == null) continue;
                for (int j = 0; j < fallbacks.Count; j++)
                {
                    TMP_FontAsset fallback = fallbacks[j];
                    if (fallback == null || fallback.atlasTextures == null || fallback.atlasTextures.Length == 0 || fallback.atlasTextures[0] == null)
                    {
                        fallbacks[j] = _safeFont != null ? _safeFont : null;
                    }
                }
            }
        }

        public static void ApplyToAllText()
        {
            RepairAllFontAssets();
            TMP_FontAsset safeFont = GetSafeFont();
            if (safeFont == null) return;

            TMP_Text[] allText = Object.FindObjectsOfType<TMP_Text>(true);
            for (int i = 0; i < allText.Length; i++)
            {
                ApplyToText(allText[i], safeFont);
            }
        }

        private static void ApplyToText(TMP_Text text, TMP_FontAsset safeFont)
        {
            if (text == null || safeFont == null) return;

            if (text.font != safeFont)
            {
                text.font = safeFont;
                text.fontSharedMaterial = safeFont.material;
                if (text is TextMeshProUGUI ugui)
                {
                    ugui.UpdateFontAsset();
                }
                else if (text is TextMeshPro textMesh)
                {
                    textMesh.UpdateFontAsset();
                }
            }

            string currentText = text.text;
            if (!string.IsNullOrEmpty(currentText))
            {
                string sanitized = SanitizeUnsupportedGlyphs(currentText);
                if (sanitized != currentText)
                {
                    text.text = sanitized;
                }
            }
        }

        private static string SanitizeUnsupportedGlyphs(string value)
        {
            StringBuilder builder = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '\u00B9': builder.Append('1'); break;
                    case '\u00B2': builder.Append('2'); break;
                    case '\u00B3': builder.Append('3'); break;
                    case '\u2070': builder.Append('0'); break;
                    case '\u2080': builder.Append('0'); break;
                    case '\u2081': builder.Append('1'); break;
                    case '\u2082': builder.Append('2'); break;
                    case '\u2083': builder.Append('3'); break;
                    case '\u2084': builder.Append('4'); break;
                    case '\u2085': builder.Append('5'); break;
                    case '\u2086': builder.Append('6'); break;
                    case '\u2087': builder.Append('7'); break;
                    case '\u2088': builder.Append('8'); break;
                    case '\u2089': builder.Append('9'); break;
                    case '\u2192': builder.Append("->"); break;
                    case '\u21D2': builder.Append("=>"); break;
                    case '\u26D4': builder.Append("DANGER"); break;
                    case '\u26A0': builder.Append("WARNING"); break;
                    case '\u274C': builder.Append("X"); break;
                    case '\u2705': builder.Append("OK"); break;
                    case '\uFE0F': break;
                    default: builder.Append(c); break;
                }
            }

            return builder.ToString();
        }

        private static void RegisterRuntimeFallback(TMP_FontAsset fontAsset)
        {
            List<TMP_FontAsset> fallbackFonts = TMP_Settings.fallbackFontAssets;
            if (fallbackFonts != null)
            {
                fallbackFonts.Clear();
                fallbackFonts.Add(fontAsset);
            }

        }

        private static bool IsUsable(TMP_FontAsset fontAsset)
        {
            return fontAsset != null &&
                   fontAsset.atlasTextures != null &&
                   fontAsset.atlasTextures.Length > 0 &&
                   fontAsset.atlasTextures[0] != null;
        }
    }
}
