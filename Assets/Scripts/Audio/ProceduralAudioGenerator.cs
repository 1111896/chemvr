using UnityEngine;

namespace ChemistryLab.Audio
{
    /// <summary>
    /// 程序化音频生成器：无需外部音频资源，用代码合成基础音效。
    /// 解决 SfxLibrary 音频资源缺失导致的静音降级问题。
    /// 挂到 AudioManager 同对象上，或作为独立组件。
    /// </summary>
    public class ProceduralAudioGenerator : MonoBehaviour
    {
        [Header("音量")]
        [Range(0f, 1f)] public float masterVolume = 0.6f;

        private AudioSource _source;

        void Awake()
        {
            _source = gameObject.GetComponent<AudioSource>();
            if (_source == null) _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f; // 2D
        }

        /// <summary>播放成功提示音（双音上升）</summary>
        public void PlaySuccess()
        {
            var clip = GenerateTone(new[] { 523f, 784f }, 0.15f, 0.3f, WaveType.Sine);
            PlayClip(clip);
        }

        /// <summary>播放错误提示音（双音下降）</summary>
        public void PlayError()
        {
            var clip = GenerateTone(new[] { 330f, 220f }, 0.2f, 0.4f, WaveType.Square);
            PlayClip(clip);
        }

        /// <summary>播放危险警告音（急促重复）</summary>
        public void PlayDangerWarning()
        {
            var clip = GenerateTone(new[] { 880f, 880f, 880f }, 0.1f, 0.35f, WaveType.Sawtooth);
            PlayClip(clip);
        }

        /// <summary>播放倒液声（白噪声滤波模拟）</summary>
        public void PlayPour()
        {
            var clip = GenerateNoise(0.5f, 0.2f, 800f, 2000f);
            PlayClip(clip);
        }

        /// <summary>播放搅拌声（低频噪声）</summary>
        public void PlayStir()
        {
            var clip = GenerateNoise(0.4f, 0.15f, 200f, 600f);
            PlayClip(clip);
        }

        /// <summary>播放气泡声（正弦波脉冲）</summary>
        public void PlayBubble()
        {
            var clip = GenerateBubble(0.6f, 0.25f);
            PlayClip(clip);
        }

        /// <summary>播放化学反应嘶嘶声（高频噪声）</summary>
        public void PlayReaction()
        {
            var clip = GenerateNoise(0.8f, 0.2f, 2000f, 5000f);
            PlayClip(clip);
        }

        /// <summary>播放按钮点击音</summary>
        public void PlayClick()
        {
            var clip = GenerateTone(new[] { 1000f }, 0.05f, 0.2f, WaveType.Sine);
            PlayClip(clip);
        }

        private void PlayClip(AudioClip clip)
        {
            if (clip == null || _source == null) return;
            _source.PlayOneShot(clip, masterVolume);
        }

        private enum WaveType { Sine, Square, Sawtooth, Triangle }

        private AudioClip GenerateTone(float[] frequencies, float noteDuration, float volume, WaveType type)
        {
            int sampleRate = 44100;
            int totalSamples = (int)(sampleRate * noteDuration * frequencies.Length);
            float[] data = new float[totalSamples];

            for (int n = 0; n < frequencies.Length; n++)
            {
                int noteStart = n * (int)(sampleRate * noteDuration);
                int noteSamples = (int)(sampleRate * noteDuration);
                float freq = frequencies[n];

                for (int i = 0; i < noteSamples && noteStart + i < totalSamples; i++)
                {
                    float t = (float)i / sampleRate;
                    float phase = 2f * Mathf.PI * freq * t;
                    float sample = type switch
                    {
                        WaveType.Sine => Mathf.Sin(phase),
                        WaveType.Square => Mathf.Sin(phase) >= 0 ? 1f : -1f,
                        WaveType.Sawtooth => 2f * (t * freq - Mathf.Floor(t * freq + 0.5f)),
                        WaveType.Triangle => 2f * Mathf.Abs(2f * (t * freq - Mathf.Floor(t * freq + 0.5f))) - 1f,
                        _ => 0f
                    };
                    // ADSR envelope
                    float attack = Mathf.Min(1f, i / (sampleRate * 0.01f));
                    float release = Mathf.Min(1f, (noteSamples - i) / (sampleRate * 0.05f));
                    float envelope = Mathf.Min(attack, release);
                    data[noteStart + i] = sample * volume * envelope;
                }
            }

            AudioClip clip = AudioClip.Create("procedural_tone", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateNoise(float duration, float volume, float lowCut, float highCut)
        {
            int sampleRate = 44100;
            int totalSamples = (int)(sampleRate * duration);
            float[] data = new float[totalSamples];

            // 简单的带通滤波白噪声
            float prev = 0f;
            float alpha = 0.1f; // 滤波系数
            for (int i = 0; i < totalSamples; i++)
            {
                float white = Random.Range(-1f, 1f);
                // 低通滤波
                prev = prev + alpha * (white - prev);
                // 简单高通（减去低频）
                float highpass = white - prev;
                // 按频率范围缩放
                float t = (float)i / totalSamples;
                float envelope = Mathf.Sin(t * Mathf.PI); // 淡入淡出
                data[i] = highpass * volume * envelope;
            }

            AudioClip clip = AudioClip.Create("procedural_noise", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateBubble(float duration, float volume)
        {
            int sampleRate = 44100;
            int totalSamples = (int)(sampleRate * duration);
            float[] data = new float[totalSamples];

            int bubbleCount = 8;
            for (int b = 0; b < bubbleCount; b++)
            {
                int start = Random.Range(0, totalSamples - 2000);
                float freq = Random.Range(400f, 800f);
                int bubbleLen = Random.Range(500, 1500);

                for (int i = 0; i < bubbleLen && start + i < totalSamples; i++)
                {
                    float t = (float)i / bubbleLen;
                    float envelope = Mathf.Sin(t * Mathf.PI);
                    float freqSweep = freq + t * 200f;
                    float sample = Mathf.Sin(2f * Mathf.PI * freqSweep * i / sampleRate);
                    data[start + i] += sample * volume * envelope * 0.5f;
                }
            }

            AudioClip clip = AudioClip.Create("procedural_bubble", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
