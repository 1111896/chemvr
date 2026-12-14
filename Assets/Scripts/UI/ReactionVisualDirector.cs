using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ChemistryLab.Core;
using ChemistryLab.VFX;

namespace ChemistryLab.UI
{
    [Serializable]
    public sealed class ReactionTelemetrySnapshot
    {
        public string reactionId;
        public string runId;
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
        private readonly Dictionary<string, AnimationClip[]> _blenderReactionClips = new Dictionary<string, AnimationClip[]>(StringComparer.OrdinalIgnoreCase);
        private Coroutine _clearRoutine;
        private Coroutine _flashRoutine;
        private Light _reactionLight;
        private Material _bubbleMaterial;
        private Material _softParticleMaterial;
        private Material _sedimentMaterial;
        private Material _flameMaterial;
        private Material _sodiumBeadMaterial;
        private Texture2D _bubbleTexture;
        private Texture2D _softParticleTexture;
        private Texture2D _sedimentTexture;
        private Texture2D _flameTexture;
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
            CreateParticleMaterials();
            LoadProfiles();
        }

        private void OnDestroy()
        {
            ClearEffects();
            if (_instance == this) _instance = null;
            if (_bubbleMaterial != null) Destroy(_bubbleMaterial);
            if (_softParticleMaterial != null) Destroy(_softParticleMaterial);
            if (_sedimentMaterial != null) Destroy(_sedimentMaterial);
            if (_flameMaterial != null) Destroy(_flameMaterial);
            if (_sodiumBeadMaterial != null) Destroy(_sodiumBeadMaterial);
            if (_bubbleTexture != null) Destroy(_bubbleTexture);
            if (_softParticleTexture != null) Destroy(_softParticleTexture);
            if (_sedimentTexture != null) Destroy(_sedimentTexture);
            if (_flameTexture != null) Destroy(_flameTexture);
        }

        public static void ReportReaction(ReactionResult result, LiquidContainer container, float addedVolume)
        {
            ReportReaction(result, container, addedVolume, container != null ? container.liquidColor : Color.clear);
        }

        public static void ReportReaction(
            ReactionResult result, LiquidContainer container, float addedVolume, Color sourceColor)
        {
            if (!Application.isPlaying) return;
            var director = GetOrCreate();
            if (director == null) return;
            director.PlayReaction(result, container, addedVolume, sourceColor);
        }

        public static void PlayFlameTest(string element)
        {
            Vector3? anchor = FindFlameTestAnchor();
            if (anchor.HasValue) PlayFlameTest(element, anchor.Value);
        }

        public static void PlayFlameTest(string element, Vector3 origin)
        {
            var director = GetOrCreate();
            if (director == null) return;
            Color flame = Color.yellow;
            if (!string.IsNullOrWhiteSpace(element) && element.IndexOf("铜", StringComparison.OrdinalIgnoreCase) >= 0)
                flame = new Color(0.22f, 1f, 0.42f, 0.95f);
            else if (!string.IsNullOrWhiteSpace(element) && element.IndexOf("钾", StringComparison.OrdinalIgnoreCase) >= 0)
                flame = new Color(0.66f, 0.38f, 1f, 0.95f);

            director.ClearEffects();
            director.SpawnFlame(origin, flame, 0.031f, 3.8f);
            CurrentTelemetry = new ReactionTelemetrySnapshot
            {
                reactionId = "flame_test",
                runId = ServiceLocator.Get<ExperimentFlowController>()?.CurrentTelemetryRunId,
                reactionTitle = "焰色反应 · " + (element ?? "样品"),
                chartProfile = "flame_spectrum",
                operation = "reaction",
                reactionProgress = 1f,
                visualState = "stable",
                updatedAt = DateTime.UtcNow.ToString("O")
            };
            OnTelemetryChanged?.Invoke(CurrentTelemetry.Copy());
            director._clearRoutine = director.StartCoroutine(director.ClearAfter(6f));
        }

