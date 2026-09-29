using System;
using UnityEngine;

namespace ChemistryLab.Audio
{
    /// <summary>
    /// 音效枚举（任务书 5.1）。
    /// </summary>
    public enum Sfx
    {
        PourLoop,
        Bubble,
        GlassClink,
        HeatingLoop,
        UiTap,
        WarningL1,
        WarningL2,
        WarningL3,
        ReactionBoom,
        GasHiss,
        Ignite,
        AmbientLab
    }

    /// <summary>
    /// 任务 5.1：SFX 库资产。每项多个变体 + 音量/音高随机区间。
    /// 音频文件由人工从 CC0 素材源下载后填入；clip 为空时安全降级（no-op + 首次日志）。
    /// </summary>
    [CreateAssetMenu(menuName = "ChemVR/SFX Library", fileName = "SfxLibrary")]
    public class SfxLibrary : ScriptableObject
    {
        [Serializable]
        public class SfxEntry
        {
            public Sfx sfx;
            public AudioClip[] clips;
            [Range(0f, 2f)] public float volume = 1f;
            [Range(0.5f, 1.5f)] public float pitchMin = 0.95f;
            [Range(0.5f, 1.5f)] public float pitchMax = 1.05f;
            public bool loop;
            [Range(0f, 1f)] public float spatialBlend = 1f;
        }

        public SfxEntry[] entries;

        public SfxEntry Find(Sfx sfx)
        {
            if (entries == null) return null;
            foreach (var e in entries)
            {
                if (e != null && e.sfx == sfx) return e;
            }
            return null;
        }

        public AudioClip GetRandomClip(Sfx sfx)
        {
            var entry = Find(sfx);
            if (entry == null || entry.clips == null || entry.clips.Length == 0) return null;
            return entry.clips[UnityEngine.Random.Range(0, entry.clips.Length)];
        }
    }
}
