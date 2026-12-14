#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using UnityEngine.XR.Hands.OpenXR;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// Quest(Android) 构建配置逐项校验；菜单可人工查看，RequireValid 供批处理构建前拦截。
    /// 已在团结引擎 Tuanjie 2022.3.62t15 / OpenXR 1.14.4-t2 / XR Hands 1.4.4-t2 验证。
    /// </summary>
    public static class QuestBuildValidator
    {
        public struct CheckResult
        {
            public string Name;
            public bool Pass;
            public string Advice;

            public CheckResult(string name, bool pass, string advice)
            {
                Name = name;
                Pass = pass;
                Advice = advice;
            }
        }

        [MenuItem("Tools/VR化学实验室/Quest 构建/② 校验 Quest 构建配置")]
        public static void ValidateAndShow()
        {
            List<CheckResult> results = Validate();
            bool allPass = results.All(r => r.Pass);
            var sb = new StringBuilder();
            foreach (CheckResult r in results)
            {
                sb.AppendLine((r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? string.Empty : "  →  " + r.Advice));
            }
            sb.AppendLine();
            sb.AppendLine(allPass ? "全部通过，可以构建 APK。" : "存在未通过项，请先修复。");

            if (allPass)
            {
                Debug.Log("[ChemVR] Quest 配置校验全部通过：\n" + sb);
            }
            else
            {
                Debug.LogError("[ChemVR] Quest 配置校验未通过：\n" + sb);
            }

            EditorUtility.DisplayDialog(allPass ? "Quest 配置校验：通过" : "Quest 配置校验：未通过", sb.ToString(), "知道了");
        }

        /// <summary>批处理入口：任一必检项失败则 Exit(1)，阻止打出不能在 Quest 运行的 APK。</summary>
        public static void RequireValid()
        {
            List<CheckResult> results = Validate();
            List<CheckResult> failed = results.Where(r => !r.Pass).ToList();
            foreach (CheckResult r in failed)
            {
                Debug.LogError("[ChemVR][Quest校验] " + r.Name + "  →  " + r.Advice);
            }

            if (failed.Count > 0)
            {
                Debug.LogError("[ChemVR][Quest校验] 共 " + failed.Count +
                               " 项未通过，终止 Android 构建。请先在编辑器运行菜单【① 修复 Quest 构建配置】。");
                EditorApplication.Exit(1);
                throw new System.Exception("Quest 配置校验未通过，已终止构建。");
            }
            Debug.Log("[ChemVR][Quest校验] 全部通过，继续构建。");
        }

        public static List<CheckResult> Validate()
        {
            var list = new List<CheckResult>();

            // 1. IL2CPP
            ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android);
            list.Add(new CheckResult(
                "Android 脚本后端为 IL2CPP",
                backend == ScriptingImplementation.IL2CPP,
                "菜单【① 修复】，或 Player Settings > Android > Other Settings > Scripting Backend 选 IL2CPP"));

            // 2. ARM64
            bool arm64 = (PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) != 0;
            list.Add(new CheckResult(
                "目标架构包含 ARM64",
                arm64,
                "菜单【① 修复】，或 Player Settings > Android > Other Settings > Target Architectures 勾选 ARM64（Quest 不接受 ARMv7-only）"));

            // 3. minSdk >= 29
            bool minSdkOk = PlayerSettings.Android.minSdkVersion >= AndroidSdkVersions.AndroidApiLevel29;
            list.Add(new CheckResult(
                "Minimum API Level ≥ 29（Quest 2 要求）",
                minSdkOk,
                "菜单【① 修复】，或 Player Settings > Android > Other Settings > Min SDK Version 设为 API 29+"));

            // 4. 包名
            string appId = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);
            list.Add(new CheckResult(
                "Android 包名为 " + ChemVRAndroidBuilder.BundleId,
                string.Equals(appId, ChemVRAndroidBuilder.BundleId, System.StringComparison.Ordinal),
                "菜单【① 修复】，或手动填写 Package Name（应为 " + ChemVRAndroidBuilder.BundleId + "）"));

            // 5. OpenXR Android 设置资产存在
            OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            list.Add(new CheckResult(
                "Android 的 OpenXR Package Settings 存在",
                settings != null,
                "打开一次 Project Settings > XR Plug-in Management 的 Android 标签页，再运行【① 修复】"));

            if (settings != null)
            {
                // 6. Multiview
                list.Add(new CheckResult(
                    "渲染模式为 Multiview(Single Pass Instanced)",
                    settings.renderMode == OpenXRSettings.RenderMode.SinglePassInstanced,
                    "菜单【① 修复】，或 XR Plug-in Management > OpenXR(Android) > Render Mode 选 Single Pass Instanced"));

                // 7-10. 必开特性
                list.Add(FeatureCheck<MetaQuestFeature>(settings, "Meta Quest Support（特性组）"));
                list.Add(FeatureCheck<OculusTouchControllerProfile>(settings, "Oculus Touch Controller Profile"));
                list.Add(FeatureCheck<HandTracking>(settings, "Hand Tracking Subsystem"));
                list.Add(FeatureCheck<MetaHandTrackingAim>(settings, "Meta Hand Tracking Aim"));

                // 11. 可选项：固定注视点（不通过也不阻断构建）
                bool foveation = FeatureEnabled<FoveatedRenderingFeature>(settings);
                list.Add(new CheckResult(
                    "Foveated Rendering（可选，性能加分项）" + (foveation ? "（已启用）" : "（未启用，不阻断）"),
                    true,
                    foveation ? "已启用" : "未启用，不阻断构建；建议在 OpenXR(Android) 特性列表手动勾选 Foveated Rendering"));
            }
            else
            {
                for (int i = 0; i < 6; i++)
                {
                    list.Add(new CheckResult("OpenXR 特性检查（因设置资产缺失跳过）", false, "先修复上一项"));
                }
            }

            // 12. Android 已分配 OpenXRLoader
            XRGeneralSettings general =
                XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            bool loaderOk = general != null && general.Manager != null &&
                           general.Manager.activeLoaders.Any(l => l is OpenXRLoader);
            list.Add(new CheckResult(
                "Android 已分配 OpenXR Loader",
                loaderOk,
                "XR Plug-in Management > Android 勾选 OpenXR 并在其下的 OpenXR 页签完成初始化"));

            // 13. 主场景在 Build Settings
            bool sceneOk = EditorBuildSettings.scenes.Any(s => s.enabled && s.path.EndsWith("ChemVRMain.unity"));
            list.Add(new CheckResult(
                "Build Settings 包含并启用 ChemVRMain.unity",
                sceneOk,
                "File > Build Profiles/Build Settings，把 Assets/Scenes/ChemVRMain.unity 加入并勾选、置于 index 0"));

            return list;
        }

        private static CheckResult FeatureCheck<T>(OpenXRSettings settings, string displayName) where T : OpenXRFeature
        {
            bool found = false;
            bool enabledNow = false;
            foreach (OpenXRFeature feature in settings.GetFeatures<OpenXRFeature>())
            {
                if (feature is T typed)
                {
                    found = true;
                    enabledNow = typed.enabled;
                    break;
                }
            }
            return new CheckResult(
                "OpenXR 特性已启用：" + displayName,
                found && enabledNow,
                found
                    ? "菜单【① 修复】会勾选它；或手动在 OpenXR(Android) 特性列表勾选"
                    : "特性实例缺失：先在 OpenXR(Android) 特性列表中展开对应特性组一次，再运行【① 修复】");
        }

        private static bool FeatureEnabled<T>(OpenXRSettings settings) where T : OpenXRFeature
        {
            foreach (OpenXRFeature feature in settings.GetFeatures<OpenXRFeature>())
            {
                if (feature is T typed)
                {
                    return typed.enabled;
                }
            }
            return false;
        }
    }
}
#endif
