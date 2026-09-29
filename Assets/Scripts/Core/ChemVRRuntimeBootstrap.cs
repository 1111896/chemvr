using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR;
using Unity.XR.CoreUtils;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (Object.FindObjectOfType<ChemVRRuntimeBootstrap>() != null) return;
            var go = new GameObject("ChemVRRuntimeBootstrap");
            go.AddComponent<ChemVRRuntimeBootstrap>();
        }

        private void Awake()
        {
            EnsureEnvironment();
            EnsurePhysicsRepair();
            NormalizeParticleVelocityCurves();
            EnsureServices();
            EnsureInteractionComponents();
            _lastXRDeviceActive = IsXRDeviceActive();
            ConfigureWorldSpaceUIRaycasters(_lastXRDeviceActive);
            ConfigureControllerLineVisuals(_lastXRDeviceActive);
            ConfigureVRLabUIVisibility(_lastXRDeviceActive);
            ConfigureXRInteractors(_lastXRDeviceActive);
        }

        private void Start()
        {
            // RuntimeLabBuilder owns its scene-level initialization. Calling it
            // here as well causes a full equipment scan twice on scene load.
        }

        private void Update()
        {
            bool xrDeviceActive = IsXRDeviceActive();
            // OpenXR can finish starting after scene load. Re-evaluate the UI
            // path so controller rays remain usable instead of leaving the
            // desktop EventSystem active in a headset.
            if (xrDeviceActive != _lastXRDeviceActive || Time.unscaledTime >= _nextUIRouterRefresh)
            {
                ConfigureInputModules(EventSystem.current);
                ConfigureWorldSpaceUIRaycasters(xrDeviceActive);
                ConfigureControllerLineVisuals(xrDeviceActive);
                ConfigureVRLabUIVisibility(xrDeviceActive);
                ConfigureXRInteractors(xrDeviceActive);
                EnsurePresentationForRuntimeMode(xrDeviceActive);
                EnsureDesktopComponentsForRuntimeMode(xrDeviceActive);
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

        private static void EnsureDesktopEventSystem()
        {
            if (EventSystem.current != null)
            {
#if ENABLE_INPUT_SYSTEM
                var xrModule = EventSystem.current.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
                var desktopModule = EventSystem.current.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                var legacy = EventSystem.current.GetComponent<StandaloneInputModule>();
                if (legacy != null) legacy.enabled = false;
#else
                var xrModule = EventSystem.current.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
                var desktopModule = EventSystem.current.GetComponent<StandaloneInputModule>();
#endif
                ConfigureInputModules(EventSystem.current);
                return;
            }

            var go = new GameObject("Desktop EventSystem");
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
            ConfigureInputModules(go.GetComponent<EventSystem>());
        }

        private static void ConfigureInputModules(EventSystem eventSystem)
        {
            if (eventSystem == null) return;
            var xrModule = eventSystem.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
            var desktopModule = eventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            // A configured XR scene is not the same thing as an active headset.
            // Desktop builds still contain XROrigin/VR UI objects, so use the
            // runtime device state as the single source of truth here.
            bool useXR = IsXRDeviceActive();

            if (useXR && xrModule == null)
                xrModule = eventSystem.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
            if (!useXR && desktopModule == null)
                desktopModule = eventSystem.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

            if (xrModule != null) xrModule.enabled = useXR;
            if (desktopModule != null) desktopModule.enabled = !useXR;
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
            if (vrUi == null || vrUi.mainPanel == null) return;
            vrUi.followCamera = useXR;
            if (vrUi.mainPanel.activeSelf != useXR) vrUi.mainPanel.SetActive(useXR);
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
            var rayInteractors = Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>(true);
            for (int i = 0; i < rayInteractors.Length; i++)
            {
                if (rayInteractors[i] == null) continue;
                rayInteractors[i].enabled = useXR;
                var baseInput = rayInteractors[i] as UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor;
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
        }

        private static bool IsXRDeviceActive()
        {
            // OpenXR 初始化失败（无头显连接 / 运行时异常）时 XRSettings.isDeviceActive
            // 可能仍返回 true，但没有任何实际可用的 XR 显示子系统在运行。
            // 此时必须按桌面模式处理，否则鼠标输入会被 XR 输入模块接管，
            // 导致桌面窗口“啥也点不了”。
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
}
