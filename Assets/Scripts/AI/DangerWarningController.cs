using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using TMPro;
using UnityEngine.UI;
using ChemistryLab.Core;

namespace ChemistryLab.AI
{
    public enum DangerResponseState
    {
        NoDanger, WarningShown, AwaitingConfirmation,
        ConfirmedProceed, ConfirmedCancel, DangerPlaying, DangerCompleted
    }

    public class DangerWarningController : MonoBehaviour
    {
        [Header("Warning UI")]
        public GameObject hintPanel;
        public GameObject warningPanel;
        public GameObject criticalPanel;
        public TMP_Text hintTitleText, hintMessageText;
        public Image hintIcon;
        public TMP_Text warningTitleText, warningMessageText, warningEquationText;
        public Image warningIcon;
        public Button warningProceedButton, warningCancelButton;
        public TMP_Text criticalTitleText, criticalMessageText, criticalEquationText, criticalConsequenceText, proceedWarningText;
        public Image criticalIcon;
        public Button criticalProceedButton, criticalCancelButton;
        public GameObject dangerExperienceOverlay;
        public TMP_Text dangerExperienceText;

        [Header("Audio")]
        public AudioSource audioSource;
        public AudioClip hintSound, warningSound, criticalSound, dangerExperienceSound;

        [Header("Backend")]
        [SerializeField] private AppConfig config;

        [Header("Settings")]
        public bool allowStudentChoice = true;
        public bool requireDoubleConfirmForCritical = true;
        public float hintDisplayDuration = 4f;
        public float warningPulseSpeed = 2f;
        public float criticalFlashSpeed = 4f;
        public float doubleConfirmTimeout = 5f;
        public float dangerExperienceDuration = 8f;

        [Header("Presentation")]
        [Range(0.25f, 0.9f)]
        [Tooltip("Opacity of the consequence card so the simulated steam and shockwave remain visible in the VR mirror.")]
        public float dangerExperienceOpacity = 0.62f;
        [Tooltip("Creates lightweight tones at runtime when the scene has no imported audio clips.")]
        public bool synthesizeMissingAudio = true;

        private DangerResponseState _state = DangerResponseState.NoDanger;
        private DangerWarningEvent _currentEvent;
        private Coroutine _hideHintCoroutine, _warningPulseCoroutine, _criticalFlashCoroutine, _dangerExperienceCoroutine, _resetDoubleConfirmCoroutine;
        private bool _doubleConfirmFirstPress;
        private readonly List<AudioClip> _runtimeAudioClips = new();
        private GameObject _uiRoot;
        private GameObject _pageBeforeSafety;

        private void CacheUiRoot()
        {
            if (_uiRoot != null) return;
            var ui = GameObject.Find("VR_LabUI");
            _uiRoot = ui != null ? ui : gameObject;
        }

        private void EnterSafetyPage()
        {
            CacheUiRoot();
            string[] normalPages = { "SelectionPanel", "GuidancePanel", "CompletePanel", "QAPanel", "VoicePanel" };
            foreach (string pageName in normalPages)
            {
                Transform page = _uiRoot.transform.Find(pageName);
                if (page == null) continue;
                if (page.gameObject.activeInHierarchy && _pageBeforeSafety == null)
                    _pageBeforeSafety = page.gameObject;
                page.gameObject.SetActive(false);
            }
        }

        private void ExitSafetyPage()
        {
            if (_pageBeforeSafety != null)
            {
                _pageBeforeSafety.SetActive(true);
                _pageBeforeSafety = null;
            }
        }

        public event Action<DangerWarningEvent> OnDangerWarning;
        public event Action<DangerWarningEvent> OnStudentProceeded;
        public event Action<DangerWarningEvent> OnStudentCancelled;
        public event Action<DangerWarningEvent> OnDangerExperienceComplete;

        void Awake()
        {
            ServiceLocator.Register(this);
            AutoBindWarningUi();
            SetupButtons();
            HideAll();
            ConfigureDangerExperienceOverlay();
            EnsureAudioFallbacks();
            if (config == null) config = AppConfig.Load();
            OnStudentProceeded += e => SendDangerChoice(e, true);
            OnStudentCancelled += e => SendDangerChoice(e, false);
        }
        void OnDestroy()
        {
            StopAllCoroutines();
            ServiceLocator.Unregister<DangerWarningController>();
        }

