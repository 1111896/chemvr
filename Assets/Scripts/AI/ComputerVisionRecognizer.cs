using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ChemistryLab;
using ChemistryLab.Core;
using ChemistryLab.Interaction;

namespace ChemistryLab.AI
{
    public enum OperationGesture
    {
        None,
        Pouring,
        Stirring,
        Heating,
        Grabbing,
        Releasing,
        Inspecting,
        Measuring,
        Mixing,
        Dropping,
        Filtering
    }

    public enum EquipmentCategory
    {
        Unknown,
        Beaker,
        Flask,
        TestTube,
        GraduatedCylinder,
        SpiritLamp,
        Dropper,
        Funnel,
        StirringRod,
        Crucible,
        TestTubeRack,
        ReagentBottle,
        Balance,
        Thermometer
    }

    [Serializable]
    public class VisionDetection
    {
        public string objectId;
        public string objectName;
        public EquipmentCategory category;
        public Vector3 position;
        public Quaternion rotation;
        public float tiltAngle;
        public float distanceToHand;
        public bool isHeld;
        public bool isDangerous;
        public LiquidType liquidType;
        public float liquidVolume;
        public float temperature;
        public float confidence;
        public DateTime detectedAt;
    }

    [Serializable]
    public class OperationEvent
    {
        public string runId;
        public OperationGesture gesture;
        public string description;
        public VisionDetection sourceObject;
        public VisionDetection targetObject;
        public float duration;
        public float intensity;
        public bool isDangerous;
        public string dangerReason;
        public DateTime timestamp;
    }

    public class ComputerVisionRecognizer : MonoBehaviour
    {
        public static ComputerVisionRecognizer instance;

        void Awake()
        {
            if (instance == null) instance = this;
            else Destroy(gameObject);

            AppConfig config = AppConfig.Load();
            // Scene-authored values may still contain the old `/api/vr` path,
            // or localhost (which points back to Quest on a real headset).
            // Keep explicit non-local custom endpoints, but centralize all
            // default/legacy endpoints through AppConfig.
            if (IsLegacyOrLocalEndpoint(visionUploadEndpoint))
                visionUploadEndpoint = config.VisionUploadUrl;
            if (IsLegacyOrLocalEndpoint(opencvAnalyzeEndpoint))
                opencvAnalyzeEndpoint = config.VisionAnalyzeUrl;
            if (IsLegacyOrLocalEndpoint(opencvFrameEndpoint))
                opencvFrameEndpoint = config.VisionFrameUrl;

            BackendConnectionProbe.EnsureExists();
        }

        private static bool IsLegacyOrLocalEndpoint(string endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint)) return true;

