using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Playables;
using UnityEngine.UI;
using TMPro;
using UnityEngine.XR;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using ChemistryLab.AI;
using ChemistryLab.Interaction;
using ChemistryLab.UI;

namespace ChemistryLab.Core
{
    /// <summary>
    /// Runtime bootstrap that makes the project runnable from any scene,
    /// including the imported laboratory scene. It creates the minimum set of
    /// services, camera/light, desktop input and interactive equipment when
    /// the scene does not already contain them.
    /// </summary>
    public class ChemVRRuntimeBootstrap : MonoBehaviour
    {
        private bool _lastXRDeviceActive;
        private float _nextUIRouterRefresh;
        private static bool _missingXRActionAssetWarningLogged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (Object.FindObjectOfType<ChemVRRuntimeBootstrap>() != null) return;
            var go = new GameObject("ChemVRRuntimeBootstrap");
            go.AddComponent<ChemVRRuntimeBootstrap>();
        }

        private void Awake()
        {
            if (ChemVRRuntimeFreeze.RuntimeSceneFallbacksEnabled)
                EnsureEnvironment();
            // Input routing is a runtime requirement even when authored scene
            // fallbacks are frozen. Keep it deterministic for both headset and
            // desktop mirror runs.
            EnsureEventSystemAndInputRouting();
            EnsureCaptureOnlyComponents();
            ApplyCaptureBackdropPolicy();
            EnsureXROriginCamera();
            EnsurePhysicsRepair();
            NormalizeParticleVelocityCurves();
            // Local desktop TTS is safe and independent of XR/runtime
            // fallback generation. Keep it available even while the authored
            // scene remains frozen, so mentor speech does not fall back to a
            // 20-second Python network request.
            EnsureLocalTts();
            if (ChemVRRuntimeFreeze.RuntimeSceneFallbacksEnabled)
            {
                EnsureServices();
                EnsureInteractionComponents();
            }
            _lastXRDeviceActive = IsXRDeviceActive();
            if (_lastXRDeviceActive) EnsureVRShowcaseDirector();
            ConfigureWorldSpaceUIRaycasters(_lastXRDeviceActive);
            ConfigureControllerLineVisuals(_lastXRDeviceActive);
            ConfigureXRUIInteractors(_lastXRDeviceActive);
            ConfigureXRInteractors(_lastXRDeviceActive);
            if (!_lastXRDeviceActive) PositionDesktopRig();
            ConfigureCameraTimelines(_lastXRDeviceActive);
            ConfigurePushToTalkControls();
        }

        /// <summary>
        /// The authored scene intentionally stays frozen during normal runs,
        /// but a local evidence capture still needs its deterministic director.
        /// Keep capture-only scene repair scoped to the explicit capture flag;
        /// normal headsets receive only the director required by the hand-menu demo button.
        /// </summary>
        private static void EnsureCaptureOnlyComponents()
        {
            if (!HasCommandLineArgument("-chemvr-capture")) return;

            GameObject host = GameObject.Find("LabManager");
            if (host == null) host = new GameObject("LabManager");

            EnsureComponentByName(host, "ChemistryLab.UI.VRShowcaseDirector");
            Debug.Log("[ChemVR][Capture] 已启用本地录屏导演组件。");
        }

