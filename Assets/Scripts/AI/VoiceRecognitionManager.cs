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
            enableLocalRecognition = false;
            backendEndpoint = config.SpeechRecognizeUrl;
            voskEndpoint = config.SpeechRecognizeUrl;
            voskStreamStartEndpoint = config.SpeechStreamUrl + "/start";
            voskStreamChunkEndpoint = config.SpeechStreamUrl + "/chunk";
            voskStreamEndEndpoint = config.SpeechStreamUrl + "/end";
        }

        [Header("Voice Recognition Settings")]
        // Backend Vosk is the deterministic primary path. Windows Dictation
        // remains available only for explicit legacy scenes that opt into it.
        public bool enableLocalRecognition = false;
        public bool enableBackendRecognition = true;
        public bool enableVoskBackend = true;
        public string backendEndpoint = "http://localhost:8080/api/v1/vr/speech/recognize";
        public string voskEndpoint = "http://localhost:8080/api/v1/vr/speech/recognize";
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

        void Start()
        {
            InitializeLocalRecognizer();
            _qa = ServiceLocator.Get<AIQuestionAnswering>();
            OnRecordingStarted += HandleVoiceRecordingStarted;
            OnRecordingStopped += HandleVoiceRecordingStopped;
            OnVoiceRecognized += HandleVoiceRecognized;
        }

        private void HandleVoiceRecordingStarted()
        {
            if (_qa != null && _qa.microphoneIcon != null) _qa.microphoneIcon.SetActive(true);
            if (_qa != null && _qa.statusText != null) _qa.statusText.text = "正在录音...";
            _qa?.SetVoiceRecordingState(true, "正在录音...");
            if (voicePanel != null && !voicePanel.activeSelf) voicePanel.SetActive(true);
        }

        private void HandleVoiceRecordingStopped()
        {
            if (_qa != null && _qa.microphoneIcon != null) _qa.microphoneIcon.SetActive(false);
            if (_qa != null && _qa.statusText != null) _qa.statusText.text = "正在识别...";
            _qa?.SetVoiceRecordingState(false, "正在识别...");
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

        public void StartRecording()
        {
            if (isRecording || isProcessing || microphonePermissionRequestPending) return;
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
                if (statusDisplay != null) statusDisplay.text = "未获得麦克风权限";
                yield break;
            }

            BeginRecording();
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
            if (statusDisplay != null) statusDisplay.text = "🎤 正在录音...";

            if (enableVoskBackend && enableBackendRecognition)
                StartCoroutine(StartVoskSessionAndRecord(recordingGeneration));
            else
                StartMicrophoneRecording();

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

            isRecording = false;
            recordingGeneration++;
            streamEnding = true;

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
                float[] samples = StopMicrophoneRecording();
                if (samples.Length > 0 && enableBackendRecognition)
                    StartCoroutine(SendToVoskBackend(samples));
                else if (samples.Length > 0)
                    ProcessLocalFallback(samples);
                else
                    CompleteWithoutSpeech();
            }

            if (recordingIndicator != null) recordingIndicator.SetActive(false);
            if (statusDisplay != null) statusDisplay.text = "处理中...";

            OnRecordingStopped?.Invoke();
        }

        private void StartMicrophoneRecording()
        {
            if (Microphone.devices.Length == 0)
            {
                Debug.LogWarning("未检测到麦克风设备");
                isRecording = false;
                streamEnding = false;
                if (recordingIndicator != null) recordingIndicator.SetActive(false);
                if (statusDisplay != null) statusDisplay.text = "未检测到麦克风设备";
                return;
            }

            recordingClip = Microphone.Start(null, true, Mathf.CeilToInt(recordingMaxLength) + 1, sampleRate);
            if (recordingClip == null)
            {
                isRecording = false;
                streamEnding = false;
                if (recordingIndicator != null) recordingIndicator.SetActive(false);
                if (statusDisplay != null) statusDisplay.text = "麦克风启动失败";
                return;
            }

            microphoneChannels = Mathf.Max(1, recordingClip.channels);
            microphoneSampleRate = Mathf.Max(1, recordingClip.frequency);
            microphoneLastPosition = Mathf.Max(0, Microphone.GetPosition(null));
            lastSignalTime = Time.unscaledTime;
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
            if (statusDisplay != null) statusDisplay.text = "未检测到语音，请重试";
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

            accumulatedText = text;

            VoiceRecognitionResult result = new VoiceRecognitionResult
            {
                text = text,
                confidence = confValue,
                commandType = ParseVoiceCommand(text),
                timestamp = DateTime.Now,
                isFinal = true
            };

            ProcessRecognitionResult(result);
        }

        private void OnDictationComplete(DictationCompletionCause cause)
        {
            if (cause != DictationCompletionCause.Complete)
            {
                Debug.LogWarning("语音识别完成原因: " + cause);
            }

            if (isRecording)
            {
                StopRecording();
            }
        }

        private void OnDictationError(string error, int hresult)
        {
            Debug.LogError("语音识别错误: " + error + " (HRESULT: " + hresult + ")");
            isRecording = false;
            if (recordingIndicator != null) recordingIndicator.SetActive(false);
            if (statusDisplay != null) statusDisplay.text = "识别出错，请重试";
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
                            StartMicrophoneRecording();
                            if (isRecording)
                                voskStreamCoroutine = StartCoroutine(VoskStreamingLoop(generation));
                            else
                                StartCoroutine(EndVoskSession(voskSessionId, false));
                        }
                        else
                        {
                            Debug.LogWarning("Vosk会话启动失败: " + www.downloadHandler.text);
                            StartMicrophoneRecording();
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("解析Vosk响应失败: " + e.Message);
                        StartMicrophoneRecording();
                    }
                }
                else
                {
                    Debug.LogWarning("Vosk流式会话不可用，将在停止录音后使用整句识别: " + www.error);
                    StartMicrophoneRecording();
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

            string jsonBody = $"{{\"sessionId\":\"{sessionId}\",\"studentId\":\"{RequestStudentId()}\",\"experimentId\":\"{RequestExperimentId()}\",\"runId\":\"{RequestRunId()}\"}}";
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

                        ProcessRecognitionResult(result, resp.answer, resp.isQuestion);
                        if (resp.isDanger && !string.IsNullOrEmpty(resp.dangerWarning))
                            ServiceLocator.Get<ExperimentMonitor>()?.TriggerDanger(resp.dangerWarning, Vector3.zero, true);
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
            isProcessing = true;
            if (statusDisplay != null) statusDisplay.text = "Vosk识别中...";

            byte[] pcmData = ConvertMicrophoneSamplesToPCM16(audioSamples);
            byte[] wavData = CreateWavFile(pcmData, sampleRate, 1);

            WWWForm form = new WWWForm();
            form.AddBinaryData("audio", wavData, "recording.wav", "audio/wav");
            form.AddField("sampleRate", sampleRate.ToString());
            form.AddField("studentId", RequestStudentId());
            form.AddField("experimentId", RequestExperimentId());
            form.AddField("runId", RequestRunId());

            using (UnityWebRequest www = UnityWebRequest.Post(voskEndpoint, form))
            {
                www.timeout = 10;
                yield return www.SendWebRequest();

                isProcessing = false;

                if (www.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var response = JsonUtility.FromJson<VoskRecognizeResponse>(ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text));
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
                                commandType = ParseVoiceCommand(text),
                                timestamp = DateTime.Now,
                                isFinal = true
                            };

                            ProcessRecognitionResult(result, response.answer, response.isQuestion);

                            if (response.isDanger && !string.IsNullOrEmpty(response.dangerWarning))
                            {
                                if (ServiceLocator.Get<ExperimentMonitor>() != null)
                                {
                                    ServiceLocator.Get<ExperimentMonitor>().TriggerDanger(response.dangerWarning, Vector3.zero, true);
                                }
                            }
                        }
                        else
                        {
                            CompleteWithoutSpeech();
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogError("解析Vosk识别结果失败: " + e.Message);
                        ProcessLocalFallback(audioSamples);
                    }
                }
                else
                {
                    Debug.LogWarning("Vosk整句识别失败: " + www.error);
                    ProcessLocalFallback(audioSamples);
                }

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
            public bool accurate;
            public int audioDurationMs;
            public float audioRms;
            public float audioPeak;
            public bool speechDetected;
            public string audioQuality;
        }

        [Serializable]
        private class VoskRecognizeResponse
        {
            public string text;
            public float confidence;
            public string language;
            public string commandType;
            public bool isQuestion;
            public bool isDanger;
            public string dangerWarning;
            public int dangerLevel;
            public string answer;
            public bool accurate;
            public string engine;
            public int audioDurationMs;
            public float audioRms;
            public float audioPeak;
            public bool speechDetected;
            public string audioQuality;
        }

        private IEnumerator SendToBackendForRecognition(float[] audioSamples)
        {
            isProcessing = true;
            if (statusDisplay != null) statusDisplay.text = "发送至AI识别...";

            byte[] audioData = ConvertMicrophoneSamplesToPCM16(audioSamples);

            WWWForm form = new WWWForm();
            form.AddBinaryData("audio", audioData, "recording.wav", "audio/wav");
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

                        VoiceRecognitionResult result = new VoiceRecognitionResult
                        {
                            text = response.text,
                            confidence = response.confidence,
                            commandType = ParseVoiceCommand(response.text),
                            timestamp = DateTime.Now,
                            isFinal = true
                        };

                        ProcessRecognitionResult(result, response.answer, response.isQuestion);
                    }
                    catch (Exception e)
                    {
                        Debug.LogError("解析语音识别结果失败: " + e.Message);
                        ProcessLocalFallback(audioSamples);
                    }
                }
                else
                {
                    Debug.LogWarning("后端语音识别失败: " + www.error);
                    ProcessLocalFallback(audioSamples);
                }
            }
        }

        [Serializable]
        private class BackendVoiceResponse
        {
            public string text;
            public float confidence;
            public string language;
            public bool isQuestion;
            public string answer;
            public bool isDanger;
            public string dangerWarning;
            public int dangerLevel;
        }

        private void ProcessLocalFallback(float[] samples)
        {
            isProcessing = false;

            float maxAmplitude = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                maxAmplitude = Mathf.Max(maxAmplitude, Mathf.Abs(samples[i]));
            }

            if (maxAmplitude < silenceThreshold)
            {
                if (statusDisplay != null) statusDisplay.text = "未检测到语音，请重试";
                return;
            }

            VoiceRecognitionResult result = new VoiceRecognitionResult
            {
                text = "[本地识别不可用，请使用文字输入]",
                confidence = 0f,
                commandType = VoiceCommandType.None,
                timestamp = DateTime.Now,
                isFinal = true
            };

            ProcessRecognitionResult(result, null, false, true);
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

        private void ProcessRecognitionResult(VoiceRecognitionResult result, string backendAnswer = null, bool backendQuestion = false, bool suppressQuestionRoute = false)
        {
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
                if (result.commandType == VoiceCommandType.AskQuestion && backendQuestion)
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
                ServiceLocator.Get<AIQuestionAnswering>()?.AskQuestion(result.text);
            }

            StartCoroutine(ClearStatusAfterDelay(3f));
        }

        private void PresentBackendAnswer(string answer)
        {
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

            return VoiceCommandType.AskQuestion;
        }

                private void ExecuteVoiceCommand(VoiceCommandType command, string rawText)
        {
            switch (command)
            {
                case VoiceCommandType.ConfirmDanger:
                    if (ServiceLocator.Get<DangerWarningController>() != null)
                    {
                        ServiceLocator.Get<DangerWarningController>().ConfirmProceed();
                    }
                    SpeakConfirmation("已确认，正在模拟危险后果");
                    break;

                case VoiceCommandType.CancelDanger:
                    if (ServiceLocator.Get<DangerWarningController>() != null)
                    {
                        ServiceLocator.Get<DangerWarningController>().CancelOperation();
                    }
                    SpeakConfirmation("好的，已取消危险操作");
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
                    Time.timeScale = 1f;
                    if (statusDisplay != null) statusDisplay.text = "实验继续";
                    SpeakConfirmation("实验继续");
                    break;

                case VoiceCommandType.AskQuestion:
                {
                    var qa = ServiceLocator.Get<AIQuestionAnswering>();
                    if (qa != null && !string.IsNullOrEmpty(rawText))
                    {
                        if (qa.textInputField != null) qa.textInputField.text = rawText;
                        qa.AskQuestion(rawText);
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

            if (isRecording && Time.time - recordingStartTime > recordingMaxLength)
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
