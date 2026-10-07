using System.Collections.Generic;
using UnityEngine;
using ChemistryLab.Core;

namespace ChemistryLab.Audio
{
    /// <summary>
    /// 任务 5.2：音频管理器（ServiceLocator 注册，与 VRHapticsManager 同模式）。
    /// AudioSource 池 + 3D 定位 + 循环淡入淡出 + 主音量/音效/语音 PlayerPrefs 持久化。
    /// clip 缺失安全降级：no-op + 首次日志，禁止 NullRef。
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public SfxLibrary library;
        [Tooltip("AudioSource 池大小")]
        public int poolSize = 12;
        [Tooltip("程序化音频生成器（无外部音频资源时自动兜底）")]
        public ProceduralAudioGenerator proceduralAudio;

        const string MasterKey = "chemvr.audio.master";
        const string SfxKey = "chemvr.audio.sfx";
        const string VoiceKey = "chemvr.audio.voice";

        private AudioSource[] _pool;
        private int _nextSource;
        private readonly Dictionary<Sfx, AudioSource> _loops = new();
        private readonly HashSet<Sfx> _loggedMissing = new();

        private AudioSource _ambientSource;
        private Coroutine _fadeRoutine;
        private bool _proceduralWarned;

        public float MasterVolume { get; private set; } = 1f;
        public float SfxVolume { get; private set; } = 1f;
        public float VoiceVolume { get; private set; } = 1f;

        void Awake()
        {
            ServiceLocator.Register(this);
            LoadPrefs();
            InitPool();
            EnsureProceduralAudio();
            StartAmbient();
        }

        private void EnsureProceduralAudio()
        {
            if (proceduralAudio == null)
            {
                proceduralAudio = GetComponent<ProceduralAudioGenerator>();
                if (proceduralAudio == null)
                {
                    proceduralAudio = gameObject.AddComponent<ProceduralAudioGenerator>();
                }
            }
        }

        /// <summary>用程序化音频兜底（无外部资源时）</summary>
        private void PlayProceduralFallback(Sfx sfx, Vector3 position, float vol)
        {
            if (proceduralAudio == null) return;
            if (!_proceduralWarned)
            {
                _proceduralWarned = true;
                Debug.Log("[ChemVR][Audio] 使用程序化音频兜底（无外部音频资源）");
            }
            switch (sfx)
            {
                case Sfx.PourLoop: proceduralAudio.PlayPour(); break;
                case Sfx.Bubble: proceduralAudio.PlayBubble(); break;
                case Sfx.GlassClink: proceduralAudio.PlayClick(); break;
                case Sfx.HeatingLoop: proceduralAudio.PlayReaction(); break;
                case Sfx.UiTap: proceduralAudio.PlayClick(); break;
                case Sfx.WarningL1:
                case Sfx.WarningL2:
                case Sfx.WarningL3: proceduralAudio.PlayDangerWarning(); break;
                case Sfx.ReactionBoom: proceduralAudio.PlayReaction(); break;
                case Sfx.GasHiss: proceduralAudio.PlayReaction(); break;
                case Sfx.Ignite: proceduralAudio.PlaySuccess(); break;
                case Sfx.AmbientLab: /* 环境音不程序化生成 */ break;
            }
        }

        void OnDestroy()
        {
            ServiceLocator.Unregister<AudioManager>();
        }

        private void InitPool()
        {
            _pool = new AudioSource[Mathf.Max(6, poolSize)];
            for (int i = 0; i < _pool.Length; i++)
            {
                _pool[i] = gameObject.AddComponent<AudioSource>();
                _pool[i].playOnAwake = false;
                _pool[i].spatialBlend = 1f;
                _pool[i].dopplerLevel = 0f;
            }
        }

        private void StartAmbient()
        {
            var entry = library != null ? library.Find(Sfx.AmbientLab) : null;
            if (entry == null || entry.clips == null || entry.clips.Length == 0) return;
            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.clip = entry.clips[0];
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;
            _ambientSource.volume = 0.08f * MasterVolume;
            _ambientSource.Play();
        }

        // ---------------- OneShot ----------------

