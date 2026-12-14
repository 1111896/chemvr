using UnityEngine;

namespace ChemistryLab.UI
{
    /// <summary>Semantic text roles used by the shared VR UI style pass.</summary>
    public enum TextRole
    {
        None,
        Title,
        Body,
        Label,
        Value,
        Accent,
        Warning,
        Danger
    }

    /// <summary>Semantic panel roles used by the shared VR UI style pass.</summary>
    public enum PanelRole
    {
        Default,
        Elevated
    }

    /// <summary>Semantic icon roles used by the shared VR UI style pass.</summary>
    public enum IconKind
    {
        None,
        Circle,
        Triangle,
        Check,
        Book,
        Warning,
        Microphone,
        Info
    }

    /// <summary>
    /// Optional semantic metadata for VR UI elements. Existing objects do not
    /// need this component; the style pass keeps its legacy name-based fallback.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UISemantic : MonoBehaviour
    {
        /// <summary>Optional text role; None keeps the legacy name-based fallback.</summary>
        public TextRole textRole = TextRole.None;

        /// <summary>Panel elevation used by the shared glass-panel style.</summary>
        public PanelRole panelRole = PanelRole.Default;

        /// <summary>Optional icon role for an Image with no authored sprite.</summary>
        public IconKind iconKind = IconKind.None;

        /// <summary>Button color role used by VRUIStyle.ApplyToButton.</summary>
        public ButtonStyle buttonStyle = ButtonStyle.Default;

        /// <summary>Opt-in typewriter animation for a static title.</summary>
        public bool enableTypewriter;

        /// <summary>Whether the shared animation pass adds hover/press scaling.</summary>
        public bool enableHoverScale = true;
    }

    /// <summary>
    /// Internal idempotence marker for the shared style pass. It is deliberately
    /// lightweight so repeated ApplyToRoot calls never add duplicate helpers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIStyledStamp : MonoBehaviour
    {
        public const int CurrentVersion = 2;

        /// <summary>Style token version written by VRUIStyle.ApplyToRoot.</summary>
        public int version = CurrentVersion;
    }
}
