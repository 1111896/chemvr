using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Unity.XR.CoreUtils;
using ChemistryLab.Core;
using ChemistryLab.Stations;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 配置化实验布局管理器（挂 LabManager）：实验开始（OnExperimentStarted）
    /// 时按 experimentId 自动切换工位，实现"点击实验卡片 → 跳转对应工位"。
    /// 未匹配的液体实验使用默认桌面布局（现有场景器材，不卸载、不破坏 F8/F9 演示）。
    /// </summary>
    public class ApparatusManager : MonoBehaviour
    {
        [Header("工位布局资产（Editor 一键配置生成）")]
        public ApparatusLayout[] layouts;

        [Header("工位实例挂载点")]
        [Tooltip("工位 prefab 实例化到该 Transform 下（默认 LabManager 自身）")]
        public Transform stationMount;

        private Transform _activeStation;
        private ExperimentStationController _activeController;
        private string _activeExperimentId;
        private int _lastFreezeNavigationFrame = -1;
        private bool _authoredStateCaptured;
        private readonly Dictionary<LiquidContainer, AuthoredLiquidState> _authoredLiquids = new();
        private readonly Dictionary<Rigidbody, AuthoredBodyState> _authoredBodies = new();

        private struct AuthoredLiquidState
        {
            public LiquidType type;
            public float volume;
            public float temperature;
            public float stirAmount;
            public Color color;
        }

        private struct AuthoredBodyState
        {
            public Vector3 position;
            public Quaternion rotation;
            public bool isKinematic;
            public bool useGravity;
        }

        public ExperimentStationController ActiveController => _activeController;

        void Awake()
        {
            ServiceLocator.Register(this);
        }

        void Start()
        {
            if (stationMount == null) stationMount = transform;
            CaptureAuthoredState();
            var flow = ServiceLocator.Get<ExperimentFlowController>();
            if (flow == null) flow = FindObjectOfType<ExperimentFlowController>();
            if (flow != null) flow.OnExperimentStarted += LoadLayout;
        }

        void OnDestroy()
        {
            var flow = ServiceLocator.Get<ExperimentFlowController>();
            if (flow != null) flow.OnExperimentStarted -= LoadLayout;
            ServiceLocator.Unregister<ApparatusManager>();
        }

        /// <summary>
        /// 实验开始 → 卸载旧工位 → 实例化匹配工位（点击实验卡片即跳转）。
        /// </summary>
        public void LoadLayout(string experimentId)
        {
            if (!ChemVRRuntimeFreeze.RuntimeSceneFallbacksEnabled)
            {
                ResetAuthoredState();
                if (_activeExperimentId == experimentId && _lastFreezeNavigationFrame == Time.frameCount) return;
                // Freeze baseline: the scene already contains the authored
                // stations. Selecting an experiment must not unload them or
                // instantiate a second runtime station under LabManager.
                _activeStation = null;
                _activeController = null;
                _activeExperimentId = experimentId;
                _lastFreezeNavigationFrame = Time.frameCount;
                NavigateXrOriginToStation(experimentId);
                Debug.Log($"[ChemVR][Apparatus] Freeze baseline: keep authored station for {experimentId}; no runtime prefab instantiation.", this);
                return;
            }

            if (_activeStation != null && _activeExperimentId == experimentId) return;
            UnloadCurrent();

            ApparatusLayout match = null;
            if (layouts != null)
            {
                foreach (var layout in layouts)
                {
                    if (layout != null && layout.experimentId == experimentId)
                    {
                        match = layout;
                        break;
                    }
                }
            }

            if (match == null || match.stationRootPrefab == null)
            {
                // 默认桌面布局：场景现有器材原样使用（酸稀释/中和/焰色等液体实验）。
                Debug.Log($"[ChemVR][Apparatus] 实验 {experimentId} → 默认桌面布局");
                return;
            }

            var instance = Instantiate(match.stationRootPrefab, stationMount);
            instance.name = "Station_" + match.experimentId;
            var stationTransform = instance.transform;
            stationTransform.localPosition = match.stationLocalPosition;
            stationTransform.localRotation = Quaternion.Euler(match.stationLocalEuler);
            _activeStation = stationTransform;
            _activeExperimentId = experimentId;
            _activeController = instance.GetComponent<ExperimentStationController>();
            if (_activeController == null) _activeController = instance.AddComponent<ExperimentStationController>();
            _activeController.Initialize();
            Debug.Log($"[ChemVR][Apparatus] 实验 {experimentId} → 已加载工位 {match.displayName}");
        }

        public void UnloadCurrent()
        {
            if (_activeStation != null)
            {
                Destroy(_activeStation.gameObject);
                _activeStation = null;
                _activeController = null;
                _activeExperimentId = null;
            }
        }

        public bool HasActiveStation => _activeStation != null;

        private void CaptureAuthoredState()
        {
            if (_authoredStateCaptured) return;
            foreach (LiquidContainer liquid in FindObjectsOfType<LiquidContainer>(true))
            {
                if (liquid == null) continue;
                _authoredLiquids[liquid] = new AuthoredLiquidState
                {
                    type = liquid.type,
                    volume = liquid.volume,
                    temperature = liquid.temperature,
                    stirAmount = liquid.stirAmount,
                    color = liquid.liquidColor
                };
            }
            foreach (Rigidbody body in FindObjectsOfType<Rigidbody>(true))
            {
                if (body == null) continue;
                _authoredBodies[body] = new AuthoredBodyState
                {
                    position = body.transform.position,
                    rotation = body.transform.rotation,
                    isKinematic = body.isKinematic,
                    useGravity = body.useGravity
                };
            }
            _authoredStateCaptured = true;
        }

        private void ResetAuthoredState()
        {
            if (!_authoredStateCaptured) return;
            foreach (var pair in _authoredLiquids)
            {
                LiquidContainer liquid = pair.Key;
                if (liquid == null) continue;
                AuthoredLiquidState state = pair.Value;
                liquid.type = state.type;
                liquid.volume = state.volume;
                liquid.temperature = state.temperature;
                liquid.stirAmount = state.stirAmount;
                liquid.liquidColor = state.color;
                liquid.UpdateVisuals();
            }
            foreach (var pair in _authoredBodies)
            {
                Rigidbody body = pair.Key;
                if (body == null) continue;
                AuthoredBodyState state = pair.Value;
                if (!body.isKinematic)
                {
                    body.velocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.transform.SetPositionAndRotation(state.position, state.rotation);
                body.isKinematic = state.isKinematic;
                body.useGravity = state.useGravity;
                if (!body.isKinematic)
                {
                    body.velocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
            }
            foreach (ParticleSystem particles in FindObjectsOfType<ParticleSystem>(true))
                if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private static void NavigateXrOriginToStation(string experimentId)
        {
            if (Application.platform != RuntimePlatform.Android)
            {
                if (!XRSettings.isDeviceActive) return;
                var displays = new List<XRDisplaySubsystem>();
                SubsystemManager.GetSubsystems(displays);
                bool displayRunning = false;
                for (int i = 0; i < displays.Count; i++)
                {
                    if (displays[i] == null || !displays[i].running) continue;
                    displayRunning = true;
                    break;
                }
                if (!displayRunning) return;
            }

            ChemVRStationRef station = ChemVRStationRef.FindStation(experimentId);
            if (station == null || station.focusPoint == null) return;

            XROrigin origin = FindObjectOfType<XROrigin>(true);
            if (origin == null || origin.Camera == null) return;

            Vector3 stationForward = Vector3.ProjectOnPlane(station.transform.forward, Vector3.up).normalized;
            if (stationForward.sqrMagnitude < 0.01f) stationForward = Vector3.forward;
            Vector3 focus = station.focusPoint.position;
            Vector3 desiredCameraPosition = focus + stationForward * 2.2f + Vector3.up * 0.65f;
            Vector3 desiredForward = Vector3.ProjectOnPlane(focus - desiredCameraPosition, Vector3.up).normalized;
            if (desiredForward.sqrMagnitude > 0.01f)
                origin.MatchOriginUpCameraForward(Vector3.up, desiredForward);
            origin.MoveCameraToWorldLocation(desiredCameraPosition);
            Debug.Log("[ChemVR][XR] Moved XR Origin to authored station: " + experimentId, origin);
        }
    }

    public class ExperimentStationController : MonoBehaviour
    {
        private readonly List<Rigidbody> _bodies = new();
        private readonly List<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable> _grabs = new();
        private readonly Dictionary<Rigidbody, (Vector3 position, Quaternion rotation)> _initial = new();
        private readonly Dictionary<LiquidContainer, (LiquidType type, float volume, float temperature)> _liquids = new();
        private readonly Dictionary<SolidSource, float> _solidSources = new();
        private readonly Dictionary<SolidSink, (SolidSubstance substance, float amount)> _solidSinks = new();
        private readonly List<ParticleSystem> _particles = new();
        private bool _initialized;

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            foreach (var body in GetComponentsInChildren<Rigidbody>(true))
            {
                if (body == null) continue;
                _bodies.Add(body);
                _initial[body] = (body.transform.localPosition, body.transform.localRotation);
            }
            _grabs.AddRange(GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(true));
            foreach (var liquid in GetComponentsInChildren<LiquidContainer>(true))
                _liquids[liquid] = (liquid.type, liquid.volume, liquid.temperature);
            foreach (var source in GetComponentsInChildren<SolidSource>(true))
                _solidSources[source] = source.amount;
            foreach (var sink in GetComponentsInChildren<SolidSink>(true))
                _solidSinks[sink] = (sink.acceptedSubstance, sink.receivedAmount);
            _particles.AddRange(GetComponentsInChildren<ParticleSystem>(true));
            LockAllEquipment();
        }

        public void LockAllEquipment()
        {
            EnsureInitialized();
            foreach (var grab in _grabs) if (grab != null) grab.enabled = false;
            foreach (var body in _bodies) SetStable(body, true);
        }

        public void UnlockForStep(ExperimentStepData step)
        {
            EnsureInitialized();
            // VR learners need to pick up the source and receiver in the same
            // step. The previous implementation locked every grab first and
            // then relied on fragile name matching, so a valid imported prefab
            // could leave the entire experiment untouchable. Keep equipment
            // available during an active step; safety validation belongs to
            // PourableLiquid/ExperimentFlowController, not this name filter.
            foreach (var grab in _grabs)
            {
                if (grab == null) continue;
                grab.enabled = true;
                SetStable(grab.GetComponent<Rigidbody>(), true);
            }
            Debug.Log($"[ChemVR][VR] Equipment unlocked: step={(step != null ? step.stepIndex.ToString() : "none")}, grabs={_grabs.Count}", this);
        }

        public void ResetStation()
        {
            EnsureInitialized();
            foreach (var body in _bodies)
            {
                if (body == null) continue;
                if (_initial.TryGetValue(body, out var state))
                {
                    body.transform.localPosition = state.position;
                    body.transform.localRotation = state.rotation;
                }
                SetStable(body, true);
            }
            foreach (var pair in _liquids)
            {
                if (pair.Key == null) continue;
                pair.Key.type = pair.Value.type;
                pair.Key.volume = pair.Value.volume;
                pair.Key.temperature = pair.Value.temperature;
                pair.Key.UpdateVisuals();
            }
            foreach (var pair in _solidSources) if (pair.Key != null) pair.Key.amount = pair.Value;
            foreach (var pair in _solidSinks)
            {
                if (pair.Key == null) continue;
                pair.Key.acceptedSubstance = pair.Value.substance;
                pair.Key.receivedAmount = pair.Value.amount;
            }
            foreach (var particles in _particles) if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            LockAllEquipment();
        }

        private bool MatchesStep(GameObject target, ExperimentStepData step)
        {
            string name = target.name.ToLowerInvariant();
            string action = step.requiredAction ?? string.Empty;
            if (action == "stir") return name.Contains("rod") || name.Contains("stir");
            if (action == "scoop") return name.Contains("spatula") || name.Contains("scoop");
            if (action == "pick") return name.Contains("tweezer") || name.Contains("forcep") || name.Contains("sodium");
            if (action == "openDoor") return name.Contains("handle") || name.Contains("door");
            if (action != "pour") return false;

            var liquid = target.GetComponentInChildren<LiquidContainer>(true);
            if (liquid == null) return false;
            if (step.requiredLiquidA.HasValue && liquid.type != step.requiredLiquidA.Value)
                return false;
            return name.Contains("beaker") || name.Contains("flask") || name.Contains("bottle") || name.Contains("cylinder");
        }

        private void EnsureInitialized()
        {
            if (!_initialized) Initialize();
        }

        private static void SetStable(Rigidbody body, bool stable)
        {
            if (body == null) return;
            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = stable;
            body.useGravity = !stable;
            if (stable) body.Sleep();
        }
    }
}
