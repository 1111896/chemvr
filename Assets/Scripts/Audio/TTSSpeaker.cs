using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.XR;
using ChemistryLab.Core;

namespace ChemistryLab.Audio
{
    /// <summary>
    /// 女声 TTS 播放：请求后端 /api/vr/tts/speak（edge-tts 中文女声"晓晓"），
    /// 返回 mp3/wav 写入 Unity 可写缓存后以 file:// 加载播放。后端不可用时保留文字提示。
    /// </summary>
    public class TTSSpeaker : MonoBehaviour
    {
        public static TTSSpeaker Instance { get; private set; }

        [Tooltip("TTS 后端地址；为空时使用 Java API 的 TTS 转发入口。")]
        public string ttsUrl = "";

        private AudioSource _source;
        private int _fileSeq;
        private Coroutine _activeRequest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (Instance != null) return;
            var go = new GameObject("TTSSpeaker");
            Instance = go.AddComponent<TTSSpeaker>();
        }

        public static TTSSpeaker EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindObjectOfType<TTSSpeaker>(true);
            if (existing != null) return existing;
            var go = new GameObject("TTSSpeaker");
            return go.AddComponent<TTSSpeaker>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
        }

        public void Speak(string text, Action onDone = null)
        {
            if (string.IsNullOrEmpty(text)) { onDone?.Invoke(); return; }
            var local = ChemistryLab.Core.ServiceLocator.Get<ChemistryLab.AI.VoiceFeedbackTTS>()
                ?? ChemistryLab.AI.VoiceFeedbackTTS.Instance;
            if (local != null)
            {
                local.Speak(text);
                StartCoroutine(NotifyDoneAfterEstimate(text, onDone));
                return;
            }

            if (IsWindowsDesktopWithoutXR())
            {
                onDone?.Invoke();
                return;
            }

            SpeakRemote(text, onDone);
        }

        private static bool IsWindowsDesktopWithoutXR()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (!Application.isEditor && Application.platform != RuntimePlatform.WindowsPlayer)
                return false;
            if (!XRSettings.isDeviceActive) return true;

            var displays = new System.Collections.Generic.List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            for (int i = 0; i < displays.Count; i++)
            {
                if (displays[i] != null && displays[i].running) return false;
            }
            return true;
#else
            return false;
#endif
        }

        /// <summary>
        /// Bypass the unified local router and use the configured Python TTS
        /// endpoint. VoiceFeedbackTTS calls this only after local engines fail.
        /// </summary>
        public void SpeakRemote(string text, Action onDone = null)
        {
            if (string.IsNullOrWhiteSpace(text)) { onDone?.Invoke(); return; }
            Stop();
            _activeRequest = StartCoroutine(RequestAndPlay(text, onDone));
        }

        /// <summary>Stop remote synthesis/playback without affecting UI text.</summary>
        public void Stop()
        {
            if (_activeRequest != null)
            {
                StopCoroutine(_activeRequest);
                _activeRequest = null;
            }
            if (_source != null) _source.Stop();
        }

        private IEnumerator NotifyDoneAfterEstimate(string text, Action onDone)
        {
            float seconds = Mathf.Clamp(0.45f + text.Length * 0.055f, 0.6f, 8f);
            yield return new WaitForSecondsRealtime(seconds);
            onDone?.Invoke();
        }

        private IEnumerator RequestAndPlay(string text, Action onDone)
        {
            string endpoint = string.IsNullOrWhiteSpace(ttsUrl) ? AppConfig.Load().TtsUrl : ttsUrl;
            // 1) 请求后端合成
            string payload = "{\"text\":\"" + EscapeJson(text) + "\",\"rate\":\"+0%\"}";
            using (UnityWebRequest req = new UnityWebRequest(endpoint, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(payload));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 20;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success || req.downloadHandler.data == null ||
                    req.downloadHandler.data.Length < 512)
                {
                    Debug.LogWarning("[TTS] 后端不可用或返回空：" + (req.error ?? "empty"));
                    _activeRequest = null;
                    onDone?.Invoke();
                    yield break;
                }

                string contentType = req.GetResponseHeader("Content-Type") ?? "";
                bool isWav = contentType.IndexOf("wav", StringComparison.OrdinalIgnoreCase) >= 0;
                string extension = isWav ? ".wav" : ".mp3";
                AudioType audioType = isWav ? AudioType.WAV : AudioType.MPEG;

                // 2) Write to Unity's writable cache on desktop and Quest.
                string cachePath = string.IsNullOrWhiteSpace(Application.temporaryCachePath)
                    ? Path.GetTempPath()
                    : Application.temporaryCachePath;
                Directory.CreateDirectory(cachePath);
                string tmpPath = Path.Combine(cachePath, "chemvr_tts_" + (_fileSeq++ % 8) + extension);
                try
                {
                    File.WriteAllBytes(tmpPath, req.downloadHandler.data);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[TTS] 写临时文件失败：" + ex.Message);
                    _activeRequest = null;
                    onDone?.Invoke();
                    yield break;
                }

                // 3) file:// 加载 mp3 并播放
                string fileUrl = new Uri(tmpPath).AbsoluteUri;
                using (UnityWebRequest audioReq = UnityWebRequestMultimedia.GetAudioClip(fileUrl, audioType))
                {
                    yield return audioReq.SendWebRequest();
                    if (audioReq.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning("[TTS] 加载音频失败：" + audioReq.error);
                        _activeRequest = null;
                        onDone?.Invoke();
                        yield break;
                    }
                    AudioClip clip = DownloadHandlerAudioClip.GetContent(audioReq);
                    if (clip == null)
                    {
                        Debug.LogWarning("[TTS] 音频解码为空");
                        _activeRequest = null;
                        onDone?.Invoke();
                        yield break;
                    }
                    _source.Stop();
                    _source.clip = clip;
                    _source.Play();

                    // 等待播放结束
                    float remaining = clip.length;
                    while (remaining > 0f && _source.isPlaying)
                    {
                        remaining -= Time.unscaledDeltaTime;
                        yield return null;
                    }
                    _activeRequest = null;
                    onDone?.Invoke();
                }
            }
        }

        private static string EscapeJson(string text)
        {
            return text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", " ");
        }
    }
}
