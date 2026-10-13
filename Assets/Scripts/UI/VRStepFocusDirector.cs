using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using ChemistryLab.Core;
using ChemistryLab.Interaction;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Presents one experiment step at a time. It keeps the authored lab
    /// environment intact, but hides unrelated reagent objects and adds a
    /// small spatial focus marker so a VR learner always knows what to touch.
    /// The same component works for every ExperimentDefinition, including
    /// definitions whose equipment is not present in the imported scene.
    /// </summary>
    public sealed class VRStepFocusDirector : MonoBehaviour
    {
        [Header("Single-step framing")]
        public bool enabledForRuntime = true;
        public bool allowKeyboardNext = true;
        public KeyCode nextStepHotkey = KeyCode.N;
        [Tooltip("Only visual focus is used in VR. Hiding containers makes real grab/pour workflows impossible, so this stays disabled by default.")]
        public bool hideUnrelatedReagents = false;
        public bool moveDesktopCamera = true;
        [Min(0.8f)] public float cameraDistance = 1.45f;
        [Min(0.1f)] public float cameraBlendSeconds = 0.35f;

        private ExperimentFlowController _flow;
        private Camera _camera;
        private Transform _cameraRig;
        private int _lastExperimentHash;
        private int _lastStep = -1;
        private Coroutine _focusRoutine;
        private GameObject _focusRoot;
        private LineRenderer _focusRing;
        private Light _focusLight;
        private Canvas _hudCanvas;
        private GameObject _hud;
        private TMP_Text _hudTitle;
        private TMP_Text _hudBody;
        private Image _hudProgress;
        private Button _inspectButton;
        private Vector3 _restCameraPosition;
        private Quaternion _restCameraRotation;
        private bool _hasCameraRest;
        private Vector3 _desktopCameraTarget;
        private bool _hasDesktopCameraTarget;
        private bool _moveDesktopCameraBeforeShowcase;
        private readonly Dictionary<GameObject, bool> _visibilityBeforeFocus = new Dictionary<GameObject, bool>();
        private readonly Dictionary<Transform, Pose> _poseBeforeFocus = new Dictionary<Transform, Pose>();
        private readonly HashSet<GameObject> _generatedReagents = new HashSet<GameObject>();
        private bool _runtimeInitialized;

        private void Awake()
        {
            ServiceLocator.Register(this);
        }

        private static bool IsXRDisplayActive()
        {
            if (Application.platform == RuntimePlatform.Android) return true;
            if (!XRSettings.isDeviceActive) return false;
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            for (int i = 0; i < displays.Count; i++)
                if (displays[i] != null && displays[i].running) return true;
            return false;
        }

        private void Start()
        {
            // OpenXR can finish device/display startup after the first scene
            // frame. Do not permanently disable the director during that
            // window; initialize lazily from Update when the display is live.
            enabledForRuntime = true;
            TryInitializeRuntime();
        }

        private void TryInitializeRuntime()
        {
            if (_runtimeInitialized || !IsXRDisplayActive()) return;
            // This director is a focus aid only. Never hide authored lab
            // objects in the real VR run, even if an older scene serialized
            // the legacy flag as true.
            hideUnrelatedReagents = false;
            _flow = ServiceLocator.Get<ExperimentFlowController>();
            _camera = Camera.main;
            XROrigin origin = _camera != null ? _camera.GetComponentInParent<XROrigin>() : null;
            _cameraRig = IsXRDisplayActive() && origin != null ? origin.transform : _camera != null ? _camera.transform : null;
            CreateFocusVisuals();
            CreateHud();
            SubscribeFlow();
            SyncNow();
            _runtimeInitialized = true;
        }

        private void Update()
        {
            if (!enabledForRuntime) return;
            if (!_runtimeInitialized)
            {
                TryInitializeRuntime();
                if (!_runtimeInitialized) return;
            }
            if (_flow == null) _flow = ServiceLocator.Get<ExperimentFlowController>();
            if (_camera == null) _camera = Camera.main;
            if (allowKeyboardNext && Input.GetKeyDown(nextStepHotkey)) AdvanceOneStep();

            VRShowcaseDirector showcase = FindObjectOfType<VRShowcaseDirector>();
            if (showcase != null && showcase.IsPlaying)
            {
                SetHud(false);
            }

            if (_flow == null || !_flow.IsExperimentActive || _flow.CurrentExperiment == null)
            {
                SetHud(false);
                return;
            }

            bool demoActive = ChemVRDemoDirector.Instance != null && ChemVRDemoDirector.Instance.IsDemoActive;
            if (!demoActive) UpdateDesktopCamera();

            int experimentHash = _flow.CurrentExperiment.id == null ? 0 : _flow.CurrentExperiment.id.GetHashCode();
            if (experimentHash != _lastExperimentHash || _flow.CurrentStepIndex != _lastStep)
                FocusCurrentStep();

            UpdateFocusVisuals();
            UpdateHud();
        }

        private void OnDestroy()
        {
            UnsubscribeFlow();
            RestoreSceneState();
            RestoreDesktopCamera();
            if (_focusRoot != null) Destroy(_focusRoot);
            if (_hudCanvas != null) Destroy(_hudCanvas.gameObject);
            ServiceLocator.Unregister<VRStepFocusDirector>();
        }

        private void SubscribeFlow()
        {
            if (_flow == null) return;
            _flow.OnExperimentStarted += HandleExperimentStarted;
            _flow.OnStepStarted += HandleStepStarted;
            _flow.OnExperimentCompleted += HandleExperimentCompleted;
        }

        private void UnsubscribeFlow()
        {
            if (_flow == null) return;
            _flow.OnExperimentStarted -= HandleExperimentStarted;
            _flow.OnStepStarted -= HandleStepStarted;
            _flow.OnExperimentCompleted -= HandleExperimentCompleted;
        }

        private void HandleExperimentStarted(string _) => FocusCurrentStep();
        private void HandleStepStarted(int _) => FocusCurrentStep();
        private void HandleExperimentCompleted(string _, float __)
        {
            RestoreSceneState();
            _hasDesktopCameraTarget = false;
            SetHud(false);
        }

        private void SyncNow()
        {
            if (_flow != null && _flow.IsExperimentActive) FocusCurrentStep();
            else SetHud(false);
        }

        private void FocusCurrentStep()
        {
            if (_flow == null || !_flow.IsExperimentActive || _flow.CurrentExperiment == null) return;
            ExperimentStepData step = _flow.GetCurrentStepData();
            if (step == null) return;

            int experimentHash = _flow.CurrentExperiment.id == null ? 0 : _flow.CurrentExperiment.id.GetHashCode();
            if (_lastExperimentHash != 0 && experimentHash != _lastExperimentHash)
                RestoreSceneState();
            _lastExperimentHash = experimentHash;
            _lastStep = _flow.CurrentStepIndex;
            HashSet<LiquidType> focusedTypes = ResolveFocusedTypes(step, _flow.CurrentExperiment);
            List<LiquidContainer> focused = EnsureFocusedReagents(focusedTypes);
            ApplySingleStepVisibility(focused);

            Vector3 target = ResolveFocusPoint(focused);
            SetFocusTarget(target, step.isDangerous);
            bool demoActive = ChemVRDemoDirector.Instance != null && ChemVRDemoDirector.Instance.IsDemoActive;
            if (!demoActive && moveDesktopCamera && !IsXRDisplayActive() && _camera != null)
                BlendDesktopCamera(target);
            UpdateHud();
        }

        private static HashSet<LiquidType> ResolveFocusedTypes(ExperimentStepData step, ExperimentDefinition experiment)
        {
            var types = new HashSet<LiquidType>();
            if (step != null)
            {
                if (step.requiredLiquidA.HasValue) types.Add(step.requiredLiquidA.Value);
                if (step.requiredLiquidB.HasValue) types.Add(step.requiredLiquidB.Value);
            }

            // Inspection and observation frames still need a compact visual
            // context. Limit the reagent shelf to three objects so the learner
            // is never forced to scan the complete workbench.
            if (types.Count == 0 && experiment != null && experiment.requiredReagents != null)
            {
                for (int i = 0; i < experiment.requiredReagents.Length && i < 3; i++)
                    types.Add(experiment.requiredReagents[i]);
            }
            return types;
        }

        private List<LiquidContainer> EnsureFocusedReagents(HashSet<LiquidType> types)
        {
            var result = new List<LiquidContainer>();
            if (types == null || types.Count == 0) return result;

            int index = 0;
            foreach (LiquidType type in types)
            {
                LiquidContainer container = FindVisibleOrFocusedContainer(type);
                if (container == null) container = CreateFocusedReagent(type, index);
                if (container != null)
                {
                    RememberPose(container.transform);
                    container.gameObject.SetActive(true);
                    result.Add(container);
                    index++;
                }
            }

            // Keep the focused objects in a predictable compact arc.
            for (int i = 0; i < result.Count; i++)
            {
                // Authored containers must stay at their physical stations so
                // grab, pour-mouth and receiver geometry remain aligned. Only
                // fallback objects created by this director may be arranged.
                if (!_generatedReagents.Contains(result[i].gameObject)) continue;
                float offset = (i - (result.Count - 1) * 0.5f) * 0.34f;
                result[i].transform.position = FocusBenchOrigin() + new Vector3(offset, 0.18f, 0f);
            }
            return result;
        }

        private LiquidContainer FindVisibleOrFocusedContainer(LiquidType type)
        {
            LiquidContainer[] containers = FindObjectsOfType<LiquidContainer>(true);
            for (int i = 0; i < containers.Length; i++)
            {
                LiquidContainer candidate = containers[i];
                if (candidate == null || candidate.type != type) continue;
                if (candidate.name.StartsWith("Focus Reagent", StringComparison.Ordinal) || candidate.gameObject.activeSelf)
                    return candidate;
            }
            return null;
        }

        private LiquidContainer CreateFocusedReagent(LiquidType type, int index)
        {
            Vector3 origin = FocusBenchOrigin();
            float offset = (index - 1f) * 0.34f;
            GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            root.name = "Focus Reagent " + type;
            root.transform.position = origin + new Vector3(offset, 0.18f, 0f);
            root.transform.localScale = new Vector3(0.12f, 0.14f, 0.12f);
            SetMaterial(root, new Color(0.70f, 0.78f, 0.80f, 0.18f), true);

            GameObject liquid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            liquid.name = "Focused Liquid";
            liquid.transform.SetParent(root.transform, false);
            liquid.transform.localScale = new Vector3(0.54f, 0.58f, 0.54f);
            Collider liquidCollider = liquid.GetComponent<Collider>();
            if (liquidCollider != null) Destroy(liquidCollider);
            Color color = LiquidContainer.GetDefaultColor(type);
            color = Color.Lerp(color, new Color(0.62f, 0.72f, 0.74f, 0.72f), 0.34f);
            SetMaterial(liquid, color, false);

            LiquidContainer container = root.AddComponent<LiquidContainer>();
            container.type = type;
            container.maxVolume = 500f;
            container.volume = type == LiquidType.SodiumMetal || type == LiquidType.PotassiumMetal ? 1f : 160f;
            container.liquidColor = color;
            container.liquidRenderer = liquid.GetComponent<MeshRenderer>();
            container.liquidMeshTransform = liquid.transform;
            container.minLiquidY = -0.95f;
            container.maxLiquidY = 0f;
            container.UpdateVisuals();

            Rigidbody body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            XRGrabInteractable grab = root.AddComponent<XRGrabInteractable>();
            grab.throwOnDetach = false;
            PourableLiquid pourable = root.AddComponent<PourableLiquid>();
            GameObject pourPoint = new GameObject("PourPoint");
            pourPoint.transform.SetParent(root.transform, false);
            pourPoint.transform.localPosition = Vector3.up * 0.92f;
            pourable.pourPoint = pourPoint.transform;
            CreateLabel(root, LiquidContainer.GetLiquidName(type), color);
            _generatedReagents.Add(root);
            return container;
        }

        private void RememberPose(Transform target)
        {
            if (target == null || _generatedReagents.Contains(target.gameObject) || _poseBeforeFocus.ContainsKey(target)) return;
            _poseBeforeFocus[target] = new Pose(target.position, target.rotation);
        }

        private void ApplySingleStepVisibility(List<LiquidContainer> focused)
        {
            if (!hideUnrelatedReagents) return;
            var keep = new HashSet<GameObject>();
            for (int i = 0; i < focused.Count; i++) if (focused[i] != null) keep.Add(focused[i].gameObject);

            LiquidContainer[] all = FindObjectsOfType<LiquidContainer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                LiquidContainer container = all[i];
                if (container == null) continue;
                GameObject go = container.gameObject;
                if (!_visibilityBeforeFocus.ContainsKey(go)) _visibilityBeforeFocus[go] = go.activeSelf;
                go.SetActive(keep.Contains(go));
            }
        }

        private void RestoreVisibility()
        {
            foreach (KeyValuePair<GameObject, bool> pair in _visibilityBeforeFocus)
                if (pair.Key != null) pair.Key.SetActive(pair.Value);
            _visibilityBeforeFocus.Clear();
        }

        private void RestoreSceneState()
        {
            RestoreVisibility();
            foreach (KeyValuePair<Transform, Pose> pair in _poseBeforeFocus)
            {
                if (pair.Key == null) continue;
                pair.Key.SetPositionAndRotation(pair.Value.position, pair.Value.rotation);
                Rigidbody body = pair.Key.GetComponent<Rigidbody>();
                if (body != null && !body.isKinematic)
                {
                    body.velocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
            }
            _poseBeforeFocus.Clear();

            foreach (GameObject generated in _generatedReagents)
                if (generated != null) Destroy(generated);
            _generatedReagents.Clear();
        }

        public void AdvanceOneStep()
        {
            if (_flow == null || !_flow.IsExperimentActive) return;
            ExperimentStepData step = _flow.GetCurrentStepData();
            if (step == null) return;
            try
            {
                if (string.Equals(step.requiredAction, "inspect", StringComparison.OrdinalIgnoreCase))
                    _flow.CheckAction("inspect", null, null);
                else if (string.Equals(step.requiredAction, "stir", StringComparison.OrdinalIgnoreCase))
                    _flow.CheckAction("stir", null, null);
                else if (string.Equals(step.requiredAction, "pour", StringComparison.OrdinalIgnoreCase))
                {
                    LiquidType source = step.requiredLiquidA ?? LiquidType.Water;
                    LiquidType target = step.requiredLiquidB ?? LiquidType.None;
                    AutoPourDemo.PlayPour(source, target);
                    return;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[VRStepFocusDirector] 单步推进失败，保留当前步骤: " + exception.Message, this);
            }
            FocusCurrentStep();
        }

        private void SetFocusTarget(Vector3 target, bool danger)
        {
            if (_focusRoot == null) return;
            _focusRoot.transform.position = target;
            Color color = danger ? VRUIStyle.DangerBright : VRUIStyle.AccentBright;
            if (_focusRing != null)
            {
                _focusRing.startColor = color;
                _focusRing.endColor = color;
            }
            if (_focusLight != null) _focusLight.color = color;
        }

        private void UpdateFocusVisuals()
        {
            if (_focusRing == null || _focusRoot == null) return;
            float radius = 0.26f + Mathf.Sin(Time.unscaledTime * 2.4f) * 0.025f;
            for (int i = 0; i < _focusRing.positionCount; i++)
            {
                float angle = i / (float)(_focusRing.positionCount - 1) * Mathf.PI * 2f;
                _focusRing.SetPosition(i, _focusRoot.transform.position + new Vector3(Mathf.Cos(angle) * radius, 0.012f, Mathf.Sin(angle) * radius));
            }
            if (_focusLight != null) _focusLight.intensity = 1.1f + Mathf.Sin(Time.unscaledTime * 3.2f) * 0.2f;
        }

        private void BlendDesktopCamera(Vector3 target)
        {
            if (_camera == null || _cameraRig == null) return;
            if (!_hasCameraRest)
            {
                _restCameraPosition = _cameraRig.position;
                _restCameraRotation = _cameraRig.rotation;
                _hasCameraRest = true;
            }
            _desktopCameraTarget = target;
            _hasDesktopCameraTarget = true;
        }

        private void UpdateDesktopCamera()
        {
            if (!_hasDesktopCameraTarget || !moveDesktopCamera || IsXRDisplayActive() || _cameraRig == null) return;
            Vector3 target = _desktopCameraTarget;
            Vector3 direction = (_cameraRig.position - target).normalized;
            if (direction.sqrMagnitude < 0.01f) direction = Vector3.back;
            Vector3 desired = target + direction * cameraDistance + Vector3.up * 0.22f;
            float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.05f, cameraBlendSeconds));
            _cameraRig.position = Vector3.Lerp(_cameraRig.position, desired, blend);
            Quaternion rotation = Quaternion.LookRotation(target - _cameraRig.position, Vector3.up);
            _cameraRig.rotation = Quaternion.Slerp(_cameraRig.rotation, rotation, blend);
        }

        private void RestoreDesktopCamera()
        {
            _hasDesktopCameraTarget = false;
            if (!_hasCameraRest || _cameraRig == null || IsXRDisplayActive()) return;
            _cameraRig.SetPositionAndRotation(_restCameraPosition, _restCameraRotation);
        }

        private Vector3 ResolveFocusPoint(List<LiquidContainer> focused)
        {
            if (focused != null && focused.Count > 0)
            {
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < focused.Count; i++) sum += focused[i].transform.position;
                return sum / focused.Count;
            }
            return FocusBenchOrigin();
        }

        private Vector3 FocusBenchOrigin()
        {
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            if (table != null) return table.transform.position + Vector3.up * 0.86f + Vector3.forward * 0.02f;
            return new Vector3(0f, 0.98f, 1.45f);
        }

        private void CreateFocusVisuals()
        {
            _focusRoot = new GameObject("VR Single Step Focus");
            _focusRing = _focusRoot.AddComponent<LineRenderer>();
            _focusRing.useWorldSpace = true;
            _focusRing.loop = true;
            _focusRing.positionCount = 48;
            _focusRing.widthMultiplier = 0.006f;
            _focusRing.numCapVertices = 3;
            Shader shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null) _focusRing.material = new Material(shader);

            GameObject lightObject = new GameObject("VR Single Step Focus Light");
            lightObject.transform.SetParent(_focusRoot.transform, false);
            _focusLight = lightObject.AddComponent<Light>();
            _focusLight.type = LightType.Point;
            _focusLight.range = 1.5f;
            _focusLight.intensity = 1.2f;
            _focusLight.shadows = LightShadows.None;
        }

        private void CreateHud()
        {
            GameObject canvasObject = new GameObject("VR Single Step HUD", typeof(Canvas), typeof(CanvasScaler));
            _hudCanvas = canvasObject.GetComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.WorldSpace;
            _hudCanvas.sortingOrder = 130;
            _hudCanvas.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 8f;
            canvasObject.transform.localScale = Vector3.one * 0.0019f;
            _hud = new GameObject("Step HUD", typeof(RectTransform), typeof(Image), typeof(Shadow), typeof(Outline));
            _hud.transform.SetParent(canvasObject.transform, false);
            RectTransform card = _hud.GetComponent<RectTransform>();
            card.sizeDelta = new Vector2(760f, 180f);
            Image image = _hud.GetComponent<Image>();
            image.sprite = VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.color = VRUIStyle.GlassPanelRaised;
            Shadow shadow = _hud.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0.015f, 0.06f, 0.82f);
            shadow.effectDistance = new Vector2(6f, -6f);
            Outline outline = _hud.GetComponent<Outline>();
            outline.effectColor = VRUIStyle.Hairline;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            _hudTitle = CreateHudText("StepTitle", _hud.transform, 26f, new Vector2(28f, -20f), new Vector2(704f, 36f));
            _hudBody = CreateHudText("StepBody", _hud.transform, 18f, new Vector2(28f, -62f), new Vector2(704f, 44f));
            GameObject inspectObject = new GameObject("CompleteInspectionButton", typeof(RectTransform), typeof(Image), typeof(Button));
            inspectObject.transform.SetParent(_hud.transform, false);
            RectTransform inspectRect = inspectObject.GetComponent<RectTransform>();
            inspectRect.anchorMin = new Vector2(1f, 0f);
            inspectRect.anchorMax = new Vector2(1f, 0f);
            inspectRect.pivot = new Vector2(1f, 0f);
            inspectRect.anchoredPosition = new Vector2(-24f, 36f);
            inspectRect.sizeDelta = new Vector2(180f, 34f);
            Image inspectImage = inspectObject.GetComponent<Image>();
            inspectImage.sprite = VRUIStyle.RoundedRect;
            inspectImage.type = Image.Type.Sliced;
            inspectImage.color = VRUIStyle.Accent;
            _inspectButton = inspectObject.GetComponent<Button>();
            _inspectButton.targetGraphic = inspectImage;
            VRUIStyle.ApplyToButton(_inspectButton);
            _inspectButton.onClick.AddListener(() => _flow?.CompleteInspectionStep());
            GameObject inspectLabel = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            inspectLabel.transform.SetParent(inspectObject.transform, false);
            RectTransform inspectLabelRect = inspectLabel.GetComponent<RectTransform>();
            inspectLabelRect.anchorMin = Vector2.zero;
            inspectLabelRect.anchorMax = Vector2.one;
            inspectLabelRect.offsetMin = Vector2.zero;
            inspectLabelRect.offsetMax = Vector2.zero;
            TextMeshProUGUI inspectText = inspectLabel.GetComponent<TextMeshProUGUI>();
            inspectText.font = VRUIStyle.GetValidFontAsset();
            inspectText.text = "完成检查";
            inspectText.fontSize = 16f;
            inspectText.alignment = TextAlignmentOptions.Center;
            inspectText.color = Color.white;
            inspectText.raycastTarget = false;
            inspectObject.SetActive(false);
            GameObject track = new GameObject("StepProgressTrack", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(_hud.transform, false);
            RectTransform trackRect = track.GetComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0f, 0f);
            trackRect.anchorMax = new Vector2(1f, 0f);
            trackRect.offsetMin = new Vector2(24f, 16f);
            trackRect.offsetMax = new Vector2(-24f, 22f);
            Image trackImage = track.GetComponent<Image>();
            trackImage.sprite = VRUIStyle.RoundedRect;
            trackImage.type = Image.Type.Sliced;
            trackImage.color = new Color(0.008f, 0.025f, 0.075f, 0.98f);
            GameObject fill = new GameObject("StepProgressFill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            _hudProgress = fill.GetComponent<Image>();
            _hudProgress.sprite = VRUIStyle.RoundedRect;
            _hudProgress.type = Image.Type.Filled;
            _hudProgress.fillMethod = Image.FillMethod.Horizontal;
            _hudProgress.fillOrigin = 0;
            _hudProgress.color = VRUIStyle.AccentBright;
            SetHud(false);
        }

        private static TMP_Text CreateHudText(string name, Transform parent, float size, Vector2 position, Vector2 dimensions)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            TMP_Text text = textObject.GetComponent<TMP_Text>();
            text.font = VRUIStyle.GetValidFontAsset();
            text.fontSize = size;
            text.color = VRUIStyle.PrimaryText;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        private void UpdateHud()
        {
            if (_flow == null || _flow.CurrentExperiment == null || !_flow.IsExperimentActive || _hudTitle == null) return;
            ExperimentStepData step = _flow.GetCurrentStepData();
            if (step == null) return;
            bool danger = step.isDangerous;
            _hudTitle.color = danger ? VRUIStyle.DangerBright : VRUIStyle.AccentBright;
            _hudTitle.text = "STEP " + (_flow.CurrentStepIndex + 1).ToString("00") + "  /  " + _flow.ActiveSteps.Count.ToString("00") + "   " + step.title;
            string action = string.IsNullOrWhiteSpace(step.requiredAction) ? "observe" : step.requiredAction.ToUpperInvariant();
            string safety = string.IsNullOrWhiteSpace(step.safetyNote) ? "按当前步骤操作，完成后进入下一帧" : step.safetyNote;
            _hudBody.text = action + "  |  " + safety + (allowKeyboardNext ? "  |  NEXT: N" : string.Empty);
            if (_inspectButton != null)
                _inspectButton.gameObject.SetActive(string.Equals(step.requiredAction, "inspect", StringComparison.OrdinalIgnoreCase));
            _hudProgress.fillAmount = Mathf.Clamp01(_flow.GetProgress());
            _hudProgress.color = danger ? VRUIStyle.DangerBright : VRUIStyle.AccentBright;
            SetHud(true);
            if (_hudCanvas != null && _camera != null)
            {
                _hudCanvas.worldCamera = _camera;
                Transform t = _hudCanvas.transform;
                Vector3 target = _camera.transform.position + _camera.transform.forward * 1.45f + Vector3.up * 0.30f;
                t.position = Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7f));
                Quaternion rotation = Quaternion.LookRotation(t.position - _camera.transform.position, Vector3.up);
                t.rotation = Quaternion.Slerp(t.rotation, rotation, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 9f));
            }
        }

        private void SetHud(bool visible)
        {
            if (_hud != null) _hud.SetActive(visible);
        }

        public void SetShowcaseMode(bool enabled)
        {
            if (enabled)
            {
                _moveDesktopCameraBeforeShowcase = moveDesktopCamera;
                moveDesktopCamera = false;
                _hasDesktopCameraTarget = false;
                SetHud(false);
            }
            else if (_flow != null && _flow.IsExperimentActive) UpdateHud();
            if (!enabled) moveDesktopCamera = _moveDesktopCameraBeforeShowcase;
        }

        private static void CreateLabel(GameObject root, string label, Color color)
        {
            GameObject labelRoot = new GameObject("Focused Reagent Label");
            labelRoot.transform.SetParent(root.transform, false);
            labelRoot.transform.localPosition = Vector3.up * 1.35f;
            TextMesh text = labelRoot.AddComponent<TextMesh>();
            text.text = label;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 30;
            text.characterSize = 0.002f;
            text.color = color.a > 0.01f ? color : Color.white;
            labelRoot.AddComponent<ReagentLabelBillboard>();
        }

        private static void SetMaterial(GameObject target, Color color, bool transparent)
        {
            Renderer renderer = target != null ? target.GetComponent<Renderer>() : null;
            if (renderer == null) return;
            Shader shader = Shader.Find(transparent ? "Legacy Shaders/Transparent/Diffuse" : "Standard");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) return;
            renderer.sharedMaterial = new Material(shader) { color = color };
        }
    }
}
