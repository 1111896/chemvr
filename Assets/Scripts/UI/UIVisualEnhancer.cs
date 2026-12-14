using UnityEngine;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Compatibility bootstrap retained for authored scenes. Visual styling is
    /// now owned exclusively by VRUIStyle so no duplicate glow hierarchy is
    /// added after the shared pass.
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
            GameObject go = new GameObject("UIVisualEnhancer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<UIVisualEnhancer>();
            _instance.Invoke(nameof(Apply), 2f);
        }

        private void Apply()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled || _applied) return;
            _applied = true;
            VRUIStyle.ApplyAll();
        }
    }
}
