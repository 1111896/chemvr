using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.UI;
using ChemistryLab.UI;

public static class VRInteractionAudit
{
    [MenuItem("ChemVR/审计 VR 交互链路")]
    public static void Audit()
    {
        StringBuilder report = new StringBuilder();
        EventSystem[] systems = Object.FindObjectsOfType<EventSystem>(true);
        report.AppendLine("EventSystems: " + systems.Length);
        if (systems.Length != 1)
            report.AppendLine("  WARNING: exactly one active EventSystem is expected.");
        for (int i = 0; i < systems.Length; i++)
        {
            EventSystem system = systems[i];
            report.AppendLine($"  {system.name} active={system.isActiveAndEnabled}");
            BaseInputModule[] modules = system.GetComponents<BaseInputModule>();
            for (int j = 0; j < modules.Length; j++)
                report.AppendLine($"    {modules[j].GetType().Name} enabled={modules[j].enabled}");
        }
        bool xrDisplayActive = IsXRDisplayActive();
        report.AppendLine($"Runtime mode: {(xrDisplayActive ? "XR" : "Desktop")} (XR display active={xrDisplayActive})");
        int enabledModuleCount = systems.Sum(system =>
            system.GetComponents<BaseInputModule>().Count(module => module.isActiveAndEnabled));
        report.AppendLine($"Enabled input modules: {enabledModuleCount}");
        if (systems.Length == 1 && enabledModuleCount != 1)
            report.AppendLine("  WARNING: exactly one input module should be enabled.");
        if (systems.Length == 1)
        {
            bool expectedModuleEnabled = xrDisplayActive
                ? systems[0].GetComponent<XRUIInputModule>()?.isActiveAndEnabled == true
                : systems[0].GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>()?.isActiveAndEnabled == true;
            if (!expectedModuleEnabled)
                report.AppendLine("  WARNING: active input module does not match the detected runtime mode.");
        }

        InputActionManager[] actionManagers = Object.FindObjectsOfType<InputActionManager>(true);
        report.AppendLine("InputActionManagers: " + actionManagers.Length);
        for (int i = 0; i < actionManagers.Length; i++)
        {
            InputActionManager manager = actionManagers[i];
            int assetCount = manager.actionAssets != null
                ? manager.actionAssets.Count(asset => asset != null)
                : 0;
            report.AppendLine($"  {manager.name} active={manager.isActiveAndEnabled} actionAssets={assetCount}");
        }

        XRInteractionManager[] managers = Object.FindObjectsOfType<XRInteractionManager>(true);
        report.AppendLine("XR interaction managers: " + managers.Length);

        Canvas[] canvases = Object.FindObjectsOfType<Canvas>(true);
        report.AppendLine("World-space canvases: " + canvases.Count(c => c.renderMode == RenderMode.WorldSpace));
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas.renderMode != RenderMode.WorldSpace) continue;
            TrackedDeviceGraphicRaycaster xr = canvas.GetComponent<TrackedDeviceGraphicRaycaster>();
            GraphicRaycaster desktop = canvas.GetComponent<GraphicRaycaster>();
            CanvasGroup[] groups = canvas.GetComponentsInParent<CanvasGroup>(true);
            string groupState = groups.Length == 0
                ? "none"
                : string.Join(" -> ", groups.Select(group =>
                    $"{group.name}[alpha={group.alpha:F2}, interactable={group.interactable}, blocks={group.blocksRaycasts}]"));
            report.AppendLine(
                $"  {canvas.name} active={canvas.gameObject.activeInHierarchy} scale={canvas.transform.lossyScale} " +
                $"camera={(canvas.worldCamera != null ? canvas.worldCamera.name : "missing")} " +
                $"xrRaycaster={(xr != null && xr.enabled)} desktopRaycaster={(desktop != null && desktop.enabled)} " +
                $"groups={groupState}");
        }

        XRRayInteractor[] rays = Object.FindObjectsOfType<XRRayInteractor>(true);
        report.AppendLine("XR ray interactors: " + rays.Length);
        for (int i = 0; i < rays.Length; i++)
        {
            XRRayInteractor ray = rays[i];
            string selectAction = DescribeReader(ray.selectInput);
            string activateAction = DescribeReader(ray.activateInput);
            string uiPressAction = DescribeReader(ray.uiPressInput);
            report.AppendLine(
                $"  {ray.name} enabled={ray.isActiveAndEnabled} hand={ray.handedness} ui={ray.enableUIInteraction} " +
                $"manager={(ray.interactionManager != null ? ray.interactionManager.name : "missing")} " +
                $"select={selectAction} activate={activateAction} uiPress={uiPressAction}");
            bool isTeleportRay = ray.name.IndexOf("Teleport", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (isTeleportRay)
            {
#pragma warning disable CS0618
                bool forceDeprecatedInput = ray.forceDeprecatedInput;
#pragma warning restore CS0618
                if (ray.enableUIInteraction)
                    report.AppendLine("    WARNING: Teleport ray should not participate in UI interaction.");
                if (!ReaderMatches(ray.selectInput, "XRI Left Locomotion", "Teleport Mode"))
                    report.AppendLine("    WARNING: Teleport ray must use XRI Left Locomotion/Teleport Mode, not the normal grab action.");
                if (forceDeprecatedInput)
                    report.AppendLine("    WARNING: Input Compatibility Mode still uses deprecated XRController input; Force Input Readers is required.");
            }
            else
            {
                string hand = ray.handedness == InteractorHandedness.Left ? "Left" : "Right";
#pragma warning disable CS0618
                bool forceDeprecatedInput = ray.forceDeprecatedInput;
#pragma warning restore CS0618
                if (!ReaderMatches(ray.selectInput, "XRI " + hand + " Interaction", "Select"))
                    report.AppendLine("    WARNING: Select action does not match the ray's handedness.");
                if (!ReaderMatches(ray.activateInput, "XRI " + hand + " Interaction", "Activate"))
                    report.AppendLine("    WARNING: Activate action is missing or assigned to the other hand.");
                if (!ReaderMatches(ray.uiPressInput, "XRI " + hand + " Interaction", "UI Press"))
                    report.AppendLine("    WARNING: UI Press action is missing or assigned to the other hand.");
                if (forceDeprecatedInput)
                    report.AppendLine("    WARNING: Input Compatibility Mode still uses deprecated XRController input; Force Input Readers is required.");
                if (!ray.enableUIInteraction)
                    report.AppendLine("    WARNING: Interaction ray cannot press world-space UI.");
            }
        }

        VRHandMenu menu = Object.FindObjectOfType<VRHandMenu>(true);
        if (menu != null)
        {
            Canvas menuCanvas = menu.GetComponent<Canvas>();
            CanvasGroup group = menu.GetComponent<CanvasGroup>();
            VRWorldSpaceUI hud = menu.GetComponentInParent<VRWorldSpaceUI>();
            report.AppendLine(
                $"Hand menu: active={menu.isActiveAndEnabled} visible={(group != null && group.alpha > 0.9f)} " +
                $"canvas={(menuCanvas == null ? "missing" : menuCanvas.renderMode.ToString())} " +
                $"parentedToHud={hud != null} runtimeDetachExpected={hud != null} " +
                $"buttons={menu.GetComponentsInChildren<Button>(true).Length} " +
                $"mainPanel={(menu.mainMenuPanel != null && menu.mainMenuPanel.activeInHierarchy)}");
        }
        else
        {
            report.AppendLine("Hand menu: missing");
        }

        string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "vr_interaction_audit.txt");
        File.WriteAllText(path, report.ToString());
        Debug.Log("[VRInteractionAudit]\n" + report);
        Debug.Log("[VRInteractionAudit] Wrote " + path);
    }

    private static bool IsXRDisplayActive()
    {
        if (Application.platform == RuntimePlatform.Android) return true;
        if (!XRSettings.isDeviceActive) return false;
        var displays = new System.Collections.Generic.List<XRDisplaySubsystem>();
        SubsystemManager.GetSubsystems(displays);
        return displays.Any(display => display != null && display.running);
    }

    private static string DescribeReader(XRInputButtonReader reader)
    {
        InputActionReference reference = reader != null ? reader.inputActionReferencePerformed : null;
        InputAction action = reference != null ? reference.action : null;
        if (action == null) return "missing";
        string mapName = action.actionMap != null ? action.actionMap.name : "no-map";
        string bindings = string.Join(", ", action.bindings.Select(binding => binding.path));
        return mapName + "/" + action.name + " [" + bindings + "]";
    }

    private static bool ReaderMatches(XRInputButtonReader reader, string mapName, string actionName)
    {
        InputActionReference reference = reader != null ? reader.inputActionReferencePerformed : null;
        InputAction action = reference != null ? reference.action : null;
        return action != null && action.actionMap != null &&
               action.actionMap.name == mapName && action.name == actionName;
    }

    public static void AuditMainScene()
    {
        const string scenePath = "Assets/Scenes/ChemVRMain.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Debug.Log("[VRInteractionAudit] Auditing scene " + scene.name);
        Audit();
    }
}
