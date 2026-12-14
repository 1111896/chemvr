using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.XR;
using ChemistryLab.Core;
using ChemistryLab.Audio;

namespace ChemistryLab.AI
{
    /// <summary>
    /// 跨平台语音播报（TTS）组件，完成“语音识别 → 指令执行 → 语音反馈”的
    /// 全双工闭环：
    /// - Windows：System.Speech（SAPI），优先选择中文语音，异步朗读不卡帧；
    /// - Android / Quest：原生 TextToSpeech，中文语言；
    /// - 本地引擎不可用：通过统一 TTSSpeaker 请求 Python edge-tts/SAPI
    ///   后端；后端也不可用时保留文字提示，不阻塞实验流程。
    /// 通过反射加载平台 TTS，避免对 System.Speech 的编译期强依赖，
    /// 无论 Unity API 兼容级别如何都能编译通过。
    /// 最新播报会打断上一条，自动净化 Markdown / HTML / 换行，并限制长度。
    /// </summary>
    public sealed class VoiceFeedbackTTS : MonoBehaviour
    {
        [Header("Behavior")]
        [Tooltip("全局语音播报开关")]
        public bool enabledByDefault = true;
        [Tooltip("单条播报最大字符数（超出截断）")]
        public int maxChars = 96;
        [Range(-10f, 10f)]
        [Tooltip("语速：负为慢、正为快（仅 Windows 生效）")]
        public float rate = 0f;
        [Range(0f, 1f)]
        [Tooltip("音量（0-1）")]
        public float volume = 1f;

        /// <summary>当前是否正在朗读（可驱动 UI 指示器）。</summary>
        public bool IsSpeaking { get; private set; }

        public static VoiceFeedbackTTS Instance { get; private set; }

        // Windows SAPI（反射句柄）
        private Type _synthType;
        private object _synth;
        private System.Reflection.MethodInfo _speakAsync;
        private System.Reflection.MethodInfo _cancelAll;
        private System.Reflection.MethodInfo _selectVoice;
        private System.Reflection.MethodInfo _setRate;
        private System.Reflection.MethodInfo _setVolume;
        private System.Reflection.MethodInfo _dispose;
        private bool _sapiReady;

        // Android TTS（反射句柄）
        private AndroidJavaObject _androidTts;
        private AndroidJavaObject _androidContext;
        private bool _androidReady;

        private bool _muted;
        private bool _desktopSpeechWarningShown;

        private static readonly Regex StripMarkdown = new Regex(@"[#*`>_~]+", RegexOptions.Compiled);
        private static readonly Regex StripHtml = new Regex(@"<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex CollapseSpace = new Regex(@"\s{2,}", RegexOptions.Compiled);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            ServiceLocator.Register(this);
            _muted = !enabledByDefault || HasCaptureArgument();
            if (HasCaptureArgument())
                Debug.Log("[VoiceFeedbackTTS] 本地录屏模式已静音，保留文字讲解以保证录制稳定。");
            TryInitSapi();
            TryInitAndroid();
        }

        private void OnDestroy()
        {
            Shutdown();
            if (Instance == this) Instance = null;
            ServiceLocator.Unregister<VoiceFeedbackTTS>();
        }

        /// <summary>朗读一段文本（最新播报打断上一条）。</summary>
        public void Speak(string text) => Speak(text, false);