        private Transform FindGlobal(string leaf)
        {
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Transform>(true))
                if (c != null && c.name == leaf) return c;
            return null;
        }

        private Transform FindWithin(Transform panel, string leaf)
        {
            if (panel == null) return null;
            var direct = panel.Find(leaf);
            if (direct != null) return direct;
            foreach (var c in panel.GetComponentsInChildren<Transform>(true))
                if (c != null && c.name == leaf) return c;
            return null;
        }

        // 先定位 Panel，再在其自身子树内查找子对象，避免误绑场景中游离的同名垃圾对象。
        private Transform Bind(string panelName, string childName)
        {
            var panel = FindGlobal(panelName);
            if (panel == null) return null;
            return string.IsNullOrEmpty(childName) ? panel : FindWithin(panel, childName);
        }

        private void AutoBindWarningUi()
        {
            if (hintPanel == null) hintPanel = Bind("HintPanel", null)?.gameObject;
            if (warningPanel == null) warningPanel = Bind("WarningPanel", null)?.gameObject;
            if (criticalPanel == null) criticalPanel = Bind("CriticalPanel", null)?.gameObject;
            if (dangerExperienceOverlay == null) dangerExperienceOverlay = Bind("DangerExperienceOverlay", null)?.gameObject;
            if (hintTitleText == null) hintTitleText = Bind("HintPanel", "HintTitle")?.GetComponent<TMP_Text>();
            if (hintMessageText == null) hintMessageText = Bind("HintPanel", "HintMessage")?.GetComponent<TMP_Text>();
            if (hintIcon == null) hintIcon = Bind("HintPanel", "HintIcon")?.GetComponent<Image>();
            if (warningTitleText == null) warningTitleText = Bind("WarningPanel", "WarningTitle")?.GetComponent<TMP_Text>();
            if (warningMessageText == null) warningMessageText = Bind("WarningPanel", "WarningMessage")?.GetComponent<TMP_Text>();
            if (warningEquationText == null) warningEquationText = Bind("WarningPanel", "WarningEquation")?.GetComponent<TMP_Text>();
            if (warningIcon == null) warningIcon = Bind("WarningPanel", "WarningIcon")?.GetComponent<Image>();
            if (warningProceedButton == null) warningProceedButton = Bind("WarningPanel", "WarningProceed")?.GetComponent<Button>();
            if (warningCancelButton == null) warningCancelButton = Bind("WarningPanel", "WarningCancel")?.GetComponent<Button>();
            criticalTitleText ??= Bind("CriticalPanel", "CriticalTitle")?.GetComponent<TMP_Text>();
            criticalMessageText ??= Bind("CriticalPanel", "CriticalMessage")?.GetComponent<TMP_Text>();
            criticalEquationText ??= Bind("CriticalPanel", "CriticalEquation")?.GetComponent<TMP_Text>();
            criticalConsequenceText ??= Bind("CriticalPanel", "CriticalConsequence")?.GetComponent<TMP_Text>();
            proceedWarningText ??= Bind("CriticalPanel", "ProceedWarning")?.GetComponent<TMP_Text>();
            criticalIcon ??= Bind("CriticalPanel", "CriticalIcon")?.GetComponent<Image>();
            criticalProceedButton ??= Bind("CriticalPanel", "CriticalProceed")?.GetComponent<Button>();
            criticalCancelButton ??= Bind("CriticalPanel", "CriticalCancel")?.GetComponent<Button>();
            dangerExperienceText ??= Bind("DangerExperienceOverlay", "DangerExperienceText")?.GetComponent<TMP_Text>();
            ChemistryLab.UI.TMPFontSafety.ApplyToAllText();
        }

        private void SetupButtons()
        {
            warningProceedButton?.onClick.AddListener(OnProceed);
            warningCancelButton?.onClick.AddListener(OnCancel);
            criticalProceedButton?.onClick.AddListener(OnCriticalProceed);
            criticalCancelButton?.onClick.AddListener(OnCancel);
        }

