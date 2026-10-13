using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using TMPro;
using ChemistryLab.AI;
using ChemistryLab.Core;
using ChemistryLab.Interaction;

namespace ChemistryLab
{
    /// <summary>
    /// 实验监控器——记录操作、管理评分、触发危险警告
    /// </summary>
    public class ExperimentMonitor : MonoBehaviour
    {
        [Header("Backend Config")]
        [SerializeField] private AppConfig config;
        [SerializeField] private bool enableDebugLogs;
        public string uploadEndpoint { get => _upEndpoint ?? config?.UploadOperationUrl ?? "http://localhost:8080/api/v1/vr/uploadOperation"; set => _upEndpoint = value; } private string _upEndpoint;
        public string scoreEndpoint { get => _scEndpoint ?? config?.SubmitScoreUrl ?? "http://localhost:8080/api/v1/vr/submitScore"; set => _scEndpoint = value; } private string _scEndpoint;
        public string studentId { get => _sid ?? config?.studentId ?? "student_01"; set => _sid = value; } private string _sid;
        public string experimentId { get => _eid ?? config?.experimentId ?? "exp_chemistry_01"; set => _eid = value; } private string _eid;

        [Header("Warning UI/Audio")]
        public AudioSource warningAudioSource;
        public AudioClip warningClip;
        public AudioClip infoClip;
        public AudioClip successClip;
        public GameObject visualWarningUI;
        public TMP_Text warningText;
        public GameObject dangerVisualizationUI;
        public bool isFlexibleControl = true;

        [Header("Info Panel")]
        public GameObject infoPanel;
        public TMP_Text infoTitleText;
        public TMP_Text infoMessageText;
        public TMP_Text infoEquationText;

        [Header("Progress")]
        public GameObject progressPanel;
        public TMP_Text stepTitleText;
        public TMP_Text stepDescText;
        public TMP_Text scoreText;
        public UnityEngine.UI.Slider progressSlider;

        [Header("Score")]
        public float totalScore = 100f;
        public float currentScore;
        public float dangerPenalty = 10f;

        [Header("Danger Debounce")]
        [Tooltip("Suppresses repeated detector frames for the same risk before they can duplicate warnings or score penalties.")]
        [Min(0f)] public float repeatedDangerCooldown = 2.5f;

        private List<OperationRecord> _operationHistory = new();
        private readonly List<ExperimentStepData> _experimentSteps = new();
        private int _currentStepIndex;
        private int _dangerEventCount;
        private string _lastDangerSignature;
        private float _lastDangerTime = float.NegativeInfinity;
        public int DangerEventCount => _dangerEventCount;
        public void ResetDangerCount()
        {
            _dangerEventCount = 0;
            _lastDangerSignature = null;
            _lastDangerTime = float.NegativeInfinity;
        }
        private Coroutine _hideInfoCoroutine;
        private Coroutine _hideWarningCoroutine;

        void Awake()
        {
            ServiceLocator.Register(this);
            if (config == null) config = AppConfig.Load();
        }

        void Start()
        {
            InitializeSteps();
            UpdateProgressUI();
        }

        void OnDestroy() => ServiceLocator.Unregister<ExperimentMonitor>();