        public static ParticleSystem PlayTroughBubbles(Transform trackedPiece, float duration, float rate)
        {
            var director = GetOrCreate();
            if (director == null || trackedPiece == null) return null;
            director.ClearEffects();
            var emitter = director.SpawnSoftParticleSystem(
                "Trough Bubbles", trackedPiece.position, Vector3.up, 0.025f,
                new Color(0.86f, 0.95f, 1f, 0.80f), duration, rate,
                0.008f, 0.018f, 0.045f, 0f, 70, true);
            director._clearRoutine = director.StartCoroutine(director.ClearAfter(duration + 1.3f));
            return emitter;
        }

        public static void PlayContainedVapor(LiquidContainer vessel, Vector3 port, float duration, float strength)
        {
            var director = GetOrCreate();
            if (director == null || vessel == null) return;
            director.ClearEffects();
            var liquid = GetLiquidBounds(vessel);
            director.SpawnBubbleColumn("Generator Bubbles",
                liquid.center - Vector3.up * liquid.depth * 0.24f,
                liquid.radius * 0.5f, new Color(0.83f, 0.92f, 0.85f, 0.8f),
                Mathf.Min(duration, 4f), 18f, 42, liquid.depth);
            director.SpawnSoftParticleSystem("Contained Vapor Plume", port, Vector3.up, 0.013f,
                new Color(0.79f, 0.88f, 0.34f, Mathf.Clamp01(strength) * 0.6f),
                Mathf.Min(duration, 3f), 15f, 0.018f, 0.038f, 0.043f, 0f, 32, false);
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

        private void PlayReaction(
            ReactionResult result, LiquidContainer container, float addedVolume, Color sourceColor)
        {
            if (container == null) return;
            var profile = ReactionVisualProfile.Resolve(result);
            var assetProfile = ResolveAssetProfile(profile);
            LiquidBounds liquid = GetLiquidBounds(container);
            Vector3 origin = liquid.surface;
            CurrentTelemetry = BuildTelemetry(profile, result, container, addedVolume);
            OnTelemetryChanged?.Invoke(CurrentTelemetry.Copy());

            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled)
                return;

            ClearEffects();
            bool hasBlenderAnimation = SpawnBlenderReaction(profile.reactionId, origin);
            if (assetProfile != null)
            {
                if (!hasBlenderAnimation && assetProfile.usePrefabAccent)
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

            if (hasBlenderAnimation)
            {
                if (profile.reactionId == "acid_dilution" || profile.reactionId == "neutralization")
                    container.AnimateReactionSurface(profile.heatIntensity);
            }
            else
            {
                SpawnReactionSequence(container, result, profile, liquid, sourceColor);
            }
            _clearRoutine = StartCoroutine(ClearAfter(6f));
        }

        private bool SpawnBlenderReaction(string reactionId, Vector3 origin)
        {
            string assetName;
            switch (reactionId)
            {
                case "acid_dilution": assetName = "AcidIntoWater"; break;
                case "water_into_acid": assetName = "WaterIntoAcidSplash"; break;
                case "neutralization": assetName = "NeutralizationBlend"; break;
                default: return false;
            }

            string resourcePath = "ChemVR/VFX/Blender/" + assetName;
            GameObject template = Resources.Load<GameObject>(resourcePath);
            AnimationClip[] clips;
            if (!_blenderReactionClips.TryGetValue(assetName, out clips))
            {
                clips = Resources.LoadAll<AnimationClip>(resourcePath)
                    .Where(clip => clip != null && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                    .ToArray();
                _blenderReactionClips[assetName] = clips ?? Array.Empty<AnimationClip>();
            }

            if (template == null || clips == null || clips.Length == 0)
            {
                Debug.LogWarning("[ChemVR][Blender] Missing imported reaction model or animation clips: " + resourcePath, this);
                return false;
            }

            GameObject instance = Instantiate(template, origin, Quaternion.identity);
            instance.name = "Blender Reaction " + assetName;
            instance.transform.localScale = Vector3.one * 0.28f;
            Animation animation = instance.GetComponent<Animation>();
            if (animation == null) animation = instance.AddComponent<Animation>();
            animation.playAutomatically = false;

            int playable = 0;
            foreach (AnimationClip clip in clips)
            {
                if (clip == null || clip.length <= 0f) continue;
                animation.AddClip(clip, clip.name);
                AnimationState state = animation[clip.name];
                if (state == null) continue;
                state.layer = playable++;
                state.wrapMode = WrapMode.Once;
                animation.Play(clip.name, PlayMode.StopSameLayer);
            }

            if (playable == 0)
            {
                Destroy(instance);
                return false;
            }

            _activeEffects.Add(instance);
            return true;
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
                runId = ServiceLocator.Get<ExperimentFlowController>()?.CurrentTelemetryRunId,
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

        private struct LiquidBounds
        {
            public Vector3 center;
            public Vector3 surface;
            public float radius;
            public float depth;
        }

        private static LiquidBounds GetLiquidBounds(LiquidContainer container)
        {
            if (container != null)
            {
                container.EnsureLiquidVisuals();
                if (container.liquidRenderer != null)
                {
                    Bounds bounds = container.liquidRenderer.bounds;
                    return new LiquidBounds
                    {
                        center = bounds.center,
                        surface = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z),
                        radius = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.72f, 0.014f, 0.075f),
                        depth = Mathf.Clamp(bounds.size.y, 0.035f, 0.22f)
                    };
                }

                Vector3 fallback = container.transform.position + Vector3.up * 0.14f;
                return new LiquidBounds
                {
                    center = fallback - Vector3.up * 0.04f,
                    surface = fallback,
                    radius = 0.035f,
                    depth = 0.08f
                };
            }

            return new LiquidBounds { center = Vector3.zero, surface = Vector3.zero, radius = 0.035f, depth = 0.08f };
        }

        private static Vector3? FindFlameTestAnchor()
        {
            var station = ChemistryLab.Stations.ChemVRStationRef.FindStation("exp_flame_test");
            if (station != null && station.focusPoint != null)
                return station.focusPoint.position;

            GameObject stationRoot = GameObject.Find("Station_FlameTest");
            if (stationRoot != null)
            {
                Renderer[] renderers = stationRoot.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    Bounds bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    return new Vector3(bounds.center.x, bounds.min.y + 1.05f, bounds.center.z);
                }
                return stationRoot.transform.position + Vector3.up * 1.05f;
            }
            return null;
        }

