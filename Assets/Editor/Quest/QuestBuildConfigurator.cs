#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using UnityEngine.XR.Hands.OpenXR;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 一键修复 Quest(Android) 构建配置：IL2CPP + ARM64、OpenXR Meta Quest 特性组、
    /// Multiview(Single Pass Instanced)、Depth16、手部追踪特性。
    /// 已在团结引擎 Tuanjie 2022.3.62t15 / OpenXR 1.14.4-t2 / XR Hands 1.4.4-t2 验证。
    /// </summary>
    public static class QuestBuildConfigurator
    {
        public const string AndroidPackageName = ChemVRAndroidBuilder.BundleId;

        [MenuItem("Tools/VR化学实验室/Quest 构建/① 修复 Quest 构建配置")]
        public static void Configure()
        {
            var log = new List<string>();

            // ---- Player Settings（Android）----
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, AndroidPackageName);
            if (PlayerSettings.Android.bundleVersionCode < 1)
            {
                PlayerSettings.Android.bundleVersionCode = 1;
            }
            log.Add("已设置：IL2CPP + ARM64 + minSdkVersion 29 + 包名 " + AndroidPackageName);

            // ---- OpenXR Settings（Android）----
            OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (settings == null)
            {
                throw new InvalidOperationException(
                    "未找到 Android 的 OpenXR Package Settings。请先打开 Project Settings > XR Plug-in Management 并切换到 Android 标签页一次，再运行本菜单。");
            }

            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            settings.depthSubmissionMode = OpenXRSettings.DepthSubmissionMode.Depth16Bit;
            log.Add("已设置：Multiview(Single Pass Instanced) + Depth16 提交");

            EnableFeature<MetaQuestFeature>(settings, "Meta Quest Support", log, false);
            EnableFeature<OculusTouchControllerProfile>(settings, "Oculus Touch Controller Profile", log, false);
            EnableFeature<HandTracking>(settings, "Hand Tracking Subsystem", log, false);
            EnableFeature<MetaHandTrackingAim>(settings, "Meta Hand Tracking Aim", log, false);
            EnableFeature<FoveatedRenderingFeature>(settings, "Foveated Rendering（固定注视点，可选）", log, true);

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // ---- 立即校验并弹窗 ----
            List<QuestBuildValidator.CheckResult> results = QuestBuildValidator.Validate();
            bool allPass = results.All(r => r.Pass);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("== 配置动作 ==");
            foreach (string line in log)
            {
                sb.AppendLine("· " + line);
            }
            sb.AppendLine();
            sb.AppendLine("== 校验结果 ==");
            foreach (QuestBuildValidator.CheckResult r in results)
            {
                sb.AppendLine((r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? string.Empty : "  →  " + r.Advice));
            }
            sb.AppendLine();
            sb.AppendLine(allPass ? "全部通过，可以构建 APK。" : "仍有未通过项，请按提示处理后再次运行【② 校验】。");

            Debug.Log("[ChemVR] Quest 配置结果：\n" + sb);
            EditorUtility.DisplayDialog(allPass ? "Quest 构建配置：完成" : "Quest 构建配置：存在未通过项", sb.ToString(), "知道了");

            if (!allPass)
            {
                throw new Exception("Quest 构建配置仍有未通过项，详见弹窗与 Console。");
            }
        }

        private static void EnableFeature<T>(OpenXRSettings settings, string displayName, List<string> log, bool optional)
            where T : OpenXRFeature
        {
            foreach (OpenXRFeature feature in settings.GetFeatures<OpenXRFeature>())
            {
                if (feature is T typed)
                {
                    if (!typed.enabled)
                    {
                        typed.enabled = true;
                        log.Add("已启用 OpenXR 特性：" + displayName);
                    }
                    else
                    {
                        log.Add("OpenXR 特性本已启用：" + displayName);
                    }
                    return;
                }
            }
            log.Add((optional ? "【可选项未找到实例，可稍后手动勾选】" : "【警告：未找到特性实例】") + displayName);
        }
    }
}
#endif
