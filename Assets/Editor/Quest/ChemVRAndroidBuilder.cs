#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.Management;
using ChemistryLab.Core;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// ChemVR Android APK 构建器（真机验收前置）：
    /// ① 设置 JDK/SDK/NDK 路径（EditorPrefs）
    /// ② 补齐 Android 打包参数：包名 / IL2CPP / ARM64 / 图形 API
    /// ③ 确保 Android 平台 OpenXR loader 启用
    /// ④ BuildPipeline 构建 APK 到 Builds/ChemVR.apk
    /// 命令行：-batchmode -quit -executeMethod ChemistryLab.EditorTools.ChemVRAndroidBuilder.BuildApk
    /// </summary>
    public static class ChemVRAndroidBuilder
    {
        static string AndroidPlayerRoot
        {
            get
            {
                string editorDirectory = System.IO.Path.GetDirectoryName(EditorApplication.applicationPath);
                return System.IO.Path.Combine(editorDirectory, "Data", "PlaybackEngines", "AndroidPlayer");
            }
        }

        public static string AndroidSdk =>
            System.IO.Path.Combine(AndroidPlayerRoot, "SDK").Replace('\\', '/');

        public static string AndroidNdk =>
            System.IO.Path.Combine(AndroidPlayerRoot, "NDK").Replace('\\', '/');

        public const string BundleId = "com.chemistrylab.vrlab";
        public const string OutputApk = "Builds/ChemVR.apk";

        [MenuItem("Tools/VR化学实验室/构建/构建 Android APK (Quest)")]
        public static void BuildApkMenu()
        {
            var report = BuildApk();
            Debug.Log("[ChemVR][APK] 构建结果: " + report.summary.result + " | " + report.summary.totalSize + " bytes");
            if (report.summary.result != BuildResult.Succeeded)
                EditorUtility.DisplayDialog("APK 构建", "构建失败：" + report.summary.result + "，详见 Console。", "确定");
        }

        public static BuildReport BuildApk()
        {
            var appConfig = AssetDatabase.LoadAssetAtPath<AppConfig>("Assets/Resources/AppConfig.asset");
            string originalAndroidUrl = appConfig != null ? appConfig.androidServerUrl : null;
            string configuredAndroidUrl = System.Environment.GetEnvironmentVariable("CHEMVR_ANDROID_SERVER_URL");
            if (!string.IsNullOrWhiteSpace(configuredAndroidUrl) &&
                (!Uri.TryCreate(configuredAndroidUrl, UriKind.Absolute, out var uri) ||
                 (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                 uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.UserInfo + uri.Query + uri.Fragment) ||
                 appConfig == null))
                throw new InvalidOperationException("CHEMVR_ANDROID_SERVER_URL must be an HTTP(S) backend origin.");

            var temporarilyDisabledFeatures = new List<OpenXRFeature>();
            try
            {
                if (!string.IsNullOrWhiteSpace(configuredAndroidUrl))
                {
                    appConfig.androidServerUrl = configuredAndroidUrl.TrimEnd('/');
                    EditorUtility.SetDirty(appConfig);
                    AssetDatabase.SaveAssetIfDirty(appConfig);
                    Debug.Log("[ChemVR][APK] Android backend: " + appConfig.androidServerUrl);
                }
                // Validate before the narrow manifest-injection workaround.
                ConfigureEnvironment(false);
                QuestBuildValidator.RequireValid();
                temporarilyDisabledFeatures = DisableQuestManifestInjection();

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/ChemVRMain.unity" },
                    locationPathName = OutputApk,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "Android APK 构建失败：" + report.summary.result +
                        "，错误数=" + report.summary.totalErrors);
                }

                WriteBuildReceipt(OutputApk, report);
                Debug.Log("[ChemVR][APK] 构建成功：" + OutputApk +
                          " | bytes=" + report.summary.totalSize);
                return report;
            }
            finally
            {
                try
                {
                    RestoreQuestManifestInjection(temporarilyDisabledFeatures);
                }
                finally
                {
                    if (appConfig != null && appConfig.androidServerUrl != originalAndroidUrl)
                    {
                        appConfig.androidServerUrl = originalAndroidUrl;
                        EditorUtility.SetDirty(appConfig);
                        AssetDatabase.SaveAssetIfDirty(appConfig);
                    }
                }
            }
        }

        /// <summary>
        /// 导出 Gradle 工程（不经 Unity 的 JDK 检测；gradle 打包由外部 JAVA_HOME 完成）。
        /// 导出目录 Builds/AndroidProject，之后执行 gradlew.bat assembleRelease 出 APK。
        /// </summary>
        public static BuildReport ExportProject()
        {
            var temporarilyDisabledFeatures = ConfigureEnvironment(false);
            QuestBuildValidator.RequireValid();
            temporarilyDisabledFeatures = DisableQuestManifestInjection();

            var scenes = new[] { "Assets/Scenes/ChemVRMain.unity" };
            EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
            try
            {
                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = "Builds/AndroidProject",
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };
                Debug.Log("[ChemVR][APK] 导出 Gradle 工程到 Builds/AndroidProject ...");
                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "Android Gradle 工程导出失败：" + report.summary.result +
                        "，错误数=" + report.summary.totalErrors);
                }
                return report;
            }
            finally
            {
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                RestoreQuestManifestInjection(temporarilyDisabledFeatures);
            }
        }

        static List<OpenXRFeature> ConfigureEnvironment(bool disableQuestManifestInjection = true)
        {
            // ① 工具链路径
            string jdk = LocateJdk();
            if (jdk == null)
                throw new InvalidOperationException("Android build requires the bundled OpenJDK or a valid JAVA_HOME.");
            AndroidExternalToolsSettings.sdkRootPath = AndroidSdk;
            AndroidExternalToolsSettings.ndkRootPath = AndroidNdk;
            AndroidExternalToolsSettings.jdkRootPath = jdk;
            Debug.Log("[ChemVR][APK] SDK=" + AndroidExternalToolsSettings.sdkRootPath +
                      " NDK=" + AndroidExternalToolsSettings.ndkRootPath + " JDK=" + AndroidExternalToolsSettings.jdkRootPath);

            // ② 打包参数
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, BundleId);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.forceSDCardPermission = false;
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            Debug.Log("[ChemVR][APK] bundle=" + BundleId + " IL2CPP/ARM64 min29 target34 Vulkan+GLES3");

            // ③ OpenXR loader（Android 平台）
            return EnsureAndroidXR(disableQuestManifestInjection);
        }

        static string LocateJdk()
        {
            // 优先 Unity 默认 OpenJDK 位置（团结引擎必然识别）
            string defaultJdk = System.IO.Path.Combine(AndroidPlayerRoot, "OpenJDK");
            if (System.IO.File.Exists(defaultJdk + "/bin/java.exe"))
                return defaultJdk.Replace('\\', '/');

            // 兜底：系统 JDK
            string javaHome = System.Environment.GetEnvironmentVariable("JAVA_HOME");
            if (!string.IsNullOrEmpty(javaHome) && System.IO.File.Exists(javaHome + "\\bin\\java.exe"))
                return javaHome.Replace('\\', '/');
            return null;
        }

        static List<OpenXRFeature> EnsureAndroidXR(bool disableQuestManifestInjection)
        {
            var temporarilyDisabledFeatures = new List<OpenXRFeature>();
            try
            {
                var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
                if (settings == null)
                {
                    Debug.LogWarning("[ChemVR][APK] Android XRGeneralSettings 为空，跳过 loader 配置。");
                    return temporarilyDisabledFeatures;
                }
                var manager = settings.Manager;
                if (manager == null) return temporarilyDisabledFeatures;
                bool hasOpenXr = manager.activeLoaders != null &&
                                 manager.activeLoaders.Any(l => l != null && l.GetType().Name == "OpenXRLoader");
                if (!hasOpenXr)
                {
                    bool assigned = XRPackageMetadataStore.AssignLoader(manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Android);
                    Debug.Log("[ChemVR][APK] Android OpenXR loader assigned=" + assigned);
                }
                else
                {
                    Debug.Log("[ChemVR][APK] Android OpenXR loader 已启用。");
                }

                if (disableQuestManifestInjection)
                {
                    temporarilyDisabledFeatures = DisableQuestManifestInjection();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ChemVR][APK] XR loader 配置异常（不影响打包）: " + e.Message);
            }

            return temporarilyDisabledFeatures;
        }

        static void WriteBuildReceipt(string outputPath, BuildReport report)
        {
            string absoluteOutput = System.IO.Path.GetFullPath(outputPath);
            string receiptPath = absoluteOutput + ".build-info.txt";
            string sha256 = "missing";
            long apkBytes = 0;
            if (System.IO.File.Exists(absoluteOutput))
            {
                apkBytes = new System.IO.FileInfo(absoluteOutput).Length;
                using (var stream = System.IO.File.OpenRead(absoluteOutput))
                using (var hash = System.Security.Cryptography.SHA256.Create())
                {
                    sha256 = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", string.Empty);
                }
            }

            OpenXRSettings openXr =
                OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            XRGeneralSettings general =
                XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            bool openXrLoader = general != null && general.Manager != null &&
                                general.Manager.activeLoaders != null &&
                                general.Manager.activeLoaders.Any(l => l is UnityEngine.XR.OpenXR.OpenXRLoader);
            string openXrMode = openXr == null ? "missing" : openXr.renderMode.ToString();
            string contents =
                "ChemVR Android build receipt\n" +
                "BuildTimeUtc=" + DateTime.UtcNow.ToString("O") + "\n" +
                "Target=Android ARM64 / OpenXR\n" +
                "Output=" + absoluteOutput + "\n" +
                "PackageId=" + PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android) + "\n" +
                "Architecture=" + PlayerSettings.Android.targetArchitectures + "\n" +
                "MinSdk=" + PlayerSettings.Android.minSdkVersion + "\n" +
                "TargetSdk=" + PlayerSettings.Android.targetSdkVersion + "\n" +
                "OpenXR=" + (openXrLoader ? "true" : "false") + "\n" +
                "OpenXRRenderMode=" + openXrMode + "\n" +
                "Result=" + report.summary.result + "\n" +
                "ApkBytes=" + apkBytes + "\n" +
                "BuildReportTotalSize=" + report.summary.totalSize + "\n" +
                "SHA256=" + sha256 + "\n";
            System.IO.File.WriteAllText(receiptPath, contents);
            Debug.Log("[ChemVR][APK] 收据已写入：" + receiptPath);
        }

        /// <summary>
        /// 团结引擎的 Oculus/Meta OpenXR 特性会在生成的 AndroidManifest 注入一个缺
        /// android:name 的 activity（引擎 bug），导致 manifest merger 失败。构建前
        /// 禁用这些特性，改由项目自定义 AndroidManifest.xml 显式声明 VR Activity。
        /// </summary>
        static List<OpenXRFeature> DisableQuestManifestInjection()
        {
            var temporarilyDisabledFeatures = new List<OpenXRFeature>();
            try
            {
                var openXrSettings = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
                if (openXrSettings == null) return temporarilyDisabledFeatures;
                foreach (var feature in openXrSettings.GetFeatures())
                {
                    if (feature == null) continue;
                    string n = feature.GetType().Name;
                    if ((n.Contains("Oculus") || n.Contains("Meta") || n.Contains("Quest")) &&
                        feature.enabled)
                    {
                        feature.enabled = false;
                        temporarilyDisabledFeatures.Add(feature);
                        Debug.Log("[ChemVR][APK] 已禁用 OpenXR 特性注入（规避缺 name activity）: " + n);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ChemVR][APK] 禁用 Quest 特性注入异常（继续构建）: " + e.Message);
            }

            return temporarilyDisabledFeatures;
        }

        static void RestoreQuestManifestInjection(List<OpenXRFeature> temporarilyDisabledFeatures)
        {
            if (temporarilyDisabledFeatures == null || temporarilyDisabledFeatures.Count == 0)
                return;

            foreach (OpenXRFeature feature in temporarilyDisabledFeatures)
            {
                if (feature == null) continue;
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[ChemVR][APK] 已恢复临时关闭的 OpenXR Meta/Quest 特性。");
        }
    }
}
#endif
