using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using TMPro;
using ChemistryLab;
using ChemistryLab.UI;
using ChemistryLab.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#if UNITY_STANDALONE_WIN || UNITY_WSA
using UnityEngine.Windows.Speech;
#endif

#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace ChemistryLab.AI
{
    public enum VoiceInteractionState
    {
        Idle,
        Recording,
        Recognizing,
        Answering,
        Speaking,
        Failed
    }

    public enum VoiceCommandType
    {
        None,
        AskQuestion,
        ConfirmDanger,
        CancelDanger,
        NextStep,
        PreviousStep,
        RepeatInstruction,
        ShowHelp,
        ResetExperiment,
        ToggleMenu,
        PauseExperiment,
        ResumeExperiment
    }

    [Serializable]
    public class VoiceRecognitionResult
    {
        public string text;
        public float confidence;
        public VoiceCommandType commandType;
        public DateTime timestamp;
        public bool isFinal;
    }

    public class VoiceRecognitionManager : MonoBehaviour
    {
        public static VoiceRecognitionManager instance;

        void Awake()
        {
            if (instance == null) instance = this;
            else Destroy(gameObject);

            AppConfig config = AppConfig.Load();
            enableLocalRecognition = config.enableLocalVoiceRecognition;
            backendEndpoint = config.SpeechRecognizeUrl;
            voskEndpoint = config.SpeechRecognizeUrl;
            pythonVoskEndpoint = $"{config.EffectiveAiServerUrl}/api/vr/speech/recognize";
            voskStreamStartEndpoint = config.SpeechStreamUrl + "/start";
            voskStreamChunkEndpoint = config.SpeechStreamUrl + "/chunk";
            voskStreamEndEndpoint = config.SpeechStreamUrl + "/end";
        }

        [Header("Voice Recognition Settings")]
        // Backend Vosk is the deterministic primary path. On Windows,
        // DictationRecognizer is an automatic fallback when Vosk is down.
        public bool enableLocalRecognition = true;
        public bool enableBackendRecognition = true;
        [Tooltip("Java Vosk不可用时，尝试本机Python Vosk服务。")]
        public bool enablePythonRecognitionFallback = true;
        [Tooltip("启用后才使用每200ms一次的Vosk流式识别；默认关闭，答辩使用整句识别。")]
        public bool enableStreamingRecognition = false;
        [Obsolete("Use enableStreamingRecognition. Kept for scene compatibility.")]
        public bool enableVoskBackend = true;
        [Tooltip("按住按钮录音，松开后提交整段音频。")]
        public bool pressAndHoldMode = true;
        public bool checkBackendOnStart = true;
        public float backendHealthTimeout = 2f;
        [Tooltip("Java Vosk单次请求超时；超时后立即切换Python Vosk，避免答辩现场卡住。")]
        [Min(1f)] public float voskRequestTimeout = 4f;
        [Tooltip("Java Vosk失败后的短暂熔断时间。")]
        [Min(0f)] public float voskFailureCooldown = 15f;
        public string backendEndpoint = "http://localhost:8080/api/v1/vr/speech/recognize";
        public string voskEndpoint = "http://localhost:8080/api/v1/vr/speech/recognize";
        public string pythonVoskEndpoint = "http://localhost:8090/api/vr/speech/recognize";
        public string voskStreamStartEndpoint = "http://localhost:8080/api/v1/vr/speech/stream/start";
        public string voskStreamChunkEndpoint = "http://localhost:8080/api/v1/vr/speech/stream/chunk";
        public string voskStreamEndEndpoint = "http://localhost:8080/api/v1/vr/speech/stream/end";
        public float recordingMaxLength = 10f;
        public float silenceThreshold = 0.01f;
        public float silenceTimeout = 2f;
        public int sampleRate = 16000;
        public float voskStreamChunkInterval = 0.2f;
        [Range(0f, 1f)] public float minimumCommandConfidence = 0.55f;
        [Range(0f, 1f)] public float minimumQuestionConfidence = 0.25f;
        public float minimumSpeechDuration = 0.35f;

        [Header("UI References")]
        public TMP_Text recognizedTextDisplay;
        public TMP_Text statusDisplay;
        public GameObject recordingIndicator;
        public GameObject voicePanel;

        [Header("Command Keywords")]
        public string[] confirmKeywords = { "确认", "继续", "是的", "确定", "好的", "同意", "执行" };
        public string[] cancelKeywords = { "取消", "停止", "不要", "放弃", "算了", "拒绝" };
        public string[] nextStepKeywords = { "下一步", "继续实验", "下一个", "前进" };
        public string[] prevStepKeywords = { "上一步", "返回", "上一个", "后退" };
        public string[] repeatKeywords = { "重复", "再说一遍", "再讲一次", "什么" };
        public string[] helpKeywords = { "帮助", "帮忙", "怎么操作", "提示", "指引" };
        public string[] resetKeywords = { "重置", "重新开始", "重来", "重做" };
        public string[] pauseKeywords = { "暂停", "等一下", "停一下" };
        public string[] resumeKeywords = { "继续", "恢复", "开始" };

#if UNITY_STANDALONE_WIN || UNITY_WSA
        private DictationRecognizer dictationRecognizer;
#endif

        private bool isRecording = false;
        private bool isProcessing = false;
        private bool microphonePermissionRequestPending = false;
        private bool streamEnding = false;
        private string accumulatedText = "";
        private float recordingStartTime;
        private AudioClip recordingClip;
        private int microphoneLastPosition;
        private int microphoneChannels = 1;
        private int microphoneSampleRate = 16000;
        private float lastSignalTime;
        private int lastAudioDurationMs;
        private float lastAudioRms;
        private float lastAudioPeak;
        private bool lastSpeechDetected;
        private string lastAudioQuality = "UNKNOWN";
        private int recordingGeneration;
        private readonly List<float> capturedAudioSamples = new List<float>();
        private List<VoiceRecognitionResult> recognitionHistory = new List<VoiceRecognitionResult>();
        private string voskSessionId = "";
        private Coroutine voskStreamCoroutine;
        private bool voskSessionActive = false;
        private string recordingStudentId = "";
        private string recordingExperimentId = "";
        private string recordingRunId = "";
        private AIQuestionAnswering _qa;
        private bool holdActive;
        private bool backendReady;
        private float voskUnavailableUntil;
        private bool localDictationActive;
        private string localDictationText = "";
        private float localDictationConfidence;
        private Coroutine localDictationTimeoutCoroutine;

        public VoiceInteractionState State { get; private set; } = VoiceInteractionState.Idle;
        public bool BackendReady => backendReady;
        public event Action<VoiceInteractionState> OnStateChanged;

        // Keep every backend speech request inside the same experiment run as
        // the operation/progress/score telemetry sent by ExperimentFlowController.
        private string CurrentStudentId()
        {
            var monitor = ServiceLocator.Get<ExperimentMonitor>();
            if (monitor != null && !string.IsNullOrWhiteSpace(monitor.studentId)) return monitor.studentId;
            return AppConfig.Load()?.studentId ?? "unknown";
        }

        private string CurrentExperimentId()
        {
            var flow = ServiceLocator.Get<ExperimentFlowController>();
            return flow?.CurrentExperiment?.id ?? (AppConfig.Load()?.experimentId ?? "");
        }

        private string CurrentRunId()
        {
            return ServiceLocator.Get<ExperimentFlowController>()?.CurrentTelemetryRunId ?? "";
        }

        private string RequestStudentId() => string.IsNullOrEmpty(recordingStudentId) ? CurrentStudentId() : recordingStudentId;
        private string RequestExperimentId() => string.IsNullOrEmpty(recordingExperimentId) ? CurrentExperimentId() : recordingExperimentId;
        private string RequestRunId() => string.IsNullOrEmpty(recordingRunId) ? CurrentRunId() : recordingRunId;

        public event Action<VoiceRecognitionResult> OnVoiceRecognized;
        public event Action<VoiceCommandType> OnVoiceCommand;
        public event Action OnRecordingStarted;
        public event Action OnRecordingStopped;

        private void SetState(VoiceInteractionState state, string message)
        {
            State = state;
            if (statusDisplay != null && !string.IsNullOrWhiteSpace(message))
                statusDisplay.text = message;
            OnStateChanged?.Invoke(state);
        }

        public void NotifyVoiceSpeaking()
        {
            SetState(VoiceInteractionState.Speaking, "正在播报...");
        }

        public void NotifyVoicePlaybackEnded()
        {
            if (State == VoiceInteractionState.Speaking)
                SetState(VoiceInteractionState.Idle, "");
        }

        private IEnumerator CheckBackendHealth()
        {
            BackendConnectionProbe probe = BackendConnectionProbe.EnsureExists();
            yield return probe.ProbeOnce();
            backendReady = probe.IsBackendAvailable;

            if (backendReady)
            {
                string statusUrl = AppConfig.Load()?.SpeechStatusUrl;
                if (!string.IsNullOrWhiteSpace(statusUrl))
                {
                    using (UnityWebRequest request = UnityWebRequest.Get(statusUrl))
                    {
                        request.timeout = Mathf.Max(1, Mathf.CeilToInt(backendHealthTimeout));
                        yield return request.SendWebRequest();

                        if (request.result == UnityWebRequest.Result.Success)
                        {
                            try
                            {
                                SpeechStatusResponse response = JsonUtility.FromJson<SpeechStatusResponse>(
                                    ChemistryLab.Core.ChemVRApi.Unwrap(request.downloadHandler.text));
                                if (response != null && !string.IsNullOrWhiteSpace(response.status))
                                {
                                    backendReady = "READY".Equals(response.status,
                                        StringComparison.OrdinalIgnoreCase) || response.initialized;
                                    if (!backendReady && statusDisplay != null)
                                        statusDisplay.text = "语音模型未就绪，仍可使用文字输入";
                                }
                            }
                            catch (Exception e)
                            {
                                Debug.LogWarning("解析语音后端状态失败，将按主机可达处理: " + e.Message);
                            }
                        }
                    }
                }
            }

            if (!backendReady && !isRecording && !isProcessing && statusDisplay != null)
            {
#if UNITY_STANDALONE_WIN || UNITY_WSA
                statusDisplay.text = dictationRecognizer != null
                    ? "Vosk后端不可用，将使用本地语音识别"
                    : "语音后端不可用，仍可使用文字输入";
#else
                statusDisplay.text = "语音后端不可用，仍可使用文字输入";
#endif
            }
        }

        void Start()
        {
            InitializeLocalRecognizer();
            _qa = ServiceLocator.Get<AIQuestionAnswering>();
            if (_qa != null) _qa.OnAnswerReceived += HandleMentorAnswer;
            OnRecordingStarted += HandleVoiceRecordingStarted;
            OnRecordingStopped += HandleVoiceRecordingStopped;
            OnVoiceRecognized += HandleVoiceRecognized;
            SetState(VoiceInteractionState.Idle, "");
            if (!DevicePermissionHelper.HasMicrophonePermission())
                SetState(VoiceInteractionState.Failed, "未获得麦克风权限，按住说话时可授权");
            if (checkBackendOnStart && enableBackendRecognition)
                StartCoroutine(CheckBackendHealth());
        }

        private void HandleVoiceRecordingStarted()
        {
            if (_qa != null && _qa.microphoneIcon != null) _qa.microphoneIcon.SetActive(true);
            string message = localDictationActive ? "正在录音（本地识别）..." : "正在录音...";
            if (_qa != null && _qa.statusText != null) _qa.statusText.text = message;
            _qa?.SetVoiceRecordingState(true, message);
            SetState(VoiceInteractionState.Recording, message);
            if (voicePanel != null && !voicePanel.activeSelf) voicePanel.SetActive(true);
        }

        private void HandleVoiceRecordingStopped()
        {
            if (_qa != null && _qa.microphoneIcon != null) _qa.microphoneIcon.SetActive(false);
            if (_qa != null && _qa.statusText != null) _qa.statusText.text = "正在识别...";
            _qa?.SetVoiceRecordingState(false, "正在识别...");
            SetState(VoiceInteractionState.Recognizing, "正在识别...");
        }

        private void HandleVoiceRecognized(VoiceRecognitionResult result)
        {
            if (_qa == null || result == null) return;
            if (_qa.microphoneIcon != null) _qa.microphoneIcon.SetActive(false);
            if (_qa.statusText != null && result.confidence < minimumQuestionConfidence)
                _qa.statusText.text = "识别置信度较低，请重新提问";
            _qa?.SetVoiceRecordingState(false, result.confidence < minimumQuestionConfidence
                ? "识别置信度较低，请重新提问"
                : "识别完成");
        }

        private void HandleMentorAnswer(string answer)
        {
            if (State == VoiceInteractionState.Answering && !string.IsNullOrWhiteSpace(answer))
                SetState(VoiceInteractionState.Idle, "答疑完成");
        }

        private void InitializeLocalRecognizer()
        {
#if UNITY_STANDALONE_WIN || UNITY_WSA
            if (enableLocalRecognition)
            {
                try
                {
                    dictationRecognizer = new DictationRecognizer();
                    dictationRecognizer.DictationResult += OnDictationResult;
                    dictationRecognizer.DictationComplete += OnDictationComplete;
                    dictationRecognizer.DictationError += OnDictationError;
                    Debug.Log(" 本地语音识别引擎初始化成功 (Windows Dictation)");
                }
                catch (Exception e)
                {
                    Debug.LogWarning("本地语音识别初始化失败: " + e.Message + "，将使用后端识别模式");
                    enableLocalRecognition = false;
                }
            }
#else
            enableLocalRecognition = false;
            Debug.Log("当前平台不支持本地语音识别，将使用后端识别模式");
#endif
        }

        public void ToggleRecording()
        {
            if (isRecording) StopRecording();
            else StartRecording();
        }

        public void BeginVoiceHold()
        {
            holdActive = true;
            if (!isRecording && !isProcessing) StartRecording();
        }

        public void EndVoiceHold()
        {
            holdActive = false;
            if (isRecording) StopRecording();
        }

        public void StartRecording()
        {
            if (isRecording || isProcessing || microphonePermissionRequestPending) return;
            // Keep legacy keyboard/QA buttons working while push-to-talk
            // controls still use BeginVoiceHold/EndVoiceHold. The flag is
            // cleared by StopRecording, so a later pointer release cannot
            // leave an explicit recording session armed.
            holdActive = true;
            microphonePermissionRequestPending = true;
            StartCoroutine(StartRecordingWithPermission());
        }

        private IEnumerator StartRecordingWithPermission()
        {
            bool authorized = false;
            yield return DevicePermissionHelper.RequestMicrophonePermission(value => authorized = value);
            microphonePermissionRequestPending = false;

            if (!authorized)
            {
                SetState(VoiceInteractionState.Failed, "未获得麦克风权限");
                yield break;
            }

            // A push-to-talk pointer can be released while the Android
            // permission dialog is open. Do not start a stale recording after
            // the user has already released the control.
            if (pressAndHoldMode && !holdActive) yield break;
            BeginRecording();
        }

        private bool ShouldUseLocalDictation()
        {
#if UNITY_STANDALONE_WIN || UNITY_WSA
            // Vosk remains primary once the backend is ready. Windows
            // Dictation provides a real local fallback while it is not.
            return enableLocalRecognition && dictationRecognizer != null &&
                (!enableBackendRecognition || !backendReady);
#else
            return false;
#endif
        }

        private void BeginRecording()
        {
            if (isRecording || isProcessing) return;

            isRecording = true;
            streamEnding = false;
            recordingGeneration++;
            accumulatedText = "";
            capturedAudioSamples.Clear();
            recordingStartTime = Time.time;
            lastSignalTime = Time.unscaledTime;
            lastAudioDurationMs = 0;
            lastAudioRms = 0f;
            lastAudioPeak = 0f;
            lastSpeechDetected = false;
            lastAudioQuality = "UNKNOWN";
            microphoneLastPosition = 0;
            microphoneChannels = 1;
            recordingStudentId = CurrentStudentId();
            recordingExperimentId = CurrentExperimentId();
            recordingRunId = CurrentRunId();

            if (recordingIndicator != null) recordingIndicator.SetActive(true);
            SetState(VoiceInteractionState.Recording, "正在录音...");

            if (ShouldUseLocalDictation() && TryStartWindowsDictation())
            {
                localDictationActive = true;
                localDictationText = "";
                localDictationConfidence = 0.65f;
                OnRecordingStarted?.Invoke();
                return;
            }

            bool microphoneStarted = StartMicrophoneRecording();
            if (!microphoneStarted)
            {
                isRecording = false;
                streamEnding = false;
                SetState(VoiceInteractionState.Failed, statusDisplay != null && !string.IsNullOrEmpty(statusDisplay.text)
                    ? statusDisplay.text
                    : "麦克风启动失败");
                if (recordingIndicator != null) recordingIndicator.SetActive(false);
                return;
            }

            if (enableStreamingRecognition && enableBackendRecognition)
                StartCoroutine(StartVoskSessionAndRecord(recordingGeneration));

            OnRecordingStarted?.Invoke();
        }



        private bool TryStartWindowsDictation()
        {
#if UNITY_STANDALONE_WIN || UNITY_WSA
            if (!enableLocalRecognition || dictationRecognizer == null)
                return false;

            try
            {
                if (dictationRecognizer.Status == SpeechSystemStatus.Failed)
                {
                    Debug.LogWarning("Windows Dictation 状态不可用，自动切换到后端/Vosk 识别");
                    DisableLocalDictation();
                    return false;
                }

                dictationRecognizer.Start();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Windows Dictation 启动失败，自动切换到后端/Vosk 识别: " + e.Message);
                DisableLocalDictation();
                return false;
            }
#else
            return false;
#endif
        }

        private void DisableLocalDictation()
        {
#if UNITY_STANDALONE_WIN || UNITY_WSA
            enableLocalRecognition = false;
            if (dictationRecognizer != null)
            {
                try { dictationRecognizer.Stop(); }
                catch (Exception) { }

                try { dictationRecognizer.Dispose(); }
                catch (Exception) { }

                dictationRecognizer = null;
            }
#endif
        }

        public void StopRecording()
        {
            if (!isRecording || streamEnding) return;

            if (localDictationActive)
            {
                isRecording = false;
                isProcessing = true;
                holdActive = false;
                recordingGeneration++;
                streamEnding = true;
                SetState(VoiceInteractionState.Recognizing, "正在识别...");
                if (recordingIndicator != null) recordingIndicator.SetActive(false);
                OnRecordingStopped?.Invoke();
#if UNITY_STANDALONE_WIN || UNITY_WSA
                try
                {
                    dictationRecognizer?.Stop();
                }
                catch (Exception e)
                {
                    FinishLocalDictationFailure("本地语音识别停止失败: " + e.Message);
                }
                if (localDictationActive)
                    localDictationTimeoutCoroutine = StartCoroutine(
                        WaitForLocalDictationCompletion(recordingGeneration));
#endif
                return;
            }

            isRecording = false;
            holdActive = false;
            recordingGeneration++;
            streamEnding = true;

            SetState(VoiceInteractionState.Recognizing, "正在识别...");

            if (voskSessionActive)
            {
                if (voskStreamCoroutine != null)
                {
                    StopCoroutine(voskStreamCoroutine);
                    voskStreamCoroutine = null;
                }
                StartCoroutine(FinishVoskSession());
            }
            else
            {
                float[] tail = StopMicrophoneRecording();
                AppendCapturedAudio(tail);
                float[] samples = capturedAudioSamples.ToArray();
                if (samples.Length > 0 && enableBackendRecognition)
                    StartCoroutine(SendToVoskBackend(samples));
                else if (samples.Length > 0)
                    ProcessLocalFallback(samples);
                else
                    CompleteWithoutSpeech();
            }

            if (recordingIndicator != null) recordingIndicator.SetActive(false);
            OnRecordingStopped?.Invoke();
        }

        private bool StartMicrophoneRecording()
        {
            if (Microphone.devices.Length == 0)
            {
                Debug.LogWarning("未检测到麦克风设备");
                isRecording = false;
                streamEnding = false;
                if (recordingIndicator != null) recordingIndicator.SetActive(false);
                if (statusDisplay != null) statusDisplay.text = "未检测到麦克风设备";
                return false;
            }

            recordingClip = Microphone.Start(null, true, Mathf.CeilToInt(recordingMaxLength) + 1, sampleRate);
            if (recordingClip == null)
            {
                isRecording = false;
                streamEnding = false;
                if (recordingIndicator != null) recordingIndicator.SetActive(false);
                if (statusDisplay != null) statusDisplay.text = "麦克风启动失败";
                return false;
            }

            microphoneChannels = Mathf.Max(1, recordingClip.channels);
            microphoneSampleRate = Mathf.Max(1, recordingClip.frequency);
            microphoneLastPosition = Mathf.Max(0, Microphone.GetPosition(null));
            lastSignalTime = Time.unscaledTime;
            return true;
        }

        private float[] StopMicrophoneRecording()
        {
            float[] tail = CaptureNewMicrophoneSamples();
            if (Microphone.IsRecording(null)) Microphone.End(null);
            recordingClip = null;
            return tail;
        }

        private float[] CaptureNewMicrophoneSamples()
        {
            if (!Microphone.IsRecording(null) || recordingClip == null) return Array.Empty<float>();

            int currentPosition = Microphone.GetPosition(null);
            if (currentPosition < 0 || recordingClip.samples <= 0) return Array.Empty<float>();

            int availableFrames = currentPosition - microphoneLastPosition;
            if (availableFrames < 0) availableFrames += recordingClip.samples;
            if (availableFrames <= 0) return Array.Empty<float>();
            availableFrames = Mathf.Min(availableFrames, recordingClip.samples);

            int sampleCount = availableFrames * microphoneChannels;
            float[] samples = new float[sampleCount];
            int firstFrames = Mathf.Min(availableFrames, recordingClip.samples - microphoneLastPosition);
            if (firstFrames > 0)
            {
                float[] first = new float[firstFrames * microphoneChannels];
                recordingClip.GetData(first, microphoneLastPosition);
                Array.Copy(first, 0, samples, 0, first.Length);
            }

            int remainingFrames = availableFrames - firstFrames;
            if (remainingFrames > 0)
            {
                float[] second = new float[remainingFrames * microphoneChannels];
                recordingClip.GetData(second, 0);
                Array.Copy(second, 0, samples, firstFrames * microphoneChannels, second.Length);
            }

            microphoneLastPosition = currentPosition;
            return samples;
        }

        private void AppendCapturedAudio(float[] samples)
        {
            if (samples == null || samples.Length == 0) return;
            capturedAudioSamples.AddRange(samples);
            float maxAmplitude = 0f;
            for (int i = 0; i < samples.Length; i++)
                maxAmplitude = Mathf.Max(maxAmplitude, Mathf.Abs(samples[i]));
            if (maxAmplitude >= silenceThreshold) lastSignalTime = Time.unscaledTime;
        }

        private void CompleteWithoutSpeech()
        {
            isProcessing = false;
            streamEnding = false;
            SetState(VoiceInteractionState.Failed, "未检测到语音，请重试");
            if (recordingIndicator != null) recordingIndicator.SetActive(false);
        }

#if UNITY_STANDALONE_WIN || UNITY_WSA
        private void OnDictationResult(string text, ConfidenceLevel confidence)
        {
            float confValue = confidence switch
            {
                ConfidenceLevel.High => 0.9f,
                ConfidenceLevel.Medium => 0.7f,
                ConfidenceLevel.Low => 0.4f,
                ConfidenceLevel.Rejected => 0.1f,
                _ => 0.5f
            };

            if (!localDictationActive || string.IsNullOrWhiteSpace(text)) return;
            localDictationText = string.IsNullOrWhiteSpace(localDictationText)
                ? text.Trim()
                : localDictationText + text.Trim();
            localDictationConfidence = Mathf.Max(localDictationConfidence, confValue);
            accumulatedText = localDictationText;
            if (recognizedTextDisplay != null)
                recognizedTextDisplay.text = localDictationText;
        }

        private void OnDictationComplete(DictationCompletionCause cause)
        {
            if (cause != DictationCompletionCause.Complete)
            {
                Debug.LogWarning("语音识别完成原因: " + cause);
            }

            if (!localDictationActive) return;

            bool notifyStopped = isRecording;
            isRecording = false;
            isProcessing = true;
            localDictationActive = false;
            if (localDictationTimeoutCoroutine != null)
            {
                StopCoroutine(localDictationTimeoutCoroutine);
                localDictationTimeoutCoroutine = null;
            }
            streamEnding = true;
            if (notifyStopped)
            {
                SetState(VoiceInteractionState.Recognizing, "正在识别...");
                if (recordingIndicator != null) recordingIndicator.SetActive(false);
                OnRecordingStopped?.Invoke();
            }

            string text = (localDictationText ?? "").Trim();
            float confidence = Mathf.Clamp(localDictationConfidence, 0.1f, 0.99f);
            localDictationText = "";
            if (string.IsNullOrWhiteSpace(text))
            {
                FinishLocalDictationFailure("未识别到语音内容，请再试一次");
                return;
            }

            accumulatedText = text;
            VoiceRecognitionResult result = new VoiceRecognitionResult
            {
                text = text,
                confidence = confidence,
                commandType = ParseVoiceCommand(text),
                timestamp = DateTime.Now,
                isFinal = true
            };
            isProcessing = false;
            streamEnding = false;
            ProcessRecognitionResult(result);
        }

        private void OnDictationError(string error, int hresult)
        {
            if (!localDictationActive) return;
            Debug.LogError("语音识别错误: " + error + " (HRESULT: " + hresult + ")");
            FinishLocalDictationFailure("本地语音识别失败，请重试");
        }

        private void FinishLocalDictationFailure(string message)
        {
            localDictationActive = false;
            if (localDictationTimeoutCoroutine != null)
            {
                StopCoroutine(localDictationTimeoutCoroutine);
                localDictationTimeoutCoroutine = null;
            }
            isRecording = false;
            isProcessing = false;
            streamEnding = false;
            localDictationText = "";
            if (recordingIndicator != null) recordingIndicator.SetActive(false);
            SetState(VoiceInteractionState.Failed, message);
            ServiceLocator.Get<AIQuestionAnswering>()?.DisplayVoiceRetryPrompt(message);
        }

        private IEnumerator WaitForLocalDictationCompletion(int generation)
        {
            yield return new WaitForSecondsRealtime(2f);
            localDictationTimeoutCoroutine = null;
            if (localDictationActive && generation == recordingGeneration)
                FinishLocalDictationFailure("本地语音识别超时，请改用文字输入");
        }
#endif

        private IEnumerator StartVoskSessionAndRecord(int generation)
        {
            isProcessing = true;
            if (statusDisplay != null) statusDisplay.text = "启动Vosk识别...";

            string sessionId = System.Guid.NewGuid().ToString();
            string jsonBody = $"{{\"sessionId\":\"{sessionId}\",\"sampleRate\":{sampleRate},\"studentId\":\"{RequestStudentId()}\",\"experimentId\":\"{RequestExperimentId()}\",\"runId\":\"{RequestRunId()}\"}}";
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonBody);

            using (UnityWebRequest www = new UnityWebRequest(voskStreamStartEndpoint, "POST"))
            {
                www.uploadHandler = new UploadHandlerRaw(bodyRaw);
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                www.timeout = 5;
                yield return www.SendWebRequest();

                if (generation != recordingGeneration || !isRecording)
                {
                    TryCloseAbandonedVoskSession(www.result == UnityWebRequest.Result.Success ? ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text) : "");
                    isProcessing = false;
                    yield break;
                }

                if (www.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var resp = JsonUtility.FromJson<VoskStreamStartResponse>(ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text));
                        if ("STARTED".Equals(resp.status))
                        {
                            voskSessionId = resp.sessionId;
                            voskSessionActive = true;
                            if (isRecording)
                                voskStreamCoroutine = StartCoroutine(VoskStreamingLoop(generation));
                            else
                                StartCoroutine(EndVoskSession(voskSessionId, false));
                        }
                        else
                        {
                            Debug.LogWarning("Vosk会话启动失败，将在停止时使用整句识别: " + www.downloadHandler.text);
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("解析Vosk响应失败，将在停止时使用整句识别: " + e.Message);
                    }
                }
                else
                {
                    Debug.LogWarning("Vosk流式会话不可用，将在停止录音后使用整句识别: " + www.error);
                }
            }

            isProcessing = false;
        }

        private void TryCloseAbandonedVoskSession(string responseBody)
        {
            try
            {
                var response = JsonUtility.FromJson<VoskStreamStartResponse>(responseBody);
                if (response != null && "STARTED".Equals(response.status) && !string.IsNullOrEmpty(response.sessionId))
                    StartCoroutine(EndVoskSession(response.sessionId, false));
            }
            catch (Exception)
            {
                // The server also expires inactive sessions; do not surface a stale start response to the user.
            }
        }

        private IEnumerator VoskStreamingLoop(int generation)
        {
            while (generation == recordingGeneration && isRecording && voskSessionActive)
            {
                yield return new WaitForSeconds(voskStreamChunkInterval);

                float[] chunk = CaptureNewMicrophoneSamples();
                if (chunk.Length == 0) continue;

                AppendCapturedAudio(chunk);
                yield return SendVoskChunk(voskSessionId, chunk, true);

                if (!voskSessionActive)
                {
                    if (statusDisplay != null) statusDisplay.text = "实时识别中断，停止后将自动重试";
                    yield break;
                }
            }
        }

        private IEnumerator SendVoskChunk(string sessionId, float[] samples, bool showPartial)
        {
            if (string.IsNullOrEmpty(sessionId) || samples == null || samples.Length == 0) yield break;

            byte[] pcmData = ConvertMicrophoneSamplesToPCM16(samples);
            WWWForm form = new WWWForm();
            form.AddBinaryData("audio", pcmData, "chunk.pcm", "audio/pcm");
            form.AddField("sessionId", sessionId);
            form.AddField("studentId", RequestStudentId());
            form.AddField("experimentId", RequestExperimentId());
            form.AddField("runId", RequestRunId());

            using (UnityWebRequest www = UnityWebRequest.Post(voskStreamChunkEndpoint, form))
            {
                www.timeout = 3;
                yield return www.SendWebRequest();
                if (www.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("Vosk分片识别失败: " + www.error);
                    voskSessionActive = false;
                    yield break;
                }

                if (!showPartial) yield break;
                try
                {
                    var partialResp = JsonUtility.FromJson<VoskPartialResponse>(ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text));
                    if ("PARTIAL".Equals(partialResp.status) && !string.IsNullOrEmpty(partialResp.text))
                    {
                        accumulatedText = partialResp.text;
                        if (recognizedTextDisplay != null) recognizedTextDisplay.text = "[实时] " + partialResp.text;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("解析Vosk实时识别结果失败: " + e.Message);
                }
            }
        }

        private IEnumerator FinishVoskSession()
        {
            string sessionId = voskSessionId;
            float[] tail = StopMicrophoneRecording();
            AppendCapturedAudio(tail);

            if (!voskSessionActive || string.IsNullOrEmpty(sessionId))
            {
                if (capturedAudioSamples.Count > 0)
                    yield return SendToVoskBackend(capturedAudioSamples.ToArray());
                else
                    CompleteWithoutSpeech();
                yield break;
            }

            isProcessing = true;
            if (statusDisplay != null) statusDisplay.text = "Vosk识别完成中...";
            if (tail.Length > 0)
                yield return SendVoskChunk(sessionId, tail, false);

            yield return EndVoskSession(sessionId, true);
        }

        private IEnumerator EndVoskSession(string sessionId, bool processResult)
        {
            if (string.IsNullOrEmpty(sessionId))
            {
                streamEnding = false;
                yield break;
            }

            string jsonBody = $"{{\"sessionId\":\"{sessionId}\",\"studentId\":\"{RequestStudentId()}\",\"experimentId\":\"{RequestExperimentId()}\",\"runId\":\"{RequestRunId()}\",\"deferAnswer\":true}}";
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonBody);
            bool requestSucceeded;
            string responseBody = "";
            string requestError = "";

            using (UnityWebRequest www = new UnityWebRequest(voskStreamEndEndpoint, "POST"))
            {
                www.uploadHandler = new UploadHandlerRaw(bodyRaw);
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                www.timeout = 10;
                yield return www.SendWebRequest();
                requestSucceeded = www.result == UnityWebRequest.Result.Success;
                responseBody = www.downloadHandler != null ? ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text) : "";
                requestError = www.error;
            }

            isProcessing = false;
            if (sessionId == voskSessionId)
            {
                voskSessionActive = false;
                voskSessionId = "";
            }

            if (!processResult)
            {
                streamEnding = false;
                yield break;
            }

            bool processed = false;
            if (requestSucceeded)
            {
                try
                {
                    var resp = JsonUtility.FromJson<VoskFinalResponse>(responseBody);
                    if ("COMPLETED".Equals(resp.status) && !string.IsNullOrEmpty(resp.text))
                    {
                        UpdateAudioQuality(
                            resp.audioDurationMs, resp.audioRms, resp.audioPeak,
                            resp.speechDetected, resp.audioQuality);
                        VoiceRecognitionResult result = new VoiceRecognitionResult
                        {
                            text = resp.text,
                            confidence = resp.confidence,
                            commandType = ParseVoiceCommand(resp.text),
                            timestamp = DateTime.Now,
                            isFinal = true
                        };

                        ProcessRecognitionResult(result, resp.answer, resp.isQuestion, false, resp.commandType, resp.answerDeferred);
                        if (resp.isDanger && !string.IsNullOrEmpty(resp.dangerWarning))
                            TriggerVoiceDanger(resp.dangerWarning, resp.dangerLevel);
                        processed = true;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("解析Vosk最终结果失败，将回退整句识别: " + e.Message);
                }
            }

            if (!processed)
            {
                if (!requestSucceeded)
                    Debug.LogWarning("Vosk会话结束请求失败，将回退整句识别: " + requestError);
                if (capturedAudioSamples.Count > 0)
                    yield return SendToVoskBackend(capturedAudioSamples.ToArray());
                else
                    CompleteWithoutSpeech();
            }

            streamEnding = false;
        }

        private IEnumerator SendToVoskBackend(float[] audioSamples)
        {
            if (Time.unscaledTime < voskUnavailableUntil)
            {
                if (enablePythonRecognitionFallback)
                {
                    yield return SendToPythonVoskBackend(audioSamples);
                }
                else
                {
                    HandleRecognitionFailure("Java语音服务刚刚超时，请改用文字输入");
                }
                yield break;
            }

            isProcessing = true;
            if (statusDisplay != null) statusDisplay.text = "Vosk识别中...";

            byte[] pcmData = ConvertMicrophoneSamplesToPCM16(audioSamples);
            byte[] wavData = CreateWavFile(pcmData, sampleRate, 1);

            WWWForm form = new WWWForm();
            form.AddBinaryData("audio", wavData, "recording.wav", "audio/wav");
            form.AddField("deferAnswer", "true");
            form.AddField("sampleRate", sampleRate.ToString());
            form.AddField("studentId", RequestStudentId());
            form.AddField("experimentId", RequestExperimentId());
            form.AddField("runId", RequestRunId());

            using (UnityWebRequest www = UnityWebRequest.Post(voskEndpoint, form))
            {
                www.timeout = Mathf.Max(1, Mathf.CeilToInt(voskRequestTimeout));
                yield return www.SendWebRequest();

                bool fallbackToPython = false;
                string fallbackMessage = "语音后端不可用，请改用文字输入";
                if (www.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var response = JsonUtility.FromJson<VoskRecognizeResponse>(ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text));
                        if (response == null || !"COMPLETED".Equals(response.status))
                        {
                            fallbackToPython = true;
                            fallbackMessage = string.IsNullOrWhiteSpace(response?.message)
                                ? "语音识别服务暂不可用，请改用文字输入"
                                : response.message;
                        }
                        else
                        {
                            string text = response.text;
                            float confidence = response.confidence;
                            if (!string.IsNullOrEmpty(text))
                            {
                                UpdateAudioQuality(
                                    response.audioDurationMs, response.audioRms, response.audioPeak,
                                    response.speechDetected, response.audioQuality);
                                VoiceRecognitionResult result = new VoiceRecognitionResult
                                {
                                    text = text,
                                    confidence = confidence,
                                    commandType = ParseBackendCommand(response.commandType, text),
                                    timestamp = DateTime.Now,
                                    isFinal = true
                                };

                                ProcessRecognitionResult(result, response.answer, response.isQuestion,
                                    false, response.commandType, response.answerDeferred);

                                if (response.isDanger && !string.IsNullOrEmpty(response.dangerWarning))
                                    TriggerVoiceDanger(response.dangerWarning, response.dangerLevel);
                                backendReady = true;
                                voskUnavailableUntil = 0f;
                            }
                            else
                            {
                                CompleteWithoutSpeech();
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogError("解析Vosk识别结果失败: " + e.Message);
                        fallbackToPython = true;
                        fallbackMessage = "语音识别响应解析失败，请改用文字输入";
                    }
                }
                else
                {
                    string error = string.IsNullOrWhiteSpace(www.error) ? "Request timeout" : www.error;
                    Debug.LogWarning($"Vosk整句识别失败 ({voskEndpoint}): {error}");
                    backendReady = false;
                    voskUnavailableUntil = Time.unscaledTime + Mathf.Max(0f, voskFailureCooldown);
                    fallbackMessage = error.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0
                        ? "Java语音服务响应超时，正在切换Python Vosk..."
                        : "Java语音服务不可用，正在切换Python Vosk...";
                    fallbackToPython = true;
                }

                isProcessing = false;
                if (fallbackToPython)
                {
                    if (enablePythonRecognitionFallback)
                        yield return SendToPythonVoskBackend(audioSamples);
                    else
                        HandleRecognitionFailure(fallbackMessage);
                }
                streamEnding = false;
            }
        }

        private IEnumerator SendToPythonVoskBackend(float[] audioSamples)
        {
            if (string.IsNullOrWhiteSpace(pythonVoskEndpoint) ||
                string.Equals(pythonVoskEndpoint, voskEndpoint, StringComparison.OrdinalIgnoreCase))
            {
                HandleRecognitionFailure("语音识别服务暂不可用，请改用文字输入");
                yield break;
            }

            isProcessing = true;
            if (statusDisplay != null) statusDisplay.text = "切换Python Vosk识别...";

            byte[] pcmData = ConvertMicrophoneSamplesToPCM16(audioSamples);
            byte[] wavData = CreateWavFile(pcmData, sampleRate, 1);
            WWWForm form = new WWWForm();
            form.AddBinaryData("audio", wavData, "recording.wav", "audio/wav");
            form.AddField("deferAnswer", "true");
            form.AddField("sampleRate", sampleRate.ToString());
            form.AddField("studentId", RequestStudentId());
            form.AddField("experimentId", RequestExperimentId());
            form.AddField("runId", RequestRunId());

            using (UnityWebRequest www = UnityWebRequest.Post(pythonVoskEndpoint, form))
            {
                www.timeout = 15;
                yield return www.SendWebRequest();

                if (www.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("Python Vosk整句识别失败: " + www.error);
                    backendReady = false;
                    ProcessLocalFallback(audioSamples, "语音识别后端不可用，请改用文字输入");
                    streamEnding = false;
                    yield break;
                }

                try
                {
                    VoskRecognizeResponse response = JsonUtility.FromJson<VoskRecognizeResponse>(
                        ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text));
                    if (response == null || !"COMPLETED".Equals(response.status))
                    {
                        backendReady = false;
                        HandleRecognitionFailure(string.IsNullOrWhiteSpace(response?.message)
                            ? "语音识别模型未就绪，请改用文字输入"
                            : response.message);
                        yield break;
                    }

                    string text = response.text;
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        CompleteWithoutSpeech();
                        yield break;
                    }

                    UpdateAudioQuality(
                        response.audioDurationMs, response.audioRms, response.audioPeak,
                        response.speechDetected, response.audioQuality);
                    VoiceRecognitionResult result = new VoiceRecognitionResult
                    {
                        text = text,
                        confidence = response.confidence,
                        commandType = ParseBackendCommand(response.commandType, text),
                        timestamp = DateTime.Now,
                        isFinal = true
                    };
                    ProcessRecognitionResult(result, response.answer, response.isQuestion,
                        false, response.commandType, response.answerDeferred);
                    if (response.isDanger && !string.IsNullOrEmpty(response.dangerWarning))
                        TriggerVoiceDanger(response.dangerWarning, response.dangerLevel);
                }
                catch (Exception e)
                {
                    Debug.LogError("解析Python Vosk识别结果失败: " + e.Message);
                    backendReady = false;
                    ProcessLocalFallback(audioSamples, "语音识别响应解析失败，请改用文字输入");
                }

                isProcessing = false;
                streamEnding = false;
            }
        }

        private byte[] CreateWavFile(byte[] pcmData, int sampleRate, int channels)
        {
            int dataSize = pcmData.Length;
            int fileSize = 44 + dataSize;
            byte[] wav = new byte[fileSize];

            System.Text.Encoding.ASCII.GetBytes("RIFF").CopyTo(wav, 0);
            BitConverter.GetBytes(fileSize - 8).CopyTo(wav, 4);
            System.Text.Encoding.ASCII.GetBytes("WAVE").CopyTo(wav, 8);
            System.Text.Encoding.ASCII.GetBytes("fmt ").CopyTo(wav, 12);
            BitConverter.GetBytes(16).CopyTo(wav, 16);
            BitConverter.GetBytes((short)1).CopyTo(wav, 20);
            BitConverter.GetBytes((short)channels).CopyTo(wav, 22);
            BitConverter.GetBytes(sampleRate).CopyTo(wav, 24);
            BitConverter.GetBytes(sampleRate * channels * 2).CopyTo(wav, 28);
            BitConverter.GetBytes((short)(channels * 2)).CopyTo(wav, 32);
            BitConverter.GetBytes((short)16).CopyTo(wav, 34);
            System.Text.Encoding.ASCII.GetBytes("data").CopyTo(wav, 36);
            BitConverter.GetBytes(dataSize).CopyTo(wav, 40);
            pcmData.CopyTo(wav, 44);

            return wav;
        }

        [Serializable]
        private class SpeechStatusResponse
        {
            public string status;
            public bool initialized;
        }

        [Serializable]
        private class VoskStreamStartResponse
        {
            public string status;
            public string sessionId;
        }

        [Serializable]
        private class VoskPartialResponse
        {
            public string status;
            public string text;
            public string sessionId;
        }

        [Serializable]
        private class VoskFinalResponse
        {
            public string status;
            public string text;
            public float confidence;
            public string commandType;
            public bool isQuestion;
            public bool isDanger;
            public string dangerWarning;
            public int dangerLevel;
            public string answer;
            public bool answerDeferred;
            public bool accurate;
            public int audioDurationMs;
            public float audioRms;
            public float audioPeak;
            public bool speechDetected;
            public string audioQuality;
            public string message;
        }

        [Serializable]
        private class VoskRecognizeResponse
        {
            public string status;
            public string text;
            public float confidence;
            public string language;
            public string commandType;
            public bool isQuestion;
            public bool isDanger;
            public string dangerWarning;
            public int dangerLevel;
            public string answer;
            public bool answerDeferred;
            public bool accurate;
            public string engine;
            public int audioDurationMs;
            public float audioRms;
            public float audioPeak;
            public bool speechDetected;
            public string audioQuality;
            public string message;
        }

        private IEnumerator SendToBackendForRecognition(float[] audioSamples)
        {
            isProcessing = true;
            if (statusDisplay != null) statusDisplay.text = "发送至AI识别...";

            byte[] audioData = CreateWavFile(ConvertMicrophoneSamplesToPCM16(audioSamples), sampleRate, 1);

            WWWForm form = new WWWForm();
            form.AddBinaryData("audio", audioData, "recording.wav", "audio/wav");
            form.AddField("deferAnswer", "true");
            form.AddField("sampleRate", sampleRate.ToString());
            form.AddField("studentId", RequestStudentId());
            form.AddField("experimentId", RequestExperimentId());
            form.AddField("runId", RequestRunId());

            using (UnityWebRequest www = UnityWebRequest.Post(backendEndpoint, form))
            {
                www.timeout = 15;
                yield return www.SendWebRequest();

                isProcessing = false;

                if (www.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        string responseJson = ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text);
                        var response = JsonUtility.FromJson<BackendVoiceResponse>(responseJson);
                        if (response == null || !"COMPLETED".Equals(response.status))
                        {
                            HandleRecognitionFailure(string.IsNullOrWhiteSpace(response?.message)
                                ? "语音识别服务暂不可用，请改用文字输入"
                                : response.message);
                            yield break;
                        }

                        VoiceRecognitionResult result = new VoiceRecognitionResult
                        {
                            text = response.text,
                            confidence = response.confidence,
                            commandType = ParseBackendCommand(response.commandType, response.text),
                            timestamp = DateTime.Now,
                            isFinal = true
                        };

                        ProcessRecognitionResult(result, response.answer, response.isQuestion,
                            false, response.commandType, response.answerDeferred);
                        if (response.isDanger && !string.IsNullOrEmpty(response.dangerWarning))
                            TriggerVoiceDanger(response.dangerWarning, response.dangerLevel);
                    }
                    catch (Exception e)
                    {
                        Debug.LogError("解析语音识别结果失败: " + e.Message);
                        ProcessLocalFallback(audioSamples, "语音识别响应解析失败，请改用文字输入");
                    }
                }
                else
                {
                    Debug.LogWarning("后端语音识别失败: " + www.error);
                    ProcessLocalFallback(audioSamples, "语音后端不可用，请改用文字输入");
                }
            }
        }

        [Serializable]
        private class BackendVoiceResponse
        {
            public string status;
            public string text;
            public float confidence;
            public string language;
            public string commandType;
            public bool isQuestion;
            public string answer;
            public bool answerDeferred;
            public bool isDanger;
            public string dangerWarning;
            public int dangerLevel;
            public string message;
        }

        private void HandleRecognitionFailure(string message)
        {
            isProcessing = false;
            streamEnding = false;
            SetState(VoiceInteractionState.Failed, message);
            if (recordingIndicator != null) recordingIndicator.SetActive(false);
            ServiceLocator.Get<AIQuestionAnswering>()?.DisplayVoiceRetryPrompt(message);
        }

        private void ProcessLocalFallback(float[] samples, string message = null)
        {
            isProcessing = false;

            float maxAmplitude = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                maxAmplitude = Mathf.Max(maxAmplitude, Mathf.Abs(samples[i]));
            }

            if (maxAmplitude < silenceThreshold)
            {
                SetState(VoiceInteractionState.Failed, "未检测到语音，请重试");
                return;
            }

            HandleRecognitionFailure(message ?? "本地语音识别不可用，请使用文字输入");
        }

        private void UpdateAudioQuality(int durationMs, float rms, float peak,
                                        bool speechDetected, string quality)
        {
            lastAudioDurationMs = Mathf.Max(0, durationMs);
            lastAudioRms = Mathf.Max(0f, rms);
            lastAudioPeak = Mathf.Max(0f, peak);
            lastSpeechDetected = speechDetected;
            lastAudioQuality = string.IsNullOrWhiteSpace(quality) ? "UNKNOWN" : quality;
        }

        private void ProcessRecognitionResult(VoiceRecognitionResult result, string backendAnswer = null,
                                              bool backendQuestion = false, bool suppressQuestionRoute = false,
                                              string backendCommandType = null, bool answerDeferred = false)
        {
            // Prefer the backend's deterministic command classification when it
            // is available, while retaining local keyword parsing for older
            // responses that do not include commandType.
            if (!string.IsNullOrWhiteSpace(backendCommandType))
                result.commandType = ParseBackendCommand(backendCommandType, result.text);
            if (answerDeferred && backendQuestion)
                result.commandType = VoiceCommandType.AskQuestion;

            recognitionHistory.Add(result);
            if (recognitionHistory.Count > 50) recognitionHistory.RemoveAt(0);

            if (recognizedTextDisplay != null)
            {
                recognizedTextDisplay.text = result.text;
            }

            if (statusDisplay != null)
            {
                if (!lastSpeechDetected && lastAudioDurationMs > 0)
                    statusDisplay.text = "未检测到有效语音，请靠近麦克风后重试";
                else if (lastAudioDurationMs > 0 && lastAudioDurationMs < minimumSpeechDuration * 1000f)
                    statusDisplay.text = "录音时间过短，请完整说完后再停止";
                else if ("QUIET".Equals(lastAudioQuality))
                    statusDisplay.text = "声音较小，建议靠近麦克风";
                else
                    statusDisplay.text = result.confidence > 0.7f ? "识别成功" :
                                         result.confidence > 0.4f ? "识别完成（低置信度）" : "识别不确定，请重试";
            }

            OnVoiceRecognized?.Invoke(result);

            if (result.commandType != VoiceCommandType.None)
            {
                if (result.commandType != VoiceCommandType.AskQuestion &&
                    result.confidence < minimumCommandConfidence)
                {
                    if (statusDisplay != null) statusDisplay.text = "指令置信度较低，请再说一次";
                    SpeakConfirmation("我没有听清指令，请再说一次");
                    StartCoroutine(ClearStatusAfterDelay(3f));
                    return;
                }

                if (result.commandType == VoiceCommandType.AskQuestion &&
                    result.confidence < minimumQuestionConfidence)
                {
                    PresentBackendRetryPrompt();
                    StartCoroutine(ClearStatusAfterDelay(3f));
                    return;
                }

                // Vosk has already classified, answered, and persisted this
                // question. Present that answer locally instead of posting a
                // second /api/vr/qa request. Fixed commands still execute
                // locally and never depend on an AI answer.
                if (result.commandType == VoiceCommandType.AskQuestion && backendQuestion && !answerDeferred)
                {
                    if (!string.IsNullOrWhiteSpace(backendAnswer))
                        PresentBackendAnswer(backendAnswer);
                    else
                        PresentBackendRetryPrompt();
                }
                else
                {
                    ExecuteVoiceCommand(result.commandType, result.text);
                    OnVoiceCommand?.Invoke(result.commandType);
                }
            }
            else if (!suppressQuestionRoute && !string.IsNullOrEmpty(result.text) && result.text.Length > 1)
            {
                ServiceLocator.Get<AIQuestionAnswering>()?.AskVoiceQuestion(result.text);
            }

            StartCoroutine(ClearStatusAfterDelay(3f));
        }

        private VoiceCommandType ParseBackendCommand(string commandType, string text)
        {
            if (!string.IsNullOrWhiteSpace(commandType))
            {
                string normalized = commandType.Trim().ToLowerInvariant()
                    .Replace("-", "_")
                    .Replace(" ", "_");

                switch (normalized)
                {
                    case "confirm":
                    case "confirm_danger":
                    case "yes":
                        if (IsDangerConfirmationActive()) return VoiceCommandType.ConfirmDanger;
                        return ContainsQuestionCue(text) ? VoiceCommandType.AskQuestion : VoiceCommandType.ResumeExperiment;
                    case "cancel":
                    case "cancel_danger":
                    case "no":
                        return VoiceCommandType.CancelDanger;
                    case "next":
                    case "next_step":
                    case "advance":
                        return VoiceCommandType.NextStep;
                    case "previous":
                    case "previous_step":
                    case "prev":
                    case "prev_step":
                    case "back":
                        return VoiceCommandType.PreviousStep;
                    case "repeat":
                    case "repeat_instruction":
                    case "replay":
                        return VoiceCommandType.RepeatInstruction;
                    case "help":
                    case "show_help":
                        return VoiceCommandType.ShowHelp;
                    case "restart":
                    case "reset":
                    case "reset_experiment":
                        return VoiceCommandType.ResetExperiment;
                    case "pause":
                    case "pause_experiment":
                        return VoiceCommandType.PauseExperiment;
                    case "resume":
                    case "resume_experiment":
                        return VoiceCommandType.ResumeExperiment;
                    case "toggle_menu":
                    case "menu":
                        return VoiceCommandType.ToggleMenu;
                    case "question":
                    case "ask_question":
                    case "qa":
                        return VoiceCommandType.AskQuestion;
                    case "none":
                    case "":
                        break;
                }
            }

            // Older backends only returned text. Keep those responses fully
            // functional and let the local parser identify questions.
            return ParseVoiceCommand(text);
        }

        private bool IsDangerConfirmationActive()
        {
            return ServiceLocator.Get<DangerWarningController>()?.IsAwaitingConfirmation() == true;
        }

        private bool ContainsQuestionCue(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return text.Contains("？") || text.Contains("?") ||
                text.Contains("什么") || text.Contains("为什么") ||
                text.Contains("怎么") || text.Contains("如何") ||
                text.Contains("哪") || text.Contains("多少") ||
                text.Contains("吗") || text.Contains("呢");
        }

        private void TriggerVoiceDanger(string message, int dangerLevel)
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            DangerLevel level = dangerLevel >= (int)DangerLevel.Critical
                ? DangerLevel.Critical
                : dangerLevel == (int)DangerLevel.Hint
                    ? DangerLevel.Hint
                    : DangerLevel.Warning;

            ServiceLocator.Get<VoiceFeedbackTTS>()?.SpeakUrgent(message);
            var monitor = ServiceLocator.Get<ExperimentMonitor>();
            if (level == DangerLevel.Warning || level == DangerLevel.Critical)
            {
                // Keep the existing monitor path so critical backend findings
                // still update the danger count and score penalty.
                if (monitor != null)
                {
                    monitor.TriggerDanger(message, Vector3.zero, level == DangerLevel.Critical);
                    return;
                }
            }

            var dangerController = ServiceLocator.Get<DangerWarningController>();
            if (dangerController != null)
            {
                dangerController.TriggerDangerWarning(level, message, Vector3.zero,
                    dangerType: "voice_backend");
                return;
            }

            // Minimal scenes may omit both UI services. Keep the event
            // observable through the existing monitor fallback when possible.
            monitor?.TriggerDanger(message, Vector3.zero, level == DangerLevel.Critical);
        }

        private void PresentBackendAnswer(string answer)
        {
            SetState(VoiceInteractionState.Answering, "正在准备回答...");
            var qa = ServiceLocator.Get<AIQuestionAnswering>();
            if (qa != null)
            {
                qa.DisplayExternalAnswer(answer);
                return;
            }

            // Keep the speech path usable even if the optional QA panel is
            // absent from a minimal scene.
            if (recognizedTextDisplay != null)
                recognizedTextDisplay.text += "\n回答：" + answer;
            ServiceLocator.Get<VoiceFeedbackTTS>()?.Speak(answer);
        }

        private void PresentBackendRetryPrompt()
        {
            SetState(VoiceInteractionState.Failed, "暂时没有得到有效答案，请再试一次");
            var qa = ServiceLocator.Get<AIQuestionAnswering>();
            if (qa != null)
            {
                qa.DisplayVoiceRetryPrompt();
                return;
            }

            const string message = "暂时没有得到有效答案，请再试一次。";
            if (recognizedTextDisplay != null)
                recognizedTextDisplay.text += "\n" + message;
            ServiceLocator.Get<VoiceFeedbackTTS>()?.Speak(message);
        }

        private VoiceCommandType ParseVoiceCommand(string text)
        {
            if (string.IsNullOrEmpty(text)) return VoiceCommandType.None;

            var dangerController = ServiceLocator.Get<DangerWarningController>();
            if (dangerController != null && dangerController.IsAwaitingConfirmation())
            {
                foreach (string keyword in confirmKeywords)
                    if (text.Contains(keyword)) return VoiceCommandType.ConfirmDanger;

                foreach (string keyword in cancelKeywords)
                    if (text.Contains(keyword)) return VoiceCommandType.CancelDanger;
            }
            else
            {
                // "取消操作" is still a safe control command outside a
                // danger modal; it must not fall through to QA. "确认" and
                // "继续" are treated as a harmless resume-style command
                // unless a danger confirmation context is active.
                foreach (string keyword in cancelKeywords)
                    if (text.Contains(keyword)) return VoiceCommandType.CancelDanger;

            }

            foreach (string keyword in nextStepKeywords)
                if (text.Contains(keyword)) return VoiceCommandType.NextStep;

            foreach (string keyword in prevStepKeywords)
                if (text.Contains(keyword)) return VoiceCommandType.PreviousStep;

            foreach (string keyword in repeatKeywords)
                if (text.Contains(keyword)) return VoiceCommandType.RepeatInstruction;

            foreach (string keyword in helpKeywords)
                if (text.Contains(keyword)) return VoiceCommandType.ShowHelp;

            foreach (string keyword in resetKeywords)
                if (text.Contains(keyword)) return VoiceCommandType.ResetExperiment;

            foreach (string keyword in pauseKeywords)
                if (text.Contains(keyword)) return VoiceCommandType.PauseExperiment;

            foreach (string keyword in resumeKeywords)
                if (text.Contains(keyword)) return VoiceCommandType.ResumeExperiment;

            foreach (string keyword in confirmKeywords)
                if (text.Contains(keyword) && !ContainsQuestionCue(text))
                    return VoiceCommandType.ResumeExperiment;

            return VoiceCommandType.AskQuestion;
        }

                private void ExecuteVoiceCommand(VoiceCommandType command, string rawText)
        {
            switch (command)
            {
                case VoiceCommandType.ConfirmDanger:
                    if (IsDangerConfirmationActive() &&
                        ServiceLocator.Get<DangerWarningController>() != null)
                    {
                        ServiceLocator.Get<DangerWarningController>().ConfirmProceed();
                        SpeakConfirmation("已确认，正在模拟危险后果");
                    }
                    else
                    {
                        SpeakConfirmation("当前没有等待确认的危险操作");
                    }
                    break;

                case VoiceCommandType.CancelDanger:
                    if (ServiceLocator.Get<DangerWarningController>() != null &&
                        IsDangerConfirmationActive())
                    {
                        ServiceLocator.Get<DangerWarningController>().CancelOperation();
                        SpeakConfirmation("好的，已取消危险操作");
                    }
                    else
                    {
                        SpeakConfirmation("当前没有等待取消的危险操作");
                    }
                    break;

                case VoiceCommandType.NextStep:
                {
                    var flow = ServiceLocator.Get<ExperimentFlowController>();
                    if (flow != null && flow.CurrentLearningMode == LearningMode.FullyAutonomous)
                    {
                        flow.ManualNextStep();
                        SpeakConfirmation("好的，正在进入下一步");
                    }
                    else
                    {
                        ShowCurrentStepInstruction();
                        SpeakConfirmation("当前为引导模式，请完成当前操作后再进入下一步");
                    }
                    break;
                }

                case VoiceCommandType.PreviousStep:
                    ShowCurrentStepInstruction();
                    SpeakConfirmation("当前实验不回退步骤，已重新显示本步骤说明");
                    break;

                case VoiceCommandType.RepeatInstruction:
                    ShowCurrentStepInstruction();
                    SpeakConfirmation("好的，重复当前步骤说明");
                    break;

                case VoiceCommandType.ShowHelp:
                    if (ServiceLocator.Get<VRHandMenu>() != null)
                    {
                        ServiceLocator.Get<VRHandMenu>().ToggleMenu();
                    }
                    SpeakConfirmation("已打开帮助菜单");
                    break;

                case VoiceCommandType.ResetExperiment:
                    if (ServiceLocator.Get<ExperimentFlowController>() != null)
                    {
                        ServiceLocator.Get<ExperimentFlowController>().RestartExperiment();
                    }
                    SpeakConfirmation("好的，实验已重置");
                    break;

                case VoiceCommandType.PauseExperiment:
                    Time.timeScale = 0f;
                    if (statusDisplay != null) statusDisplay.text = "实验已暂停";
                    SpeakConfirmation("实验已暂停");
                    break;

                case VoiceCommandType.ResumeExperiment:
                    if (Time.timeScale <= 0f)
                    {
                        Time.timeScale = 1f;
                        if (statusDisplay != null) statusDisplay.text = "实验继续";
                        SpeakConfirmation("实验继续");
                    }
                    else
                    {
                        SpeakConfirmation("当前实验没有暂停");
                    }
                    break;

                case VoiceCommandType.AskQuestion:
                {
                    var qa = ServiceLocator.Get<AIQuestionAnswering>();
                    if (qa != null && !string.IsNullOrEmpty(rawText))
                    {
                        SetState(VoiceInteractionState.Answering, "正在回答...");
                        if (qa.textInputField != null) qa.textInputField.text = rawText;
                        qa.AskVoiceQuestion(rawText);
                    }
                    break;
                }
            }
        }

        private void ShowCurrentStepInstruction()
        {
            var monitor = ServiceLocator.Get<ExperimentMonitor>();
            if (monitor == null) return;
            var step = monitor.GetCurrentStep();
            if (step != null)
                monitor.TriggerInfo($"当前步骤：{step.title}", Vector3.zero, step.description);
        }

        /// <summary>语音反馈闭环：命令执行后给出简短播报确认。</summary>
        private void SpeakConfirmation(string message)
        {
            var tts = ServiceLocator.Get<VoiceFeedbackTTS>();
            if (tts != null) tts.Speak(message);
        }

        private byte[] ConvertMicrophoneSamplesToPCM16(float[] samples)
        {
            if (samples == null || samples.Length == 0) return Array.Empty<byte>();

            int channels = Mathf.Max(1, microphoneChannels);
            int frameCount = samples.Length / channels;
            float[] mono = new float[frameCount];
            for (int frame = 0; frame < frameCount; frame++)
            {
                float mixed = 0f;
                int offset = frame * channels;
                for (int channel = 0; channel < channels; channel++)
                    mixed += samples[offset + channel];
                mono[frame] = mixed / channels;
            }

            if (microphoneSampleRate != sampleRate)
                mono = ResampleMono(mono, microphoneSampleRate, sampleRate);
            return ConvertFloatToPCM16(mono);
        }

        private float[] ResampleMono(float[] source, int sourceRate, int targetRate)
        {
            if (source == null || source.Length == 0 || sourceRate <= 0 || targetRate <= 0 ||
                sourceRate == targetRate)
                return source ?? Array.Empty<float>();

            int targetLength = Mathf.Max(1, Mathf.RoundToInt(source.Length * (targetRate / (float)sourceRate)));
            float[] result = new float[targetLength];
            float ratio = sourceRate / (float)targetRate;
            for (int i = 0; i < targetLength; i++)
            {
                float sourceIndex = i * ratio;
                int lower = Mathf.Min(Mathf.FloorToInt(sourceIndex), source.Length - 1);
                int upper = Mathf.Min(lower + 1, source.Length - 1);
                result[i] = Mathf.Lerp(source[lower], source[upper], sourceIndex - lower);
            }
            return result;
        }

        private byte[] ConvertFloatToPCM16(float[] floatSamples)
        {
            if (floatSamples == null || floatSamples.Length == 0) return Array.Empty<byte>();

            byte[] pcmData = new byte[floatSamples.Length * 2];
            for (int frame = 0; frame < floatSamples.Length; frame++)
            {
                float sample = Mathf.Clamp(floatSamples[frame], -1f, 1f);
                short pcmSample = (short)(sample * short.MaxValue);
                byte[] sampleBytes = BitConverter.GetBytes(pcmSample);
                pcmData[frame * 2] = sampleBytes[0];
                pcmData[frame * 2 + 1] = sampleBytes[1];
            }
            return pcmData;
        }

        private IEnumerator ClearStatusAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (statusDisplay != null && !isRecording && !isProcessing)
            {
                statusDisplay.text = "";
            }
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
            {
                ToggleRecording();
            }
