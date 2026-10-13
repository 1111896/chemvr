using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ChemistryLab.Core;
using ChemistryLab.VFX;

namespace ChemistryLab.UI
{
    [Serializable]
    public sealed class ReactionTelemetrySnapshot
    {
        public string reactionId;
        public string reactionTitle;
        public string chartProfile;
        public string focusedObject;
        public string operation;
        public string equation;
        public float temperature;
        public float ph;
        public float gasFlow;
        public float precipitateAmount;
        public float reactionProgress;
        public string visualState;
        public string updatedAt;

        public ReactionTelemetrySnapshot Copy()
        {
            return (ReactionTelemetrySnapshot)MemberwiseClone();
        }
    }

    /// <summary>
    /// Shared visual layer for all chemistry reactions. It generates restrained
    /// effects at runtime, keeps the single-step focus readable, and exposes a
    /// compact telemetry snapshot for the teacher console.
    /// </summary>
    public sealed class ReactionVisualDirector : MonoBehaviour
    {
        private static ReactionVisualDirector _instance;
        private readonly List<GameObject> _activeEffects = new List<GameObject>();
        private readonly Dictionary<string, ReactionVfxProfile> _profileCache = new Dictionary<string, ReactionVfxProfile>(StringComparer.OrdinalIgnoreCase);
        private Coroutine _clearRoutine;
        private Coroutine _heatRoutine;
        private Coroutine _flashRoutine;
        private Light _reactionLight;
        private bool _profilesLoaded;
        private bool _profileLoadWarningShown;

        public static ReactionTelemetrySnapshot CurrentTelemetry { get; private set; } = new ReactionTelemetrySnapshot
        {
            reactionId = "idle", reactionTitle = "等待反应", chartProfile = "observe",
            visualState = "idle", updatedAt = ""
        };

        public static event Action<ReactionTelemetrySnapshot> OnTelemetryChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<ReactionVisualDirector>() != null) return;
            var host = new GameObject("ChemVR Reaction Visual Director");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<ReactionVisualDirector>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            LoadProfiles();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        public static void ReportReaction(ReactionResult result, LiquidContainer container, float addedVolume)
        {
            var director = GetOrCreate();
            if (director == null) return;
            director.PlayReaction(result, container, addedVolume);
        }

        public static void PlayFlameTest(string element)
        {
            var director = GetOrCreate();
            if (director == null) return;
            Color flame = Color.yellow;
            if (!string.IsNullOrWhiteSpace(element) && element.IndexOf("铜", StringComparison.OrdinalIgnoreCase) >= 0)
                flame = new Color(0.22f, 1f, 0.42f, 0.95f);
            else if (!string.IsNullOrWhiteSpace(element) && element.IndexOf("钾", StringComparison.OrdinalIgnoreCase) >= 0)
                flame = new Color(0.66f, 0.38f, 1f, 0.95f);

            director.ClearEffects();
            director.SpawnFlame(Vector3.up * 0.12f, flame);
            director.SpawnParticles("FlameSpectrum", Vector3.up * 0.26f,
                new Color(flame.r, flame.g, flame.b, 0.85f), 30, 0.7f, 0.012f, 0.02f);
            CurrentTelemetry = new ReactionTelemetrySnapshot
            {
                reactionId = "flame_test",
                reactionTitle = "焰色反应 · " + (element ?? "样品"),
                chartProfile = "flame_spectrum",
                operation = "inspect",
                reactionProgress = 1f,
                visualState = "stable",
                updatedAt = DateTime.UtcNow.ToString("O")
            };
            OnTelemetryChanged?.Invoke(CurrentTelemetry.Copy());
            director._clearRoutine = director.StartCoroutine(director.ClearAfter(6f));
        }

        public static ReactionTelemetrySnapshot GetTelemetry()
        {
            return CurrentTelemetry == null ? new ReactionTelemetrySnapshot() : CurrentTelemetry.Copy();
        }

        private static ReactionVisualDirector GetOrCreate()
        {
            if (_instance != null) return _instance;
            var existing = FindObjectOfType<ReactionVisualDirector>();
            if (existing != null) return existing;
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return null;
            var host = new GameObject("ChemVR Reaction Visual Director");
            DontDestroyOnLoad(host);
            return host.AddComponent<ReactionVisualDirector>();
        }

