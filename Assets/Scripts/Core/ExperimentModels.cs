using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChemistryLab.Core
{
    public enum LearningMode
    {
        Guided,
        SemiAutonomous,
        FullyAutonomous
    }

    public enum StepStatus
    {
        NotStarted,
        InProgress,
        Completed,
        Skipped,
        Failed
    }

    [Serializable]
    public class ExperimentStepData
    {
        public int stepIndex;
        public string title;
        public string description;
        public string detailedGuide;
        public string safetyNote;
        public string successCriteria;
        public string requiredAction;
        public string[] requiredEquipment;
        public LiquidType[] requiredLiquids;
        public LiquidType? requiredLiquidA;
        public LiquidType? requiredLiquidB;
        public bool isDangerous;
        public string dangerType;
        [Tooltip("量取类步骤的目标体积（mL），>0 时步骤须由真实读数判定完成")]
        public float expectedVolumeMl;
        [Tooltip("量取容差（mL），默认按 ±10% 由 expectedVolumeMl 推导，显式设置优先")]
        public float volumeToleranceMl;
        public float scoreWeight;
        public StepStatus status;
        public float timeStarted;
        public float timeCompleted;
        public int hintLevel;
        public bool IsCompleted => status == StepStatus.Completed || status == StepStatus.Skipped;
        public float Duration => (status == StepStatus.Completed || status == StepStatus.Failed) ? timeCompleted - timeStarted : 0f;
    }

    [Serializable]
    public class ExperimentDefinition
    {
        public string id;
        public string displayName;
        public string description;
        public string difficulty;
        public Color themeColor = Color.white;
        public LiquidType[] requiredReagents;
        public ExperimentStepData[] steps;
        public string category;
        public int estimatedMinutes;
    }

    [Serializable]
    public class LearningSession
    {
        public string studentId;
        public string experimentId;
        public LearningMode mode;
        public List<ExperimentStepData> steps;
        public int currentStepIndex;
        public float sessionStartTime;
        public float totalScore;
        public float maxScore;
        public int hintsUsed;
        public int dangersTriggered;
        public int dangersProceeded;
        public int questionsAsked;
        public bool isCompleted;
    }

    [Serializable]
    public class OperationRecord
    {
        public string timestamp;
        public string operation;
        public string detail;
        public float score;
        public bool isDangerous;
    }

    // JsonUtility only serializes fields on concrete [Serializable] types.
    // Keep transport payloads explicit so client telemetry cannot silently turn
    // into an empty JSON object during a real-device session.
    [Serializable]
    public class OperationUploadPayload
    {
        public string studentId;
        public string experimentId;
        // A short-lived run identifier keeps a re-recorded showcase from
        // being mixed with an earlier attempt by the same learner.
        public string runId;
        public string operation;
        public string operationType;
        public string liquidA;
        public string liquidB;
        public float temperature;
        public float volume;
    }

    [Serializable]
    public class ExperimentProgressPayload
    {
        public string studentId;
        public string experimentId;
        public string runId;
        public string experimentName;
        public int currentStep;
        public int totalSteps;
        public float progress;
        public float score;
        public string status;
        public string focusedObject;
        public string operation;
        public string reaction;
        public string equation;
        public string chartProfile;
        public float temperature;
        public float ph;
        public float gasFlow;
        public float precipitateAmount;
        public float reactionProgress;
    }

    [Serializable]
    public class ScoreSubmissionPayload
    {
        public string studentId;
        public string experimentId;
        public string runId;
        public int score;
        public int maxScore;
        public int completedSteps;
        public int totalSteps;
        public int dangerCount;
        public int durationSeconds;
        public string details;
    }

    [Serializable]
    public class VisionTelemetryPayload
    {
        public string studentId;
        public string experimentId;
        public string runId;
        public string timestamp;
        public int gestureCount;
        public int dangerCount;
        public string currentGesture;
        public int detectedObjects;
    }

    public enum DangerLevel
    {
        None = 0,
        Hint = 1,
        Warning = 2,
        Critical = 3
    }

    [Serializable]
    public class DangerWarningEvent
    {
        public DangerLevel level;
        public string message;
        public string chemicalEquation;
        public Vector3 dangerPosition;
        public string dangerType;
        public float timestamp;
        public bool studentConfirmedProceed;
        public bool studentCancelled;
    }
}