#else
            if (Input.GetKeyDown(KeyCode.V))
            {
                ToggleRecording();
            }
#endif

            // The default path submits one complete WAV when the button is
            // released. Accumulate microphone samples here; streaming mode
            // owns sampling in VoskStreamingLoop once its session is active.
            if (isRecording && (!enableStreamingRecognition || !voskSessionActive))
                AppendCapturedAudio(CaptureNewMicrophoneSamples());

            if (isRecording && Time.unscaledTime - recordingStartTime > recordingMaxLength)
            {
                StopRecording();
            }

            if (isRecording && Microphone.IsRecording(null) &&
                Time.unscaledTime - lastSignalTime >= silenceTimeout)
            {
                StopRecording();
            }
        }

        public bool IsRecording() => isRecording;
        public bool IsProcessing() => isProcessing;
        public string GetLastRecognizedText() => accumulatedText;
        public List<VoiceRecognitionResult> GetRecognitionHistory() => new List<VoiceRecognitionResult>(recognitionHistory);

        void OnDestroy()
        {
            OnRecordingStarted -= HandleVoiceRecordingStarted;
            OnRecordingStopped -= HandleVoiceRecordingStopped;
            OnVoiceRecognized -= HandleVoiceRecognized;
            if (_qa != null) _qa.OnAnswerReceived -= HandleMentorAnswer;
            if (voskStreamCoroutine != null) StopCoroutine(voskStreamCoroutine);
            if (Microphone.IsRecording(null)) Microphone.End(null);
#if UNITY_STANDALONE_WIN || UNITY_WSA
            if (dictationRecognizer != null)
            {
                dictationRecognizer.DictationResult -= OnDictationResult;
                dictationRecognizer.DictationComplete -= OnDictationComplete;
                dictationRecognizer.DictationError -= OnDictationError;
                dictationRecognizer.Dispose();
            }
#endif
        }
    }

    public static class DevicePermissionHelper
    {
        public static bool HasMicrophonePermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return Permission.HasUserAuthorizedPermission(Permission.Microphone);
#else
            return true;
#endif
        }

        public static bool HasCameraPermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return Permission.HasUserAuthorizedPermission(Permission.Camera);
#else
            return true;
#endif
        }

        public static IEnumerator RequestMicrophonePermission(System.Action<bool> callback)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            yield return RequestAndroidPermission(Permission.Microphone, callback);
#else
            callback?.Invoke(true);
            yield break;
#endif
        }

        public static IEnumerator RequestCameraPermission(System.Action<bool> callback)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            yield return RequestAndroidPermission(Permission.Camera, callback);
#else
            callback?.Invoke(true);
            yield break;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static IEnumerator RequestAndroidPermission(string permission, System.Action<bool> callback)
        {
            if (Permission.HasUserAuthorizedPermission(permission))
            {
                callback?.Invoke(true);
                yield break;
            }

            var callbacks = new PermissionCallbacks();
            bool granted = false;
            bool completed = false;
            callbacks.PermissionGranted += _ => { granted = true; completed = true; };
            callbacks.PermissionDenied += _ => { completed = true; };
            callbacks.PermissionDeniedAndDontAskAgain += _ => { completed = true; };

            Permission.RequestUserPermission(permission, callbacks);

            float timeout = 0f;
            while (!completed && timeout < 10f)
            {
                yield return null;
                timeout += Time.unscaledDeltaTime;
            }

            callback?.Invoke(granted && completed);
        }
#endif
    }
}