        private void PlayReaction(ReactionResult result, LiquidContainer container, float addedVolume)
        {
            if (container == null) return;
            var profile = ReactionVisualProfile.Resolve(result);
            var assetProfile = ResolveAssetProfile(profile);
            Vector3 origin = container.transform.position + Vector3.up * 0.14f;
            CurrentTelemetry = BuildTelemetry(profile, result, container, addedVolume);
            OnTelemetryChanged?.Invoke(CurrentTelemetry.Copy());

            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled)
                return;

            ClearEffects();
            if (assetProfile != null)
            {
                SpawnProfilePrefab(assetProfile, origin);
                if (assetProfile.lightFlash)
                    StartFlash(origin, assetProfile.primaryColor, Mathf.Max(0.5f, assetProfile.heatIntensity));
                if (assetProfile.sfx != ChemistryLab.Audio.Sfx.AmbientLab)
                    ChemistryLab.Core.ServiceLocator.Get<ChemistryLab.Audio.AudioManager>()?.PlayOneShot(assetProfile.sfx, origin);
            }
            else
            {
                Debug.LogWarning("[ChemVR][VFX] 未找到 reactionId=" + profile.reactionId + " 的 ReactionVfxProfile，使用程序化降级效果。", this);
            }

            switch (profile.particleStyle)
            {
                case ReactionParticleStyle.Sediment:
                    SpawnParticles("Sediment", origin, profile.primaryColor, 22, 0.22f, 0.006f, -0.08f);
                    SpawnParticles("SedimentSpark", origin + Vector3.up * 0.05f, profile.secondaryColor, 6, 0.24f, 0.004f, -0.02f);
                    break;
                case ReactionParticleStyle.Bubbles:
                case ReactionParticleStyle.GasCloud:
                    SpawnParticles("GasBubbles", origin, profile.primaryColor, 28, 0.72f, 0.009f, 0.22f);
                    SpawnParticles("GasCloud", origin + Vector3.up * 0.1f, profile.secondaryColor, 8, 0.48f, 0.026f, 0.08f);
                    break;
                case ReactionParticleStyle.Foam:
                    SpawnParticles("Foam", origin, profile.primaryColor, 34, 0.62f, 0.010f, 0.18f);
                    SpawnParticles("OxygenBubbles", origin, Color.white, 24, 0.88f, 0.006f, 0.28f);
                    break;
                case ReactionParticleStyle.HeatHalo:
                    SpawnHeatHalo(origin, profile);
                    SpawnParticles("Steam", origin + Vector3.up * 0.06f, new Color(1f, 0.95f, 0.88f, 0.38f), 24, 0.8f, 0.018f, 0.16f);
                    break;
                case ReactionParticleStyle.Flame:
                    SpawnFlame(origin, profile.primaryColor);
                    break;
                case ReactionParticleStyle.Splash:
                    SpawnParticles("Splash", origin, profile.primaryColor, 100, 0.6f, 0.04f, 0.1f);
                    break;
                default:
                    SpawnParticles("ColorTransition", origin, profile.primaryColor, 32, 0.22f, 0.045f, 0.05f);
                    break;
            }

