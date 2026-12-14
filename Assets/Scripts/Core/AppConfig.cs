using UnityEngine;

namespace ChemistryLab.Core
{
    /// <summary>
    /// 全局应用配置——集中管理 URL、学生信息等，替代硬编码
    /// 在 Unity 中右键 Create > ChemVR > App Config 创建配置文件
    /// </summary>
    [CreateAssetMenu(fileName = "AppConfig", menuName = "ChemVR/App Config", order = 0)]
    public class AppConfig : ScriptableObject
    {
        [Header("Server")]
        public string serverUrl = "http://localhost:8080";
        [Tooltip("Quest/PICO 真机访问电脑后端的局域网地址。PC/编辑器仍使用 serverUrl。")]
        public string androidServerUrl = "http://172.24.214.29:8080";
        public string apiPrefix = "/api/v1/vr";

        [Header("AI Auxiliary Server")]
        [Tooltip("Python AI/TTS 服务地址；Java 业务数据仍通过 serverUrl 写入数据库。")]
        public string aiServerUrl = "http://localhost:8090";
        public string androidAiServerUrl = "http://172.24.214.29:8090";

        [Header("Student")]
        public string studentId = "2024001";
        public string experimentId = "exp_acid_dilution";

        public string EffectiveServerUrl => SelectRuntimeUrl(serverUrl, androidServerUrl);
        public string EffectiveAiServerUrl => SelectRuntimeUrl(aiServerUrl, androidAiServerUrl);

        // Endpoints (auto-generated from the runtime-selected server URLs).
        public string HealthUrl => $"{EffectiveServerUrl}{apiPrefix}/system/status";
        public string UploadOperationUrl => $"{EffectiveServerUrl}{apiPrefix}/uploadOperation";
        public string SubmitScoreUrl => $"{EffectiveServerUrl}{apiPrefix}/submitScore";
        public string QaUrl => $"{EffectiveServerUrl}{apiPrefix}/qa";
        public string DangerInterceptUrl => $"{EffectiveServerUrl}{apiPrefix}/danger/intercept";
        public string DangerReportUrl => $"{EffectiveServerUrl}{apiPrefix}/danger/report";
        public string ProgressUrl => $"{EffectiveServerUrl}{apiPrefix}/progress";
        public string VisionUploadUrl => $"{EffectiveServerUrl}{apiPrefix}/vision/upload";
        public string VisionAnalyzeUrl => $"{EffectiveServerUrl}{apiPrefix}/vision/analyze";
        public string VisionFrameUrl => $"{EffectiveServerUrl}{apiPrefix}/vision/frame";
        public string VoiceRecognizeUrl => $"{EffectiveServerUrl}{apiPrefix}/speech/recognize";
        public string SpeechRecognizeUrl => $"{EffectiveServerUrl}{apiPrefix}/speech/recognize";
        public string SpeechStreamUrl => $"{EffectiveServerUrl}{apiPrefix}/speech/stream";
        public string SpeechStatusUrl => $"{EffectiveServerUrl}{apiPrefix}/speech/status";
        public string TtsUrl => $"{EffectiveServerUrl}{apiPrefix}/tts/speak";

        private string SelectRuntimeUrl(string desktopUrl, string androidUrl)
        {
            if (Application.platform == RuntimePlatform.Android && !string.IsNullOrWhiteSpace(androidUrl))
                return androidUrl.TrimEnd('/');
            return (desktopUrl ?? string.Empty).TrimEnd('/');
        }

        [Header("Behavior")]
        public LearningMode defaultLearningMode = LearningMode.Guided;
        public bool enableAutoHints = true;
        public bool enableDangerWarning = true;
        public float hintDelay = 15f;
        public float detailedHintDelay = 30f;
        public float webRequestTimeout = 5f;
        [Min(10f)] public float qaRequestTimeoutSeconds = 60f;

        [Header("Recognition")]
        public bool enableLocalVoiceRecognition = true;
        public bool enableBackendVoiceRecognition = true;
        public bool enableOpenCVBackend = true;
        public float recordingMaxLength = 10f;
        public int cameraCaptureWidth = 640;
        public int cameraCaptureHeight = 480;

        private static AppConfig _cached;

        public static AppConfig Load()
        {
            if (_cached != null) return _cached;
            _cached = Resources.Load<AppConfig>("AppConfig");
            if (_cached == null)
            {
                Debug.LogWarning("[AppConfig] 未找到 Resources/AppConfig.asset，使用默认配置");
                _cached = CreateInstance<AppConfig>();
            }
            return _cached;
        }
    }
}