        public void PlayOneShot(Sfx sfx, Vector3 position, float vol = 1f)
        {
            var entry = library != null ? library.Find(sfx) : null;
            AudioClip clip = entry != null && library != null ? library.GetRandomClip(sfx) : null;
            if (clip == null)
            {
                LogMissingOnce(sfx);
                PlayProceduralFallback(sfx, position, vol);
                return;
            }

            AudioSource src = GetFreeSource();
            if (src == null) return;
            src.transform.position = position;
            src.spatialBlend = entry.spatialBlend;
            src.volume = Mathf.Clamp01(entry.volume * vol * SfxVolume * MasterVolume);
            src.pitch = UnityEngine.Random.Range(entry.pitchMin, entry.pitchMax);
            src.clip = clip;
            src.loop = false;
            src.Play();
        }

        public void PlayOneShotAtListener(Sfx sfx, float vol = 1f)
        {
            var cam = Camera.main;
            PlayOneShot(sfx, cam != null ? cam.transform.position : transform.position, vol);
        }

        // ---------------- Loops ----------------

        public void PlayLoop(Sfx sfx, Transform follow, float vol = 1f)
        {
            var entry = library != null ? library.Find(sfx) : null;
            AudioClip clip = entry != null && library != null ? library.GetRandomClip(sfx) : null;
            if (clip == null)
            {
                LogMissingOnce(sfx);
                return;
            }
            if (_loops.ContainsKey(sfx)) return;

            AudioSource src = GetFreeSource();
            if (src == null) return;
            src.clip = clip;
            src.loop = true;
            src.spatialBlend = entry.spatialBlend;
            src.volume = 0f;
            src.pitch = UnityEngine.Random.Range(entry.pitchMin, entry.pitchMax);
            src.Play();
            _loops[sfx] = src;
            SetLoopVolume(sfx, vol);
        }

        public void SetLoopVolume(Sfx sfx, float vol)
        {
            if (!_loops.TryGetValue(sfx, out var src) || src == null) return;
            var entry = library != null ? library.Find(sfx) : null;
            float target = entry != null ? entry.volume : 1f;
            src.volume = Mathf.Clamp01(target * vol * SfxVolume * MasterVolume);
        }

        public void StopLoop(Sfx sfx)
        {
            if (!_loops.TryGetValue(sfx, out var src) || src == null) return;
            _loops.Remove(sfx);
            src.Stop();
        }

        public void StopAllLoops()
        {
            foreach (var sfx in new List<Sfx>(_loops.Keys)) StopLoop(sfx);
        }

        // ---------------- 音量设置（PlayerPrefs 持久化） ----------------

        public void SetMasterVolume(float v) { MasterVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(MasterKey, MasterVolume); PlayerPrefs.Save(); ApplyVolumes(); }
        public void SetSfxVolume(float v) { SfxVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(SfxKey, SfxVolume); PlayerPrefs.Save(); ApplyVolumes(); }
        public void SetVoiceVolume(float v) { VoiceVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(VoiceKey, VoiceVolume); PlayerPrefs.Save(); }

        private void LoadPrefs()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, 1f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
            VoiceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VoiceKey, 1f));
        }

        private void ApplyVolumes()
        {
            foreach (var src in _pool)
            {
                if (src != null && src.isPlaying && !src.loop) src.volume = Mathf.Clamp01(src.volume);
            }
            if (_ambientSource != null) _ambientSource.volume = 0.08f * MasterVolume;
        }

        // ---------------- 工具 ----------------

        private AudioSource GetFreeSource()
        {
            for (int i = 0; i < _pool.Length; i++)
            {
                int idx = (_nextSource + i) % _pool.Length;
                var src = _pool[idx];
                if (src != null && !src.isPlaying)
                {
                    _nextSource = (idx + 1) % _pool.Length;
                    return src;
                }
            }
            return null;
        }

        private void LogMissingOnce(Sfx sfx)
        {
            if (_loggedMissing.Add(sfx))
            {
                Debug.LogWarning($"[ChemVR][Audio] 音效 {sfx} 无音频资源（降级为静音）。请将 CC0 音频填入 SfxLibrary 资产。");
            }
        }
    }
}
