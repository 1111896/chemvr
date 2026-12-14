using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ChemistryLab.AI;
using ChemistryLab.Core;

namespace ChemistryLab.UI
{
    public class VRLabPresentationController : MonoBehaviour
    {
        [Header("Presentation")]
        public bool enablePresentationLights = true;
        public bool enableDynamicMaterialResponse = true;
        public bool enableReactionParticles = true;
        public int targetFrameRate = 90;
        public float focusLightIntensity = 1.4f;
        public float focusLightRange = 2.8f;
        public float responseRefreshInterval = 0.2f;

        private ExperimentFlowController _flow;
        private DangerWarningController _danger;
        private Visualizer _visualizer;
        private Light _focusLight;
        private Color _baseLightColor;
        private Coroutine _dangerRoutine;
        private float _lastRefresh;
        private float _lastResponseRefresh;
        private LiquidContainer[] _containers = new LiquidContainer[0];
        private readonly Dictionary<LiquidContainer, ContainerSnapshot> _snapshots = new Dictionary<LiquidContainer, ContainerSnapshot>();
        private readonly Dictionary<LiquidContainer, float> _nextEffectTime = new Dictionary<LiquidContainer, float>();

        private struct ContainerSnapshot
        {
            public float volume;
            public float temperature;
            public float stirAmount;
            public LiquidType type;
        }

        private void Awake()
        {
            ServiceLocator.Register(this);
            Application.targetFrameRate = targetFrameRate;
            QualitySettings.vSyncCount = 0;
        }

        private void Start()
        {
            if (!ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled)
            {
                _flow = ServiceLocator.Get<ExperimentFlowController>();
                _danger = ServiceLocator.Get<DangerWarningController>();
                _visualizer = ServiceLocator.Get<Visualizer>();
                SubscribeToEvents();
                return;
            }

            if (FindObjectOfType<VRWorldSpaceUI>() == null)
            {
                enabled = false;
                return;
            }

            _flow = ServiceLocator.Get<ExperimentFlowController>();
            _danger = ServiceLocator.Get<DangerWarningController>();
            _visualizer = ServiceLocator.Get<Visualizer>();

            SubscribeToEvents();

            ConfigureCamera();
            ConfigureEnvironment();
            CreateFocusLight();
            RefreshFocusTarget();
        }

        private void SubscribeToEvents()
        {
            if (_flow != null)
            {
                _flow.OnStepStarted += HandleStepStarted;
                _flow.OnStepCompleted += HandleStepCompleted;
            }
            if (_danger != null) _danger.OnDangerWarning += HandleDangerWarning;
        }

        private void Update()
        {
            if (Time.unscaledTime - _lastRefresh > 1f)
            {
                _lastRefresh = Time.unscaledTime;
                RefreshFocusTarget();
            }

            if (Time.unscaledTime - _lastResponseRefresh > responseRefreshInterval)
            {
                _lastResponseRefresh = Time.unscaledTime;
                UpdateLabPresentation();
            }

            UpdateFocusLight();
        }

        private void OnDestroy()
        {
            if (_flow != null)
            {
                _flow.OnStepStarted -= HandleStepStarted;
                _flow.OnStepCompleted -= HandleStepCompleted;
            }

            if (_danger != null)
                _danger.OnDangerWarning -= HandleDangerWarning;

            if (_focusLight != null)
                Destroy(_focusLight.gameObject);

            ServiceLocator.Unregister<VRLabPresentationController>();
        }

        private void ConfigureCamera()
        {
            Camera camera = Camera.main;
            if (camera == null) return;

            camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, 0.03f);
            camera.farClipPlane = Mathf.Max(camera.farClipPlane, 80f);
            camera.backgroundColor = new Color(0.012f, 0.022f, 0.026f, 1f);
        }