        public void TriggerDangerWarning(DangerLevel level, string message, Vector3 pos, string equation = "", string dangerType = "")
        {
            // A confirmation is a modal safety boundary. Replacing it with a
            // later detector event can make the user's choice apply to the
            // wrong operation, so keep the first event until it is resolved.
            if (_state == DangerResponseState.AwaitingConfirmation ||
                _state == DangerResponseState.ConfirmedProceed ||
                _state == DangerResponseState.DangerPlaying)
                return;

            AutoBindWarningUi();
            if ((level == DangerLevel.Critical && criticalPanel == null) ||
                (level == DangerLevel.Warning && warningPanel == null) ||
                (level == DangerLevel.Hint && hintPanel == null))
            {
                Debug.LogWarning("危险提示 UI 尚未就绪，保留当前实验页面并跳过弹窗。", this);
                return;
            }
            StopTransientCoroutines();
            ResetConfirmationUI();
            EnterSafetyPage();
            _currentEvent = new DangerWarningEvent { level = level, message = message, chemicalEquation = equation, dangerPosition = pos, dangerType = dangerType, timestamp = Time.time };
            OnDangerWarning?.Invoke(_currentEvent);
            SendDangerInterception(_currentEvent);

            switch (level)
            {
                case DangerLevel.Hint: ShowHint(message); break;
                case DangerLevel.Warning: ShowWarning(message, equation); break;
                case DangerLevel.Critical: ShowCritical(message, equation); break;
            }

            // 任务 5.4：三级警告音（Hint→WarningL1 / Warning→WarningL2 / Critical→WarningL3），
            // 走 AudioManager 统一音量设置；无音频资源时安全降级。
            var audioManager = ServiceLocator.Get<ChemistryLab.Audio.AudioManager>();
            if (audioManager != null)
            {
                switch (level)
                {
                    case DangerLevel.Hint: audioManager.PlayOneShotAtListener(ChemistryLab.Audio.Sfx.WarningL1, 0.5f); break;
                    case DangerLevel.Warning: audioManager.PlayOneShotAtListener(ChemistryLab.Audio.Sfx.WarningL2, 0.8f); break;
                    case DangerLevel.Critical: audioManager.PlayOneShotAtListener(ChemistryLab.Audio.Sfx.WarningL3, 1f); break;
                }
            }
        }

        private void ShowHint(string msg)
        {
            _state = DangerResponseState.WarningShown;
            if (hintPanel) hintPanel.SetActive(true);
            if (hintMessageText) hintMessageText.text = msg;
            PlaySound(hintSound);
            ServiceLocator.Get<ChemistryLab.Interaction.VRHapticsManager>()?.SendLevelHaptic(1);
            _hideHintCoroutine = StartCoroutine(HideHintDelay());
        }

        private void ShowWarning(string msg, string eq)
        {
            _state = DangerResponseState.AwaitingConfirmation;
            if (warningPanel) warningPanel.SetActive(true);
            if (warningMessageText) warningMessageText.text = msg;
            if (warningEquationText) warningEquationText.text = eq;
            PlaySound(warningSound);
            ServiceLocator.Get<ChemistryLab.Interaction.VRHapticsManager>()?.SendLevelHaptic(2);
            _warningPulseCoroutine = StartCoroutine(Pulse(warningIcon, Color.yellow, warningPulseSpeed));
        }

        private void ShowCritical(string msg, string eq)
        {
            _state = DangerResponseState.AwaitingConfirmation;
            if (criticalPanel) criticalPanel.SetActive(true);
            if (criticalMessageText) criticalMessageText.text = msg;
            if (criticalEquationText) criticalEquationText.text = eq;
            PlaySound(criticalSound);
            ChemistryLab.Interaction.VRHapticsManager haptics = ServiceLocator.Get<ChemistryLab.Interaction.VRHapticsManager>();
            haptics?.SendLevelHaptic(3);
            _criticalFlashCoroutine = StartCoroutine(Flash(criticalIcon, Color.red, criticalFlashSpeed));
        }