        private static void ApplyCaptureBackdropPolicy()
        {
            if (!HasCommandLineArgument("-chemvr-capture")) return;

            HideNonShowcaseSceneObjects();

            // Keep the authored lab and its real acid-dilution station visible.
            // The capture-specific primitive studio obscures those assets and
            // makes the showcase look unlike the headset experience.
            GameObject backdrop = GameObject.Find("ChemVR Backdrop");
            if (backdrop != null) backdrop.SetActive(true);

            Camera camera = Camera.main;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.Skybox;
                Debug.Log("[ChemVR][Capture] 桌面镜像相机已切换为 Skybox clear flags。");
            }
        }

        private static void HideNonShowcaseSceneObjects()
        {
            // The authored scene contains eight stations. A competition-style
            // desktop mirror should read as one deliberate experiment, not a
            // wide room with unrelated props leaking into frame.
            string[] inactiveStations =
            {
                "Station_Neutralization",
                "Station_Precipitation",
                "Station_CarbonDioxide",
                "Station_Catalyst",
                "Station_Chlorine",
                "ChlorineStation",
                "Station_SodiumWater",
                "SodiumStation",
                "Station_FlameTest"
            };

            for (int i = 0; i < inactiveStations.Length; i++)
            {
                GameObject station = GameObject.Find(inactiveStations[i]);
                if (station != null) station.SetActive(false);
            }

            // ChemVRVisualPolish creates these at a generic fallback origin
            // when the authored scene has no runtime table. They are useful in
            // free exploration but become a stray line in the capture lens.
            string[] captureOnlyNoise =
            {
                "ChemVR Hero Backdrop",
                "ChemVR Hero Backdrop Accent",
                "ChemVR Ground Glow",
                "ChemVR Polish Rim Light",
                "ChemVR Lab Assistant"
            };
            for (int i = 0; i < captureOnlyNoise.Length; i++)
            {
                GameObject noise = GameObject.Find(captureOnlyNoise[i]);
                if (noise != null) noise.SetActive(false);
            }

            // The authored environment adds floating station identifiers for
            // free exploration. They sit directly over the apparatus in a
            // close desktop showcase and compete with the experiment labels.
            Transform[] transforms = Object.FindObjectsOfType<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform candidate = transforms[i];
                if (candidate == null) continue;
                string name = candidate.name ?? string.Empty;
                if (name.StartsWith("TableLabel_", System.StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "StationLabel", System.StringComparison.OrdinalIgnoreCase))
                    candidate.gameObject.SetActive(false);
            }

            // Preserve the authored lab renderers. A blanket disable used to
            // replace the real apparatus with a capture-only primitive mockup.
        }

        private static void CreateCaptureStudio()
        {
            if (GameObject.Find("ChemVR Capture Studio") != null) return;

            Vector3 focus = new Vector3(-4.85f, 1.0f, 3.83f);
            GameObject water = GameObject.Find("Reagent_Water");
            GameObject acid = GameObject.Find("Reagent_ConcentratedSulfuricAcid");
            if (water != null && acid != null)
                focus = (water.transform.position + acid.transform.position) * 0.5f;
            else
            {
                GameObject station = GameObject.Find("Station_AcidDilution");
                if (station != null) focus = station.transform.position + Vector3.up;
            }

            GameObject root = new GameObject("ChemVR Capture Studio");
            root.transform.position = focus;
            Debug.Log("[ChemVR][Capture] 展示棚锚点: " + focus.ToString("F2"));

            // Place the studio just behind the active apparatus. The authored
            // environment is farther back, but its white wall can otherwise
            // overpower the capture grade and wash out the glassware.
            float wallZ = 0.52f;
            Material wall = CreateCaptureMaterial(
                "ChemVR Capture Wall",
                new Color(0.12f, 0.20f, 0.21f, 1f),
                0.02f, 0.18f, 0.68f);
            Material panelA = CreateCaptureMaterial(
                "ChemVR Capture Panel A",
                new Color(0.17f, 0.28f, 0.28f, 1f),
                0.05f, 0.24f, 0.7f);
            Material panelB = CreateCaptureMaterial(
                "ChemVR Capture Panel B",
                new Color(0.22f, 0.26f, 0.26f, 1f),
                0.02f, 0.32f, 0.74f);
            Material trim = CreateCaptureMaterial(
                "ChemVR Capture Cyan Trim",
                new Color(0.12f, 0.72f, 0.76f, 1f),
                1.8f, 0.12f, 0.82f);
            Material amber = CreateCaptureMaterial(
                "ChemVR Capture Amber Trim",
                new Color(0.95f, 0.46f, 0.15f, 1f),
                1.2f, 0.12f, 0.8f);
            Material floor = CreateCaptureMaterial(
                "ChemVR Capture Floor",
                new Color(0.20f, 0.25f, 0.25f, 1f),
                0.01f, 0.28f, 0.55f);

            CreateCaptureCube(root.transform, "Capture Floor",
                focus + new Vector3(0f, -0.12f, 0.45f),
                new Vector3(7.0f, 0.08f, 4.4f), floor);
            CreateCaptureCube(root.transform, "Capture Wall",
                focus + new Vector3(0f, 1.65f, wallZ),
                new Vector3(8.8f, 4.35f, 0.12f), wall);

            // Three offset wall bays provide depth and a readable silhouette
            // behind the glassware without competing with the live apparatus.
            CreateCaptureCube(root.transform, "Capture Bay Left",
                focus + new Vector3(-2.15f, 1.65f, wallZ - 0.09f),
                new Vector3(2.55f, 3.75f, 0.045f), panelA);
            CreateCaptureCube(root.transform, "Capture Bay Center",
                focus + new Vector3(0f, 1.65f, wallZ - 0.10f),
                new Vector3(2.55f, 3.75f, 0.045f), panelB);
            CreateCaptureCube(root.transform, "Capture Bay Right",
                focus + new Vector3(2.15f, 1.65f, wallZ - 0.09f),
                new Vector3(2.55f, 3.75f, 0.045f), panelA);

            CreateCaptureCube(root.transform, "Capture Top Trim",
                focus + new Vector3(0f, 1.48f, wallZ - 0.15f),
                new Vector3(6.5f, 0.035f, 0.035f), trim);
            CreateCaptureCube(root.transform, "Capture Mid Trim",
                focus + new Vector3(0f, 0.42f, wallZ - 0.15f),
                new Vector3(6.5f, 0.018f, 0.018f), trim);
            CreateCaptureCube(root.transform, "Capture Amber Trim",
                focus + new Vector3(-2.35f, 0.96f, wallZ - 0.16f),
                new Vector3(0.028f, 2.55f, 0.028f), amber);
            CreateCaptureCube(root.transform, "Capture Cyan Trim",
                focus + new Vector3(2.35f, 0.96f, wallZ - 0.16f),
                new Vector3(0.028f, 2.55f, 0.028f), trim);

            // A shallow header board and two shelves make the space feel like
            // a designed lab bay instead of a flat color card.
            Material header = CreateCaptureMaterial(
                "ChemVR Capture Header",
                new Color(0.13f, 0.26f, 0.26f, 1f),
                0.12f, 0.36f, 0.8f);
            CreateCaptureCube(root.transform, "Capture Header",
                focus + new Vector3(0f, 0.62f, wallZ - 0.18f),
                new Vector3(3.8f, 0.48f, 0.06f), header);
            CreateCaptureCube(root.transform, "Capture Shelf Left",
                focus + new Vector3(-2.55f, 0.98f, wallZ - 0.22f),
                new Vector3(1.25f, 0.045f, 0.30f), header);
            CreateCaptureCube(root.transform, "Capture Shelf Right",
                focus + new Vector3(2.55f, 0.98f, wallZ - 0.22f),
                new Vector3(1.25f, 0.045f, 0.30f), header);

            CreateCaptureText(root.transform, "Capture Title",
                "CHEMVR  /  ACID DILUTION",
                focus + new Vector3(0f, 0.56f, wallZ - 0.23f),
                0.009f, 30, new Color(0.88f, 0.99f, 0.96f, 1f));
            CreateCaptureText(root.transform, "Capture Subtitle",
                "AI SAFETY TRAINING  //  STATION 01",
                focus + new Vector3(0f, 0.30f, wallZ - 0.23f),
                0.007f, 18, new Color(1f, 0.68f, 0.30f, 1f));

            CreateCaptureLight(root.transform, "Capture Key Light",
                focus + new Vector3(-1.5f, 2.4f, -0.45f),
                new Color(0.58f, 0.90f, 1f, 1f), 1.55f, 4.5f);
            CreateCaptureLight(root.transform, "Capture Warm Light",
                focus + new Vector3(1.5f, 1.65f, -0.25f),
                new Color(1f, 0.46f, 0.18f, 1f), 0.7f, 3.0f);
            CreateCaptureLight(root.transform, "Capture Back Light",
                focus + new Vector3(0f, 2.0f, 1.0f),
                new Color(0.10f, 0.72f, 0.68f, 1f), 0.55f, 3.5f);

            // Small display bottles echo the real glassware and add scale to
            // the background shelves without touching experiment colliders.
            for (int i = 0; i < 4; i++)
            {
                float x = -2.90f + i * 0.24f;
                CreateCaptureCylinder(root.transform, "Capture Bottle L" + i,
                    focus + new Vector3(x, 1.15f, wallZ - 0.38f),
                    new Vector3(0.07f, 0.14f, 0.07f),
                    i % 2 == 0 ? amber : trim);
            }
            for (int i = 0; i < 4; i++)
            {
                float x = 2.20f + i * 0.24f;
                CreateCaptureCylinder(root.transform, "Capture Bottle R" + i,
                    focus + new Vector3(x, 1.15f, wallZ - 0.38f),
                    new Vector3(0.07f, 0.14f, 0.07f),
                    i % 2 == 0 ? trim : amber);
            }

            Debug.Log("[ChemVR][Capture] 已创建独立展示棚：单实验台、层板、灯带与标题牌。");
        }

        private static GameObject CreateCaptureCube(
            Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.transform.localScale = scale;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return go;
        }

        private static GameObject CreateCaptureCylinder(
            Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.transform.localScale = scale;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return go;
        }

        private static void CreateCaptureText(
            Transform parent, string name, string value, Vector3 position,
            float characterSize, int fontSize, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = position;
            TextMesh text = go.AddComponent<TextMesh>();
            text.text = value;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = characterSize;
            text.fontSize = fontSize;
            text.color = color;
            text.richText = false;
        }

        private static void CreateCaptureLight(
            Transform parent, string name, Vector3 position, Color color,
            float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        private static Material CreateCaptureMaterial(
            string name, Color color, float emission, float metallic, float smoothness)
        {
            return ChemVRMaterialFactory.CreateLit(
                name, color, metallic, smoothness, emission * 0.18f);
        }

        private static bool HasCommandLineArgument(string expected)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], expected, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void Start()
        {
            // RuntimeLabBuilder owns its scene-level initialization. Calling it
            // here as well causes a full equipment scan twice on scene load.
            ConfigurePushToTalkControls();
            ConfigureVRLabUIVisibility(_lastXRDeviceActive);
        }

        private static void ConfigurePushToTalkControls()
        {
            var voice = Object.FindObjectOfType<VoiceRecognitionManager>(true);
            if (voice == null) return;

            // Keep the authored buttons, but replace click-toggle behavior with
            // pointer down/up push-to-talk. This works for desktop and XR UI.
            foreach (string objectName in new[] { "VoiceStart", "MicButton" })
            {
                GameObject buttonObject = FindSceneObject(objectName);
                if (buttonObject == null) continue;
                Button button = buttonObject.GetComponent<Button>();
                if (button == null) continue;
                button.onClick.RemoveAllListeners();
                VoiceHoldButton hold = buttonObject.GetComponent<VoiceHoldButton>();
                if (hold == null) hold = buttonObject.AddComponent<VoiceHoldButton>();
                hold.voice = voice;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = "按住说话";
            }
        }

        private static GameObject FindSceneObject(string objectName)
        {
            foreach (Transform candidate in Object.FindObjectsOfType<Transform>(true))
            {
                if (candidate != null && candidate.name == objectName)
                    return candidate.gameObject;
            }
            return null;
        }

        private void Update()
        {
            bool xrDeviceActive = IsXRDeviceActive();
            // OpenXR can finish starting after scene load. Re-evaluate the UI
            // path so controller rays remain usable instead of leaving the
            // desktop EventSystem active in a headset.
            if (xrDeviceActive != _lastXRDeviceActive || Time.unscaledTime >= _nextUIRouterRefresh)
            {
                bool modeChanged = xrDeviceActive != _lastXRDeviceActive;
                if (modeChanged && xrDeviceActive) EnsureVRShowcaseDirector();
                ConfigureInputModules(EventSystem.current);
                ConfigureWorldSpaceUIRaycasters(xrDeviceActive);
                ConfigureControllerLineVisuals(xrDeviceActive);
                ConfigureXRUIInteractors(xrDeviceActive);
                ConfigureVRLabUIVisibility(xrDeviceActive);
                ConfigureXRInteractors(xrDeviceActive);
                if (modeChanged && !xrDeviceActive) PositionDesktopRig();
                ConfigureCameraTimelines(xrDeviceActive);
                if (ChemVRRuntimeFreeze.RuntimeSceneFallbacksEnabled)
                {
                    EnsurePresentationForRuntimeMode(xrDeviceActive);
                    EnsureDesktopComponentsForRuntimeMode(xrDeviceActive);
                }
                _lastXRDeviceActive = xrDeviceActive;
                _nextUIRouterRefresh = Time.unscaledTime + 1.5f;
            }
        }

        /// <summary>
        /// 导入模型（如 forceps.fbx 镊子）常带非凸 MeshCollider + 非运动学 Rigidbody，
        /// Unity 5 之后已不再支持，会持续打印错误并影响物理求解。
        /// 统一把这类刚体置为运动学（XR 抓取交互同样要求 kinematic），消除报错。
        /// </summary>
        private static void EnsurePhysicsRepair()
        {
            Rigidbody[] bodies = Object.FindObjectsOfType<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++)
            {
                Rigidbody rb = bodies[i];
                if (rb == null || rb.isKinematic) continue;
                MeshCollider mesh = rb.GetComponent<MeshCollider>();
                if (mesh != null && !mesh.convex)
                {
                    rb.isKinematic = true;
                }
            }
        }

        /// <summary>
        /// Unity requires the X/Y/Z curves in ParticleSystem.velocityOverLifetime
        /// to use one shared curve mode. Older scene data can contain a mix of
        /// TwoConstants and Constant curves (notably the legacy ChlorineGas
        /// effect), which produces the editor/runtime error "Particle Velocity
        /// curves must all be in the same mode". Normalize only mismatched
        /// modules, preserving each axis' current range as TwoConstants.
        /// </summary>
        public static int NormalizeParticleVelocityCurves()
        {
            int changed = 0;
            ParticleSystem[] systems = Object.FindObjectsOfType<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem system = systems[i];
                if (system == null) continue;

                ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
                ParticleSystem.MinMaxCurve x = velocity.x;
                ParticleSystem.MinMaxCurve y = velocity.y;
                ParticleSystem.MinMaxCurve z = velocity.z;
                if (x.mode == y.mode && y.mode == z.mode) continue;

                float xMin, xMax, yMin, yMax, zMin, zMax;
                GetCurveRange(x, out xMin, out xMax);
                GetCurveRange(y, out yMin, out yMax);
                GetCurveRange(z, out zMin, out zMax);

                bool wasEnabled = velocity.enabled;
                velocity.enabled = false;
                velocity.x = new ParticleSystem.MinMaxCurve(xMin, xMax);
                velocity.y = new ParticleSystem.MinMaxCurve(yMin, yMax);
                velocity.z = new ParticleSystem.MinMaxCurve(zMin, zMax);
                velocity.enabled = wasEnabled;
                changed++;
            }

            if (changed > 0)
                Debug.Log("[ChemVR][粒子] 已统一 Velocity over Lifetime 三轴曲线模式 ×" + changed);
            return changed;
        }

        private static void GetCurveRange(ParticleSystem.MinMaxCurve curve, out float min, out float max)
        {
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.TwoConstants:
                    min = curve.constantMin;
                    max = curve.constantMax;
                    break;
                case ParticleSystemCurveMode.TwoCurves:
                    min = curve.curveMin != null ? curve.curveMin.Evaluate(0f) * curve.curveMultiplier : curve.constant;
                    max = curve.curveMax != null ? curve.curveMax.Evaluate(0f) * curve.curveMultiplier : curve.constant;
                    break;
                case ParticleSystemCurveMode.Curve:
                    min = max = curve.curve != null ? curve.curve.Evaluate(0f) * curve.curveMultiplier : curve.constant;
                    break;
                default:
                    min = max = curve.constant;
                    break;
            }
            if (min > max)
            {
                float swap = min;
                min = max;
                max = swap;
            }
        }
        private static void EnsureEnvironment()
        {
            EnsureCamera();
            EnsureLight();
            EnsureDesktopEventSystem();
        }

        private static void EnsureLocalTts()
        {
            GameObject host = GameObject.Find("LabManager");
            if (host == null) host = new GameObject("LabManager");
            EnsureComponent<VoiceFeedbackTTS>(host);
        }

        private static void EnsureCamera()
        {
            if (Camera.main != null) return;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 1.6f, -1.8f);
            camGo.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        }

        private static void EnsureLight()
        {
            if (Object.FindObjectOfType<Light>() != null) return;
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1f;
            light.color = Color.white;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void EnsureXROriginCamera()
        {
            Camera mainCamera = Camera.main;
            if (mainCamera == null) return;

            XROrigin[] origins = Object.FindObjectsOfType<XROrigin>(true);
            for (int i = 0; i < origins.Length; i++)
            {
                XROrigin origin = origins[i];
                if (origin == null || origin.Camera != null) continue;
                origin.Camera = mainCamera;
                Debug.Log("[ChemVR][XR] 已修复 XROrigin.Camera 引用: " + origin.name);
            }
        }

        private static void EnsureDesktopEventSystem()
        {
            EnsureEventSystemAndInputRouting();
        }

        private static void EnsureEventSystemAndInputRouting()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                GameObject go = new GameObject(IsXRDeviceActive() ? "XR EventSystem" : "Desktop EventSystem");
                eventSystem = go.AddComponent<EventSystem>();
            }

            ConfigureInputModules(eventSystem);
            ConfigureWorldSpaceUIRaycasters(IsXRDeviceActive());
        }

        private static void ConfigureInputModules(EventSystem eventSystem)
        {
            if (eventSystem == null) return;
            UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule xrModule =
                eventSystem.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
            UnityEngine.InputSystem.UI.InputSystemUIInputModule desktopModule =
                eventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            StandaloneInputModule legacyModule = eventSystem.GetComponent<StandaloneInputModule>();
            bool useXR = IsXRDeviceActive();

            if (useXR && xrModule == null)
                xrModule = eventSystem.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
            if (!useXR && desktopModule == null)
                desktopModule = eventSystem.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

            if (useXR && xrModule != null)
                ConfigureXRUIInputActions(xrModule);
            if (!useXR && desktopModule != null)
                ConfigureDesktopUIInputActions(desktopModule);
            bool inputModeChanged =
                (xrModule != null && xrModule.enabled != useXR) ||
                (desktopModule != null && desktopModule.enabled == useXR);
            if (xrModule != null) xrModule.enabled = useXR;
            if (desktopModule != null) desktopModule.enabled = !useXR;
            if (legacyModule != null) legacyModule.enabled = false;

            int enabledModuleCount = 0;
            UnityEngine.EventSystems.BaseInputModule[] inputModules =
                eventSystem.GetComponents<UnityEngine.EventSystems.BaseInputModule>();
            for (int i = 0; i < inputModules.Length; i++)
                if (inputModules[i] != null && inputModules[i].isActiveAndEnabled)
                    enabledModuleCount++;
            if (enabledModuleCount != 1)
                Debug.LogWarning($"[ChemVR][UI Input] EventSystem '{eventSystem.name}' has {enabledModuleCount} enabled input modules; exactly one is expected.");
            if (inputModeChanged)
                Debug.Log($"[ChemVR][UI Input] Routed world-space UI to {(useXR ? "XR tracked-device" : "desktop")} input.");
        }

        private static void ConfigureDesktopUIInputActions(
            UnityEngine.InputSystem.UI.InputSystemUIInputModule module)
        {
            if (module.point != null && module.leftClick != null &&
                module.move != null && module.submit != null && module.cancel != null)
                return;

            UnityEngine.InputSystem.InputActionAsset asset =
                UnityEngine.Resources.Load<UnityEngine.InputSystem.InputActionAsset>("XRI Default Input Actions");
            if (asset == null)
            {
                UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager manager =
                    Object.FindObjectOfType<UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager>(true);
                System.Type managerType = manager != null ? manager.GetType() : null;
                System.Reflection.FieldInfo assetsField = managerType != null
                    ? managerType.GetField("m_ActionAssets", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    : null;
                var assets = assetsField != null
                    ? assetsField.GetValue(manager) as System.Collections.Generic.List<UnityEngine.InputSystem.InputActionAsset>
                    : null;
                if (assets != null)
                {
                    for (int i = 0; i < assets.Count; i++)
                    {
                        if (assets[i] != null && assets[i].FindAction("XRI UI/Point", false) != null)
                        {
                            asset = assets[i];
                            break;
                        }
                    }
                }
            }

            if (asset == null)
            {
                Debug.LogWarning("[ChemVR][Desktop UI] No input actions asset found; Unity default UI actions remain in use.");
                module.AssignDefaultActions();
                return;
            }

            module.point = CreateUIActionReference(asset, "XRI UI/Point");
            module.leftClick = CreateUIActionReference(asset, "XRI UI/Click");
            module.rightClick = CreateUIActionReference(asset, "XRI UI/RightClick");
            module.middleClick = CreateUIActionReference(asset, "XRI UI/MiddleClick");
            module.scrollWheel = CreateUIActionReference(asset, "XRI UI/ScrollWheel");
            module.move = CreateUIActionReference(asset, "XRI UI/Navigate");
            module.submit = CreateUIActionReference(asset, "XRI UI/Submit");
            module.cancel = CreateUIActionReference(asset, "XRI UI/Cancel");
            module.trackedDevicePosition = null;
            module.trackedDeviceOrientation = null;
            module.deselectOnBackgroundClick = true;
        }

        private static UnityEngine.InputSystem.InputActionReference CreateUIActionReference(
            UnityEngine.InputSystem.InputActionAsset asset, string actionName)
        {
            UnityEngine.InputSystem.InputAction action = asset.FindAction(actionName, false);
            return action != null ? UnityEngine.InputSystem.InputActionReference.Create(action) : null;
        }

        private static void ConfigureXRUIInputActions(
            UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule module)
        {
            if (module == null) return;

            // XRI 3.x routes tracked rays from IUIInteractor models. Input
            // actions below are only for the module's 2D pointer fallback.
            module.enableXRInput = true;
            module.pointAction = null;
            module.leftClickAction = null;
            module.rightClickAction = null;
            module.middleClickAction = null;
            module.scrollWheelAction = null;
            module.navigateAction = null;
            module.submitAction = null;
            module.cancelAction = null;
            module.enableBuiltinActionsAsFallback = true;
            SetHudCanvasGroupVisibility(useXR: true);
        }

        private static void ConfigureControllerLineVisuals(bool useXR)
        {
            var visuals = Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals.XRInteractorLineVisual>(true);
            foreach (var visual in visuals)
            {
                if (visual == null) continue;
                var ray = visual.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>();
                if (ray == null)
                {
                    visual.enabled = false;
                    continue;
                }
                visual.enabled = useXR && ray.enabled;
            }
        }

        private static void ConfigureXRUIInteractors(bool useXR)
        {
            var rays = Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>(true);
            for (int i = 0; i < rays.Length; i++)
            {
                UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor ray = rays[i];
                if (ray == null) continue;
                bool isTeleportRay =
                    ray.name.IndexOf("Teleport", System.StringComparison.OrdinalIgnoreCase) >= 0;
                ray.enableUIInteraction = useXR && !isTeleportRay;
            }
        }

        private static void ConfigureWorldSpaceUIRaycasters(bool useXR)
        {
            Canvas[] canvases = Object.FindObjectsOfType<Canvas>(true);
            foreach (Canvas canvas in canvases)
            {
                if (canvas == null || canvas.renderMode != RenderMode.WorldSpace) continue;

                UnityEngine.UI.GraphicRaycaster desktopRaycaster = canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>();
                UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster xrRaycaster =
                    canvas.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();

                if (useXR && xrRaycaster == null)
                {
                    xrRaycaster = canvas.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
                }

                // XRI requires its own world-space raycaster. Keeping the
                // desktop GraphicRaycaster active at the same time can create
                // duplicate hits, so exactly one path owns the Canvas.
                if (xrRaycaster != null) xrRaycaster.enabled = useXR;
                if (desktopRaycaster != null) desktopRaycaster.enabled = !useXR;

                CanvasGroup group = canvas.GetComponent<CanvasGroup>();
                if (group != null && useXR && canvas.transform.root.name.IndexOf("Device Simulator", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    group.interactable = true;
                    group.blocksRaycasts = true;
                    if (canvas.name.IndexOf("VR_LabUI", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        group.alpha = 1f;
                }
            }

            VRWorldSpaceUI vrUi = Object.FindObjectOfType<VRWorldSpaceUI>(true);
            if (vrUi != null && vrUi.mainCanvas != null)
            {
                UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster raycaster =
                    vrUi.mainCanvas.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
                if (useXR && raycaster == null)
                    raycaster = vrUi.mainCanvas.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
                if (raycaster != null) raycaster.enabled = useXR;
            }

            VRHandMenu handMenu = Object.FindObjectOfType<VRHandMenu>(true);
            if (handMenu != null)
            {
                Canvas menuCanvas = handMenu.GetComponent<Canvas>();
                if (menuCanvas != null && menuCanvas.renderMode == RenderMode.WorldSpace)
                {
                    UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster raycaster =
                        menuCanvas.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
                    if (useXR && raycaster == null)
                        raycaster = menuCanvas.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
                    if (raycaster != null) raycaster.enabled = useXR;
                }
            }
        }

        /// <summary>
        /// VR_LabUI 是世界空间 VR 专用面板。桌面模式下它会跟随相机贴脸，
        /// 挡住实验台视线并拦截鼠标点击，导致 3D 物体无法抓取。
        /// 桌面交互由 DesktopDemoController 的屏幕空间 HUD 承担，因此桌面模式下隐藏它。
        /// </summary>
        private static void ConfigureVRLabUIVisibility(bool useXR)
        {
            VRWorldSpaceUI vrUi = Object.FindObjectOfType<VRWorldSpaceUI>(true);
            if (vrUi == null) return;
            vrUi.followCamera = useXR;

            SetHudCanvasGroupVisibility(useXR);
        }

        private static void SetHudCanvasGroupVisibility(bool useXR)
        {
            VRWorldSpaceUI vrUi = Object.FindObjectOfType<VRWorldSpaceUI>(true);
            if (vrUi == null) return;
            CanvasGroup group = vrUi.GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = useXR ? 1f : 0f;
                group.interactable = useXR;
                group.blocksRaycasts = useXR;
            }

            VRHandMenu menu = Object.FindObjectOfType<VRHandMenu>(true);
            CanvasGroup menuGroup = menu != null ? menu.GetComponent<CanvasGroup>() : null;
            if (menuGroup != null && !useXR)
            {
                menuGroup.alpha = 0f;
                menuGroup.interactable = false;
                menuGroup.blocksRaycasts = false;
            }
        }

        private static void EnsureServices()
        {
            GameObject host = GameObject.Find("LabManager");
            if (host == null) host = new GameObject("LabManager");

            EnsureComponent<ServiceLocator>(host);
            EnsureComponent<Visualizer>(host);
            EnsureComponent<ExperimentMonitor>(host);
            EnsureComponent<ExperimentFlowController>(host);
            EnsureComponent<DangerWarningController>(host);
            EnsureComponent<AIQuestionAnswering>(host);
            EnsureComponent<VoiceRecognitionManager>(host);
            EnsureComponent<VoiceFeedbackTTS>(host);
            EnsureComponent<ComputerVisionRecognizer>(host);
            EnsureComponent<AutonomousLearningSystem>(host);
            EnsureComponent<VRHapticsManager>(host);
            EnsureComponent<TMPFontSafety>(host);
            // The showcase director is a shared, deterministic presentation
            // layer. It works in-headset and in the desktop mirror used for
            // recording, while the richer lighting controller remains VR-only.
            EnsureComponentByName(host, "ChemistryLab.UI.VRShowcaseDirector");
            EnsureComponentByName(host, "ChemistryLab.UI.VRStepFocusDirector");
            // 数字大屏：世界空间实时数据看板，桌面镜像与 VR 内均可见。
            EnsureComponentByName(host, "ChemistryLab.UI.VRDataWall");
            if (IsXRDeviceActive())
            {
                EnsureComponentByName(host, "ChemistryLab.UI.VRLabPresentationController");
            }
            else
            {
                EnsureComponent<DesktopDemoController>(host);
                EnsureComponent<DesktopMouseLabController>(host);
            }
        }

        /// <summary>
        /// Imported prefab instances can reject scene-time component additions.
        /// Reconcile the interaction surface at runtime so the VR loop always
        /// has a pour receiver, calibrated liquid visual, and cleaning cloth.
        /// </summary>
        private static void EnsureInteractionComponents()
        {
            foreach (var container in Object.FindObjectsOfType<LiquidContainer>(true))
            {
                if (container == null) continue;
                if (container.GetComponent<PourReceiver>() == null)
                    container.gameObject.AddComponent<PourReceiver>();
                container.EnsureLiquidVisuals();
                container.CalibrateLiquidSurface();

                string name = container.gameObject.name.ToLowerInvariant();
                if ((name.Contains("cylinder") || container.gameObject.name.Contains("量筒")) &&
                    container.GetComponent<LiquidGraduationScale>() == null)
                    container.gameObject.AddComponent<LiquidGraduationScale>();
            }

            GameObject cloth = GameObject.Find("Cleaning Cloth");
            if (cloth != null && cloth.GetComponent<SpillCleaningCloth>() == null)
                cloth.AddComponent<SpillCleaningCloth>();
        }

        private static void EnsureVRShowcaseDirector()
        {
            GameObject host = GameObject.Find("LabManager");
            if (host == null) host = new GameObject("LabManager");
            EnsureComponent<VRShowcaseDirector>(host);
        }

        private static void EnsurePresentationForRuntimeMode(bool useXR)
        {
            if (!useXR) return;

            GameObject host = GameObject.Find("LabManager");
            if (host != null)
                EnsureComponentByName(host, "ChemistryLab.UI.VRLabPresentationController");
        }

        private static void EnsureDesktopComponentsForRuntimeMode(bool useXR)
        {
            if (useXR) return;

            GameObject host = GameObject.Find("LabManager");
            if (host == null) return;
            EnsureComponent<DesktopDemoController>(host);
            EnsureComponent<DesktopMouseLabController>(host);
        }

        /// <summary>
        /// XR Origin (VR) 是场景静态对象，无论 OpenXR 是否初始化成功都会随场景启用。
        /// 其子物体 Left/Right Controller 上的 XRRayInteractor 在无头显（OpenXR
        /// FORM_FACTOR_UNAVAILABLE）时依然启用，会持续注册输入处理并拦截桌面鼠标点击
        /// （日志特征：每会话 3 条 "interactor has input properties configured ... 
        /// deprecated XR Controller" 警告）。
        /// 桌面模式下必须禁用这些 XR 交互组件；注意 Main Camera 挂在 XR Origin 层级下，
        /// 因此不能整对象 SetActive(false)，只能逐个禁用交互组件。
        /// </summary>
        private static void ConfigureXRInteractors(bool useXR)
        {
            // 桌面模式下：全局禁用所有 XR 射线交互器/控制器/射线可视化，
            // 无论它们挂在 XR Origin 层级还是其他对象下，避免任何 XR 输入拦截。
            // VR 模式下：确保交互器启用（供头显手柄射线使用）。
            UnityEngine.XR.Interaction.Toolkit.XRInteractionManager interactionManager =
                Object.FindObjectOfType<UnityEngine.XR.Interaction.Toolkit.XRInteractionManager>(true);
            InputActionAsset inputAsset = useXR ? FindXRInputActionsAsset() : null;
            var rayInteractors = Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>(true);
            bool repairedBindings = false;
            for (int i = 0; i < rayInteractors.Length; i++)
            {
                UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor ray = rayInteractors[i];
                if (ray == null) continue;
                ray.enabled = useXR;
                if (useXR)
                {
                    UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness handedness;
                    if (TryGetInteractorHandedness(ray.transform, out handedness))
                        ray.handedness = handedness;
                    if (interactionManager != null)
                        ray.interactionManager = interactionManager;
                    repairedBindings |= ConfigureRayInputActions(ray, inputAsset);
                }
                var baseInput = ray as UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor;
                if (baseInput != null) baseInput.enabled = useXR;
            }

            var controllers = Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.XRController>(true);
            for (int i = 0; i < controllers.Length; i++)
            {
                if (controllers[i] != null) controllers[i].enabled = useXR;
            }

            var lineVisuals = Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals.XRInteractorLineVisual>(true);
            for (int i = 0; i < lineVisuals.Length; i++)
            {
                if (lineVisuals[i] != null) lineVisuals[i].enabled = useXR;
            }

            // 初始化 / 模式切换时由调用方复位 XR Origin；普通 UI 刷新不能
            // 再次改写用户当前的移动与演示机位。
            ConfigureXRSimulator(useXR);

            if (repairedBindings)
                Debug.Log("[ChemVR][XR Input] 已自动修复左右交互射线与传送射线的输入动作绑定。");
        }

        private static InputActionAsset FindXRInputActionsAsset()
        {
            UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager[] managers =
                Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager>(true);
            for (int i = 0; i < managers.Length; i++)
            {
                UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager manager = managers[i];
                if (manager == null || manager.actionAssets == null) continue;

                for (int j = 0; j < manager.actionAssets.Count; j++)
                {
                    InputActionAsset asset = manager.actionAssets[j];
                    if (asset == null) continue;
                    if (asset.FindAction("XRI Left Interaction/Select", false) != null &&
                        asset.FindAction("XRI Left Interaction/Activate", false) != null &&
                        asset.FindAction("XRI Left Interaction/UI Press", false) != null &&
                        asset.FindAction("XRI Left Locomotion/Teleport Mode", false) != null)
                        return asset;
                }
            }

            if (!_missingXRActionAssetWarningLogged)
            {
                _missingXRActionAssetWarningLogged = true;
                Debug.LogWarning("[ChemVR][XR Input] 未找到包含 XRI 交互动作的 InputActionAsset；保留场景当前绑定。");
            }
            return null;
        }

        private static bool ConfigureRayInputActions(
            UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor ray,
            InputActionAsset asset)
        {
            if (ray == null || asset == null) return false;

#pragma warning disable CS0618
            // XRI 3.x can still discover the deprecated XRController on the
            // prefab. Automatic compatibility then bypasses these input
            // readers, leaving the ray visible but unresponsive.
            ray.inputCompatibilityMode =
                UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor.InputCompatibilityMode.ForceInputReaders;
#pragma warning restore CS0618

            bool teleportRay = ray.name.IndexOf("Teleport", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool changed = false;
            if (teleportRay)
            {
                InputAction teleport = FindXRAction(
                    asset, "XRI Left Locomotion", "Teleport Mode");
                if (teleport != null)
                {
                    changed |= ConfigureButtonReader(ray.selectInput, teleport);
                    ray.handedness = UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Left;
                }
                ray.enableUIInteraction = false;
                return changed;
            }

            UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness hand;
            if (!TryGetInteractorHandedness(ray.transform, out hand))
                return false;

            string handName = hand == UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Left
                ? "Left"
                : "Right";
            ray.handedness = hand;
            changed |= ConfigureButtonReader(ray.selectInput,
                FindXRAction(asset, "XRI " + handName + " Interaction", "Select"));
            changed |= ConfigureButtonReader(ray.activateInput,
                FindXRAction(asset, "XRI " + handName + " Interaction", "Activate"));
            changed |= ConfigureButtonReader(ray.uiPressInput,
                FindXRAction(asset, "XRI " + handName + " Interaction", "UI Press"));
            ray.enableUIInteraction = true;
            return changed;
        }

        private static InputAction FindXRAction(
            InputActionAsset asset, string mapName, string actionName)
        {
            if (asset == null) return null;
            InputAction action = asset.FindAction(mapName + "/" + actionName, false);
            if (action == null)
            {
                Debug.LogWarning($"[ChemVR][XR Input] 动作缺失：{mapName}/{actionName}");
                return null;
            }

            return action;
        }

        private static bool ConfigureButtonReader(
            XRInputButtonReader reader, InputAction action)
        {
            if (reader == null || action == null) return false;
            bool changed = reader.inputSourceMode != XRInputButtonReader.InputSourceMode.InputActionReference ||
                           reader.inputActionReferencePerformed == null ||
                           reader.inputActionReferencePerformed.action != action;
            reader.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
            if (changed)
                reader.inputActionReferencePerformed = InputActionReference.Create(action);
            return changed;
        }

        private static bool TryGetInteractorHandedness(
            Transform interactor,
            out UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness handedness)
        {
            for (Transform current = interactor; current != null; current = current.parent)
            {
                string objectName = current.name ?? string.Empty;
                if (objectName.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    handedness = UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Left;
                    return true;
                }
                if (objectName.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    handedness = UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Right;
                    return true;
                }
            }

            handedness = UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.None;
            return false;
        }

        /// <summary>
        /// The authored scene contains a desktop presentation PlayableDirector
        /// on Main Camera. In a headset it competes with tracked camera pose,
        /// producing the one-frame jump and then an apparently frozen lab.
        /// Keep that timeline for desktop capture only.
        /// </summary>
        private static void ConfigureCameraTimelines(bool useXR)
        {
            PlayableDirector[] directors = Object.FindObjectsOfType<PlayableDirector>(true);
            Camera main = Camera.main;
            for (int i = 0; i < directors.Length; i++)
            {
                PlayableDirector director = directors[i];
                if (director == null) continue;
                bool belongsToMainCamera = main != null &&
                    (director.gameObject == main.gameObject || director.transform.IsChildOf(main.transform));
                if (!belongsToMainCamera) continue;

                if (useXR)
                {
                    if (director.state == PlayState.Playing) director.Stop();
                    director.enabled = false;
                    Debug.Log("[ChemVR][VR] Disabled camera PlayableDirector to preserve XR tracking.", director);
                }
                else if (HasCommandLineArgument("-chemvr-capture"))
                {
                    // The authored timeline is useful in the Unity editor,
                    // but its camera binding is not serialized into the
                    // standalone capture player. Leaving it enabled there
                    // can move the camera outside the lab and record only
                    // the skybox. The showcase director supplies a
                    // deterministic desktop composition for capture mode.
                    bool wasActive = director.enabled || director.state == PlayState.Playing;
                    if (director.state == PlayState.Playing) director.Stop();
                    director.enabled = false;
                    if (wasActive)
                        Debug.Log("[ChemVR][Capture] Disabled unbound camera PlayableDirector; showcase camera owns the composition.");
                }
                else
                {
                    director.enabled = true;
                }
            }
        }

        /// <summary>
        /// 启用/禁用 XR Device Simulator。该组件位于 XR Interaction Toolkit
        /// 示例程序集，直接引用类型可能编译失败，因此按类型名匹配，
        /// 桌面模式下禁用以隐藏遮挡画面的 Simulator 面板。
        /// </summary>
        private static void ConfigureXRSimulator(bool useXR)
        {
            var behaviours = Object.FindObjectsOfType<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] == null) continue;
                string typeName = behaviours[i].GetType().Name;
                if (typeName.IndexOf("DeviceSimulator", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    behaviours[i].enabled = useXR;
            }

            // 停用模拟器的独立 UI Canvas（仅禁用组件不会隐藏已实例化的面板）
            var canvases = Object.FindObjectsOfType<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null) continue;
                string rootName = canvases[i].transform.root.name;
                if (rootName.IndexOf("Device Simulator", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    canvases[i].transform.root.gameObject.SetActive(useXR);
            }
        }

        /// <summary>
        /// 桌面（无VR设备）模式下的默认观察机位：位于实验站阵列正前方，
        /// 人眼高度、水平朝向 +z 方向的实验台。用名字查找 XR Origin，
        /// 不依赖特定 XROrigin 类型，避免版本差异导致编译失败。
        /// </summary>
        private static void PositionDesktopRig()
        {
            // ChemVRMain already contains the authored desktop composition
            // used by the laboratory scene. Moving its XR Origin to a generic
            // front-of-table fallback puts the Lab Assistant in the camera
            // foreground and makes standalone capture differ from the editor.
            if (HasAuthoredChemVRMainCamera())
                return;

            const float eyeHeight = 1.6f;
            const float standFrontZ = -1.2f;

            GameObject rig = GameObject.Find("XR Origin");
            if (rig == null && Camera.main != null)
            {
                GameObject root = Camera.main.transform.root.gameObject;
                if (root != null && root.name.IndexOf("XR", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    rig = root;
            }

            if (rig != null)
            {
                // XR Origin 置于地面，相机子物体的 Y 偏移提供人眼高度
                rig.transform.SetPositionAndRotation(
                    new Vector3(0f, 0f, standFrontZ), Quaternion.identity);
                if (Camera.main != null)
                    Camera.main.transform.localRotation = Quaternion.identity;
            }
            else if (Camera.main != null)
            {
                Camera.main.transform.SetPositionAndRotation(
                    new Vector3(0f, eyeHeight, standFrontZ), Quaternion.identity);
            }
        }

        private static bool HasAuthoredChemVRMainCamera()
        {
            if (!string.Equals(SceneManager.GetActiveScene().name, "ChemVRMain",
                System.StringComparison.OrdinalIgnoreCase))
                return false;

            Camera camera = Camera.main;
            if (camera == null) return false;

            Transform root = camera.transform.root;
            // The authored scene places the XR Origin behind the station array
            // (z ~= 6.4). A missing/fallback camera remains eligible for the
            // generic desktop placement below.
            return root != null &&
                root.name.IndexOf("XR Origin", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                root.position.z > 2.0f;
        }

        private static bool IsXRDeviceActive()
        {
            // Android VR players can report isDeviceActive=false during the
            // first frames while OpenXR is bringing up the headset. Treat the
            // player as XR from startup so the world-space UI and controller
            // rays are not disabled permanently during that window.
            if (Application.platform == RuntimePlatform.Android)
                return true;

            // OpenXR 初始化失败（无头显连接 / 运行时异常）时 XRSettings.isDeviceActive
            // 可能仍返回 true，但没有任何实际可用的 XR 显示子系统在运行。
            // 桌面编辑器/Windows Player 仍需按真实显示子系统判定，避免鼠标被 XR 接管。
            if (!XRSettings.isDeviceActive) return false;
            var displaySubsystems = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displaySubsystems);
            for (int i = 0; i < displaySubsystems.Count; i++)
            {
                if (displaySubsystems[i] != null && displaySubsystems[i].running) return true;
            }
            return false;
        }

        private static T EnsureComponent<T>(GameObject host) where T : Component
        {
            T existing = Object.FindObjectOfType<T>();
            if (existing != null) return existing;
            return host.AddComponent<T>();
        }

        private static Component EnsureComponentByName(GameObject host, string typeName)
        {
            System.Type type = System.Type.GetType(typeName + ", Assembly-CSharp");
            if (type == null || !typeof(Component).IsAssignableFrom(type)) return null;
            Component existing = Object.FindObjectOfType(type) as Component;
            return existing != null ? existing : host.AddComponent(type);
        }
    }

    /// <summary>
    /// Runtime policy for the authored-scene baseline. The authored lab stays
    /// intact while the restrained visual polish pass remains enabled; runtime
    /// scene construction and fallback content stay disabled.
    /// </summary>
    public static class ChemVRRuntimeFreeze
    {
        // Runtime switches are readonly fields rather than const values so the
        // compiler does not report every guarded legacy entry point as dead code.
        // Desktop presentation uses the authored lab plus the restrained
        // lighting/material/detail pass. Runtime scene fallbacks stay off so
        // visual polish cannot replace missing interaction content.
        public static readonly bool AutomaticVisualEnhancementsEnabled = true;
        public static readonly bool RuntimeSceneFallbacksEnabled = false;
        public static readonly bool RuntimeVisualBackfillsEnabled = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Announce()
        {
            Debug.Log($"[ChemVR][Freeze] authored-scene baseline active; AutomaticVisualEnhancementsEnabled={AutomaticVisualEnhancementsEnabled}, RuntimeSceneFallbacksEnabled={RuntimeSceneFallbacksEnabled}, RuntimeVisualBackfillsEnabled={RuntimeVisualBackfillsEnabled}.");
        }
    }
}
