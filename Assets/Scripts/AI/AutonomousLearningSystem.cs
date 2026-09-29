using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using ChemistryLab.Core;

namespace ChemistryLab.AI
{
    /// <summary>
    /// 自主学习系统——管理学习会话和提示策略
    /// </summary>
    public class AutonomousLearningSystem : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ExperimentFlowController flowController;

        [Header("Progress UI")]
        public GameObject progressBar;
        public TMP_Text scoreText;
        public TMP_Text modeText;

        private LearningSession _currentSession;

        public event Action<ExperimentStepData> OnStepStarted;
        public event Action<ExperimentStepData> OnStepCompleted;
        public event Action<LearningSession> OnSessionCompleted;

        void Awake()
        {
            ServiceLocator.Register(this);
            if (flowController == null) flowController = GetComponent<ExperimentFlowController>();
        }
        void OnDestroy() => ServiceLocator.Unregister<AutonomousLearningSystem>();

        void Start()
        {
            if (flowController != null)
            {
                flowController.OnExperimentStarted += OnExpStarted;
                flowController.OnStepStarted += OnStepIdxStarted;
                flowController.OnStepCompleted += OnStepIdxCompleted;
                flowController.OnExperimentCompleted += OnExpCompleted;
                flowController.OnLearningModeChanged += OnLearningModeChanged;
                flowController.OnHintRequested += OnHintRequested;
            }
        }

        private void OnExpStarted(string expId)
        {
            _currentSession = new LearningSession
            {
                studentId = AppConfig.Load().studentId,
                experimentId = expId,
                mode = flowController.CurrentLearningMode,
                steps = flowController.ActiveSteps,
                sessionStartTime = Time.time,
                maxScore = flowController.MaxScore
            };
        }

        private void OnStepIdxStarted(int idx)
        {
            var step = flowController.GetCurrentStepData();
            if (step != null) OnStepStarted?.Invoke(step);
        }

        private void OnStepIdxCompleted(int idx, float score)
        {
            var step = flowController.GetCurrentStepData();
            if (step != null && _currentSession != null)
            {
                _currentSession.hintsUsed = flowController.ActiveSteps?.FindAll(s => s.hintLevel > 0).Count ?? 0;
            }
            OnStepCompleted?.Invoke(step);
        }

        private void OnExpCompleted(string expId, float score)
        {
            if (_currentSession != null)
            {
                _currentSession.isCompleted = true;
                _currentSession.totalScore = score;
                OnSessionCompleted?.Invoke(_currentSession);
            }
        }

        private void OnLearningModeChanged(LearningMode mode)
        {
            if (_currentSession != null) _currentSession.mode = mode;
            RecordLearningEvent("autonomous_mode", $"切换学习模式：{GetModeName(mode)}");
        }

        private void OnHintRequested(int level)
        {
            RecordLearningEvent("hint_requested", $"请求第{level}级提示");
        }

        private void RecordLearningEvent(string operation, string detail)
        {
            if (_currentSession == null) return;
            ServiceLocator.Get<ExperimentMonitor>()?.RecordOperation(operation, detail, 0f, false);
        }

        private string GetModeName(LearningMode mode) => mode switch
        {
            LearningMode.Guided => "引导模式",
            LearningMode.SemiAutonomous => "半自主模式",
            LearningMode.FullyAutonomous => "全自主模式",
            _ => "未知模式"
        };

        public void CompleteCurrentStep()
        {
            flowController?.ManualNextStep();
        }

        public void RequestHint()
        {
            flowController?.RequestHint();
        }

        public void SkipCurrentStep()
        {
            flowController?.SkipStep();
        }

        public void SwitchMode(int modeIndex)
        {
            flowController?.SetLearningMode(modeIndex);
        }

        void Update()
        {
            if (modeText != null && flowController != null)
            {
                modeText.text = flowController.CurrentLearningMode switch
                {
                    LearningMode.Guided => "引导",
                    LearningMode.SemiAutonomous => "半自主",
                    LearningMode.FullyAutonomous => "全自主",
                    _ => ""
                };
            }
            if (scoreText != null && flowController != null)
                scoreText.text = $"{flowController.TotalScore:F0}";
        }

        public LearningSession GetCurrentSession() => _currentSession;
        public ExperimentStepData GetCurrentStep() => flowController?.GetCurrentStepData();
    }
}