        public void ConfirmProceed()
        {
            // Keep all entry points on the same safety protocol. Critical
            // operations always require the configured double confirmation.
            if (_currentEvent != null && _currentEvent.level == DangerLevel.Critical)
                OnCriticalProceed();
            else
                OnProceed();
        }
        private void OnProceed()
        {
            if (_state != DangerResponseState.AwaitingConfirmation || _currentEvent == null) return;
            DangerWarningEvent acceptedEvent = _currentEvent;
            acceptedEvent.studentConfirmedProceed = true;
            HideAll();
            _state = DangerResponseState.DangerPlaying;
            OnStudentProceeded?.Invoke(acceptedEvent);
            if (dangerExperienceOverlay) dangerExperienceOverlay.SetActive(true);
            ConfigureDangerExperienceOverlay();
            PlaySound(dangerExperienceSound);
            ServiceLocator.Get<ChemistryLab.Interaction.VRHapticsManager>()?.SendDangerHaptic();
            _dangerExperienceCoroutine = StartCoroutine(EndDanger(acceptedEvent));
        }

        private void OnCriticalProceed()
        {
            if (_state != DangerResponseState.AwaitingConfirmation || _currentEvent == null) return;
            if (!allowStudentChoice)
            {
                OnCancel();
                return;
            }
            if (requireDoubleConfirmForCritical)
            {
                if (!_doubleConfirmFirstPress)
                {
                    _doubleConfirmFirstPress = true;
                    if (proceedWarningText) proceedWarningText.text = "再次确认：你真的要执行这个危险操作吗？";
                    if (criticalProceedButton) criticalProceedButton.GetComponentInChildren<TMP_Text>().text = "再次确认执行";
                    if (_resetDoubleConfirmCoroutine != null) StopCoroutine(_resetDoubleConfirmCoroutine);
                    _resetDoubleConfirmCoroutine = StartCoroutine(ResetDoubleConfirm());
                    return;
                }
            }
            OnProceed();
        }

        private void OnCancel()
        {
            if (_state != DangerResponseState.AwaitingConfirmation || _currentEvent == null) return;
            DangerWarningEvent cancelledEvent = _currentEvent;
            cancelledEvent.studentCancelled = true;
            _state = DangerResponseState.ConfirmedCancel;
            OnStudentCancelled?.Invoke(cancelledEvent);
            HideAll();
            ExitSafetyPage();
        }

        public void CancelOperation() => OnCancel();