        private void InitializeSteps()
        {
            _experimentSteps.Clear();
            _experimentSteps.AddRange(new ExperimentStepData[]
            {
                new() { stepIndex = 0, title = "检查实验器材", description = "确认实验台上器材齐全", requiredAction = "inspect", scoreWeight = 5f },
                new() { stepIndex = 1, title = "取用蒸馏水", description = "量取50ml蒸馏水倒入烧杯", requiredAction = "pour", requiredLiquidA = LiquidType.Water, scoreWeight = 10f },
                new() { stepIndex = 2, title = "稀释浓硫酸", description = "将浓硫酸沿烧杯壁缓慢倒入水中并搅拌", requiredAction = "pour", requiredLiquidA = LiquidType.ConcentratedSulfuricAcid, requiredLiquidB = LiquidType.Water, scoreWeight = 20f },
                new() { stepIndex = 3, title = "搅拌散热", description = "用玻璃棒轻轻搅拌使热量均匀散开", requiredAction = "stir", scoreWeight = 10f },
                new() { stepIndex = 4, title = "加入氢氧化钠溶液", description = "向稀硫酸中逐滴加入NaOH溶液", requiredAction = "pour", requiredLiquidA = LiquidType.SodiumHydroxide, requiredLiquidB = LiquidType.DiluteSulfuricAcid, scoreWeight = 20f },
                new() { stepIndex = 5, title = "观察记录", description = "记录实验现象和数据", requiredAction = "inspect", scoreWeight = 10f }
            });
        }

        public void CheckPouringAction(LiquidContainer source, LiquidContainer target, float speed)
        {
            CheckPouringAction(source != null ? source.type : LiquidType.None, target, speed);
        }

        public void CheckPouringAction(LiquidType sourceType, LiquidContainer target, float speed)
        {
            CheckPouringAction(sourceType, target != null ? target.type : LiquidType.None, target, speed);
        }

        public void CheckPouringAction(LiquidType sourceType, LiquidType targetType, LiquidContainer target, float speed)
        {
            if (!isFlexibleControl) return;
            RecordOperation("pour", $"Pour {LiquidContainer.GetLiquidName(sourceType)} into {LiquidContainer.GetLiquidName(targetType)}", speed * 2f, false, LiquidContainer.GetLiquidName(sourceType), LiquidContainer.GetLiquidName(targetType), target != null ? target.temperature : 0f, target != null ? target.volume : 0f);

            var fc = ServiceLocator.Get<ExperimentFlowController>();
            if (fc != null)
            {
                var step = fc.GetCurrentStepData();
                if (step != null && step.expectedVolumeMl > 0f && target != null)
                {
                    // 量取类步骤：真实读数达标（如 50±5mL）才完成，未达标继续倒
                    float tolerance = step.volumeToleranceMl > 0f ? step.volumeToleranceMl : step.expectedVolumeMl * 0.1f;
                    bool measured = MeasurementJudge.CheckMeasuredAmount(target, step.expectedVolumeMl, tolerance);
                    // Authored scenes may start with a pre-filled receiving
                    // beaker rather than an empty measuring vessel. In that
                    // case the first real pour is the actionable operation;
                    // do not make the step impossible because the baseline
                    // volume is already above the nominal target.
                    if (!measured && target.volume <= step.expectedVolumeMl + tolerance)
                        return;
                }
                fc.CheckAction("pour", sourceType, targetType);
            }
        }

        /// <summary>
        /// Records the second half of a dangerous demonstration after the
        /// learner has explicitly confirmed the risk. The operation is still
        /// visible to the teacher, but it must not open a second confirmation
        /// dialog or deduct the score twice.
        /// </summary>
        public void RecordAcknowledgedDangerOperation(LiquidType sourceType, LiquidType targetType, LiquidContainer target, float speed)
        {
            if (!isFlexibleControl) return;
            RecordOperation("pour_danger_confirmed",
                $"已确认危险体验：{LiquidContainer.GetLiquidName(sourceType)} -> {LiquidContainer.GetLiquidName(targetType)}",
                -Mathf.Abs(speed), true,
                LiquidContainer.GetLiquidName(sourceType),
                LiquidContainer.GetLiquidName(targetType),
                target != null ? target.temperature : 0f,
                target != null ? target.volume : 0f,
                true);
            // The confirmed virtual consequence is still the learner's real
            // completion of the current pour step. Advance only here, after
            // the safety protocol has accepted the operation.
            ServiceLocator.Get<ExperimentFlowController>()?.CheckAction("pour", sourceType, targetType);
        }

