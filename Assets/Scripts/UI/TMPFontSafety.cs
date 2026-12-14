using TMPro;
using UnityEngine;

namespace ChemistryLab.UI
{
    /// <summary>
    /// One-shot TMP font repair. Font resolution is delegated to VRUIStyle so
    /// configured fallback assets remain read-only and chemically meaningful
    /// Unicode text is never rewritten.
    /// </summary>
    public class TMPFontSafety : MonoBehaviour
    {
        private bool _applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (Object.FindObjectOfType<TMPFontSafety>() != null) return;
            GameObject go = new GameObject("TMPFontSafety");
            go.AddComponent<TMPFontSafety>();
        }

        private void OnEnable()
        {
            if (_applied) return;
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            _applied = true;
            ApplyToAllText();
        }

        /// <summary>Returns the same validated project font used by VRUIStyle.</summary>
        public static TMP_FontAsset GetSafeFont()
        {
            return VRUIStyle.GetValidFontAsset();
        }

        /// <summary>
        /// Compatibility entry point retained for existing callers. It only
        /// repairs missing or invalid text font references.
        /// </summary>
        public static void ApplyToAllText()
        {
            TMP_FontAsset safeFont = GetSafeFont();
            if (safeFont == null) return;

            TMP_Text[] allText = Object.FindObjectsOfType<TMP_Text>(true);
            for (int i = 0; i < allText.Length; i++)
                ApplyToText(allText[i], safeFont);
        }

        /// <summary>
        /// Compatibility entry point retained without mutating global fallback
        /// lists or replacing authored fallback entries.
        /// </summary>
        public static void RepairAllFontAssets()
        {
            ApplyToAllText();
        }

        private static void ApplyToText(TMP_Text text, TMP_FontAsset safeFont)
        {
            if (text == null || safeFont == null) return;
            if (text.font != null && text.font.atlasTextures != null &&
                text.font.atlasTextures.Length > 0 && text.font.atlasTextures[0] != null &&
                text.font.name.IndexOf("LiberationSans", System.StringComparison.OrdinalIgnoreCase) < 0)
                return;

            text.font = safeFont;
            if (text is TextMeshProUGUI ugui)
                ugui.UpdateFontAsset();
            else if (text is TextMeshPro textMesh)
                textMesh.UpdateFontAsset();
        }
    }
}
