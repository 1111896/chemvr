using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class ChemVRBuildScript
{
    private const string AndroidIdentifier = "com.chemvr.lab";

    private static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;

    [MenuItem("Tools/VR化学实验室/Build Windows x64")]
    public static void BuildWindows64()
    {
        // Batch-mode editor processes do not guarantee that their current
        // directory is the project directory. An absolute project-root path
        // makes the package consumed by scripts/build-windows.ps1 the same
        // package that BuildPipeline writes.
        string path = Path.Combine(ProjectRoot, "Builds", "Windows", "ChemVR.exe");
        Build(path, BuildTarget.StandaloneWindows64, "Windows x64");
    }

    [MenuItem("Tools/VR化学实验室/Build Android APK (Quest/PICO)")]
    public static void BuildAndroidApk()
    {
        ChemistryLab.EditorTools.QuestBuildValidator.RequireValid();
        if (string.IsNullOrWhiteSpace(PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android)) ||
            PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android) == "{}")
        {
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, AndroidIdentifier);
        }

        string path = Path.Combine(ProjectRoot, "Builds", "Android", "ChemVR.apk");
        Build(path, BuildTarget.Android, "Android APK");
    }

    private static void Build(string outputPath, BuildTarget target, string displayName)
    {
        string directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string[] scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            throw new System.InvalidOperationException("Build Settings 中没有可用的场景。请先勾选并添加实验室场景。");
        }

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = target,
            options = BuildOptions.None
        };

        Debug.Log($"[ChemVR] 开始构建 {displayName} -> {outputPath}");
        BuildReport report = BuildPipeline.BuildPlayer(options);

        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new System.Exception($"构建失败：{report.summary.result}，共 {report.summary.totalErrors} 个错误。");
        }

        WriteBuildReceipt(outputPath, displayName, report);
        Debug.Log($"[ChemVR] 构建成功：{outputPath}");
    }

    private static void WriteBuildReceipt(string outputPath, string displayName, BuildReport report)
    {
        string dataDirectory = Path.Combine(
            Path.GetDirectoryName(outputPath) ?? ProjectRoot,
            Path.GetFileNameWithoutExtension(outputPath) + "_Data");
        string managedAssembly = Path.Combine(dataDirectory, "Managed", "Assembly-CSharp.dll");
        string receiptPath = outputPath + ".build-info.txt";
        string assemblyStamp = File.Exists(managedAssembly)
            ? File.GetLastWriteTimeUtc(managedAssembly).ToString("O")
            : "missing";
        string contents =
            "ChemVR build receipt\n" +
            "UTC=" + System.DateTime.UtcNow.ToString("O") + "\n" +
            "Target=" + displayName + "\n" +
            "Output=" + outputPath + "\n" +
            "Result=" + report.summary.result + "\n" +
            "AssemblyCSharpUtc=" + assemblyStamp + "\n";
        File.WriteAllText(receiptPath, contents);
    }
}