        public void CheckStirAction(LiquidContainer container, float speed)
        {
            if (!isFlexibleControl) return;
            RecordOperation("stir", $"搅拌 {LiquidContainer.GetLiquidName(container.type)}", speed, false);

            var fc = ServiceLocator.Get<ExperimentFlowController>();
            fc?.CheckAction("stir", null, container != null ? container.type : LiquidType.None);
        }

        public void RecordOperation(string operation, string detail, float score, bool isDangerous, string liquidA = null, string liquidB = null, float temperature = 0f, float volume = 0f, bool suppressDangerResponse = false)
        {
            _operationHistory.Add(new OperationRecord
            {
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                operation = operation,
                detail = detail,
                score = score,
                isDangerous = isDangerous
            });

            StartCoroutine(UploadOperationCoroutine(operation, isDangerous, detail, liquidA, liquidB, temperature, volume, suppressDangerResponse));
        }

        public void TriggerDanger(string message, Vector3 position, bool isCritical)
        {
            var dangerController = ServiceLocator.Get<DangerWarningController>();
            if (IsDangerConfirmationActive(dangerController)) return;

            string signature = (isCritical ? "critical:" : "warning:") + (message ?? string.Empty).Trim();
            if (signature == _lastDangerSignature &&
                Time.unscaledTime - _lastDangerTime < repeatedDangerCooldown)
                return;

            _lastDangerSignature = signature;
            _lastDangerTime = Time.unscaledTime;
            _dangerEventCount++;
            if (dangerController != null)
            {
                DangerLevel level = isCritical ? DangerLevel.Critical : DangerLevel.Warning;
                dangerController.TriggerDangerWarning(level, message, position, dangerType: "chemical_reaction");

                if (isCritical)
                {
                    ApplyDangerPenalty();
                    UpdateProgressUI();
                }
                return;
            }

            if (warningAudioSource != null && warningClip != null)
                warningAudioSource.PlayOneShot(warningClip);

            if (visualWarningUI != null)
            {
                visualWarningUI.SetActive(true);
                if (warningText != null) warningText.text = message;
            }

            if (isCritical)
            {
                ApplyDangerPenalty();
                if (dangerVisualizationUI != null)
                {
                    dangerVisualizationUI.SetActive(true);
                    StartCoroutine(HideDangerAfterDelay(5f));
                }
            }

            if (_hideWarningCoroutine != null) StopCoroutine(_hideWarningCoroutine);
            _hideWarningCoroutine = StartCoroutine(HideWarningAfterDelay(isCritical ? 8f : 4f));

            UpdateProgressUI();
        }

        private static bool IsDangerConfirmationActive(DangerWarningController controller)
        {
            if (controller == null) return false;

            DangerResponseState state = controller.GetCurrentState();
            return state == DangerResponseState.AwaitingConfirmation ||
                   state == DangerResponseState.ConfirmedProceed ||
                   state == DangerResponseState.DangerPlaying;
        }

        private void ApplyDangerPenalty()
        {
            var flow = ServiceLocator.Get<ExperimentFlowController>();
            if (flow == null) return;
            flow.TotalScore = Mathf.Max(0, flow.TotalScore - dangerPenalty);
            currentScore = flow.TotalScore;
        }

        public void TriggerInfo(string message, Vector3 position, string equation)
        {
            if (infoPanel != null)
            {
                infoPanel.SetActive(true);
                if (infoTitleText != null) infoTitleText.text = "实验信息";
                if (infoMessageText != null) infoMessageText.text = message;
                if (infoEquationText != null) infoEquationText.text = equation;
            }
            if (_hideInfoCoroutine != null) StopCoroutine(_hideInfoCoroutine);
            _hideInfoCoroutine = StartCoroutine(HideInfoAfterDelay(6f));
        }

        public void ResumeExperiment()
        {
            Time.timeScale = 1f;
            if (dangerVisualizationUI != null) dangerVisualizationUI.SetActive(false);
            if (visualWarningUI != null) visualWarningUI.SetActive(false);
        }

