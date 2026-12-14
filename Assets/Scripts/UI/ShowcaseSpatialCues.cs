using System;
using TMPro;
using UnityEngine;
using ChemistryLab;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Adds a small world-space visual proof of the transfer direction during
    /// the scripted competition showcase. The director still owns timing and
    /// safety logic; this component only reads its visible phase label.
    /// </summary>
    public class ShowcaseSpatialCues : MonoBehaviour
    {
        private enum CueMode
        {
            Hidden,
            SafeTransfer,
            DangerousTransfer,
            SimulatedConsequence
        }

        [Header("Presentation")]
        [Tooltip("Only visible while the deterministic showcase phase card is on screen.")]
        public bool enabledForShowcase = true;
        [Range(0.005f, 0.05f)]
        public float lineWidth = 0.017f;
        [Range(0.12f, 0.8f)]
        public float labelLift = 0.42f;

        private const string WaterBeakerName = "Water Beaker";
        private const string AcidBeakerName = "Acid Beaker";
        private const string CaptureWaterName = "Reagent_Water";
        private const string CaptureAcidName = "Reagent_ConcentratedSulfuricAcid";
        private const int CircleSegments = 40;

        private GameObject _root;
        private LineRenderer _transferLine;
        private LineRenderer _arrowLeft;
        private LineRenderer _arrowRight;
        private LineRenderer _waterHalo;
        private LineRenderer _acidHalo;
        private LineRenderer _temperatureTrack;
        private LineRenderer _temperatureFill;
        private GameObject _flowMarker;
        private Renderer _flowMarkerRenderer;
        private TextMesh _caption;
        private TextMesh _telemetry;
        private TMP_Text _phaseText;
        private LiquidContainer _water;
        private LiquidContainer _acid;
        private CueMode _mode;
        private float _nextResolveTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (FindObjectOfType<ShowcaseSpatialCues>() != null) return;
            GameObject host = GameObject.Find("LabManager");
            if (host == null) host = new GameObject("LabManager");
            host.AddComponent<ShowcaseSpatialCues>();
        }

        private void Start()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (HasCaptureArgument())
            {
                // Capture mode uses the director's dedicated apparatus
                // stage. The authored spatial-cue lines target full station
                // geometry and become misleading when the station renderers
                // are intentionally hidden for a clean close-up.
                enabledForShowcase = false;
                return;
            }
            CreateVisuals();
            ApplyMode(CueMode.Hidden);
        }

        private static bool HasCaptureArgument()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], "-chemvr-capture", StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private void Update()
        {
            if (!enabledForShowcase)
            {
                ApplyMode(CueMode.Hidden);
                return;
            }

            if (Time.unscaledTime >= _nextResolveTime)
            {
                _nextResolveTime = Time.unscaledTime + 0.35f;
                ResolveReferences();
            }

            CueMode requested = ResolveMode();
            ApplyMode(requested);
            if (requested != CueMode.Hidden) UpdateGeometry(requested);
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root);
        }

        private void ResolveReferences()
        {
            if (_water == null)
                _water = HasCaptureArgument()
                    ? FindNamedContainer(CaptureWaterName)
                    : FindContainer(WaterBeakerName, LiquidType.Water);
            if (_acid == null)
                _acid = HasCaptureArgument()
                    ? FindNamedContainer(CaptureAcidName)
                    : FindContainer(AcidBeakerName, LiquidType.ConcentratedSulfuricAcid);

            if (_phaseText == null)
            {
                VRShowcaseDirector director = FindObjectOfType<VRShowcaseDirector>();
                if (director != null)
                {
                    Transform phase = director.transform.Find("ChemVR Showcase Overlay/ShowcaseStatus/Phase");
                    if (phase != null) _phaseText = phase.GetComponent<TMP_Text>();
                }
            }
        }

        private CueMode ResolveMode()
        {
            if (_phaseText == null || !_phaseText.gameObject.activeInHierarchy) return CueMode.Hidden;

            string phase = _phaseText.text ?? string.Empty;
            if (phase.IndexOf("CONSEQUENCE", StringComparison.OrdinalIgnoreCase) >= 0)
                return CueMode.SimulatedConsequence;
            if (phase.IndexOf("STEP 2", StringComparison.OrdinalIgnoreCase) >= 0 ||
                phase.IndexOf("STUDENT DECISION", StringComparison.OrdinalIgnoreCase) >= 0 ||
                // Keep the red transfer proof visible during the short gap
                // between the second confirmation and the first consequence
                // frame. The pour has been approved, but its visual-start
                // signal may arrive a few frames later on slower devices.
                phase.IndexOf("DANGER POUR CONFIRMED", StringComparison.OrdinalIgnoreCase) >= 0)
                return CueMode.DangerousTransfer;
            if (phase.IndexOf("STEP 1", StringComparison.OrdinalIgnoreCase) >= 0)
                return CueMode.SafeTransfer;
            return CueMode.Hidden;
        }

        private void CreateVisuals()
        {
            if (_root != null) return;

            _root = new GameObject("ChemVR Showcase Spatial Cues");
            _root.transform.SetParent(transform, false);
            _transferLine = CreateLine("Transfer Direction", lineWidth);
            _arrowLeft = CreateLine("Transfer Arrow Left", lineWidth * 0.9f);
            _arrowRight = CreateLine("Transfer Arrow Right", lineWidth * 0.9f);
            _waterHalo = CreateLine("Water Receiver Halo", lineWidth * 0.82f);
            _acidHalo = CreateLine("Acid Receiver Halo", lineWidth * 0.82f);
            _temperatureTrack = CreateLine("Temperature Track", lineWidth * 0.72f);
            _temperatureFill = CreateLine("Temperature Fill", lineWidth * 1.18f);
            _transferLine.transform.SetParent(_root.transform, false);
            _arrowLeft.transform.SetParent(_root.transform, false);
            _arrowRight.transform.SetParent(_root.transform, false);
            _waterHalo.transform.SetParent(_root.transform, false);
            _acidHalo.transform.SetParent(_root.transform, false);
            _temperatureTrack.transform.SetParent(_root.transform, false);
            _temperatureFill.transform.SetParent(_root.transform, false);
            _waterHalo.loop = true;
            _acidHalo.loop = true;
            _waterHalo.positionCount = CircleSegments;
            _acidHalo.positionCount = CircleSegments;

            GameObject label = new GameObject("Showcase Transfer Caption");
            label.transform.SetParent(_root.transform, false);
            _caption = label.AddComponent<TextMesh>();
            _caption.anchor = TextAnchor.MiddleCenter;
            _caption.alignment = TextAlignment.Center;
            _caption.fontSize = 34;
            _caption.characterSize = 0.0105f;
            _caption.fontStyle = FontStyle.Bold;
            _caption.richText = false;

            GameObject telemetry = new GameObject("Showcase AI Telemetry");
            telemetry.transform.SetParent(_root.transform, false);
            _telemetry = telemetry.AddComponent<TextMesh>();
            _telemetry.anchor = TextAnchor.UpperCenter;
            _telemetry.alignment = TextAlignment.Center;
            _telemetry.fontSize = 28;
            _telemetry.characterSize = 0.0075f;
            _telemetry.fontStyle = FontStyle.Bold;
            _telemetry.richText = false;
            // The top showcase overlay already carries the readable AI
            // telemetry. Keep these world-space captions disabled because a
            // TextMesh can become edge-on/vertical when the desktop camera
            // changes angle, obscuring the vessel in a recorded frame.
            _caption.gameObject.SetActive(false);
            _telemetry.gameObject.SetActive(false);

            _flowMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _flowMarker.name = "Animated Transfer Direction Marker";
            _flowMarker.transform.SetParent(_root.transform, false);
            Collider markerCollider = _flowMarker.GetComponent<Collider>();
            if (markerCollider != null) Destroy(markerCollider);
            _flowMarkerRenderer = _flowMarker.GetComponent<Renderer>();
            if (_flowMarkerRenderer != null)
            {
                Shader shader = Shader.Find("Unlit/Color");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Standard");
                if (shader != null) _flowMarkerRenderer.material = new Material(shader);
            }
        }

        private void ApplyMode(CueMode requested)
        {
            if (_root == null) CreateVisuals();
            if (_mode == requested && _root != null && _root.activeSelf == (requested != CueMode.Hidden)) return;

            _mode = requested;
            if (_root != null) _root.SetActive(requested != CueMode.Hidden);
        }

        private void UpdateGeometry(CueMode requested)
        {
            if (_water == null || _acid == null || _transferLine == null) return;

            bool safe = requested == CueMode.SafeTransfer;
            LiquidContainer source = safe ? _acid : _water;
            LiquidContainer receiver = safe ? _water : _acid;
            Color pathColor = safe ? new Color(0.20f, 0.93f, 0.92f, 0.98f) : new Color(1f, 0.20f, 0.12f, 0.98f);
            Color sourceColor = safe ? new Color(0.93f, 0.66f, 0.15f, 0.95f) : new Color(0.32f, 0.72f, 1f, 0.95f);
            Color receiverColor = requested == CueMode.SimulatedConsequence
                ? new Color(1f, 0.15f, 0.08f, 0.98f)
                : pathColor;
            float pulse = 0.86f + 0.14f * Mathf.Sin(Time.unscaledTime *
                (requested == CueMode.DangerousTransfer || requested == CueMode.SimulatedConsequence ? 6.5f : 3.4f));
            pathColor.a = pulse;
            receiverColor.a = pulse;
            sourceColor.a = Mathf.Lerp(0.78f, 0.98f, pulse);
            _transferLine.widthMultiplier = lineWidth * (0.92f + 0.12f * pulse);
            _arrowLeft.widthMultiplier = lineWidth * 0.9f * (0.92f + 0.12f * pulse);
            _arrowRight.widthMultiplier = lineWidth * 0.9f * (0.92f + 0.12f * pulse);

            Vector3 sourceTop = GetTop(source) + Vector3.up * 0.035f;
            Vector3 receiverTop = GetTop(receiver) + Vector3.up * 0.035f;
            DrawTransferArc(sourceTop, receiverTop, pathColor);
            UpdateFlowMarker(sourceTop, receiverTop, pathColor, requested);
            DrawHalo(_waterHalo, GetBase(_water), _water, _water == receiver ? receiverColor : sourceColor);
            DrawHalo(_acidHalo, GetBase(_acid), _acid, _acid == receiver ? receiverColor : sourceColor);
            DrawTemperatureGauge(receiver, receiverColor, requested);

            Vector3 midpoint = (sourceTop + receiverTop) * 0.5f + Vector3.up * labelLift;
            _caption.transform.position = midpoint;
            FaceCamera(_caption.transform);
            _caption.color = pathColor;
            _caption.text = requested == CueMode.SafeTransfer
                ? "SAFE: H2SO4 -> H2O"
                : requested == CueMode.DangerousTransfer
                    ? "RISK: H2O -> H2SO4"
                    : "SIMULATED CONSEQUENCE";

            if (_telemetry != null)
            {
                float measuredTemperature = Mathf.Max(0f, receiver.temperature);
                string risk = requested == CueMode.SafeTransfer ? "0/3" : "3/3 CRITICAL";
                string state = requested == CueMode.SimulatedConsequence ? "VIRTUAL OUTCOME" : "LIVE";
                _telemetry.transform.position = midpoint + Vector3.up * 0.13f;
                FaceCamera(_telemetry.transform);
                _telemetry.color = requested == CueMode.SafeTransfer
                    ? new Color(0.68f, 0.96f, 1f, 0.98f)
                    : new Color(1f, 0.72f, 0.24f, 0.98f);
                _telemetry.text = "AI OPERATION MONITOR  |  " + state +
                    "\nTEMP " + measuredTemperature.ToString("0") + " C  |  RISK " + risk;
            }
        }

        private void UpdateFlowMarker(Vector3 start, Vector3 end, Color color, CueMode requested)
        {
            if (_flowMarker == null) return;

            float distance = Vector3.Distance(start, end);
            Vector3 control = (start + end) * 0.5f + Vector3.up * Mathf.Clamp(distance * 0.34f, 0.16f, 0.42f);
            float speed = requested == CueMode.SafeTransfer ? 0.42f : 0.72f;
            float t = Mathf.Repeat(Time.unscaledTime * speed, 1f);
            _flowMarker.transform.position = QuadraticBezier(start, control, end, t);
            float markerPulse = 0.018f + 0.006f * (Mathf.Sin(Time.unscaledTime * 7f) * 0.5f + 0.5f);
            _flowMarker.transform.localScale = Vector3.one * markerPulse;
            if (_flowMarkerRenderer != null && _flowMarkerRenderer.material != null)
            {
                if (_flowMarkerRenderer.material.HasProperty("_Color"))
                    _flowMarkerRenderer.material.SetColor("_Color", color);
                else
                    _flowMarkerRenderer.material.color = color;
            }
        }

        private void DrawTemperatureGauge(LiquidContainer receiver, Color color, CueMode requested)
        {
            if (receiver == null || _temperatureTrack == null || _temperatureFill == null) return;

            Vector3 basePosition = GetBase(receiver) + CameraRightOnFloor() * (GetRadius(receiver) * 1.45f);
            float height = Mathf.Clamp(GetTop(receiver).y - GetBase(receiver).y, 0.24f, 0.52f);
            Vector3 topPosition = basePosition + Vector3.up * height;
            float normalizedTemperature = Mathf.InverseLerp(20f, 100f, receiver.temperature);
            if (requested == CueMode.SimulatedConsequence)
                normalizedTemperature = Mathf.Max(normalizedTemperature, 0.86f);

            _temperatureTrack.positionCount = 2;
            _temperatureTrack.SetPosition(0, basePosition);
            _temperatureTrack.SetPosition(1, topPosition);
            _temperatureTrack.startColor = new Color(0.12f, 0.18f, 0.20f, 0.88f);
            _temperatureTrack.endColor = new Color(0.28f, 0.34f, 0.36f, 0.88f);

            Color heatColor = Color.Lerp(new Color(0.20f, 0.82f, 1f, 0.98f), new Color(1f, 0.12f, 0.05f, 0.98f), normalizedTemperature);
            _temperatureFill.positionCount = 2;
            _temperatureFill.SetPosition(0, basePosition);
            _temperatureFill.SetPosition(1, Vector3.Lerp(basePosition, topPosition, Mathf.Clamp01(normalizedTemperature)));
            _temperatureFill.startColor = heatColor;
            _temperatureFill.endColor = requested == CueMode.SafeTransfer ? color : heatColor;
        }

        private static Vector3 CameraRightOnFloor()
        {
            Camera camera = Camera.main;
            if (camera == null) return Vector3.right;
            Vector3 right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
            return right.sqrMagnitude > 0.001f ? right : Vector3.right;
        }

        private void DrawTransferArc(Vector3 start, Vector3 end, Color color)
        {
            const int points = 18;
            float distance = Vector3.Distance(start, end);
            Vector3 control = (start + end) * 0.5f + Vector3.up * Mathf.Clamp(distance * 0.34f, 0.16f, 0.42f);
            _transferLine.positionCount = points;
            _transferLine.startColor = color;
            _transferLine.endColor = color;

            for (int i = 0; i < points; i++)
            {
                float t = i / (float)(points - 1);
                _transferLine.SetPosition(i, QuadraticBezier(start, control, end, t));
            }

            Vector3 direction = (end - QuadraticBezier(start, control, end, 0.87f)).normalized;
            Vector3 sideways = Vector3.Cross(Vector3.up, direction).normalized;
            if (sideways.sqrMagnitude < 0.001f) sideways = Vector3.right;
            float arrowSize = Mathf.Clamp(distance * 0.13f, 0.06f, 0.12f);
            _arrowLeft.startColor = color;
            _arrowLeft.endColor = color;
            _arrowRight.startColor = color;
            _arrowRight.endColor = color;
            _arrowLeft.positionCount = 2;
            _arrowRight.positionCount = 2;
            _arrowLeft.SetPosition(0, end);
            _arrowLeft.SetPosition(1, end - direction * arrowSize + sideways * arrowSize * 0.55f);
            _arrowRight.SetPosition(0, end);
            _arrowRight.SetPosition(1, end - direction * arrowSize - sideways * arrowSize * 0.55f);
        }

        private static void DrawHalo(LineRenderer line, Vector3 center, LiquidContainer container, Color color)
        {
            if (line == null || container == null) return;
            float radius = GetRadius(container) * 1.12f;
            for (int i = 0; i < CircleSegments; i++)
            {
                float angle = i / (float)CircleSegments * Mathf.PI * 2f;
                line.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, 0.006f, Mathf.Sin(angle) * radius));
            }
            line.startColor = color;
            line.endColor = color;
        }

        private static LineRenderer CreateLine(string name, float width)
        {
            GameObject go = new GameObject(name);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.widthMultiplier = width;
            line.numCapVertices = 4;
            line.numCornerVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            Shader shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null) line.material = new Material(shader);
            return line;
        }

        private static LiquidContainer FindContainer(string preferredName, LiquidType type)
        {
            GameObject preferred = GameObject.Find(preferredName);
            LiquidContainer named = preferred != null ? preferred.GetComponent<LiquidContainer>() : null;
            if (named != null) return named;

            LiquidContainer[] containers = FindObjectsOfType<LiquidContainer>(true);
            for (int i = 0; i < containers.Length; i++)
                if (containers[i] != null && containers[i].type == type) return containers[i];
            return null;
        }

        private static LiquidContainer FindNamedContainer(string objectName)
        {
            GameObject preferred = GameObject.Find(objectName);
            return preferred != null ? preferred.GetComponentInChildren<LiquidContainer>(true) : null;
        }

        private static Vector3 GetTop(LiquidContainer container)
        {
            Renderer renderer = container != null ? container.GetComponent<Renderer>() : null;
            return renderer != null
                ? new Vector3(renderer.bounds.center.x, renderer.bounds.max.y, renderer.bounds.center.z)
                : container.transform.position + Vector3.up * 0.22f;
        }

        private static Vector3 GetBase(LiquidContainer container)
        {
            Renderer renderer = container != null ? container.GetComponent<Renderer>() : null;
            return renderer != null
                ? new Vector3(renderer.bounds.center.x, renderer.bounds.min.y, renderer.bounds.center.z)
                : container.transform.position;
        }

        private static float GetRadius(LiquidContainer container)
        {
            Renderer renderer = container != null ? container.GetComponent<Renderer>() : null;
            if (renderer == null) return 0.12f;
            Bounds bounds = renderer.bounds;
            return Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), 0.08f, 0.42f);
        }

        private static Vector3 QuadraticBezier(Vector3 start, Vector3 control, Vector3 end, float t)
        {
            float inv = 1f - t;
            return inv * inv * start + 2f * inv * t * control + t * t * end;
        }

        private static void FaceCamera(Transform target)
        {
            Camera camera = Camera.main;
            if (camera == null || target == null) return;
            // TextMesh faces its local +Z side. Look back toward the camera;
            // the previous inverse direction made captions appear mirrored or
            // edge-on in the desktop mirror and obscured the reaction vessel.
            Vector3 direction = camera.transform.position - target.position;
            if (direction.sqrMagnitude > 0.0001f)
                target.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }
    }
}
