#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;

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
        public const string AndroidSdk = "D:/tuanjie/2022.3.62t15/Editor/Data/PlaybackEngines/AndroidPlayer/SDK";
        public const string AndroidNdk = "D:/tuanjie/2022.3.62t15/Editor/Data/PlaybackEngines/AndroidPlayer/NDK";
        public const string JdkRoot = "D:/tuanjie/jdk11";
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
            ConfigureEnvironment();

            var scenes = new[] { "Assets/Scenes/ChemVRMain.unity" };
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputApk,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            return BuildPipeline.BuildPlayer(options);
        }

        /// <summary>
        /// 导出 Gradle 工程（不经 Unity 的 JDK 检测；gradle 打包由外部 JAVA_HOME 完成）。
        /// 导出目录 Builds/AndroidProject，之后执行 gradlew.bat assembleRelease 出 APK。
        /// </summary>
        public static BuildReport ExportProject()
        {
            ConfigureEnvironment();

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
                return BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            }
        }

        static void ConfigureEnvironment()
        {
            // ① 工具链路径
            EditorPrefs.SetString("AndroidSdkRoot", AndroidSdk);
            EditorPrefs.SetString("AndroidNdkRoot", AndroidNdk);
            string jdk = LocateJdk();
            if (jdk != null) EditorPrefs.SetString("JdkPath", jdk);
            Debug.Log("[ChemVR][APK] SDK=" + EditorPrefs.GetString("AndroidSdkRoot") +
                      " NDK=" + EditorPrefs.GetString("AndroidNdkRoot") + " JDK=" + EditorPrefs.GetString("JdkPath"));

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
            EnsureAndroidXR();
        }

        static string LocateJdk()
        {
            // 优先 Unity 默认 OpenJDK 位置（团结引擎必然识别）
            string defaultJdk = "D:/tuanjie/2022.3.62t15/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK";
            if (System.IO.File.Exists(defaultJdk + "/bin/java.exe"))
                return defaultJdk;
            if (System.IO.Directory.Exists(JdkRoot))
            {
                foreach (var dir in System.IO.Directory.GetDirectories(JdkRoot))
                {
                    if (System.IO.File.Exists(dir + "/bin/java.exe"))
                        return dir.Replace('\\', '/');
                }
            }
            // 兜底：系统 JDK
            string javaHome = System.Environment.GetEnvironmentVariable("JAVA_HOME");
            if (!string.IsNullOrEmpty(javaHome) && System.IO.File.Exists(javaHome + "\\bin\\java.exe"))
                return javaHome.Replace('\\', '/');
            return null;
        }

        static void EnsureAndroidXR()
        {
            try
            {
                var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
                if (settings == null)
                {
                    Debug.LogWarning("[ChemVR][APK] Android XRGeneralSettings 为空，跳过 loader 配置。");
                    return;
                }
                var manager = settings.Manager;
                if (manager == null) return;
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

                DisableQuestManifestInjection();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ChemVR][APK] XR loader 配置异常（不影响打包）: " + e.Message);
            }
        }

        /// <summary>
        /// 团结引擎的 Oculus/Meta OpenXR 特性会在生成的 AndroidManifest 注入一个缺
        /// android:name 的 activity（引擎 bug），导致 manifest merger 失败。构建前
        /// 禁用这些特性，改由项目自定义 AndroidManifest.xml 显式声明 VR Activity。
        /// </summary>
        static void DisableQuestManifestInjection()
        {
            try
            {
                var openXrSettings = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
                if (openXrSettings == null) return;
                foreach (var feature in openXrSettings.GetFeatures())
                {
                    if (feature == null) continue;
                    string n = feature.GetType().Name;
                    if (n.Contains("Oculus") || n.Contains("Meta") || n.Contains("Quest"))
                    {
                        feature.enabled = false;
                        Debug.Log("[ChemVR][APK] 已禁用 OpenXR 特性注入（规避缺 name activity）: " + n);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ChemVR][APK] 禁用 Quest 特性注入异常（继续构建）: " + e.Message);
            }
        }
    }
}
#endif
