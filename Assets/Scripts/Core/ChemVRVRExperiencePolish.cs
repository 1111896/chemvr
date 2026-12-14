using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Unity.XR.CoreUtils;
using ChemistryLab.UI;

namespace ChemistryLab.Core
{
    /// <summary>
    /// VR-only finishing pass for the authored lab:
    /// reliable OpenXR interaction wiring, comfortable teleport locomotion,
    /// restrained controller rays and a readable side-mounted world-space HUD.
    /// </summary>
    public sealed class ChemVRVRExperiencePolish : MonoBehaviour
    {
        private static ChemVRVRExperiencePolish _instance;
        private bool _configured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (_instance != null || FindObjectOfType<ChemVRVRExperiencePolish>() != null)
                return;

            GameObject host = GameObject.Find("LabManager");
            if (host == null) host = new GameObject("LabManager");
            _instance = host.AddComponent<ChemVRVRExperiencePolish>();
        }

        private void Start()
        {
            Invoke(nameof(Configure), 0.35f);
        }

        private void Configure()
        {
            if (_configured) return;
            _configured = true;

            // ChemVRRuntimeBootstrap owns EventSystem mode switching and the
            // concrete XRI actions, including the desktop-to-XR late startup.
            // Reconfiguring it here would re-enable the empty scene XR module.
            if (!IsXRDisplayReady())
            {
                Debug.Log("[ChemVR][VR] XR display 尚未就绪，暂缓专用配置。");
                _configured = false;
                Invoke(nameof(Configure), 0.5f);
                return;
            }

            XRInteractionManager manager = FindObjectOfType<XRInteractionManager>(true);
            if (manager == null)
            {
                GameObject managerObject = new GameObject("XR Interaction Manager");
                manager = managerObject.AddComponent<XRInteractionManager>();
            }

            XROrigin origin = FindObjectOfType<XROrigin>(true);
            if (origin == null)
            {
                Debug.LogWarning("[ChemVR][VR] 未找到 XROrigin，跳过 VR 传送配置。");
                return;
            }

            TeleportationProvider provider = origin.GetComponent<TeleportationProvider>();
            if (provider == null) provider = origin.gameObject.AddComponent<TeleportationProvider>();
            provider.delayTime = 0.08f;

            ConfigureTeleportArea(provider);
            ConfigureInteractors(manager);
            ConfigureWorldSpaceHud();
            ConfigureWorldSpaceCanvases();

            Debug.Log("[ChemVR][VR] OpenXR 交互、舒适传送、射线视觉和空间 HUD 已就绪。");
        }

        private static void ConfigureTeleportArea(TeleportationProvider provider)
        {
            GameObject floor = FindSceneObject("ChemVR Floor (instanced)");
            if (floor == null) floor = FindSceneObject("Runtime Interactive Lab Floor");
            if (floor == null)
            {
                Transform[] transforms = FindObjectsOfType<Transform>(true);
                for (int i = 0; i < transforms.Length; i++)
                {
                    Transform candidate = transforms[i];
                    if (candidate == null ||
                        candidate.name.IndexOf("floor", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    if (candidate.GetComponent<Collider>() != null ||
                        candidate.GetComponent<MeshFilter>() != null)
                    {
                        floor = candidate.gameObject;
                        break;
                    }
                }
            }
            if (floor == null)
            {
                Debug.LogWarning("[ChemVR][VR] 未找到 authored floor，未自动创建传送面。");
                return;
            }

            Collider floorCollider = floor.GetComponent<Collider>();
            if (floorCollider == null)
            {
                MeshFilter meshFilter = floor.GetComponent<MeshFilter>();
                if (meshFilter != null && meshFilter.sharedMesh != null)
                {
                    MeshCollider meshCollider = floor.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = meshFilter.sharedMesh;
                    floorCollider = meshCollider;
                }
            }

            if (floorCollider == null)
            {
                Debug.LogWarning("[ChemVR][VR] 地面没有可用碰撞体，未自动创建传送面。");
                return;
            }
            floorCollider.enabled = true;

            TeleportationArea area = floor.GetComponent<TeleportationArea>();
            if (area == null) area = floor.AddComponent<TeleportationArea>();
            area.teleportationProvider = provider;
        }

        private static void ConfigureInteractors(XRInteractionManager manager)
        {
            XRBaseInteractor[] interactors = FindObjectsOfType<XRBaseInteractor>(true);
            for (int i = 0; i < interactors.Length; i++)
            {
                XRBaseInteractor interactor = interactors[i];
                if (interactor == null) continue;
                interactor.interactionManager = manager;

                XRRayInteractor ray = interactor as XRRayInteractor;
                if (ray == null) continue;
                XRInteractorLineVisual visual = ray.GetComponent<XRInteractorLineVisual>();
                if (visual != null) StyleLine(visual);
            }
        }

        private static void StyleLine(XRInteractorLineVisual visual)
        {
            visual.lineWidth = 0.006f;
            visual.lineRetractionDelay = 0.2f;
            visual.lineLengthChangeSpeed = 16f;
            visual.validColorGradient = CreateGradient(
                new Color(0.35f, 0.95f, 0.86f, 0.96f),
                new Color(0.08f, 0.62f, 0.68f, 0.12f));
            visual.invalidColorGradient = CreateGradient(
                new Color(1f, 0.34f, 0.28f, 0.96f),
                new Color(0.76f, 0.12f, 0.10f, 0.12f));
            visual.blockedColorGradient = CreateGradient(
                new Color(1f, 0.70f, 0.24f, 0.96f),
                new Color(0.60f, 0.32f, 0.08f, 0.12f));
        }

        private static Gradient CreateGradient(Color start, Color end)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(start, 0f),
                    new GradientColorKey(end, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(start.a, 0f),
                    new GradientAlphaKey(end.a, 1f)
                });
            return gradient;
        }