        private void UpdateProgressUI()
        {
            var fc = ServiceLocator.Get<ExperimentFlowController>();
            if (fc == null) return;

            var step = fc.GetCurrentStepData();
            if (step != null)
            {
                if (stepTitleText != null) stepTitleText.text = $"步骤 {fc.CurrentStepIndex + 1}/{fc.ActiveSteps.Count}: {step.title}";
                if (stepDescText != null) stepDescText.text = step.description;
            }
            if (fc != null)
            {
                currentScore = fc.TotalScore;
                totalScore = fc.MaxScore;
            }
            if (scoreText != null) scoreText.text = $"得分: {currentScore:F0}/{totalScore:F0}";
            if (progressSlider != null && fc.ActiveSteps?.Count > 0)
                progressSlider.value = fc.GetProgress();
        }

        [Serializable]
        private class OperationUploadResponse
        {
            public string status;
            public string feedback;
            public int dangerLevel;
            public string dangerType;
            public float scoreChange;
            public bool requiresConfirmation;
            public int logId;
        }


        private IEnumerator UploadOperationCoroutine(string operation, bool isDanger, string detail, string liquidA, string liquidB, float temperature, float volume, bool suppressDangerResponse)
        {
            var cfg = config ?? AppConfig.Load();
            string operationText = string.IsNullOrWhiteSpace(detail) ? operation : detail;
            var flow = ServiceLocator.Get<ExperimentFlowController>();
            var payload = new OperationUploadPayload
            {
                studentId = cfg.studentId,
                experimentId = flow?.CurrentExperiment?.id ?? cfg.experimentId,
                runId = flow?.CurrentTelemetryRunId ?? string.Empty,
                operation = operationText,
                operationType = operation,
                liquidA = liquidA ?? "",
                liquidB = liquidB ?? "",
                temperature = temperature,
                volume = volume
            };
            string json = JsonUtility.ToJson(payload);
            using var www = new UnityWebRequest(cfg.UploadOperationUrl, "POST");
            byte[] body = System.Text.Encoding.UTF8.GetBytes(json);
            www.uploadHandler = new UploadHandlerRaw(body);
            www.downloadHandler = new DownloadHandlerBuffer();
            www.SetRequestHeader("Content-Type", "application/json");
            www.timeout = (int)cfg.webRequestTimeout;
            yield return www.SendWebRequest();
            if (www.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    OperationUploadResponse response = JsonUtility.FromJson<OperationUploadResponse>(ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text));
                    if (!suppressDangerResponse && response != null && !string.IsNullOrEmpty(response.status) && response.status.Equals("DANGER", StringComparison.OrdinalIgnoreCase))
                    {
                        TriggerDanger(string.IsNullOrWhiteSpace(response.feedback) ? "后台AI检测到危险操作" : response.feedback, Vector3.zero, response.dangerLevel >= 3);
                    }
                }
                catch
                {
                    // Response parsing is best-effort only; local monitoring remains the source of truth.
                }
            }

            // Backend logging is intentionally quiet here: local monitoring remains
            // available when the optional service is offline.
            if (www.result != UnityWebRequest.Result.Success && www.responseCode != 400 && enableDebugLogs)
                Debug.LogWarning("Backend unavailable: " + www.error);
        }

        private IEnumerator HideInfoAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (infoPanel != null) infoPanel.SetActive(false);
        }

        private IEnumerator HideWarningAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (visualWarningUI != null) visualWarningUI.SetActive(false);
        }

        private IEnumerator HideDangerAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (dangerVisualizationUI != null) dangerVisualizationUI.SetActive(false);
        }

        public List<OperationRecord> GetOperationHistory() => new(_operationHistory);
        public float GetProgress()
        {
            return ServiceLocator.Get<ExperimentFlowController>()?.GetProgress() ?? 0f;
        }
        public ExperimentStepData GetCurrentStep() => ServiceLocator.Get<ExperimentFlowController>()?.GetCurrentStepData();
    }
}
