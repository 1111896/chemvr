using UnityEngine;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// 任务 6.3：反应 VFX 预制档。ReactionVisualDirector 按 ChemicalReaction 的
    /// reactionId 查 profile 播放（替代写死在导演脚本里的粒子）。
    /// </summary>
    [CreateAssetMenu(menuName = "ChemVR/Reaction VFX Profile", fileName = "ReactionVfxProfile")]
    public class ReactionVfxProfile : ScriptableObject
    {
        [Tooltip("ChemicalReaction.reactionId，如 sodium_water / chlorine_preparation")]
        public string reactionId;
        [Tooltip("显示名称；留空时由运行时反应画像提供")]
        public string title;
        [Tooltip("教师端图表类型，例如 temperature / gas_flow / precipitate")]
        public string chartProfile;
        public ParticleSystem vfxPrefab;
        [Tooltip("Keep this true only for a curated accent. Main reaction cues are generated at the vessel liquid surface.")]
        public bool usePrefabAccent;
        [Tooltip("播放时长（秒），持续型填 -1")]
        public float duration = 3f;
        public Color primaryColor = Color.white;
        public Color secondaryColor = Color.white;
        [Range(0f, 2f)] public float heatIntensity = 1f;
        public ChemistryLab.Audio.Sfx sfx = ChemistryLab.Audio.Sfx.ReactionBoom;
        [Tooltip("触觉模式：light / strong / pulse")]
        public string hapticPattern = "light";
        public bool lightFlash;
    }
}