            string normalized = endpoint.Trim();
            // `/api/vr` was used before Spring's version prefix was enabled.
            if (normalized.IndexOf("/api/vr/", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri)) return true;
            return uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                   uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                   uri.Host.Equals("0.0.0.0", StringComparison.OrdinalIgnoreCase);
        }

        [Header("Detection Settings")]
        public float detectionRadius = 3f;
        public float gestureRecognitionInterval = 0.1f;
        public float pourAngleThreshold = 30f;
        public float stirSpeedThreshold = 0.3f;
        public float heatProximityThreshold = 0.2f;
        public float inspectionHoldTime = 2f;
        public float confidenceThreshold = 0.6f;

        [Header("Tracking")]
        public Transform leftHand;
        public Transform rightHand;
        public Transform headTransform;

        [Header("Vision Output")]
        public bool enableDebugVisualization = true;
        public bool enableDebugLogs = false;
        public int maxDetectionHistory = 50;

        [Header("Backend Integration")]
        public string visionUploadEndpoint = "http://localhost:8080/api/v1/vr/vision/upload";
        public string opencvAnalyzeEndpoint = "http://localhost:8080/api/v1/vr/vision/analyze";
        public string opencvFrameEndpoint = "http://localhost:8080/api/v1/vr/vision/frame";
        public float uploadInterval = 2f;
        public bool enableOpenCVBackend = true;
        public float opencvAnalyzeInterval = 5f;
        public int cameraCaptureWidth = 640;
        public int cameraCaptureHeight = 480;

        private Dictionary<string, VisionDetection> currentDetections = new Dictionary<string, VisionDetection>();
        private List<OperationEvent> operationEvents = new List<OperationEvent>();
        private Dictionary<string, float> holdTimers = new Dictionary<string, float>();
        private Dictionary<string, Vector3> previousPositions = new Dictionary<string, Vector3>();
        private Dictionary<string, Quaternion> previousRotations = new Dictionary<string, Quaternion>();
        private Coroutine recognitionCoroutine;
        private Coroutine uploadCoroutine;
        private Coroutine opencvAnalyzeCoroutine;
        private WebCamTexture webcamTexture;
        private bool webcamInitialized = false;
        private bool cameraPermissionRequestPending = false;
        private bool cameraPermissionDenied = false;
        private bool opencvBackendUnavailable = false;
        private bool opencvBackendWarningLogged = false;
        private string trackedRunId = null;

        // The camera stream and local gesture detector must report against the
        // same short-lived run boundary as the rest of the VR telemetry.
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

        private OperationGesture lastDetectedGesture = OperationGesture.None;
        private float gestureStartTime = 0f;
        private VisionDetection currentSourceObject;
        private VisionDetection currentTargetObject;

        public event Action<OperationEvent> OnOperationDetected;
        public event Action<VisionDetection> OnObjectDetected;
        public event Action<OperationGesture> OnGestureChanged;

        void Start()
        {
            // Desktop evidence capture must remain deterministic on machines
            // without a physical webcam. Local scene recognition still runs;
            // only the optional WebCamTexture/OpenCV path is disabled.
            if (HasCaptureArgument())
                enableOpenCVBackend = false;

            FindHands();
            recognitionCoroutine = StartCoroutine(ContinuousRecognition());
            uploadCoroutine = StartCoroutine(PeriodicUpload());


            if (enableOpenCVBackend && WebCamTexture.devices != null && WebCamTexture.devices.Length > 0)
            {
                opencvAnalyzeCoroutine = StartCoroutine(PeriodicOpenCVAnalysis());
            }
            else if (enableOpenCVBackend && enableDebugLogs)
            {
                Debug.Log("[OpenCV] No webcam device found; backend vision analysis will remain idle.");
            }
        }

        private void FindHands()
        {
            if (leftHand == null || rightHand == null)
            {
                var actionControllers = FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>();
                foreach (var ctrl in actionControllers)
                {
                    string ctrlName = ctrl.name.ToLower();
                    if (ctrlName.Contains("left"))
                        leftHand = ctrl.transform;
                    else if (ctrlName.Contains("right"))
                        rightHand = ctrl.transform;
                }
            }

            if (headTransform == null)
            {
                Camera mainCam = Camera.main;
                if (mainCam != null) headTransform = mainCam.transform;
            }
        }

        private IEnumerator ContinuousRecognition()
        {
            while (true)
            {
                yield return new WaitForSeconds(gestureRecognitionInterval);

                EnsureRunBoundary();
                ScanEnvironment();
                RecognizeGestures();
                AnalyzeOperationSafety();
            }
        }

        private static bool HasCaptureArgument()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-chemvr-capture", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void EnsureRunBoundary()
        {
            string currentRunId = CurrentRunId();
            if (trackedRunId == currentRunId) return;

            // A showcase replay starts a new telemetry run without recreating
            // this persistent recognizer. Drop prior events so they cannot be
            // uploaded or safety-evaluated under the new run identifier.
            trackedRunId = currentRunId;
            operationEvents.Clear();
            currentDetections.Clear();
            holdTimers.Clear();
            previousPositions.Clear();
            previousRotations.Clear();
            lastDetectedGesture = OperationGesture.None;
            currentSourceObject = null;
            currentTargetObject = null;
        }

        private void ScanEnvironment()
        {
            Collider[] nearbyObjects = Physics.OverlapSphere(
                headTransform != null ? headTransform.position : transform.position,
                detectionRadius);

            foreach (var col in nearbyObjects)
            {
                GameObject obj = col.gameObject;
                LiquidContainer container = col.GetComponentInParent<LiquidContainer>();
                EquipmentCategory category = ClassifyEquipment(obj.name);

                if (container == null && category == EquipmentCategory.Unknown)
                {
                    continue;
                }

                string objId = obj.GetInstanceID().ToString();

                VisionDetection detection = new VisionDetection
                {
                    objectId = objId,
                    objectName = obj.name,
                    category = category,
                    position = obj.transform.position,
                    rotation = obj.transform.rotation,
                    tiltAngle = Vector3.Angle(obj.transform.up, Vector3.up),
                    distanceToHand = GetDistanceToNearestHand(obj.transform.position),
                    isHeld = IsObjectHeld(obj),
                    liquidType = container != null ? container.type : LiquidType.None,
                    liquidVolume = container != null ? container.volume : 0f,
                    temperature = container != null ? container.temperature : 25f,
                    confidence = CalculateDetectionConfidence(container, obj),
                    detectedAt = DateTime.Now
                };

                currentDetections[objId] = detection;
                OnObjectDetected?.Invoke(detection);

                TrackObjectMovement(objId, obj.transform);
            }

            CleanStaleDetections();
        }
        private EquipmentCategory ClassifyEquipment(string objectName)
        {
            string nameLower = objectName.ToLower();

            if (nameLower.Contains("beaker")) return EquipmentCategory.Beaker;
            if (nameLower.Contains("erlenmeyer") || nameLower.Contains("flask"))
                return EquipmentCategory.Flask;
            if (nameLower.Contains("test_tube") || nameLower.Contains("testtube"))
                return EquipmentCategory.TestTube;
            if (nameLower.Contains("graduated") || nameLower.Contains("cylinder"))
                return EquipmentCategory.GraduatedCylinder;
            if (nameLower.Contains("lamp") || nameLower.Contains("spirit"))
                return EquipmentCategory.SpiritLamp;
            if (nameLower.Contains("dropper") || nameLower.Contains("pipette"))
                return EquipmentCategory.Dropper;
            if (nameLower.Contains("funnel")) return EquipmentCategory.Funnel;
            if (nameLower.Contains("stirring") || nameLower.Contains("rod") || nameLower.Contains("glass_rod"))
                return EquipmentCategory.StirringRod;
            if (nameLower.Contains("crucible")) return EquipmentCategory.Crucible;
            if (nameLower.Contains("rack")) return EquipmentCategory.TestTubeRack;
            if (nameLower.Contains("reagent") || nameLower.Contains("bottle"))
                return EquipmentCategory.ReagentBottle;
            if (nameLower.Contains("balance") || nameLower.Contains("scale"))
                return EquipmentCategory.Balance;
            if (nameLower.Contains("thermometer") || nameLower.Contains("temp"))
                return EquipmentCategory.Thermometer;

            return EquipmentCategory.Unknown;
        }

        private void TrackObjectMovement(string objId, Transform objTransform)
        {
            Vector3 currentPos = objTransform.position;
            Quaternion currentRot = objTransform.rotation;

            if (previousPositions.ContainsKey(objId))
            {
                Vector3 prevPos = previousPositions[objId];
                Quaternion prevRot = previousRotations[objId];

                float moveSpeed = Vector3.Distance(currentPos, prevPos) / Time.deltaTime;
                float rotSpeed = Quaternion.Angle(currentRot, prevRot) / Time.deltaTime;

                if (currentDetections.ContainsKey(objId))
                {
                    var det = currentDetections[objId];
                    if (det.isHeld && moveSpeed < 0.01f && rotSpeed < 1f)
                    {
                        if (!holdTimers.ContainsKey(objId))
                            holdTimers[objId] = 0f;
                        holdTimers[objId] += Time.deltaTime;
                    }
                    else
                    {
                        holdTimers[objId] = 0f;
                    }
                }
            }

            previousPositions[objId] = currentPos;
            previousRotations[objId] = currentRot;
        }

        private void RecognizeGestures()
        {
            OperationGesture detectedGesture = OperationGesture.None;
            VisionDetection source = null;
            VisionDetection target = null;
            string description = "";
            float intensity = 0f;

            foreach (var kvp in currentDetections)
            {
                VisionDetection det = kvp.Value;

                if (det.tiltAngle > pourAngleThreshold && det.isHeld && det.liquidVolume > 0)
                {
                    detectedGesture = OperationGesture.Pouring;
                    source = det;
                    target = FindTargetBelow(det);
                    intensity = Mathf.InverseLerp(pourAngleThreshold, 90f, det.tiltAngle);
                    description = $"将{LiquidContainer.GetLiquidName(det.liquidType)} 从{det.objectName} 倒出";
                    break;
                }

                if (det.category == EquipmentCategory.StirringRod && det.isHeld)
                {
                    string objId = det.objectId;
                    if (previousPositions.ContainsKey(objId))
                    {
                        float moveSpeed = Vector3.Distance(det.position, previousPositions[objId]) / Time.deltaTime;
                        if (moveSpeed > stirSpeedThreshold)
                        {
                            detectedGesture = OperationGesture.Stirring;
                            source = det;
                            target = FindContainerNear(det);
                            intensity = Mathf.InverseLerp(stirSpeedThreshold, 5f, moveSpeed);
                            description = "用玻璃棒搅拌";
                            break;
                        }
                    }
                }

                if (det.category == EquipmentCategory.SpiritLamp)
                {
                    float distToContainer = FindNearestContainerDistance(det);
                    if (distToContainer < heatProximityThreshold)
                    {
                        detectedGesture = OperationGesture.Heating;
                        source = det;
                        target = FindNearestContainer(det);
                        intensity = 1f - (distToContainer / heatProximityThreshold);
                        description = "使用酒精灯加热";
                        break;
                    }
                }

                if (det.category == EquipmentCategory.Dropper && det.isHeld)
                {
                    detectedGesture = OperationGesture.Dropping;
                    source = det;
                    target = FindContainerNear(det);
                    description = "使用滴管滴加";
                    break;
                }

                if (det.isHeld && holdTimers.ContainsKey(det.objectId) && holdTimers[det.objectId] > inspectionHoldTime)
                {
                    detectedGesture = OperationGesture.Inspecting;
                    source = det;
                    description = $"观察 {det.objectName}";
                    break;
                }
            }

            if (detectedGesture != OperationGesture.None && detectedGesture != lastDetectedGesture)
            {
                OperationEvent evt = new OperationEvent
                {
                    runId = CurrentRunId(),
                    gesture = detectedGesture,
                    description = description,
                    sourceObject = source,
                    targetObject = target,
                    duration = 0f,
                    intensity = intensity,
                    isDangerous = false,
                    dangerReason = "",
                    timestamp = DateTime.Now
                };

                operationEvents.Add(evt);
                if (operationEvents.Count > maxDetectionHistory)
                    operationEvents.RemoveAt(0);

                OnOperationDetected?.Invoke(evt);
                OnGestureChanged?.Invoke(detectedGesture);

                gestureStartTime = Time.time;
                currentSourceObject = source;
                currentTargetObject = target;
            }

            if (detectedGesture != OperationGesture.None && detectedGesture == lastDetectedGesture)
            {
                if (operationEvents.Count > 0)
                {
                    var lastEvent = operationEvents[operationEvents.Count - 1];
                    lastEvent.duration = Time.time - gestureStartTime;
                }
            }

            lastDetectedGesture = detectedGesture;
        }

        private void AnalyzeOperationSafety()
        {
            if (lastDetectedGesture == OperationGesture.None) return;

            foreach (var evt in operationEvents)
            {
                if (evt.isDangerous) continue;

                bool dangerFound = false;
                string reason = "";

                if (evt.gesture == OperationGesture.Pouring && evt.sourceObject != null && evt.targetObject != null)
                {
                    if (evt.sourceObject.liquidType == LiquidType.Water &&
                        evt.targetObject.liquidType == LiquidType.ConcentratedSulfuricAcid)
                    {
                        dangerFound = true;
                        reason = "水倒入浓硫酸！会导致剧烈飞溅！";
                    }

                    if (evt.sourceObject.liquidType == LiquidType.ConcentratedSulfuricAcid &&
                        evt.targetObject.liquidType == LiquidType.Water &&
                        evt.intensity > 0.8f)
                    {
                        dangerFound = true;
                        reason = "浓硫酸倒入速度过快，应沿容器壁缓慢加入";
                    }

                    if ((evt.sourceObject.liquidType == LiquidType.PotassiumPermanganate &&
                         evt.targetObject.liquidType == LiquidType.HydrogenPeroxide) ||
                        (evt.sourceObject.liquidType == LiquidType.HydrogenPeroxide &&
                         evt.targetObject.liquidType == LiquidType.PotassiumPermanganate))
                    {
                        dangerFound = true;
                        reason = "高锰酸钾与过氧化氢剧烈反应，可能喷溅";
                    }
                }

                if (evt.gesture == OperationGesture.Heating)
                {
                    if (evt.targetObject != null &&
                        (evt.targetObject.category == EquipmentCategory.GraduatedCylinder))
                    {
                        dangerFound = true;
                        reason = "量筒不可直接加热，会导致玻璃炸裂";
                    }

                    if (evt.sourceObject != null && evt.sourceObject.liquidType != LiquidType.None)
                    {
                        if (evt.sourceObject.liquidType == LiquidType.Ethanol)
                        {
                            dangerFound = true;
                            reason = "乙醇易燃，加热时需格外小心";
                        }
                    }
                }

                if (evt.gesture == OperationGesture.Pouring && evt.sourceObject != null)
                {
                    if (evt.sourceObject.category == EquipmentCategory.GraduatedCylinder &&
                        evt.sourceObject.temperature > 40f)
                    {
                        dangerFound = true;
                        reason = "量筒不可用于配制溶液或加热后倒液";
                    }
                }

                if (dangerFound)
                {
                    evt.isDangerous = true;
                    evt.dangerReason = reason;

                    if (ServiceLocator.Get<ExperimentMonitor>() != null)
                    {
                        ServiceLocator.Get<ExperimentMonitor>().TriggerDanger(reason,
                            evt.sourceObject != null ? evt.sourceObject.position : Vector3.zero,
                            true);
                    }

                    if (ServiceLocator.Get<VRHapticsManager>() != null)
                    {
                        ServiceLocator.Get<VRHapticsManager>().SendDangerHaptic();
                    }
                }
            }
        }

        private VisionDetection FindTargetBelow(VisionDetection source)
        {
            VisionDetection bestTarget = null;
            float bestDist = float.MaxValue;

            foreach (var kvp in currentDetections)
            {
                VisionDetection det = kvp.Value;
                if (det.objectId == source.objectId) continue;

                if (det.position.y < source.position.y)
                {
                    float horizontalDist = Vector3.Distance(
                        new Vector3(source.position.x, 0, source.position.z),
                        new Vector3(det.position.x, 0, det.position.z));

                    if (horizontalDist < 0.3f && horizontalDist < bestDist)
                    {
                        bestDist = horizontalDist;
                        bestTarget = det;
                    }
                }
            }

            return bestTarget;
        }

        private VisionDetection FindContainerNear(VisionDetection tool)
        {
            VisionDetection bestTarget = null;
            float bestDist = float.MaxValue;

            foreach (var kvp in currentDetections)
            {
                VisionDetection det = kvp.Value;
                if (det.objectId == tool.objectId) continue;

                if (det.liquidVolume > 0 || det.category == EquipmentCategory.Beaker ||
                    det.category == EquipmentCategory.Flask || det.category == EquipmentCategory.TestTube)
                {
                    float dist = Vector3.Distance(tool.position, det.position);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestTarget = det;
                    }
                }
            }

            return bestTarget;
        }

        private VisionDetection FindNearestContainer(VisionDetection source)
        {
            VisionDetection bestTarget = null;
            float bestDist = float.MaxValue;

            foreach (var kvp in currentDetections)
            {
                VisionDetection det = kvp.Value;
                if (det.objectId == source.objectId) continue;

                if (det.liquidVolume > 0)
                {
                    float dist = Vector3.Distance(source.position, det.position);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestTarget = det;
                    }
                }
            }

            return bestTarget;
        }

        private float FindNearestContainerDistance(VisionDetection source)
        {
            VisionDetection nearest = FindNearestContainer(source);
            return nearest != null ? Vector3.Distance(source.position, nearest.position) : float.MaxValue;
        }

        private float GetDistanceToNearestHand(Vector3 position)
        {
            float leftDist = leftHand != null ? Vector3.Distance(position, leftHand.position) : float.MaxValue;
            float rightDist = rightHand != null ? Vector3.Distance(position, rightHand.position) : float.MaxValue;
            return Mathf.Min(leftDist, rightDist);
        }

        private bool IsObjectHeld(GameObject obj)
        {
            var grabInteractable = obj.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            return grabInteractable != null && grabInteractable.isSelected;
        }

        private float CalculateDetectionConfidence(LiquidContainer container, GameObject obj)
        {
            float confidence = 0.5f;

            float distToHand = GetDistanceToNearestHand(obj.transform.position);
            if (distToHand < 0.5f) confidence += 0.3f;
            else if (distToHand < 1f) confidence += 0.15f;

            if (IsObjectHeld(obj)) confidence += 0.2f;

            if (container != null && container.volume > 0) confidence += 0.1f;

            return Mathf.Clamp01(confidence);
        }
        private void CleanStaleDetections()
        {
            List<string> staleKeys = new List<string>();
            DateTime threshold = DateTime.Now.AddSeconds(-2);

            foreach (var kvp in currentDetections)
            {
                if (kvp.Value.detectedAt < threshold)
                    staleKeys.Add(kvp.Key);
            }

            foreach (string key in staleKeys)
            {
                currentDetections.Remove(key);
                previousPositions.Remove(key);
                previousRotations.Remove(key);
                holdTimers.Remove(key);
            }
        }

        private IEnumerator PeriodicUpload()
        {
            while (true)
            {
                yield return new WaitForSeconds(uploadInterval);

                if (operationEvents.Count > 0)
                {
                    yield return StartCoroutine(UploadVisionData());
                }
            }
        }

        private IEnumerator UploadVisionData()
        {
            string runId = CurrentRunId();
            var recentEvents = operationEvents.FindAll(e =>
                (string.IsNullOrEmpty(runId) || e.runId == runId) &&
                (DateTime.Now - e.timestamp).TotalSeconds < uploadInterval * 2);

            if (recentEvents.Count == 0) yield break;

            var payload = new VisionTelemetryPayload
            {
                studentId = CurrentStudentId(),
                experimentId = CurrentExperimentId(),
                runId = runId,
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                gestureCount = recentEvents.Count,
                dangerCount = recentEvents.FindAll(e => e.isDangerous).Count,
                currentGesture = lastDetectedGesture.ToString(),
                detectedObjects = currentDetections.Count
            };
            string jsonData = JsonUtility.ToJson(payload);

            using (UnityEngine.Networking.UnityWebRequest www =
                   new UnityEngine.Networking.UnityWebRequest(visionUploadEndpoint, "POST"))
            {
                byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonData);
                www.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(bodyRaw);
                www.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                www.timeout = 5;

                yield return www.SendWebRequest();

                if (www.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("Vision data upload failed: " + www.error);
                }
            }
        }

        public OperationGesture GetCurrentGesture()
        {
            return lastDetectedGesture;
        }

        public List<VisionDetection> GetCurrentDetections()
        {
            return new List<VisionDetection>(currentDetections.Values);
        }

        public List<OperationEvent> GetRecentEvents(int count = 10)
        {
            int start = Mathf.Max(0, operationEvents.Count - count);
            return operationEvents.GetRange(start, operationEvents.Count - start);
        }

        public Dictionary<EquipmentCategory, int> GetEquipmentStatistics()
        {
            Dictionary<EquipmentCategory, int> stats = new Dictionary<EquipmentCategory, int>();
            foreach (var det in currentDetections.Values)
            {
                if (!stats.ContainsKey(det.category))
                    stats[det.category] = 0;
                stats[det.category]++;
            }
            return stats;
        }

        void OnDrawGizmosSelected()
        {
            if (!enableDebugVisualization) return;

            Gizmos.color = new Color(0, 1, 0, 0.1f);
            Gizmos.DrawWireSphere(
                headTransform != null ? headTransform.position : transform.position,
                detectionRadius);

            foreach (var kvp in currentDetections)
            {
                VisionDetection det = kvp.Value;
                Gizmos.color = det.isDangerous ? Color.red : Color.green;
                Gizmos.DrawWireSphere(det.position, 0.05f);

                if (det.isHeld)
                {
                    Gizmos.color = Color.cyan;
                    Gizmos.DrawLine(det.position, GetNearestHandPosition(det.position));
                }
            }
        }

        private Vector3 GetNearestHandPosition(Vector3 pos)
        {
            float leftDist = leftHand != null ? Vector3.Distance(pos, leftHand.position) : float.MaxValue;
            float rightDist = rightHand != null ? Vector3.Distance(pos, rightHand.position) : float.MaxValue;
            return leftDist < rightDist && leftHand != null ? leftHand.position :
                   rightHand != null ? rightHand.position : pos;
        }

        private IEnumerator PeriodicOpenCVAnalysis()
        {
            yield return new WaitForSeconds(2f);

            while (true)
            {
                yield return new WaitForSeconds(opencvAnalyzeInterval);

                if (!enableOpenCVBackend || opencvBackendUnavailable) continue;

                yield return StartCoroutine(SendFrameToOpenCV());
            }
        }

        private IEnumerator SendFrameToOpenCV()
        {
            if (headTransform == null) yield break;

            if (cameraPermissionDenied)
            {
                Debug.LogWarning("[OpenCV] 摄像头权限已被拒绝，跳过帧分析");
                yield break;
            }
            if (cameraPermissionRequestPending) yield break;

            cameraPermissionRequestPending = true;
            bool cameraAuthorized = false;
            yield return DevicePermissionHelper.RequestCameraPermission(value => cameraAuthorized = value);
            cameraPermissionRequestPending = false;

            if (!cameraAuthorized)
            {
                cameraPermissionDenied = true;
                Debug.LogWarning("[OpenCV] 未获得摄像头权限，跳过帧分析");
                yield break;
            }

            if (!webcamInitialized)
            {
                if (WebCamTexture.devices.Length == 0)
                {
                    Debug.LogWarning("[OpenCV] 未检测到摄像头设备，跳过帧分析");
                    yield break;
                }
                webcamTexture = new WebCamTexture(cameraCaptureWidth, cameraCaptureHeight, 30);
                webcamTexture.Play();
                yield return new WaitWhile(() => !webcamTexture.didUpdateThisFrame);
                webcamInitialized = true;
            }
            if (webcamTexture == null || !webcamTexture.isPlaying) yield break;
            Texture2D tex = new Texture2D(webcamTexture.width, webcamTexture.height, TextureFormat.RGB24, false);
            tex.SetPixels(webcamTexture.GetPixels());
            tex.Apply();
            byte[] jpgData = tex.EncodeToJPG(80);
            Destroy(tex);
            string studentId = CurrentStudentId();
            string experimentId = CurrentExperimentId();
            string runId = CurrentRunId();
            float handX = 0f, handY = 0f, handZ = 0f;
            if (rightHand != null)
            {
                handX = rightHand.position.x;
                handY = rightHand.position.y;
                handZ = rightHand.position.z;
            }
            var vrContext = new OpenCVFrameContext
            {
                studentId = studentId,
                experimentId = experimentId,
                runId = runId,
                handX = handX,
                handY = handY,
                handZ = handZ,
                currentGesture = lastDetectedGesture.ToString(),
                detectedObjectCount = currentDetections.Count,
                dangerEventCount = operationEvents.FindAll(e =>
                    (string.IsNullOrEmpty(runId) || e.runId == runId) && e.isDangerous).Count
            };
            var payload = new OpenCVFramePayload
            {
                frameData = Convert.ToBase64String(jpgData),
                width = webcamTexture.width,
                height = webcamTexture.height,
                studentId = studentId,
                experimentId = experimentId,
                runId = runId,
                context = vrContext
            };
            string jsonBody = JsonUtility.ToJson(payload);
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonBody);
            using (UnityEngine.Networking.UnityWebRequest www =
                   new UnityEngine.Networking.UnityWebRequest(opencvFrameEndpoint, "POST"))
            {
                www.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(bodyRaw);
                www.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                www.timeout = 8;
                yield return www.SendWebRequest();
                if (www.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var resp = JsonUtility.FromJson<OpenCVFrameResponse>(ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text));
                        ProcessOpenCVResponse(resp);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("OpenCV响应解析失败: " + e.Message);
                    }
                }
                else
                {
                    opencvBackendUnavailable = true;
                    if (!opencvBackendWarningLogged)
                    {
                        opencvBackendWarningLogged = true;
                        Debug.LogWarning("OpenCV后端不可用，已切换到本地识别模式: " + www.error);
                    }
                }
            }
        }

        private IEnumerator CaptureAndSendImage()
        {
            string studentId = CurrentStudentId();
            string experimentId = CurrentExperimentId();
            string runId = CurrentRunId();

            if (cameraPermissionDenied)
            {
                Debug.LogWarning("[OpenCV] 摄像头权限已被拒绝，跳过图像采集");
                yield break;
            }
            if (cameraPermissionRequestPending) yield break;

            cameraPermissionRequestPending = true;
            bool cameraAuthorized = false;
            yield return DevicePermissionHelper.RequestCameraPermission(value => cameraAuthorized = value);
            cameraPermissionRequestPending = false;

            if (!cameraAuthorized)
            {
                cameraPermissionDenied = true;
                Debug.LogWarning("[OpenCV] 未获得摄像头权限，跳过图像采集");
                yield break;
            }

            if (!webcamInitialized)
            {
                if (WebCamTexture.devices.Length == 0)
                {
                    Debug.LogWarning("未检测到摄像头设备");
                    yield break;
                }

                webcamTexture = new WebCamTexture(cameraCaptureWidth, cameraCaptureHeight, 30);
                webcamTexture.Play();
                yield return new WaitWhile(() => !webcamTexture.didUpdateThisFrame);
                webcamInitialized = true;
            }

            if (webcamTexture != null && webcamTexture.isPlaying)
            {
                Texture2D tex = new Texture2D(webcamTexture.width, webcamTexture.height, TextureFormat.RGB24, false);
                tex.SetPixels(webcamTexture.GetPixels());
                tex.Apply();
                byte[] jpgData = tex.EncodeToJPG(80);
                Destroy(tex);

                WWWForm form = new WWWForm();
                form.AddBinaryData("image", jpgData, "capture.jpg", "image/jpeg");
                form.AddField("studentId", studentId);
                form.AddField("experimentId", experimentId);
                form.AddField("runId", runId);

                if (rightHand != null)
                {
                    form.AddField("handX", rightHand.position.x.ToString("F3"));
                    form.AddField("handY", rightHand.position.y.ToString("F3"));
                    form.AddField("handZ", rightHand.position.z.ToString("F3"));
                }

                using (UnityEngine.Networking.UnityWebRequest www =
                       UnityEngine.Networking.UnityWebRequest.Post(opencvAnalyzeEndpoint, form))
                {
                    www.timeout = 10;
                    yield return www.SendWebRequest();

                    if (www.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                    {
                        try
                        {
                            var resp = JsonUtility.FromJson<OpenCVAnalyzeResponse>(ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text));
                            ProcessOpenCVAnalyzeResponse(resp);
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning("OpenCV图像分析响应解析失败: " + e.Message);
                        }
                    }
                }
            }
        }

        private void ProcessOpenCVResponse(OpenCVFrameResponse resp)
        {
            if (resp == null || !"OK".Equals(resp.status)) return;

            if (resp.analysis != null)
            {
                if (!string.IsNullOrEmpty(resp.analysis.detectedReaction))
                {
                    if (enableDebugLogs) Debug.Log($"[OpenCV] 检测到化学反应: {resp.analysis.detectedReaction}");

                    if (ServiceLocator.Get<ExperimentMonitor>() != null)
                    {
                        ServiceLocator.Get<ExperimentMonitor>().TriggerInfo(
                            "视觉检测: " + resp.analysis.detectedReaction,
                            Vector3.zero, "");
                    }
                }

                if (!string.IsNullOrEmpty(resp.analysis.alert))
                {
                    if (enableDebugLogs) Debug.Log($"[OpenCV] 警告: {resp.analysis.alert}");

                    if (resp.analysis.alert.Contains("强光") || resp.analysis.alert.Contains("火焰"))
                    {
                        if (ServiceLocator.Get<ExperimentMonitor>() != null)
                        {
                            ServiceLocator.Get<ExperimentMonitor>().TriggerDanger(
                                resp.analysis.alert, Vector3.zero, false);
                        }
                    }
                }
            }
        }

        private void ProcessOpenCVAnalyzeResponse(OpenCVAnalyzeResponse resp)
        {
            if (resp == null || !"OK".Equals(resp.status)) return;

            if (resp.dangerAlerts != null && resp.dangerAlerts.Count > 0)
            {
                foreach (var alert in resp.dangerAlerts)
                {
                    if ("CRITICAL".Equals(alert.level))
                    {
                        if (ServiceLocator.Get<ExperimentMonitor>() != null)
                        {
                            ServiceLocator.Get<ExperimentMonitor>().TriggerDanger(alert.message, Vector3.zero, true);
                        }

                        if (ServiceLocator.Get<VRHapticsManager>() != null)
                        {
                            ServiceLocator.Get<VRHapticsManager>().SendDangerHaptic();
                        }
                    }
                    else if ("WARNING".Equals(alert.level))
                    {
                        if (ServiceLocator.Get<ExperimentMonitor>() != null)
                        {
                            ServiceLocator.Get<ExperimentMonitor>().TriggerInfo(alert.message, Vector3.zero, "");
                        }
                    }
                }
            }

            if (resp.detectedObjects != null && resp.detectedObjects.Count > 0)
            {
                foreach (var obj in resp.detectedObjects)
                {
                    if (!string.IsNullOrEmpty(obj.inferredChemical))
                    {
                        if (enableDebugLogs) Debug.Log($"[OpenCV] 识别到 {obj.inferredChemical} (置信度 {obj.confidence:F2})");
                    }
                }
            }
        }

        [Serializable]
        private class OpenCVFrameContext
        {
            public string studentId;
            public string experimentId;
            public string runId;
            public float handX;
            public float handY;
            public float handZ;
            public string currentGesture;
            public int detectedObjectCount;
            public int dangerEventCount;
        }
        [Serializable]
        private class OpenCVFramePayload
        {
            public string frameData;
            public int width;
            public int height;
            public string studentId;
            public string experimentId;
            public string runId;
            public OpenCVFrameContext context;
        }

        [Serializable]
        private class OpenCVFrameResponse
        {
            public string status;
            public OpenCVAnalysis analysis;
            public long processingTimeMs;
            public string engine;
        }

        [Serializable]
        private class OpenCVAnalysis
        {
            public string detectedReaction;
            public string alert;
            public float brightness;
        }

        [Serializable]
        private class OpenCVAnalyzeResponse
        {
            public string status;
            public List<OpenCVDetectedObject> detectedObjects;
            public List<OpenCVDangerAlert> dangerAlerts;
            public int objectCount;
            public int dangerCount;
            public long processingTimeMs;
            public string engine;
        }

        [Serializable]
        private class OpenCVDetectedObject
        {
            public string type;
            public string colorName;
            public double area;
            public float confidence;
            public string inferredChemical;
        }

        [Serializable]
        private class OpenCVDangerAlert
        {
            public string level;
            public string type;
            public string message;
            public double distance;
            public double angle;
        }

        void OnDestroy()
        {
            if (webcamTexture != null)
            {
                webcamTexture.Stop();
                webcamInitialized = false;
            }
        }
    }
}