        private static void ConfigureWorldSpaceHud()
        {
            VRWorldSpaceUI ui = FindObjectOfType<VRWorldSpaceUI>(true);
            if (ui == null) return;

            ui.followCamera = true;
            ui.cameraDistance = 1.65f;
            ui.cameraHeight = 0.03f;
            ui.cameraViewOffset = new Vector2(0.58f, -0.2f);
            ui.followPositionSpeed = 12f;
            ui.followRotationSpeed = 14f;

            if (ui.mainCanvas != null)
            {
                var raycaster = ui.mainCanvas.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
                if (raycaster == null)
                    raycaster = ui.mainCanvas.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
                raycaster.enabled = IsXRDeviceActive();
            }
        }

        private static void ConfigureEventSystem()
        {
            if (!IsXRDeviceActive()) return;

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                GameObject eventSystemObject = new GameObject("XR EventSystem");
                eventSystem = eventSystemObject.AddComponent<EventSystem>();
            }

            UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule xrModule =
                eventSystem.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
            if (xrModule == null)
                xrModule = eventSystem.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
            xrModule.enabled = true;

#if ENABLE_INPUT_SYSTEM
            var desktopModule = eventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (desktopModule != null) desktopModule.enabled = false;
#endif
        }

        private static void ConfigureWorldSpaceCanvases()
        {
            bool useXR = IsXRDeviceActive();
            Canvas[] canvases = FindObjectsOfType<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas canvas = canvases[i];
                if (canvas == null || canvas.renderMode != RenderMode.WorldSpace) continue;

                var xrRaycaster = canvas.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
                if (useXR && xrRaycaster == null)
                    xrRaycaster = canvas.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
                if (xrRaycaster != null) xrRaycaster.enabled = useXR;

                var desktopRaycaster = canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>();
                if (desktopRaycaster != null) desktopRaycaster.enabled = !useXR;
            }
        }

        private static bool IsXRDeviceActive()
        {
            if (Application.platform == RuntimePlatform.Android) return true;
            if (!UnityEngine.XR.XRSettings.isDeviceActive) return false;

            var displays = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
            UnityEngine.SubsystemManager.GetSubsystems(displays);
            for (int i = 0; i < displays.Count; i++)
            {
                if (displays[i] != null && displays[i].running) return true;
            }

            return false;
        }

        private static bool IsXRDisplayReady()
        {
            if (Application.platform == RuntimePlatform.Android) return true;
            if (!UnityEngine.XR.XRSettings.isDeviceActive) return false;
            var displays = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
            UnityEngine.SubsystemManager.GetSubsystems(displays);
            for (int i = 0; i < displays.Count; i++)
                if (displays[i] != null && displays[i].running) return true;
            return false;
        }

        private static GameObject FindSceneObject(string name)
        {
            Transform[] transforms = FindObjectsOfType<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null && string.Equals(transforms[i].name, name, StringComparison.Ordinal))
                    return transforms[i].gameObject;
            }
            return null;
        }
    }
}