            if (profile.showFlame) SpawnFlame(origin + Vector3.up * 0.08f, new Color(1f, 0.42f, 0.08f, 0.95f));
            if (ShouldDriveHeat(profile, assetProfile))
                StartHeat(container, Mathf.Clamp01((assetProfile != null ? assetProfile.heatIntensity : profile.heatIntensity) * 0.72f));
            _clearRoutine = StartCoroutine(ClearAfter(7f));
        }

        private void LoadProfiles()
        {
            if (_profilesLoaded) return;
            _profilesLoaded = true;
            ReactionVfxProfile[] profiles = Resources.LoadAll<ReactionVfxProfile>("ChemVR/VFX/Profiles");
            if (profiles == null || profiles.Length == 0)
            {
                if (!_profileLoadWarningShown)
                {
                    _profileLoadWarningShown = true;
                    Debug.LogWarning("[ChemVR][VFX] Resources/ChemVR/VFX/Profiles 下没有 ReactionVfxProfile，运行时将使用程序化降级效果。", this);
                }
                return;
            }

            foreach (var profile in profiles)
            {
                if (profile == null || string.IsNullOrWhiteSpace(profile.reactionId)) continue;
                _profileCache[profile.reactionId] = profile;
            }
            Debug.Log("[ChemVR][VFX] 已加载 ReactionVfxProfile ×" + _profileCache.Count, this);
        }

        private ReactionVfxProfile ResolveAssetProfile(ReactionVisualProfile runtimeProfile)
        {
            LoadProfiles();
            if (runtimeProfile == null) return null;

            string id = runtimeProfile.reactionId;
            string[] candidates;
            switch (id)
            {
                case "carbon_dioxide": candidates = new[] { "co2_preparation", id }; break;
                case "chlorine": candidates = new[] { "chlorine_preparation", id }; break;
                case "hydrogen_peroxide": candidates = new[] { "catalytic_h2o2", id }; break;
                case "acid_dilution": candidates = new[] { "acid_into_water", id }; break;
                case "neutralization": candidates = new[] { "acid_into_water", id }; break;
                case "color_change": candidates = new[] { "precipitation", id }; break;
                default: candidates = new[] { id }; break;
            }

            foreach (string candidate in candidates)
            {
                if (_profileCache.TryGetValue(candidate, out var profile)) return profile;
            }
            return null;
        }

        private void SpawnProfilePrefab(ReactionVfxProfile profile, Vector3 origin)
        {
            if (profile == null || profile.vfxPrefab == null) return;
            ParticleSystem instance = Instantiate(profile.vfxPrefab, origin, Quaternion.identity);
            instance.name = "Reaction VFX " + profile.reactionId;
            var main = instance.main;
            main.loop = profile.duration < 0f;
            if (profile.primaryColor != Color.clear)
                main.startColor = profile.primaryColor;
            instance.Play(true);
            _activeEffects.Add(instance.gameObject);
        }

        private static bool ShouldDriveHeat(ReactionVisualProfile runtimeProfile, ReactionVfxProfile assetProfile)
        {
            if (assetProfile != null && assetProfile.heatIntensity > 0.01f)
                return true;
            if (runtimeProfile == null) return false;
            return runtimeProfile.particleStyle == ReactionParticleStyle.HeatHalo ||
                   string.Equals(runtimeProfile.reactionId, "sodium_water", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(runtimeProfile.reactionId, "acid_dilution", StringComparison.OrdinalIgnoreCase);
        }

        private void StartHeat(LiquidContainer container, float peak)
        {
            if (_heatRoutine != null) StopCoroutine(_heatRoutine);
            _heatRoutine = StartCoroutine(HeatRoutine(container, peak));
        }

        private IEnumerator HeatRoutine(LiquidContainer container, float peak)
        {
            if (container == null) yield break;
            container.EnsureLiquidVisuals();
            Material material = container.liquidRenderer != null ? container.liquidRenderer.material : null;
            if (material == null) yield break;

            bool hasHeat = material.HasProperty("_Heat");
            Color baseEmission = material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
            const float rise = 0.35f;
            const float fall = 1.15f;
            float elapsed = 0f;
            while (elapsed < rise)
            {
                float value = Mathf.Lerp(0f, peak, elapsed / rise);
                ApplyHeat(material, value, hasHeat, baseEmission);
                elapsed += Time.deltaTime;
                yield return null;
            }
            elapsed = 0f;
            while (elapsed < fall)
            {
                float value = Mathf.Lerp(peak, 0f, elapsed / fall);
                ApplyHeat(material, value, hasHeat, baseEmission);
                elapsed += Time.deltaTime;
                yield return null;
            }
            ApplyHeat(material, 0f, hasHeat, baseEmission);
            _heatRoutine = null;
        }

        private static void ApplyHeat(Material material, float value, bool hasHeat, Color baseEmission)
        {
            if (material == null) return;
            if (hasHeat)
                material.SetFloat("_Heat", Mathf.Clamp01(value));
            else if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.Lerp(baseEmission, new Color(1f, 0.28f, 0.06f, 1f), value));
            }
        }

        private void StartFlash(Vector3 origin, Color color, float intensity)
        {
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            if (_reactionLight == null)
            {
                var go = new GameObject("Reaction Flash Light");
                go.transform.position = origin;
                _reactionLight = go.AddComponent<Light>();
                _reactionLight.type = LightType.Point;
                _reactionLight.range = 1.4f;
                _activeEffects.Add(go);
            }
            _reactionLight.color = color;
            _flashRoutine = StartCoroutine(FlashRoutine(Mathf.Clamp(intensity, 0.4f, 2f)));
        }

        private IEnumerator FlashRoutine(float intensity)
        {
            if (_reactionLight == null) yield break;
            float elapsed = 0f;
            while (elapsed < 1.4f && _reactionLight != null)
            {
                float pulse = Mathf.Sin(elapsed * 16f) * 0.5f + 0.5f;
                _reactionLight.intensity = Mathf.Lerp(0.1f, 1.5f * intensity, pulse) * (1f - elapsed / 2f);
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (_reactionLight != null) _reactionLight.intensity = 0f;
            _flashRoutine = null;
        }

        private static ReactionTelemetrySnapshot BuildTelemetry(ReactionVisualProfile profile, ReactionResult result, LiquidContainer container, float addedVolume)
        {
            float ph = InferPh(container.type, profile.phTarget);
            float progress = Mathf.Clamp01(0.18f + Mathf.Abs(addedVolume) / Mathf.Max(1f, container.maxVolume) * 0.82f);
            return new ReactionTelemetrySnapshot
            {
                reactionId = profile.reactionId,
                reactionTitle = profile.title,
                chartProfile = profile.chartProfile,
                focusedObject = container.name,
                operation = "reaction",
                equation = result != null ? result.equation : profile.equation,
                temperature = container.temperature,
                ph = ph,
                gasFlow = profile.gasFlow,
                precipitateAmount = profile.precipitateTarget,
                reactionProgress = progress,
                visualState = "stable",
                updatedAt = DateTime.UtcNow.ToString("O")
            };
        }

        private static float InferPh(LiquidType type, float fallback)
        {
            switch (type)
            {
                case LiquidType.ConcentratedSulfuricAcid: return 0.5f;
                case LiquidType.DiluteSulfuricAcid:
                case LiquidType.HydrochloricAcid: return 2.0f;
                case LiquidType.SodiumHydroxide: return 13.0f;
                case LiquidType.Water: return 7.0f;
                default: return fallback;
            }
        }

        private void SpawnHeatHalo(Vector3 origin, ReactionVisualProfile profile)
        {
            var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            halo.name = "Reaction Heat Halo";
            halo.transform.position = origin;
            halo.transform.localScale = Vector3.one * 0.24f;
            var collider = halo.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = halo.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = CreateMaterial(profile.primaryColor, true);
            _activeEffects.Add(halo);
            _reactionLight = halo.AddComponent<Light>();
            _reactionLight.type = LightType.Point;
            _reactionLight.range = 1.2f;
            _reactionLight.intensity = 1.4f * profile.heatIntensity;
            _reactionLight.color = profile.primaryColor;
        }

        private void SpawnFlame(Vector3 origin, Color color)
        {
            SpawnParticles("FlameCore", origin, color, 42, 0.55f, 0.018f, 0.12f);
            SpawnParticles("FlameTip", origin + Vector3.up * 0.08f, new Color(1f, 0.92f, 0.4f, 0.86f), 22, 0.42f, 0.010f, 0.18f);
        }

        private void SpawnParticles(string name, Vector3 origin, Color color, int count, float lifetime, float size, float upward)
        {
            var go = new GameObject("Reaction " + name);
            go.transform.position = origin;
            var ps = go.AddComponent<ParticleSystem>();
            // AddComponent starts the system immediately in Unity; stop and
            // clear it before changing duration/module settings to avoid the
            // runtime warning and partially configured fallback effects.
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = Mathf.Max(0.5f, lifetime + 0.2f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.015f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.35f);
            main.startColor = color;
            main.gravityModifier = upward < 0f ? Mathf.Abs(upward) * 0.18f : 0f;
            var emission = ps.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 1, 500)) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.09f;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = false;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-upward * 0.12f, upward * 0.12f);
            velocity.y = new ParticleSystem.MinMaxCurve(upward * 0.55f, upward);
            velocity.z = new ParticleSystem.MinMaxCurve(-upward * 0.12f, upward * 0.12f);
            velocity.enabled = true;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = CreateMaterial(color, false);
            }
            ps.Play();
            _activeEffects.Add(go);
        }

        private static Material CreateMaterial(Color color, bool emission)
        {
            Shader shader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            if (shader == null) return null;
            var material = new Material(shader) { color = color };
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", color);
            if (emission && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 1.8f);
            }
            material.renderQueue = 3000;
            return material;
        }

        private IEnumerator ClearAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            ClearEffects();
        }

        private void ClearEffects()
        {
            if (_clearRoutine != null) StopCoroutine(_clearRoutine);
            _clearRoutine = null;
            if (_heatRoutine != null) StopCoroutine(_heatRoutine);
            _heatRoutine = null;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = null;
            for (int i = _activeEffects.Count - 1; i >= 0; i--)
            {
                if (_activeEffects[i] != null) Destroy(_activeEffects[i]);
            }
            _activeEffects.Clear();
            _reactionLight = null;
        }
    }
}