        private void CreateParticleMaterials()
        {
            _bubbleTexture = CreateParticleTexture(true);
            _softParticleTexture = CreateParticleTexture(false);
            _sedimentTexture = CreateParticleTexture(false, true);
            _flameTexture = CreateFlameTexture();
            _bubbleMaterial = CreateParticleMaterial(_bubbleTexture, 3002);
            _softParticleMaterial = CreateParticleMaterial(_softParticleTexture);
            _sedimentMaterial = CreateParticleMaterial(_sedimentTexture, 3002);
            _flameMaterial = CreateParticleMaterial(_flameTexture);
        }

        private static Texture2D CreateFlameTexture()
        {
            const int w = 48, h = 80;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false, true)
            {
                name = "ChemVR Flame Silhouette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float taper = Mathf.Max(0.045f, Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.58f)) * (1f - v * 0.50f));
                for (int x = 0; x < w; x++)
                {
                    float u = ((x + 0.5f) / w) * 2f - 1f;
                    float bend = Mathf.Sin(v * 4.6f) * v * 0.22f;
                    float edge = Mathf.Abs(u - bend) / taper;
                    float opacity = (1f - SmoothRange(0.28f, 0.95f, edge)) *
                        SmoothRange(0f, 0.17f, v) * (1f - SmoothRange(0.62f, 0.99f, v));
                    pixels[y * w + x] = new Color(1f, 1f, 1f, opacity);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static float SmoothRange(float a, float b, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, value));

        private static Texture2D CreateParticleTexture(bool hollow, bool floc = false)
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = hollow ? "ChemVR Reaction Bubble Texture" : "ChemVR Reaction Vapor Texture",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha;
                    if (hollow)
                    {
                        float rim = Mathf.Exp(-Mathf.Pow((radius - 0.76f) / 0.105f, 2f)) * 0.76f;
                        float highlight = Mathf.Exp(-((dx + 0.28f) * (dx + 0.28f) + (dy - 0.26f) * (dy - 0.26f)) / 0.055f) * 0.42f;
                        alpha = Mathf.Clamp01((rim + highlight) * Mathf.Clamp01((1f - radius) * 5f));
                    }
                    else if (floc)
                    {
                        float grain = Mathf.PerlinNoise(3.7f + dx * 3.4f, 7.8f + dy * 3.4f);
                        alpha = Mathf.Clamp01((0.94f - radius) * 4f) *
                                Mathf.SmoothStep(0.10f, 1f, Mathf.Clamp01(grain * 2.0f - 0.38f));
                    }
                    else
                    {
                        float cloud = Mathf.Exp(-(dx * dx * 3.3f + dy * dy * 2.5f));
                        float structure = Mathf.PerlinNoise(1.7f + dx * 2.1f, 4.2f + dy * 2.6f);
                        alpha = cloud * Mathf.Lerp(0.37f, 0.85f, structure)
                            * (1f - SmoothRange(0.70f, 1f, radius));
                    }
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Material CreateParticleMaterial(Texture2D texture, int queue = 3000)
        {
            Shader shader = Shader.Find("Sprites/Default") ??
                            Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (shader == null) return null;

            var material = new Material(shader) { name = "ChemVR Reaction Particle Material" };
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", Color.white);
            material.renderQueue = queue;
            return material;
        }

        private void SpawnReactionSequence(
            LiquidContainer container, ReactionResult result, ReactionVisualProfile profile,
            LiquidBounds liquid, Color sourceColor)
        {
            if (profile == null) return;
            if (result != null && !ColorsNear(sourceColor, result.productColor))
                container.AnimateReactionTint(sourceColor,
                    profile.particleStyle == ReactionParticleStyle.ColorTransition ? 1.65f : 0.92f);

            Vector3 bubbleOrigin = liquid.center - Vector3.up * liquid.depth * 0.24f;
            switch (profile.particleStyle)
            {
                case ReactionParticleStyle.Sediment:
                    SpawnSoftParticleSystem(
                        "Precipitate Settling", liquid.center + Vector3.up * liquid.depth * 0.30f,
                        Vector3.down, liquid.radius * 0.58f,
                        Color.Lerp(profile.primaryColor, new Color(0.74f, 0.91f, 1f), 0.35f),
                        2.4f, 30f, 0.008f, 0.023f,
                        liquid.depth * 0.44f, 0f, 72, false);
                    break;

                case ReactionParticleStyle.Bubbles:
                case ReactionParticleStyle.GasCloud:
                    float flow = Mathf.Clamp(profile.gasFlow, 0.45f, 2.4f);
                    SpawnBubbleColumn(
                        "Reaction Gas Bubbles", bubbleOrigin, liquid.radius * 0.68f,
                        new Color(0.82f, 0.93f, 1f, 0.82f),
                        2.35f, Mathf.Lerp(12f, 32f, flow / 2.4f), 76, liquid.depth);
                    if (IsReaction(profile.reactionId, "chlorine"))
                    {
                        SpawnSoftParticleSystem(
                            "Chlorine Hood Plume", liquid.surface + Vector3.up * 0.025f,
                            Vector3.up, liquid.radius * 0.42f,
                            new Color(0.78f, 0.91f, 0.39f, 0.21f),
                            1.8f, 4.5f, 0.018f, 0.047f, 0.12f, 0f, 32, false);
                    }
                    break;

                case ReactionParticleStyle.Foam:
                    SpawnBubbleColumn(
                        "Oxygen Bubble Column", bubbleOrigin, liquid.radius * 0.72f,
                        new Color(0.89f, 0.96f, 1f, 0.86f),
                        2.7f, 42f, 92, liquid.depth);
                    SpawnSoftParticleSystem(
                        "Oxygen Surface Foam", liquid.surface - Vector3.up * 0.008f,
                        Vector3.up, liquid.radius * 0.52f,
                        new Color(0.93f, 0.98f, 1f, 0.32f),
                        1.8f, 6.5f, 0.012f, 0.026f, 0.035f, 0f, 48, false);
                    break;

                case ReactionParticleStyle.HeatHalo:
                    container.AnimateReactionSurface(profile.heatIntensity);
                    if (profile.gasFlow > 0f)
                        SpawnBubbleColumn(
                            "Thermal Reaction Bubbles", bubbleOrigin, liquid.radius * 0.42f,
                            new Color(0.92f, 0.94f, 0.96f, 0.58f),
                            1.5f, 8f, 34, liquid.depth);
                    if (profile.showFlame)
                        SpawnFlame(liquid.surface + Vector3.up * 0.02f, new Color(1f, 0.52f, 0.16f, 0.94f), liquid.radius);
                    if (IsReaction(profile.reactionId, "sodium_water"))
                        StartCoroutine(AnimateSodiumBead(
                            liquid.surface, liquid.radius * 0.35f,
                            new Color(0.78f, 0.84f, 0.90f, 1f), 1.5f));
                    break;

                case ReactionParticleStyle.Flame:
                    SpawnFlame(liquid.surface, profile.primaryColor, liquid.radius);
                    break;

                case ReactionParticleStyle.Splash:
                    SpawnDropletBurst(liquid.surface, profile.primaryColor, liquid.radius);
                    SpawnSoftParticleSystem(
                        "Acid Dilution Vapor", liquid.surface + Vector3.up * 0.02f,
                        Vector3.up, liquid.radius * 0.28f,
                        new Color(0.93f, 0.94f, 0.96f, 0.20f),
                        1.5f, 5f, 0.014f, 0.034f, 0.11f, 0f, 32, false);
                    break;

                default:
                    break;
            }
        }

        private static bool ColorsNear(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.06f &&
                   Mathf.Abs(a.g - b.g) < 0.06f &&
                   Mathf.Abs(a.b - b.b) < 0.06f &&
                   Mathf.Abs(a.a - b.a) < 0.06f;
        }

        private static bool IsReaction(string reactionId, string expected)
        {
            return string.Equals(reactionId, expected, StringComparison.OrdinalIgnoreCase);
        }

        private void SpawnBubbleColumn(
            string name, Vector3 origin, float radius, Color color,
            float duration, float rate, int maxParticles, float depth)
        {
            SpawnSoftParticleSystem(
                name, origin, Vector3.up, radius, color,
                duration, rate, 0.008f, 0.020f, depth * 0.44f, 0f,
                maxParticles, true);
        }

        private IEnumerator AnimateSodiumBead(Vector3 origin, float radius, Color color, float duration)
        {
            EnsureSodiumBeadMaterial(color);
            if (_sodiumBeadMaterial == null) yield break;

            var bead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bead.name = "Reaction Sodium Bead";
            bead.transform.position = origin;
            bead.transform.localScale = Vector3.one * radius;
            Collider collider = bead.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            Renderer renderer = bead.GetComponent<Renderer>();
            renderer.sharedMaterial = _sodiumBeadMaterial;
            _activeEffects.Add(bead);

            float elapsed = 0f;
            Vector3 center = origin + Vector3.up * 0.012f;
            float travel = Mathf.Max(0.025f, radius * 2.2f);
            while (elapsed < duration && bead != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float angle = elapsed * 4.8f;
                float height = Mathf.Sin(t * Mathf.PI) * radius * 0.45f;
                bead.transform.position = center +
                    new Vector3(Mathf.Cos(angle) * travel * t, height, Mathf.Sin(angle) * travel * t);
                bead.transform.Rotate(Vector3.forward, 420f * Time.unscaledDeltaTime, Space.Self);
                bead.transform.localScale = Vector3.one * (radius * (1f - 0.28f * t));
                yield return null;
            }
            if (bead != null) Destroy(bead);
        }

        private void EnsureSodiumBeadMaterial(Color color)
        {
            if (_sodiumBeadMaterial != null) return;
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse");
            if (shader == null) return;
            _sodiumBeadMaterial = new Material(shader)
            {
                name = "ChemVR Sodium Bead Material",
                color = color
            };
            if (_sodiumBeadMaterial.HasProperty("_Metallic"))
                _sodiumBeadMaterial.SetFloat("_Metallic", 0.72f);
            if (_sodiumBeadMaterial.HasProperty("_Glossiness"))
                _sodiumBeadMaterial.SetFloat("_Glossiness", 0.86f);
        }

        private ParticleSystem SpawnSoftParticleSystem(
            string name, Vector3 origin, Vector3 direction, float radius, Color color,
            float duration, float rate, float minSize, float maxSize,
            float speed, float gravity, int maxParticles, bool bubbles)
        {
            var go = new GameObject("Reaction " + name);
            go.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = Mathf.Max(0.35f, duration);
            main.startLifetime = bubbles
                ? new ParticleSystem.MinMaxCurve(0.80f, 1.25f)
                : new ParticleSystem.MinMaxCurve(duration * 0.42f, duration * 0.76f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.62f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.maxParticles = Mathf.Max(1, maxParticles);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = Mathf.Max(0f, rate);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = bubbles || direction.y < 0f ? 6f : 16f;
            shape.radius = Mathf.Max(0.004f, radius);
            shape.arc = 360f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 0.50f), new Keyframe(0.28f, 1f), new Keyframe(1f, 0.72f)));

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.72f, 0.14f),
                    new GradientAlphaKey(0.42f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLifetime.color = gradient;

            if (!bubbles && (name.IndexOf("Plume", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             name.IndexOf("Steam", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 0.018f;
                noise.frequency = 1.3f;
                noise.scrollSpeed = 0.35f;
                main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
            }

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = bubbles ? _bubbleMaterial
                    : direction.y < 0f ? _sedimentMaterial : _softParticleMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            ps.Play(true);
            _activeEffects.Add(go);
            return ps;
        }

        private void SpawnDropletBurst(Vector3 origin, Color color, float radius)
        {
            var go = new GameObject("Reaction Dilution Droplets");
            go.transform.position = origin;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.82f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.52f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.010f);
            main.startColor = new Color(color.r, color.g, color.b, 0.72f);
            main.gravityModifier = 0.42f;
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(0.008f, radius * 0.28f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = _softParticleMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ps.Play(true);
            _activeEffects.Add(go);
        }

        private void SpawnFlame(Vector3 origin, Color color, float radius, float duration = 0.85f)
        {
            float width = Mathf.Clamp(radius * 1.1f, 0.016f, 0.045f);
            var flame = SpawnSoftParticleSystem(
                "Flame Core", origin + Vector3.up * width * 1.1f, Vector3.up,
                width * 0.08f, color, duration, 23f, width, width * 1.25f, 0.045f, 0f, 19, false);
            flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = flame.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.47f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(width * 0.86f, width * 1.17f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(width * 2.3f, width * 3.2f);
            main.startSizeZ = main.startSizeX;
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            var renderer = flame.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _flameMaterial;
            renderer.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            flame.Play(true);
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
