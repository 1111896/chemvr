using UnityEngine;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Compatibility bootstrap for the hand menu. The shared VRUIStyle pass
    /// owns panel tint, borders and title colors; this component only forwards
    /// to that idempotent entry point.
    /// </summary>
    public sealed class ChemVRUIAesthetics : MonoBehaviour
    {
        private static ChemVRUIAesthetics _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<ChemVRUIAesthetics>() != null) return;
            GameObject host = new GameObject("ChemVR UI Aesthetics");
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
            VRHandMenu handMenu = FindObjectOfType<VRHandMenu>();
            if (handMenu != null) VRUIStyle.ApplyToRoot(handMenu.transform);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
