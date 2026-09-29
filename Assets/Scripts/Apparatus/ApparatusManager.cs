using System;
using System.Collections.Generic;
using UnityEngine;
using ChemistryLab.Core;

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

        public ExperimentStationController ActiveController => _activeController;

        void Awake()
        {
            ServiceLocator.Register(this);
        }

        void Start()
        {
            if (stationMount == null) stationMount = transform;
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
            LockAllEquipment();
            if (step == null) return;
            foreach (var grab in _grabs)
            {
                if (grab == null || !MatchesStep(grab.gameObject, step)) continue;
                grab.enabled = true;
                SetStable(grab.GetComponent<Rigidbody>(), true);
            }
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