        private IEnumerator HideHintDelay()
        {
            yield return new WaitForSecondsRealtime(hintDisplayDuration);
            if (_state == DangerResponseState.WarningShown)
            {
                if (hintPanel) hintPanel.SetActive(false);
                _state = DangerResponseState.NoDanger;
            }
            _hideHintCoroutine = null;
        }
        private IEnumerator Pulse(Image icon, Color c, float speed) { while (icon && icon.gameObject.activeSelf) { float t = (Mathf.Sin(Time.unscaledTime * speed) + 1f) / 2f; c.a = Mathf.Lerp(0.4f, 1f, t); icon.color = c; yield return null; } }
        private IEnumerator Flash(Image icon, Color c, float speed) { while (icon && icon.gameObject.activeSelf) { float t = (Mathf.Sin(Time.unscaledTime * speed) + 1f) / 2f; c.a = Mathf.Lerp(0.3f, 1f, t); icon.color = c; yield return null; } }
        private IEnumerator ResetDoubleConfirm()
        {
            yield return new WaitForSecondsRealtime(doubleConfirmTimeout);
            if (_state == DangerResponseState.AwaitingConfirmation)
            {
                _doubleConfirmFirstPress = false;
                if (proceedWarningText) proceedWarningText.text = string.Empty;
                if (criticalProceedButton) criticalProceedButton.GetComponentInChildren<TMP_Text>().text = "我已了解风险，继续体验";
            }
            _resetDoubleConfirmCoroutine = null;
        }
        private IEnumerator EndDanger(DangerWarningEvent experienceEvent)
        {
            float duration = Mathf.Max(0.8f, dangerExperienceDuration);
            float elapsed = 0f;

            // A short, staged caption makes the consequence legible in a
            // recording even when particle effects are small in the headset
            // mirror. It also explicitly labels the event as simulated.
            while (elapsed < duration)
            {
                if (dangerExperienceText != null)
                {
                    string caption;
                    if (elapsed < duration * 0.24f)
                        caption = "危险后果模拟中\n放热峰值上升 · AI 记录中";
                    else if (elapsed < duration * 0.56f)
                        caption = "危险后果模拟中\n蒸汽与飞溅路径已可视化";
                    else if (elapsed < duration * 0.82f)
                        caption = "危险后果模拟中\n冲击波扩散 · 不接触真实试剂";
                    else
                        caption = "模拟完成\n本次选择已写入学习记录";
                    dangerExperienceText.text = caption;
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (dangerExperienceOverlay) dangerExperienceOverlay.SetActive(false);
            _state = DangerResponseState.DangerCompleted;
            ExitSafetyPage();
            _dangerExperienceCoroutine = null;
            OnDangerExperienceComplete?.Invoke(experienceEvent);
        }

        [Serializable]
        private class DangerReportPayload
        {
            public string studentId;
            public string experimentId;
            public string runId;
            public int dangerLevel;
            public string dangerType;
            public string message;
            public bool studentProceeded;
        }

        private void SendDangerChoice(DangerWarningEvent dangerEvent, bool proceeded)
        {
            if (config == null || dangerEvent == null) return;

            var flow = ServiceLocator.Get<ExperimentFlowController>();
            string activeExperimentId = flow?.CurrentExperiment?.id;

            var payload = new DangerReportPayload
            {
                studentId = config.studentId,
                experimentId = string.IsNullOrEmpty(activeExperimentId) ? config.experimentId : activeExperimentId,
                runId = flow?.CurrentTelemetryRunId ?? string.Empty,
                dangerLevel = (int)dangerEvent.level,
                dangerType = dangerEvent.dangerType,
                message = dangerEvent.message,
                studentProceeded = proceeded
            };
            StartCoroutine(PostDangerChoice(payload));
        }

        // Record the AI boundary when it is raised, before the learner makes a
        // choice.  The decision report below remains a separate event, which
        // makes the teacher timeline prove "intercept -> choice" rather than
        // fabricating that sequence from a single final record.
        private void SendDangerInterception(DangerWarningEvent dangerEvent)
        {
            if (config == null || dangerEvent == null || dangerEvent.level == DangerLevel.None) return;

            var flow = ServiceLocator.Get<ExperimentFlowController>();
            string activeExperimentId = flow?.CurrentExperiment?.id;
            var payload = new DangerReportPayload
            {
                studentId = config.studentId,
                experimentId = string.IsNullOrEmpty(activeExperimentId) ? config.experimentId : activeExperimentId,
                runId = flow?.CurrentTelemetryRunId ?? string.Empty,
                dangerLevel = (int)dangerEvent.level,
                dangerType = dangerEvent.dangerType,
                message = dangerEvent.message,
                studentProceeded = false
            };
            StartCoroutine(PostDangerInterception(payload));
        }

        private IEnumerator PostDangerInterception(DangerReportPayload payload)
        {
            string json = JsonUtility.ToJson(payload);
            using (var www = new UnityWebRequest(config.DangerInterceptUrl, "POST"))
            {
                byte[] body = System.Text.Encoding.UTF8.GetBytes(json);
                www.uploadHandler = new UploadHandlerRaw(body);
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                www.timeout = Mathf.RoundToInt(Mathf.Max(1f, config.webRequestTimeout));
                yield return www.SendWebRequest();
                if (www.result != UnityWebRequest.Result.Success)
                    Debug.LogWarning("Failed to report AI danger interception: " + www.error);
            }
        }

        private IEnumerator PostDangerChoice(DangerReportPayload payload)
        {
            string json = JsonUtility.ToJson(payload);
            using (var www = new UnityWebRequest(config.DangerReportUrl, "POST"))
            {
                byte[] body = System.Text.Encoding.UTF8.GetBytes(json);
                www.uploadHandler = new UploadHandlerRaw(body);
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                www.timeout = 5;
                yield return www.SendWebRequest();
            }
        }

        private void HideAll()
        {
            if (hintPanel) hintPanel.SetActive(false);
            if (warningPanel) warningPanel.SetActive(false);
            if (criticalPanel) criticalPanel.SetActive(false);
            if (dangerExperienceOverlay) dangerExperienceOverlay.SetActive(false);
            StopTransientCoroutines();
            ResetConfirmationUI();
        }

        private void StopTransientCoroutines()
        {
            if (_hideHintCoroutine != null) { StopCoroutine(_hideHintCoroutine); _hideHintCoroutine = null; }
            if (_warningPulseCoroutine != null) { StopCoroutine(_warningPulseCoroutine); _warningPulseCoroutine = null; }
            if (_criticalFlashCoroutine != null) { StopCoroutine(_criticalFlashCoroutine); _criticalFlashCoroutine = null; }
            if (_resetDoubleConfirmCoroutine != null) { StopCoroutine(_resetDoubleConfirmCoroutine); _resetDoubleConfirmCoroutine = null; }
            if (_dangerExperienceCoroutine != null) { StopCoroutine(_dangerExperienceCoroutine); _dangerExperienceCoroutine = null; }
        }

        private void ResetConfirmationUI()
        {
            _doubleConfirmFirstPress = false;
            if (proceedWarningText != null) proceedWarningText.text = string.Empty;
            if (criticalProceedButton != null)
            {
                TMP_Text buttonText = criticalProceedButton.GetComponentInChildren<TMP_Text>();
                if (buttonText != null) buttonText.text = "我已了解风险，继续体验";
            }
        }

        /// <summary>
        /// Clears every modal and consequence coroutine so a stopped showcase
        /// cannot leak its old decision into the next recording.
        /// </summary>
        public void ResetForReplay()
        {
            StopTransientCoroutines();
            HideAll();
            _currentEvent = null;
            _state = DangerResponseState.NoDanger;
        }

        private void ConfigureDangerExperienceOverlay()
        {
            if (dangerExperienceOverlay == null) return;
            Image background = dangerExperienceOverlay.GetComponent<Image>();
            if (background != null)
            {
                Color color = background.color;
                color.a = Mathf.Clamp(dangerExperienceOpacity, 0.25f, 0.9f);
                background.color = color;
                background.raycastTarget = false;
            }

            TMP_Text[] labels = dangerExperienceOverlay.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i] != null) labels[i].raycastTarget = false;
            }
        }

        private void EnsureAudioFallbacks()
        {
            if (!synthesizeMissingAudio) return;
            if (audioSource == null)
            {
                GameObject audioObject = new GameObject("ChemVR Danger Audio");
                audioObject.transform.SetParent(transform, false);
                audioSource = audioObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 0f;
                audioSource.volume = 0.75f;
            }

            if (hintSound == null) hintSound = CreateTone("ChemVR Hint", 660f, 0.12f, 0.18f);
            if (warningSound == null) warningSound = CreateTone("ChemVR Warning", 520f, 0.22f, 0.25f);
            if (criticalSound == null) criticalSound = CreateTone("ChemVR Critical", 180f, 0.55f, 0.42f);
            if (dangerExperienceSound == null) dangerExperienceSound = CreateTone("ChemVR Consequence", 92f, 1.15f, 0.32f);
        }

        private AudioClip CreateTone(string clipName, float frequency, float duration, float amplitude)
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.Max(1, Mathf.CeilToInt(sampleRate * duration));
            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
            float[] samples = new float[sampleCount];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)sampleRate;
                float envelope = Mathf.Min(1f, t * 34f) * Mathf.Min(1f, (duration - t) * 12f);
                samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * amplitude * envelope;
            }
            clip.SetData(samples, 0);
            _runtimeAudioClips.Add(clip);
            return clip;
        }

        private void PlaySound(AudioClip clip) { if (audioSource && clip) audioSource.PlayOneShot(clip); }
        public DangerResponseState GetCurrentState() => _state;
        public DangerWarningEvent GetCurrentDangerEvent() => _currentEvent;
        public bool IsAwaitingConfirmation() => _state == DangerResponseState.AwaitingConfirmation;
    }
}