        public void Speak(string text, bool allowDesktopFallback)
        {
            if (_muted) return;
            string clean = Sanitize(text);
            if (string.IsNullOrEmpty(clean)) return;

            if (_sapiReady)
            {
                ServiceLocator.Get<VoiceRecognitionManager>()?.NotifyVoiceSpeaking();
                SpeakSapi(clean);
            }
            else if (_androidReady)
            {
                ServiceLocator.Get<VoiceRecognitionManager>()?.NotifyVoiceSpeaking();
                SpeakAndroid(clean);
            }
            else if (!allowDesktopFallback && IsWindowsDesktopWithoutXR())
            {
                IsSpeaking = false;
                if (!_desktopSpeechWarningShown)
                {
                    Debug.LogWarning("[VoiceFeedbackTTS] Windows 桌面本地语音不可用，已跳过远程 TTS；实验讲解仍会显示为屏幕文字。");
                    _desktopSpeechWarningShown = true;
                }
            }
            else
            {
                SpeakRemoteFallback(clean);
            }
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

        private static bool HasCaptureArgument()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-chemvr-capture", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>高优先级安全播报：打断普通问答或导师播报后立即提醒。</summary>
        public void SpeakUrgent(string text)
        {
            Stop();
            Speak(text);
        }

        public void SetMuted(bool muted)
        {
            _muted = muted;
            if (muted) Stop();
        }

        public bool IsMuted => _muted;

        /// <summary>打断当前播报。</summary>
        public void Stop()
        {
            if (_sapiReady)
            {
                try
                {
                    _cancelAll?.Invoke(_synth, null);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[VoiceFeedbackTTS] SAPI 打断失败: " + e.Message);
                }
            }
#if UNITY_ANDROID
            if (_androidReady && _androidTts != null)
            {
                try
                {
                    _androidTts.Call<int>("stop");
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[VoiceFeedbackTTS] Android TTS 打断失败: " + e.Message);
                }
            }
#endif
            TTSSpeaker.Instance?.Stop();
            IsSpeaking = false;
        }

        private void SpeakRemoteFallback(string text)
        {
            TTSSpeaker speaker = TTSSpeaker.EnsureInstance();
            if (speaker == null)
            {
                Debug.LogWarning("[VoiceFeedbackTTS] 本地与后端 TTS 均不可用，保留文字提示: " + text);
                return;
            }

            ServiceLocator.Get<VoiceRecognitionManager>()?.NotifyVoiceSpeaking();
            IsSpeaking = true;
            speaker.SpeakRemote(text, () =>
            {
                IsSpeaking = false;
                ServiceLocator.Get<VoiceRecognitionManager>()?.NotifyVoicePlaybackEnded();
            });
            Debug.Log("[VoiceFeedbackTTS] 本地引擎不可用，已切换后端 TTS");
        }

        private void Shutdown()
        {
            try
            {
                if (_sapiReady && _synth != null)
                {
                    _cancelAll?.Invoke(_synth, null);
                    _dispose?.Invoke(_synth, null);
                }
            }
            catch (Exception)
            {
            }
            _synth = null;
            _sapiReady = false;

            try
            {
                _androidTts?.Call("shutdown");
            }
            catch (Exception)
            {
            }
            _androidTts = null;
            _androidReady = false;
        }

        private string Sanitize(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string clean = StripHtml.Replace(text, " ");
            clean = StripMarkdown.Replace(clean, " ");
            clean = Regex.Replace(clean, @"https?://\S+", " ");
            clean = CollapseSpace.Replace(clean, " ").Trim();
            if (clean.Length > maxChars) clean = clean.Substring(0, maxChars) + "…";
            return clean;
        }

        /* ================= Windows SAPI ================= */

        private void TryInitSapi()
        {
#if !UNITY_ANDROID && !UNITY_IOS
            try
            {
                System.Reflection.Assembly assembly = System.Reflection.Assembly.Load("System.Speech");
                _synthType = assembly.GetType("System.Speech.Synthesis.SpeechSynthesizer");
                if (_synthType == null) return;

                _synth = Activator.CreateInstance(_synthType);
                if (_synth == null) return;

                _speakAsync = _synthType.GetMethod("SpeakAsync", new[] { typeof(string) });
                _cancelAll = _synthType.GetMethod("SpeakAsyncCancelAll");
                _selectVoice = _synthType.GetMethod("SelectVoice", new[] { typeof(string) });
                _setRate = _synthType.GetMethod("SetRate", new[] { typeof(int) });
                _setVolume = _synthType.GetMethod("SetVolume", new[] { typeof(int) });
                _dispose = _synthType.GetMethod("Dispose");

                if (_speakAsync == null) return;

                // 优选中文语音（若存在）
                TrySelectChineseVoice();

                _setRate?.Invoke(_synth, new object[] { Mathf.Clamp(Mathf.RoundToInt(rate), -10, 10) });
                _setVolume?.Invoke(_synth, new object[] { Mathf.Clamp(Mathf.RoundToInt(volume * 100f), 0, 100) });

                _sapiReady = true;
                Debug.Log("[VoiceFeedbackTTS] Windows SAPI 语音播报已就绪");
            }
            catch (Exception e)
            {
                Debug.Log("[VoiceFeedbackTTS] SAPI 不可用（将静默降级）: " + e.Message);
                _sapiReady = false;
            }
#endif
        }

        private void TrySelectChineseVoice()
        {
            try
            {
                var getVoices = _synthType.GetMethod("GetInstalledVoices");
                if (getVoices == null) return;
                var voices = getVoices.Invoke(_synth, null) as System.Collections.IEnumerable;
                if (voices == null) return;

                foreach (object voice in voices)
                {
                    var voiceType = voice.GetType();
                    var infoProp = voiceType.GetProperty("VoiceInfo");
                    var enabledProp = voiceType.GetProperty("Enabled");
                    if (infoProp == null) continue;
                    var info = infoProp.GetValue(voice, null);
                    if (info == null) continue;
                    var infoType = info.GetType();
                    var cultureProp = infoType.GetProperty("Culture");
                    var nameProp = infoType.GetProperty("Name");
                    var culture = cultureProp?.GetValue(info, null);
                    var name = nameProp?.GetValue(info, null) as string;
                    bool enabled = true;
                    if (enabledProp != null)
                    {
                        var enabledValue = enabledProp.GetValue(voice, null);
                        if (enabledValue is bool b) enabled = b;
                    }
                    string cultureName = culture != null ? culture.ToString() : "";
                    bool isChinese = cultureName.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                        || (name != null && (name.Contains("Huihui") || name.Contains("Yaoyao")
                            || name.Contains("Xiaoxiao") || name.Contains("Yunxi") || name.Contains("Yunyang")));
                    if (isChinese && enabled)
                    {
                        _selectVoice?.Invoke(_synth, new object[] { name });
                        Debug.Log("[VoiceFeedbackTTS] 已选择中文语音: " + name);
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.Log("[VoiceFeedbackTTS] 中文语音选择失败（使用默认语音）: " + e.Message);
            }
        }

        private void SpeakSapi(string text)
        {
            try
            {
                IsSpeaking = true;
                _speakAsync.Invoke(_synth, new object[] { text });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[VoiceFeedbackTTS] SAPI 朗读失败: " + e.Message);
                IsSpeaking = false;
            }
        }

        /* ================= Android TTS ================= */

        private void TryInitAndroid()
        {
#if UNITY_ANDROID
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    _androidContext = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                }
                if (_androidContext == null) return;

                var listener = new AndroidTtsListener(this);
                _androidTts = new AndroidJavaObject("android.speech.tts.TextToSpeech", _androidContext, listener);
                // 初始化异步回调中设置语言并标记就绪
            }
            catch (Exception e)
            {
                Debug.Log("[VoiceFeedbackTTS] Android TTS 不可用: " + e.Message);
                _androidTts = null;
                _androidReady = false;
            }
#endif
        }

        private void OnAndroidInit(int status)
        {
#if UNITY_ANDROID
            try
            {
                const int success = 0; // TextToSpeech.SUCCESS
                if (status != success || _androidTts == null) return;

                using (var locale = new AndroidJavaObject("java.util.Locale", "zh", "CN"))
                {
                    int result = _androidTts.Call<int>("setLanguage", locale);
                    if (result == -2 || result == -1) // LANG_MISSING_DATA / LANG_NOT_SUPPORTED
                    {
                        using (var defaultLocale = new AndroidJavaObject("java.util.Locale", "zh"))
                        {
                            _androidTts.Call<int>("setLanguage", defaultLocale);
                        }
                    }
                }
                _androidReady = true;
                Debug.Log("[VoiceFeedbackTTS] Android TTS 已就绪");
            }
            catch (Exception e)
            {
                Debug.Log("[VoiceFeedbackTTS] Android TTS 初始化失败: " + e.Message);
                _androidReady = false;
            }
#endif
        }

        private void SpeakAndroid(string text)
        {
            try
            {
                IsSpeaking = true;
                const int queueFlush = 0; // TextToSpeech.QUEUE_FLUSH
                _androidTts.Call<int>("speak", text, queueFlush, (string)null, "chemvr_tts_" + Guid.NewGuid().ToString("N"));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[VoiceFeedbackTTS] Android 朗读失败: " + e.Message);
                IsSpeaking = false;
            }
        }

#if UNITY_ANDROID
        private sealed class AndroidTtsListener : AndroidJavaProxy
        {
            private readonly VoiceFeedbackTTS _owner;

            public AndroidTtsListener(VoiceFeedbackTTS owner)
                : base("android.speech.tts.TextToSpeech$OnInitListener")
            {
                _owner = owner;
            }

            // 由 Android 回调到主线程，经此转发
            private void onInit(int status)
            {
                _owner.OnAndroidInit(status);
            }
        }
#endif
    }
}