        private void ConfigureEnvironment()
        {
            if (!ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.17f, 0.18f, 1f);
            RenderSettings.ambientIntensity = 0.9f;
            RenderSettings.reflectionIntensity = 0.7f;
            RenderSettings.fog = false;

            Light[] sceneLights = FindObjectsOfType<Light>();
            foreach (Light sceneLight in sceneLights)
            {
                if (sceneLight == null || sceneLight == _focusLight) continue;
                if (sceneLight.type == LightType.Directional)
                {
                    sceneLight.color = new Color(0.78f, 0.90f, 0.92f, 1f);
                    sceneLight.intensity = Mathf.Clamp(sceneLight.intensity, 0.45f, 1.15f);
                }
                else if (sceneLight.type == LightType.Area)
                {
                    sceneLight.color = new Color(0.72f, 0.86f, 0.86f, 1f);
                    sceneLight.intensity = Mathf.Clamp(sceneLight.intensity, 0.45f, 1.4f);
                }
            }
        }

        private void CreateFocusLight()
        {
            if (!ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (!enablePresentationLights || _focusLight != null) return;

            GameObject lightObject = new GameObject("ChemVR Focus Light");
            lightObject.transform.SetParent(transform, false);
            _focusLight = lightObject.AddComponent<Light>();
            _focusLight.type = LightType.Point;
            _focusLight.range = focusLightRange;
            _focusLight.intensity = focusLightIntensity;
            _focusLight.shadows = LightShadows.None;
            _baseLightColor = VRUIStyle.Accent;
            _focusLight.color = _baseLightColor;
        }

        private void RefreshFocusTarget()
        {
            if (_focusLight == null) return;

            _containers = FindObjectsOfType<LiquidContainer>();
            LiquidContainer best = null;
            float bestScore = float.MinValue;
            Camera camera = Camera.main;

            foreach (LiquidContainer container in _containers)
            {
                if (container == null) continue;
                float score = container.volume > 0.01f ? 2f : 0f;
                if (camera != null)
                {
                    float distance = Vector3.Distance(camera.transform.position, container.transform.position);
                    score += Mathf.Clamp01(4f - distance);
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = container;
                }
            }

            if (best != null)
                _focusLight.transform.position = best.transform.position + Vector3.up * 0.35f;
        }

        private void UpdateFocusLight()
        {
            if (_focusLight == null) return;

            LiquidContainer active = null;
            float highestTemperature = 25f;

            foreach (LiquidContainer container in _containers)
            {
                if (container == null || container.volume <= 0.01f) continue;
                if (container.temperature >= highestTemperature)
                {
                    highestTemperature = container.temperature;
                    active = container;
                }
            }

            if (active != null && enableDynamicMaterialResponse)
            {
                float heat = Mathf.InverseLerp(25f, 90f, active.temperature);
                _focusLight.color = Color.Lerp(VRUIStyle.Accent, new Color(1f, 0.34f, 0.12f, 1f), heat);
                _focusLight.intensity = Mathf.Lerp(focusLightIntensity, focusLightIntensity * 1.45f, heat);
                _focusLight.transform.position = active.transform.position + Vector3.up * 0.35f;
            }
            else
            {
                _focusLight.color = Color.Lerp(_focusLight.color, _baseLightColor, Time.unscaledDeltaTime * 3f);
                _focusLight.intensity = Mathf.Lerp(_focusLight.intensity, focusLightIntensity, Time.unscaledDeltaTime * 3f);
            }
        }

        private void UpdateLabPresentation()
        {
            for (int i = 0; i < _containers.Length; i++)
            {
                LiquidContainer container = _containers[i];
                if (container == null) continue;

                ContainerSnapshot current = new ContainerSnapshot
                {
                    volume = container.volume,
                    temperature = container.temperature,
                    stirAmount = container.stirAmount,
                    type = container.type
                };

                if (_snapshots.TryGetValue(container, out ContainerSnapshot previous))
                {
                    Vector3 position = container.transform.position;
                    if (enableReactionParticles && CanPlayContainerEffect(container))
                    {
                        if (current.temperature > previous.temperature + 1.5f)
                        {
                            _visualizer?.PlayHeatEffect(position);
                            MarkContainerEffect(container, 0.8f);
                        }
                        else if (current.type != previous.type && current.type != LiquidType.None)
                        {
                            _visualizer?.PlayColorChangeEffect(position, container.liquidColor);
                            MarkContainerEffect(container, 0.8f);
                        }
                    }
                }

                ApplyLiquidMaterialResponse(container);
                _snapshots[container] = current;
            }

            List<LiquidContainer> stale = null;
            foreach (LiquidContainer container in _snapshots.Keys)
            {
                if (container == null || System.Array.IndexOf(_containers, container) < 0)
                {
                    stale ??= new List<LiquidContainer>();
                    stale.Add(container);
                }
            }

            if (stale != null)
                for (int i = 0; i < stale.Count; i++) _snapshots.Remove(stale[i]);
        }

        private bool CanPlayContainerEffect(LiquidContainer container)
        {
            return !_nextEffectTime.TryGetValue(container, out float nextTime) || Time.unscaledTime >= nextTime;
        }

        private void MarkContainerEffect(LiquidContainer container, float cooldown)
        {
            _nextEffectTime[container] = Time.unscaledTime + cooldown;
        }

        private void ApplyLiquidMaterialResponse(LiquidContainer container)
        {
            if (!enableDynamicMaterialResponse || container == null || container.liquidRenderer == null) return;

            Material material = container.liquidRenderer.material;
            if (material == null || !material.HasProperty("_EmissionColor")) return;

            float heat = Mathf.InverseLerp(25f, 90f, container.temperature);
            Color baseColor = container.liquidColor.a > 0.01f ? container.liquidColor : VRUIStyle.Accent;
            Color emission = Color.Lerp(baseColor * 0.05f, new Color(1f, 0.22f, 0.06f, 1f), heat);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }

        private void HandleStepStarted(int stepIndex)
        {
            VRWorldSpaceUI ui = ServiceLocator.Get<VRWorldSpaceUI>();
            if (ui != null) ui.PlayStateTransition(VRWorldSpaceUI.PresentationState.Active);
        }

        private void HandleStepCompleted(int stepIndex, float score)
        {
            VRWorldSpaceUI ui = ServiceLocator.Get<VRWorldSpaceUI>();
            if (ui != null) ui.PlayStateTransition(score >= 12f ? VRWorldSpaceUI.PresentationState.Success : VRWorldSpaceUI.PresentationState.Active);
        }

        private void HandleDangerWarning(DangerWarningEvent dangerEvent)
        {
            if (_focusLight != null && dangerEvent != null)
                _focusLight.transform.position = dangerEvent.dangerPosition + Vector3.up * 0.35f;
            if (_dangerRoutine != null) StopCoroutine(_dangerRoutine);
            _dangerRoutine = StartCoroutine(DangerLightRoutine(dangerEvent != null && dangerEvent.level == DangerLevel.Critical));
        }

        private IEnumerator DangerLightRoutine(bool critical)
        {
            if (_focusLight == null) yield break;

            Color originalColor = _focusLight.color;
            float originalIntensity = _focusLight.intensity;
            float duration = critical ? 5f : 3f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float pulse = (Mathf.Sin(elapsed * (critical ? 10f : 6f)) + 1f) * 0.5f;
                _focusLight.color = Color.Lerp(originalColor, VRUIStyle.DangerBright, 0.55f + pulse * 0.35f);
                _focusLight.intensity = Mathf.Lerp(originalIntensity, originalIntensity * (critical ? 2.2f : 1.5f), 0.55f + pulse * 0.35f);
                yield return null;
            }

            _focusLight.color = originalColor;
            _focusLight.intensity = originalIntensity;
            _dangerRoutine = null;
        }
    }
}
