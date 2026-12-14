#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using ChemistryLab.AI;
using ChemistryLab.Apparatus;
using ChemistryLab.Core;
using ChemistryLab.Stations;
using ChemistryLab.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChemistryLab.EditorTools
{
    [InitializeOnLoad]
    public static class ChemVRAuthoredReactionReview
    {
        private const string Running = "ChemVR.AuthoredReactionReview.Running";
        private const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        private const string Student = "codex-authored-review";
        private static string Output => Path.GetFullPath("outputs/reaction-authored");
        private static double _next;
        private static double _deadline;
        private static int _stage;
        private static Camera _camera;
        private static ExperimentFlowController _flow;
        private static ChemVRStationRef _station;
        private static LiquidContainer _receiver;
        private static TMP_Text _status;
        private static TMP_Text _answer;

        static ChemVRAuthoredReactionReview()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        public static void Run()
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                throw new InvalidOperationException("Run in batch mode with graphics and without -quit.");
            EditorSceneManager.OpenScene(ScenePath);
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false)) return;
            if (state == PlayModeStateChange.EnteredEditMode)
                Finish(1, "Exited Play Mode before review finished.");
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            _stage = 0;
            _next = EditorApplication.timeSinceStartup + 2.0;
            _deadline = _next + 100;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < _next) return;
            try
            {
                Require(now < _deadline, "Timed out waiting for stage " + _stage);
                switch (_stage++)
                {
                    case 0:
                        Initialize();
                        Select("exp_precipitation");
                        _next = now + 0.35;
                        break;
                    case 1:
                        PrepareReceiver("beaker");
                        RunDesktopStep();
                        _next = now + 0.1;
                        break;
                    case 2:
                        if (!WaitForStep(1, now)) break;
                        Require(_receiver.type == LiquidType.CopperSulfate && _receiver.volume > 0f,
                            "The precipitation dose did not enter the beaker.");
                        Capture("precipitation-before");
                        RunDesktopStep();
                        _next = now + 0.1;
                        break;
                    case 3:
                        if (!WaitForStep(2, now)) break;
                        Require(_receiver.type == LiquidType.SodiumSulfate, "The precipitation reaction missed its beaker.");
                        _next = now + 0.95;
                        break;
                    case 4:
                        VerifyReaction("precipitation", "precipitation-active", "Reaction Precipitate Settling");
                        Select("exp_neutralization");
                        _next = now + 0.35;
                        break;
                    case 5:
                        PrepareReceiver("erlenmeyer", reset: false);
                        Require(_receiver.type == LiquidType.SodiumHydroxide, "Neutralization flask was not prepared.");
                        Capture("indicator-before");
                        RunDesktopStep();
                        Require(_flow.CurrentStepIndex == 1, "Desktop apparatus inspection did not advance.");
                        RunDesktopStep();
                        _next = now + 0.1;
                        break;
                    case 6:
                        if (!WaitForStep(2, now)) break;
                        Require(_receiver.type == LiquidType.SodiumHydroxide && _receiver.liquidColor.r > _receiver.liquidColor.g + 0.2f,
                            "The indicator did not change the observation flask.");
                        _next = now + 0.70;
                        break;
                    case 7:
                        VerifyReaction("color_change", "indicator-active");
                        _next = now + 1.1;
                        break;
                    case 8:
                        RunDesktopStep();
                        _next = now + 0.1;
                        break;
                    case 9:
                        if (!WaitForStep(3, now)) break;
                        Require(_receiver.type == LiquidType.SodiumChloride, "Neutralization did not occur in its observation flask.");
                        _next = now + 0.70;
                        break;
                    case 10:
                        VerifyReaction("neutralization", "neutralization-active");
                        Select("exp_gas_generation");
                        _next = now + 0.35;
                        break;
                    case 11:
                        PrepareReceiver("erlenmeyer");
                        RunDesktopStep();
                        Require(_flow.CurrentStepIndex == 1, "Desktop inspection did not advance.");
                        RunDesktopStep();
                        _next = now + 0.1;
                        break;
                    case 12:
                        if (!WaitForStep(2, now)) break;
                        Require(_receiver.type == LiquidType.SodiumCarbonate && _receiver.volume > 0f,
                            "The first desktop dose did not use the observation flask.");
                        RunDesktopStep();
                        _next = now + 0.1;
                        break;
                    case 13:
                        if (!WaitForStep(3, now)) break;
                        Require(_receiver.type == LiquidType.SodiumChloride, "The desktop reaction missed its receiver.");
                        _next = now + 0.95;
                        break;
                    case 14:
                        VerifyReaction("carbon_dioxide", "gas-active", "Reaction Reaction Gas Bubbles", true);
                        Require(GameObject.Find("ReactionBurst") == null, "Desktop reaction showed a generic burst.");
                        Select("exp_catalyst_decomposition");
                        _next = now + 0.35;
                        break;
                    case 15:
                        PrepareReceiver("erlenmeyer", reset: false);
                        Require(_receiver.type == LiquidType.HydrogenPeroxide, "Catalyst flask was not prepared.");
                        Capture("catalyst-before");
                        RunDesktopStep();
                        Require(_flow.CurrentStepIndex == 1, "Catalyst inspection did not advance.");
                        RunDesktopStep();
                        _next = now + 0.1;
                        break;
                    case 16:
                        if (!WaitForStep(2, now)) break;
                        Require(_receiver.type == LiquidType.Water, "The catalyst dose missed the observation flask.");
                        _next = now + 1.15;
                        break;
                    case 17:
                        VerifyReaction("hydrogen_peroxide", "catalyst-active", "Reaction Oxygen Bubble Column");
                        SubmitMentorQuestion();
                        _next = now + 0.1;
                        break;
                    case 18:
                        if (!WaitForMentor(now)) break;
                        Require(_answer.text.Contains("气泡"), "Desktop answer did not name the phenomenon.");
                        Require(_answer.GetComponentInParent<ScrollRect>() != null, "Missing scrollable answer viewport.");
                        Ask("那只看刚才说的现象，就能确定是什么气体吗？");
                        _next = now + 0.1;
                        break;
                    case 19:
                        if (!WaitForMentor(now)) break;
                        Require(_answer.text.Contains("气泡") &&
                            (_answer.text.Contains("不能") || _answer.text.Contains("不足")),
                            "The follow-up did not resolve the observation or its limit.");
                        Debug.Log("[ChemVR][AuthoredReview] Desktop QA: grounded answer and follow-up reached the visible labels.");
                        Finish(0, "PASS: eight station references, five reaction paths via four desktop flows, and mentor follow-up.");
                        break;
                }
            }
            catch (Exception ex) { Finish(1, ex.ToString()); }
        }

        private static void RunDesktopStep()
        {
            var button = FindDesktop<Button>("AutoStepButton");
            Require(button.interactable && button.gameObject.activeInHierarchy, "Desktop action button is not available.");
            button.onClick.Invoke();
        }

        private static bool WaitForStep(int step, double now)
        {
            if (_flow.CurrentStepIndex == step) return true;
            Require(_flow.CurrentStepIndex < step, "Desktop experiment skipped a step.");
            _stage--;
            _next = now + 0.1;
            return false;
        }

        private static void Initialize()
        {
            Directory.CreateDirectory(Output);
            _flow = ServiceLocator.Get<ExperimentFlowController>();
            Require(_flow != null, "The main lab experiment controller did not start.");
            AppConfig.Load().studentId = Student;
            var stations = ChemVRStationRef.FindAllStations();
            var missing = _flow.availableExperiments
                .Where(experiment => !stations.Any(station => station.experimentId == experiment.id && station.focusPoint != null))
                .Select(experiment => experiment.id).ToArray();
            Require(missing.Length == 0 && _flow.availableExperiments.Length == 8,
                "Unexpected experiment layout; missing: " + string.Join(", ", missing));
            foreach (var station in stations)
            {
                string targets = string.Join(", ", station.GetComponentsInChildren<LiquidContainer>(true)
                    .Select(item => $"{item.name}:{item.type}/{item.liquidRenderer != null}"));
                Debug.Log("[ChemVR][AuthoredReview] " + station.experimentId + " -> " + targets);
            }
            _camera = new GameObject("Authored Reaction Review Camera").AddComponent<Camera>();
            _camera.enabled = false;
            _camera.stereoTargetEye = StereoTargetEyeMask.None;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.16f, 0.19f, 0.20f);
            _camera.nearClipPlane = 0.025f;
            _camera.fieldOfView = 31f;
            _camera.allowHDR = false;
        }

        private static void Select(string id)
        {
            var definition = _flow.availableExperiments.Single(experiment => experiment.id == id);
            _flow.SelectExperiment(definition);
            Require(_flow.IsExperimentActive && _flow.CurrentExperiment == definition, "Selection failed: " + id);
            _station = ChemVRStationRef.FindStation(id);
        }

        private static void PrepareReceiver(string preferredPart, bool reset = true)
        {
            var candidates = _station.GetComponentsInChildren<LiquidContainer>(true)
                .Where(item => item.gameObject.activeInHierarchy && item.liquidRenderer != null).ToArray();
            _receiver = candidates.FirstOrDefault(item => item.GetComponent<StationObservationVessel>() != null &&
                item.name.IndexOf(preferredPart, StringComparison.OrdinalIgnoreCase) >= 0);
            Require(_receiver != null, "No authored liquid renderer for " + _station.experimentId);
            if (reset) _receiver.RemoveLiquid(_receiver.volume);
            var body = _receiver.GetComponent<Rigidbody>();
            if (body != null) body.isKinematic = true;
            Debug.Log($"[ChemVR][AuthoredReview] receiver {_receiver.name}: radius {Mathf.Min(_receiver.liquidRenderer.bounds.extents.x, _receiver.liquidRenderer.bounds.extents.z):F3}.");
        }

        private static void VerifyReaction(string id, string snapshot, string emitterName = null, bool frontOnly = false)
        {
            var telemetry = ReactionVisualDirector.GetTelemetry();
            Require(telemetry.reactionId == id && telemetry.runId == _flow.CurrentTelemetryRunId,
                "Incorrect reaction/run telemetry: " + telemetry.reactionId);
            var emitter = emitterName == null ? null : GameObject.Find(emitterName)?.GetComponent<ParticleSystem>();
            Require(emitterName == null || (emitter != null && emitter.particleCount > 3 &&
                Vector3.Distance(emitter.transform.position, _receiver.liquidRenderer.bounds.center) < 0.22f),
                "Effect was missing or misplaced: " + id);

            var renderer = emitter != null ? emitter.GetComponent<ParticleSystemRenderer>() : null;
            var liquid = _receiver.liquidRenderer.material;
            float mix = liquid.GetFloat("_MixProgress");
            int changed = 0;
            foreach (float orbit in frontOnly ? new[] { 0f } : new[] { 0f, 55f, -55f, 150f })
            {
                Color32[] active = Capture(null, true, orbit);
                if (renderer != null) renderer.enabled = false;
                else liquid.SetFloat("_MixProgress", 1f);
                Color32[] without = Capture(null, false);
                if (renderer != null) renderer.enabled = true;
                else liquid.SetFloat("_MixProgress", mix);
                changed = active.Where((p, i) =>
                    Math.Abs(p.r - without[i].r) + Math.Abs(p.g - without[i].g) + Math.Abs(p.b - without[i].b) > 11).Count();
                if (changed > (frontOnly ? 150 : 20))
                {
                    Capture(snapshot, false);
                    break;
                }
            }
            if (changed <= (frontOnly ? 150 : 20))
                Capture(snapshot + "-failed", false);
            Require(changed > (frontOnly ? 150 : 20), $"No visible effect through authored geometry: {id}, changed={changed}.");
            Debug.Log($"[ChemVR][AuthoredReview] {id}: visible pixels={changed}, receiver={_receiver.name}.");
        }

        private static Color32[] Capture(string name, bool setView = true, float orbit = 0f)
        {
            if (setView)
            {
                Bounds liquid = _receiver.liquidRenderer.bounds;
                Vector3 targetPoint = liquid.center;
                Vector3 front = Vector3.ProjectOnPlane(_station.transform.forward, Vector3.up).normalized;
                float distance = Mathf.Clamp(liquid.size.magnitude * 3.05f, 0.48f, 1.2f);
                Vector3 offset = front * distance + _station.transform.right * (distance * 0.24f);
                Vector3 eye = targetPoint + Quaternion.AngleAxis(orbit, Vector3.up) * offset
                    + Vector3.up * (distance * (Mathf.Abs(orbit) > 1f ? 1.15f : 0.74f));
                _camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(targetPoint - eye));
            }

            const int width = 1280, height = 800;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                _camera.targetTexture = target;
                _camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                if (name != null) File.WriteAllBytes(Path.Combine(Output, name + ".png"), frame.EncodeToPNG());
                return frame.GetPixels32();
            }
            finally
            {
                _camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(frame);
            }
        }

        private static void SubmitMentorQuestion()
        {
            var qa = ServiceLocator.Get<AIQuestionAnswering>();
            Require(qa != null && !qa.IsAsking, "Missing ready mentor component.");
            qa.studentId = Student;
            ServiceLocator.Get<VoiceFeedbackTTS>()?.SetMuted(true);
            FindDesktop<Button>("QAToggle").onClick.Invoke();
            _status = FindDesktop<TMP_Text>("QAAnswerSource");
            _answer = FindDesktop<TMP_Text>("QAAnswer");
            Require(_status.gameObject.activeInHierarchy, "The question panel did not expand.");
            Ask("把我们看到的白色小圆圈称为观察线索甲，它表现了什么？请用一句话回答。");
            Color32[] frame = Capture("catalyst-context");
            Require(frame.Any(pixel => pixel.r > 20 || pixel.g > 20 || pixel.b > 20), "Main scene rendered black.");
        }

        private static void Ask(string question)
        {
            var qa = ServiceLocator.Get<AIQuestionAnswering>();
            var input = FindDesktop<TMP_InputField>("QuestionInput");
            input.text = question;
            var ask = FindDesktop<Button>("AskButton");
            ask.onClick.Invoke();
            Require(qa.IsAsking && !ask.interactable && _status.text == "正在思考…",
                "Desktop QA did not enter its waiting state.");
        }

        private static bool WaitForMentor(double now)
        {
            if (_status.text == "正在思考…")
            {
                _stage--;
                _next = now + 0.15;
                return false;
            }
            Require(_status.text == "AI 回答 · 参考实验资料", "Unexpected visible answer source: " + _status.text);
            Require(_answer.text.Length >= 10, "Desktop answer was not populated.");
            return true;
        }

        private static T FindDesktop<T>(string name) where T : Component
        {
            var root = Object.FindObjectOfType<DesktopDemoController>(true);
            Require(root != null, "Desktop controller missing.");
            var match = root.GetComponentsInChildren<T>(true).FirstOrDefault(item => item.name == name);
            Require(match != null, "Missing desktop control: " + name);
            return match;
        }

        private static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        private static void Finish(int code, string message)
        {
            SessionState.SetBool(Running, false);
            EditorApplication.update -= Tick;
            if (code == 0) Debug.Log("[ChemVR][AuthoredReview] " + message);
            else Debug.LogError("[ChemVR][AuthoredReview] " + message);
            EditorApplication.Exit(code);
        }
    }
}
#endif
