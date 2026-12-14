using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEngine;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Optional player-side evidence capture for the competition-video flow.
    /// It is inert unless the executable is started with -chemvr-capture.
    /// The normal student and headset experience never enters this code path.
    /// </summary>
    public class VRShowcaseCaptureProbe : MonoBehaviour
    {
        private const string CaptureArgument = "-chemvr-capture";
        private const float DirectorWaitSeconds = 12f;
        private const float PhaseWaitSeconds = 16f;
        private readonly List<string> _runtimeErrors = new List<string>();
        private readonly List<string> _captureEvidence = new List<string>();
        private string _captureDirectory;
        private DateTime _captureStartedUtc;
        private int _frameCount;
        private float _captureElapsed;
        private string _currentPhase = "BOOT / WAITING";
        private string _currentEvidenceFile = string.Empty;
        private int _capturedEvidenceCount;

        /// <summary>
        /// Runtime evidence state exposed to the capture HUD. These values
        /// describe the local desktop capture agent only; they are not
        /// classroom outcome data.
        /// </summary>
        public static VRShowcaseCaptureProbe Instance { get; private set; }
        public bool IsCapturing => _captureStartedUtc != default(DateTime);
        public string CurrentPhase => _currentPhase;
        public string CurrentEvidenceFile => _currentEvidenceFile;
        public int CapturedEvidenceCount => _capturedEvidenceCount;
        public int RuntimeErrorCount => _runtimeErrors.Count;
        public float ElapsedSeconds => _captureElapsed;
        public int FrameCount => _frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!HasCaptureArgument() || FindObjectOfType<VRShowcaseCaptureProbe>() != null) return;

            GameObject host = new GameObject("ChemVR Showcase Capture Probe");
            DontDestroyOnLoad(host);
            host.AddComponent<VRShowcaseCaptureProbe>();
        }

        private void Awake()
        {
            Instance = this;
            Application.logMessageReceived += HandleLogMessage;
        }

        private void Start()
        {
            _captureDirectory = ResolveCaptureDirectory();
            _captureStartedUtc = DateTime.UtcNow;
            StartCoroutine(CaptureRoutine());
        }

        private void Update()
        {
            if (_captureStartedUtc == default(DateTime)) return;
            _frameCount++;
            _captureElapsed += Time.unscaledDeltaTime;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= HandleLogMessage;
            if (ReferenceEquals(Instance, this)) Instance = null;
        }

        private IEnumerator CaptureRoutine()
        {
            _currentPhase = "BOOT / PREPARING";
            Directory.CreateDirectory(_captureDirectory);
            ClearPreviousEvidenceFiles();

            VRShowcaseDirector director = null;
            float remaining = DirectorWaitSeconds;
            while (director == null && remaining > 0f)
            {
                director = FindObjectOfType<VRShowcaseDirector>();
                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }

            if (director == null)
            {
                WriteManifest("FAILED: VRShowcaseDirector was not created.");
                Application.Quit(1);
                yield break;
            }
            if (!director.ValidateCapturePrerequisites(out string failureReason))
            {
                _runtimeErrors.Add("Preflight: " + failureReason);
                WriteManifest("FAILED: " + failureReason);
                Application.Quit(1);
                yield break;
            }

            // Both components may be created by AfterSceneLoad callbacks.
            // Give the director and desktop HUD their Start lifecycle before
            // starting F9, otherwise the first capture can race their setup.
            yield return null;
            yield return null;

            // Uses the same F9 state machine used for the stable backup take.
            // Capture against visible stage labels rather than a fixed timeline:
            // the backend and player frame rate can otherwise shift a screen
            // grab into the next stage (especially the short analytics card).
            director.PlayVideoCaptureShowcase();
            yield return CaptureWhenPhaseShown(director, "STEP 1", 1.9f, "01_safe_path.png");
            yield return CaptureWhenPhaseShown(director, "STUDENT DECISION", 0.4f, "02_ai_intercept.png");
            // The consequence label is emitted on the first visual frame of
            // the confirmed pour. Capture inside the effect's peak window so
            // the evidence frame contains steam, afterglow, and shockwave,
            // rather than a late caption after those short-lived effects end.
            yield return CaptureWhenPhaseShown(director, "CONSEQUENCE SIMULATED", 0.8f, "03_simulated_consequence.png");
            yield return CaptureWhenPhaseShown(director, "AI SAFETY ANSWER", 0.4f, "04_ai_question_answer.png");
            yield return CaptureWhenPhaseShown(director, "LEARNING ANALYTICS", 0.5f, "05_learning_analytics.png");

            // Allow Unity to flush the final screenshot before writing a
            // manifest that can be attached to the recording acceptance log.
            yield return new WaitForSecondsRealtime(1.2f);
            bool passed = _runtimeErrors.Count == 0;
            _currentPhase = passed ? "COMPLETE / MANIFEST WRITTEN" : "FAILED / SEE MANIFEST";
            WriteManifest(passed ? "COMPLETED" : "FAILED: runtime capture errors were recorded.");
            Application.Quit(passed ? 0 : 1);
        }

        private void ClearPreviousEvidenceFiles()
        {
            // Keep the capture folder reusable without deleting unrelated files
            // or recursively removing a user-selected output directory.
            string[] evidenceFiles =
            {
                "01_safe_path.png",
                "02_ai_intercept.png",
                "03_simulated_consequence.png",
                "04_ai_question_answer.png",
                "05_learning_analytics.png",
                "capture-manifest.txt"
            };

            for (int i = 0; i < evidenceFiles.Length; i++)
            {
                string path = Path.Combine(_captureDirectory, evidenceFiles[i]);
                if (File.Exists(path)) File.Delete(path);
            }
        }

        private IEnumerator CaptureWhenPhaseShown(VRShowcaseDirector director, string expectedPhase, float settleSeconds, string fileName)
        {
            _currentPhase = expectedPhase + " / WAITING";
            _currentEvidenceFile = fileName;
            TMP_Text phaseText = null;
            float remaining = PhaseWaitSeconds;
            while (remaining > 0f)
            {
                phaseText = FindPhaseText(director);
                if (phaseText != null && phaseText.gameObject.activeInHierarchy &&
                    phaseText.text.IndexOf(expectedPhase, StringComparison.OrdinalIgnoreCase) >= 0)
                    break;

                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }

            if (remaining <= 0f)
                _runtimeErrors.Add("Capture phase was not observed: " + expectedPhase);

            _currentPhase = expectedPhase + " / CAPTURING";
            yield return new WaitForSecondsRealtime(settleSeconds);
            yield return new WaitForEndOfFrame();
            string capturePath = Path.Combine(_captureDirectory, fileName);
            ScreenCapture.CaptureScreenshot(capturePath, 1);

            // CaptureScreenshot is asynchronous on some Unity/Tuanjie
            // versions. Wait briefly for the file to be flushed and record
            // its byte size and timestamp so the acceptance log can prove
            // that each requested evidence frame is fresh for this run.
            float flushTimeout = 2.0f;
            // NTFS timestamp granularity and the capture thread's clock can
            // differ by a fraction of a second. A small tolerance avoids
            // rejecting a valid freshly written frame at a second boundary.
            DateTime freshnessFloor = _captureStartedUtc.AddSeconds(-5.0);
            FileInfo captureInfo = null;
            while (flushTimeout > 0f)
            {
                if (File.Exists(capturePath))
                {
                    var candidate = new FileInfo(capturePath);
                    if (candidate.Length > 0 && candidate.LastWriteTimeUtc >= freshnessFloor)
                    {
                        captureInfo = candidate;
                        break;
                    }
                }
                flushTimeout -= Time.unscaledDeltaTime;
                yield return new WaitForSecondsRealtime(0.1f);
            }

            if (captureInfo == null)
            {
                _runtimeErrors.Add("Capture file was not flushed for phase " + expectedPhase + ": " + fileName);
            }
            else
            {
                _captureEvidence.Add(fileName + "|bytes=" + captureInfo.Length +
                    "|utc=" + captureInfo.LastWriteTimeUtc.ToString("O") +
                    "|screen=" + Screen.width + "x" + Screen.height);
                _capturedEvidenceCount = _captureEvidence.Count;
            }
            _currentPhase = expectedPhase + " / RECORDED";
            yield return new WaitForSecondsRealtime(0.2f);
        }

        private static TMP_Text FindPhaseText(VRShowcaseDirector director)
        {
            if (director == null) return null;
            Transform phase = director.transform.Find("ChemVR Showcase Overlay/ShowcaseStatus/Phase");
            return phase != null ? phase.GetComponent<TMP_Text>() : null;
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            string detail = type + ": " + condition;
            if (_runtimeErrors.Count == 0 && !string.IsNullOrWhiteSpace(stackTrace))
            {
                string compactStack = stackTrace.Replace('\r', ' ').Replace('\n', ' ');
                if (compactStack.Length > 900) compactStack = compactStack.Substring(0, 900);
                detail += " | " + compactStack;
            }
            _runtimeErrors.Add(detail);
        }

        private void WriteManifest(string result)
        {
            string[] captureFiles = Directory.Exists(_captureDirectory)
                ? Directory.GetFiles(_captureDirectory, "*.png")
                : Array.Empty<string>();
            string content =
                "ChemVR showcase capture\n" +
                "Result=" + result + "\n" +
                "StartedUTC=" + _captureStartedUtc.ToString("O") + "\n" +
                "UTC=" + DateTime.UtcNow.ToString("O") + "\n" +
                "Screen=" + Screen.width + "x" + Screen.height + "\n" +
                "AverageFPS=" + (_captureElapsed > 0.01f
                    ? (_frameCount / _captureElapsed).ToString("0.0", CultureInfo.InvariantCulture)
                    : "0") + "\n" +
                "Screenshots=" + captureFiles.Length + "\n" +
                "RuntimeErrors=" + _runtimeErrors.Count + "\n";
            content += "EvidenceRecords=" + _captureEvidence.Count + "\n";
            for (int i = 0; i < _captureEvidence.Count; i++)
                content += "Evidence" + (i + 1) + "=" + _captureEvidence[i] + "\n";
            for (int i = 0; i < _runtimeErrors.Count; i++)
                content += "Error" + (i + 1) + "=" + _runtimeErrors[i] + "\n";

            File.WriteAllText(Path.Combine(_captureDirectory, "capture-manifest.txt"), content);
        }

        private static string ResolveCaptureDirectory()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-chemvr-capture-dir", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(args[i + 1]))
                    return Path.GetFullPath(args[i + 1]);
            }

            DirectoryInfo playerDirectory = Directory.GetParent(Application.dataPath);
            string root = playerDirectory != null ? playerDirectory.FullName : Application.persistentDataPath;
            return Path.Combine(root, "CaptureEvidence");
        }

        private static bool HasCaptureArgument()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], CaptureArgument, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
