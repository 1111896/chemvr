using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace ChemistryLab.Core
{
    /// <summary>
    /// ChemVR 的单一运行时视觉质量入口。项目保持 Built-in Render Pipeline；
    /// 此组件只应用显示质量、相机、灯光和粒子预算，不触碰实验数据或交互状态。
    /// </summary>
    public sealed class ChemVRVisualQualityDirector : MonoBehaviour
    {
        private static ChemVRVisualQualityDirector _instance;
        private ChemVRVisualQualityProfile _activeProfile;
        private readonly List<XRDisplaySubsystem> _xrDisplays = new List<XRDisplaySubsystem>(1);
        private bool _applied;
        private bool _foveationApplied;

        /// <summary>获取当前场景中的视觉质量入口。</summary>
        public static ChemVRVisualQualityDirector Instance => _instance;

        /// <summary>获取当前应用的视觉质量配置。</summary>
        public ChemVRVisualQualityProfile ActiveProfile => _activeProfile;

        /// <summary>旧增强器用此状态避免重复改写全局画面。</summary>
        public static bool IsVisualAuthorityActive => true;

        /// <summary>Built-in 项目始终不绑定 SRP 管线。</summary>
        public bool IsUrpActive => false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled || _instance != null)
                return;

            ChemVRVisualQualityDirector existing =
                FindObjectOfType<ChemVRVisualQualityDirector>(true);
            if (existing != null)
            {
                _instance = existing;
                return;
            }

            GameObject host = GameObject.Find("LabManager");
            if (host == null) host = new GameObject("LabManager");
            _instance = host.AddComponent<ChemVRVisualQualityDirector>();
            DontDestroyOnLoad(host);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }

            _instance = this;
            ApplyForCurrentPlatform();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>按当前平台和 XR 状态应用一次 Built-in 质量配置。</summary>
        public void ApplyForCurrentPlatform()
        {
            _activeProfile = SelectProfile();
            if (_activeProfile == null)
            {
                Debug.LogWarning("[ChemVR][VisualQuality] 未找到质量配置，保持引擎默认设置。");
                return;
            }

            ApplyBuiltinSettings(_activeProfile);
            ApplyCameraSettings(_activeProfile);
            ApplyPostProcess(_activeProfile);
            ApplyParticleBudget(_activeProfile);
            ApplyFoveatedRendering(_activeProfile);
            _applied = true;

            Debug.Log(
                $"[ChemVR][VisualQuality] 已应用 {_activeProfile.tier}：" +
                $"Pipeline=Built-in, MSAA={_activeProfile.msaaSamples}, " +
                $"Scale={_activeProfile.renderScale:0.00}, " +
                $"HDR={_activeProfile.hdr}, Bloom={_activeProfile.bloomIntensity:0.00}");
        }

        private void Update()
        {
            if (!_applied) ApplyForCurrentPlatform();
            else if (!_foveationApplied) ApplyFoveatedRendering(_activeProfile);
        }

        private static ChemVRVisualQualityProfile SelectProfile()
        {
            if (HasArgument("-chemvr-capture"))
                return Resources.Load<ChemVRVisualQualityProfile>(
                    "ChemVR/VisualQuality/DesktopCapture");

            if (Application.platform == RuntimePlatform.Android)
                return Resources.Load<ChemVRVisualQualityProfile>(
                    "ChemVR/VisualQuality/Premium");

            // Desktop XR uses the PC profile. XRSettings.isDeviceActive alone
            // cannot distinguish a PC headset from a standalone Android headset.
            return Resources.Load<ChemVRVisualQualityProfile>(
                "ChemVR/VisualQuality/Ultimate");
        }

        private static void ApplyBuiltinSettings(ChemVRVisualQualityProfile profile)
        {
            QualitySettings.antiAliasing = NormalizeMsaa(profile.msaaSamples);
            QualitySettings.shadowDistance =
                profile.tier == ChemVRVisualQualityTier.Premium ? 18f : 42f;
            QualitySettings.realtimeReflectionProbes = profile.realtimeReflectionProbes;
            QualitySettings.pixelLightCount =
                Mathf.Clamp(profile.additionalLightLimit + 1, 1, 8);
            QualitySettings.softParticles = profile.tier != ChemVRVisualQualityTier.Premium;
            QualitySettings.lodBias =
                profile.tier == ChemVRVisualQualityTier.Premium ? 1f : 1.5f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.76f, 0.78f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.57f, 0.58f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.27f, 0.27f, 1f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = false;

            Light[] lights = FindObjectsOfType<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light light = lights[i];
                if (light == null) continue;
                if (light.type == LightType.Directional)
                {
                    light.color = new Color(0.93f, 0.97f, 1f, 1f);
                    light.intensity = Mathf.Clamp(light.intensity, 0.65f, 1.15f);
                    light.shadows = profile.tier == ChemVRVisualQualityTier.Premium
                        ? LightShadows.None
                        : LightShadows.Soft;
                }
                else if (light.type == LightType.Area)
                {
                    light.intensity = Mathf.Clamp(light.intensity, 350f, 900f);
                }
            }
        }

        private static void ApplyCameraSettings(ChemVRVisualQualityProfile profile)
        {
            if (XRSettings.isDeviceActive)
            {
                XRSettings.eyeTextureResolutionScale =
                    Mathf.Clamp(profile.renderScale, 0.7f, 1.2f);
            }

            Camera[] cameras = FindObjectsOfType<Camera>(true);
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera == null) continue;
                camera.allowHDR = profile.hdr;
                camera.depthTextureMode = profile.depthTexture
                    ? DepthTextureMode.Depth
                    : DepthTextureMode.None;
                camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, 0.03f);
            }
        }

        private static void ApplyPostProcess(ChemVRVisualQualityProfile profile)
        {
            if (!profile.useBuiltinPostProcess) return;

            Camera[] cameras = FindObjectsOfType<Camera>(true);
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera == null) continue;

                ChemistryLab.VFX.SimpleBloom bloom =
                    camera.GetComponent<ChemistryLab.VFX.SimpleBloom>();
                if (bloom == null)
                    bloom = camera.gameObject.AddComponent<ChemistryLab.VFX.SimpleBloom>();
                bloom.threshold = Mathf.Max(1.1f, profile.bloomThreshold);
                bloom.intensity = Mathf.Clamp(profile.bloomIntensity, 0f, 0.22f);
                bloom.blurIterations =
                    profile.tier == ChemVRVisualQualityTier.Premium ? 1 : 2;
                bloom.downsample = profile.tier == ChemVRVisualQualityTier.Premium ? 2 : 1;
                bloom.enableTonemapping = profile.enableAcesTonemapping;
                bloom.enabled = !XRSettings.isDeviceActive || profile.bloomOnStandalone;
            }
        }

        private static void ApplyParticleBudget(ChemVRVisualQualityProfile profile)
        {
            ParticleSystem[] systems = FindObjectsOfType<ParticleSystem>(true);
            float multiplier = Mathf.Clamp(profile.particleMultiplier, 0.1f, 1f);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem system = systems[i];
                if (system == null) continue;
                ParticleSystem.MainModule main = system.main;
                main.maxParticles = Mathf.Max(1, Mathf.RoundToInt(main.maxParticles * multiplier));
            }
        }

        private void ApplyFoveatedRendering(ChemVRVisualQualityProfile profile)
        {
            if (profile == null ||
                Application.platform != RuntimePlatform.Android ||
                !profile.fixedFoveatedRendering)
            {
                _foveationApplied = true;
                return;
            }

            _xrDisplays.Clear();
            SubsystemManager.GetSubsystems(_xrDisplays);
            for (int i = 0; i < _xrDisplays.Count; i++)
            {
                XRDisplaySubsystem display = _xrDisplays[i];
                if (display == null || !display.running) continue;

                // Premium uses fixed foveation; no eye-tracking permission is requested.
                display.foveatedRenderingFlags = XRDisplaySubsystem.FoveatedRenderingFlags.None;
                display.foveatedRenderingLevel = 0.5f;
                _foveationApplied = true;
                Debug.Log("[ChemVR][VisualQuality] Android fixed foveated rendering enabled (0.5).");
                return;
            }
        }

        private static int NormalizeMsaa(int samples)
        {
            if (samples >= 8) return 8;
            if (samples >= 4) return 4;
            if (samples >= 2) return 2;
            return 0;
        }

        private static bool HasArgument(string expected)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], expected, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
