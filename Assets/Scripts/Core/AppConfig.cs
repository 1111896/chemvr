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
        public string apiPrefix = "/api/v1/vr";

        [Header("Student")]
        public string studentId = "2024001";
        public string experimentId = "exp_acid_dilution";

        // Endpoints (auto-generated from serverUrl + apiPrefix)
        public string UploadOperationUrl => $"{serverUrl}{apiPrefix}/uploadOperation";
        public string SubmitScoreUrl => $"{serverUrl}{apiPrefix}/submitScore";
        public string QaUrl => $"{serverUrl}{apiPrefix}/qa";
        public string DangerInterceptUrl => $"{serverUrl}{apiPrefix}/danger/intercept";
        public string DangerReportUrl => $"{serverUrl}{apiPrefix}/danger/report";
        public string ProgressUrl => $"{serverUrl}{apiPrefix}/progress";
        public string VisionUploadUrl => $"{serverUrl}{apiPrefix}/vision/upload";
        public string VisionAnalyzeUrl => $"{serverUrl}{apiPrefix}/vision/analyze";
        public string VisionFrameUrl => $"{serverUrl}{apiPrefix}/vision/frame";
        public string VoiceRecognizeUrl => $"{serverUrl}{apiPrefix}/speech/recognize";
        public string SpeechRecognizeUrl => $"{serverUrl}{apiPrefix}/speech/recognize";
        public string SpeechStreamUrl => $"{serverUrl}{apiPrefix}/speech/stream";

        [Header("Behavior")]
        public LearningMode defaultLearningMode = LearningMode.Guided;
        public bool enableAutoHints = true;
        public bool enableDangerWarning = true;
        public float hintDelay = 15f;
        public float detailedHintDelay = 30f;
        public float webRequestTimeout = 5f;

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
