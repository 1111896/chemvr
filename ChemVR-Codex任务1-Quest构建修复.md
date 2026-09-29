# Codex 任务 1（单任务版）：Quest 构建配置修复 — 可直接复制执行

> 用法：把下面「===== 复制起点 =====」到「===== 复制终点 =====」之间的全部内容一次性发给 Codex。
> Codex 跑完后，回到 Unity 点两次菜单、打一个 APK 验证即可（本文件第二、三部分是你的操作步骤，不用发给 Codex）。
> 代码中所有 API 已对照本机实际安装包核实：团结引擎 Tuanjie 2022.3.62t15、OpenXR 1.14.4-t2、XR Hands 1.4.4-t2、XR Management 4.4.0，相关 asmdef 均 autoReferenced=True，Assembly-CSharp-Editor 可直接引用。



***

## 一、发给 Codex 的完整 Prompt（复制下面整段）



```
\# 任务：修复 ChemVR 的 Quest/Android 构建配置（只读诊断后的第 1 个任务）

\## 工程背景（已核实，直接采信，不要重新调研）

\- 团结引擎 Tuanjie 2022.3.62t15（Unity 2022.3 LTS 分支），工程根目录即当前仓库。

\- 已安装包：com.unity.xr.openxr@1.14.4-t2、com.unity.xr.hands@1.4.4-t2、com.unity.xr.interaction.toolkit@3.2.2-t2、com.unity.xr.management@4.4.0，运行时 asmdef 均 autoReferenced。

\- 已核实的问题（Android 目标）：

&#x20; 1\. ProjectSettings.asset 中 AndroidTargetArchitectures: 1（仅 ARMv7），Quest 2/3 必须 ARM64；

&#x20; 2\. scriptingBackend 未显式设置，需 IL2CPP；AndroidMinSdkVersion: 22，需 ≥29；

&#x20; 3\. OpenXR Package Settings 中 Android 目标下 MetaQuestFeature、OculusTouchControllerProfile、HandTracking、MetaHandTrackingAim 均 m\_enabled:0（Standalone 下 OculusTouch 已启用，不要动 Standalone 配置）；

&#x20; 4\. depthSubmissionMode 为 None；renderMode 已是 SinglePassInstanced（保持）；

&#x20; 5\. Android 的 XR Plug-in Management 已分配 OpenXRLoader（已核实，不要重复添加）；

&#x20; 6\. Android applicationIdentifier 为空（现有 Assets/Editor/ChemVRBuildScript.cs 构建时才写 com.chemvr.lab）。

\- 已核实可用的 API（直接使用，命名空间已确认）：

&#x20; \- UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup)

&#x20; \- OpenXRSettings.RenderMode.SinglePassInstanced、OpenXRSettings.DepthSubmissionMode.Depth16Bit

&#x20; \- settings.GetFeatures\<OpenXRFeature>() 返回 IEnumerable<(BuildTargetGroup buildTargetGroup, OpenXRFeature feature)>

&#x20; \- 特性类型：UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature；

&#x20;   UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile；

&#x20;   UnityEngine.XR.OpenXR.Features.Features.FoveatedRenderingFeature（实际命名空间 UnityEngine.XR.OpenXR.Features）；

&#x20;   UnityEngine.XR.Hands.OpenXR.HandTracking；UnityEngine.XR.Hands.OpenXR.MetaHandTrackingAim

&#x20; \- OpenXRFeature.enabled 是 public bool

&#x20; \- UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup).Manager.activeLoaders

&#x20; \- 团结引擎 2022.3 分支使用 BuildTargetGroup 重载的 PlayerSettings API（SetScriptingBackend(BuildTargetGroup, ScriptingImplementation)），不要用 NamedBuildTarget。

\## 硬约束

\- 只新增/最小修改，不删除任何现有文件与场景对象；Standalone(Windows) 配置与 F8/F9 桌面演示不得受影响。

\- 不修改后端、不引入新包。

\- 两个新 .cs 文件必须保存为 UTF-8（带 BOM 更好），菜单名含中文。

\- 完成后必须 0 编译错误：dotnet build Assembly-CSharp-Editor.csproj --no-restore 与 dotnet build Assembly-CSharp.csproj --no-restore。

\## 要做的事

\### 1) 新增文件 Assets/Editor/Quest/QuestBuildConfigurator.cs，内容如下：

\`\`\`csharp

\#if UNITY\_EDITOR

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

&#x20;   /// \<summary>

&#x20;   /// 一键修复 Quest(Android) 构建配置：IL2CPP + ARM64、OpenXR Meta Quest 特性组、

&#x20;   /// Multiview、Depth16、手部追踪特性。团结引擎 2022.3 / OpenXR 1.14.4 验证可用。

&#x20;   /// \</summary>

&#x20;   public static class QuestBuildConfigurator

&#x20;   {

&#x20;       public const string AndroidPackageName = "com.chemvr.lab";

&#x20;       \[MenuItem("Tools/VR化学实验室/Quest 构建/① 修复 Quest 构建配置")]

&#x20;       public static void Configure()

&#x20;       {

&#x20;           var log = new List\<string>();

&#x20;           // ---- Player Settings（Android）----

&#x20;           PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);

&#x20;           PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

&#x20;           PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;

&#x20;           PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, AndroidPackageName);

&#x20;           if (PlayerSettings.Android.bundleVersionCode < 1)

&#x20;               PlayerSettings.Android.bundleVersionCode = 1;

&#x20;           log.Add("已设置：IL2CPP + ARM64 + minSdkVersion 29 + 包名 " + AndroidPackageName);

&#x20;           // ---- OpenXR Settings（Android）----

&#x20;           OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);

&#x20;           if (settings == null)

&#x20;           {

&#x20;               throw new InvalidOperationException(

&#x20;                   "未找到 Android 的 OpenXR Package Settings。请先打开 Project Settings > XR Plug-in Management 并切换到 Android 标签页一次，再运行本菜单。");

&#x20;           }

&#x20;           settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;

&#x20;           settings.depthSubmissionMode = OpenXRSettings.DepthSubmissionMode.Depth16Bit;

&#x20;           log.Add("已设置：Multiview(Single Pass Instanced) + Depth16 提交");

&#x20;           EnableFeature\<MetaQuestFeature>(settings, "Meta Quest Support", log, false);

&#x20;           EnableFeature\<OculusTouchControllerProfile>(settings, "Oculus Touch Controller Profile", log, false);

&#x20;           EnableFeature\<HandTracking>(settings, "Hand Tracking Subsystem", log, false);

&#x20;           EnableFeature\<MetaHandTrackingAim>(settings, "Meta Hand Tracking Aim", log, false);

&#x20;           EnableFeature\<FoveatedRenderingFeature>(settings, "Foveated Rendering（固定注视点，可选）", log, true);

&#x20;           EditorUtility.SetDirty(settings);

&#x20;           AssetDatabase.SaveAssets();

&#x20;           AssetDatabase.Refresh();

&#x20;           // ---- 立即校验并弹窗 ----

&#x20;           List\<QuestBuildValidator.CheckResult> results = QuestBuildValidator.Validate();

&#x20;           bool allPass = results.All(r => r.Pass);

&#x20;           var sb = new System.Text.StringBuilder();

&#x20;           sb.AppendLine("== 配置动作 ==");

&#x20;           foreach (string line in log) sb.AppendLine("· " + line);

&#x20;           sb.AppendLine();

&#x20;           sb.AppendLine("== 校验结果 ==");

&#x20;           foreach (QuestBuildValidator.CheckResult r in results)

&#x20;               sb.AppendLine((r.Pass ? "\[通过] " : "\[未通过] ") + r.Name + (r.Pass ? string.Empty : "  →  " + r.Advice));

&#x20;           sb.AppendLine();

&#x20;           sb.AppendLine(allPass ? "全部通过，可以构建 APK。" : "仍有未通过项，请按提示处理后再次运行【② 校验】。");

&#x20;           Debug.Log("\[ChemVR] Quest 配置结果：\n" + sb);

&#x20;           EditorUtility.DisplayDialog(allPass ? "Quest 构建配置：完成" : "Quest 构建配置：存在未通过项", sb.ToString(), "知道了");

&#x20;           if (!allPass)

&#x20;               throw new Exception("Quest 构建配置仍有未通过项，详见弹窗与 Console。");

&#x20;       }

&#x20;       private static void EnableFeature\<T>(OpenXRSettings settings, string displayName, List\<string> log, bool optional)

&#x20;           where T : OpenXRFeature

&#x20;       {

&#x20;           foreach (var item in settings.GetFeatures\<OpenXRFeature>())

&#x20;           {

&#x20;               if (item.feature is T typed)

&#x20;               {

&#x20;                   if (!typed.enabled)

&#x20;                   {

&#x20;                       typed.enabled = true;

&#x20;                       log.Add("已启用 OpenXR 特性：" + displayName);

&#x20;                   }

&#x20;                   else

&#x20;                   {

&#x20;                       log.Add("OpenXR 特性本已启用：" + displayName);

&#x20;                   }

&#x20;                   return;

&#x20;               }

&#x20;           }

&#x20;           log.Add((optional ? "【可选项未找到实例，可稍后手动勾选】" : "【警告：未找到特性实例】") + displayName);

&#x20;       }

&#x20;   }

}

\#endif

\`\`\`

\### 2) 新增文件 Assets/Editor/Quest/QuestBuildValidator.cs，内容如下：

\`\`\`csharp

\#if UNITY\_EDITOR

using System.Collections.Generic;

using System.Linq;

using System.Text;

using UnityEditor;

using UnityEditor.XR.Management;

using UnityEngine;

using UnityEngine.XR.OpenXR;

using UnityEngine.XR.OpenXR.Features;

using UnityEngine.XR.OpenXR.Features.Interactions;

using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

using UnityEngine.XR.Hands.OpenXR;

namespace ChemistryLab.EditorTools

{

&#x20;   /// \<summary>

&#x20;   /// Quest(Android) 构建配置逐项校验；菜单可人工查看，RequireValid 供批处理构建前拦截。

&#x20;   /// \</summary>

&#x20;   public static class QuestBuildValidator

&#x20;   {

&#x20;       public struct CheckResult

&#x20;       {

&#x20;           public string Name;

&#x20;           public bool Pass;

&#x20;           public string Advice;

&#x20;           public CheckResult(string name, bool pass, string advice)

&#x20;           {

&#x20;               Name = name; Pass = pass; Advice = advice;

&#x20;           }

&#x20;       }

&#x20;       \[MenuItem("Tools/VR化学实验室/Quest 构建/② 校验 Quest 构建配置")]

&#x20;       public static void ValidateAndShow()

&#x20;       {

&#x20;           List\<CheckResult> results = Validate();

&#x20;           bool allPass = results.All(r => r.Pass);

&#x20;           var sb = new StringBuilder();

&#x20;           foreach (CheckResult r in results)

&#x20;               sb.AppendLine((r.Pass ? "\[通过] " : "\[未通过] ") + r.Name + (r.Pass ? string.Empty : "  →  " + r.Advice));

&#x20;           sb.AppendLine();

&#x20;           sb.AppendLine(allPass ? "全部通过，可以构建 APK。" : "存在未通过项，请先修复。");

&#x20;           if (allPass)

&#x20;               Debug.Log("\[ChemVR] Quest 配置校验全部通过：\n" + sb);

&#x20;           else

&#x20;               Debug.LogError("\[ChemVR] Quest 配置校验未通过：\n" + sb);

&#x20;           EditorUtility.DisplayDialog(allPass ? "Quest 配置校验：通过" : "Quest 配置校验：未通过", sb.ToString(), "知道了");

&#x20;       }

&#x20;       /// \<summary>批处理入口：任一必检项失败则 Exit(1)，阻止打出不能在 Quest 运行的 APK。\</summary>

&#x20;       public static void RequireValid()

&#x20;       {

&#x20;           List\<CheckResult> results = Validate();

&#x20;           List\<CheckResult> failed = results.Where(r => !r.Pass).ToList();

&#x20;           foreach (CheckResult r in failed)

&#x20;               Debug.LogError("\[ChemVR]\[Quest校验] " + r.Name + "  →  " + r.Advice);

&#x20;           if (failed.Count > 0)

&#x20;           {

&#x20;               Debug.LogError(\$"\[ChemVR]\[Quest校验] 共 {failed.Count} 项未通过，终止 Android 构建。请先在编辑器运行菜单【① 修复 Quest 构建配置】。");

&#x20;               EditorApplication.Exit(1);

&#x20;               throw new System.Exception("Quest 配置校验未通过，已终止构建。");

&#x20;           }

&#x20;           Debug.Log("\[ChemVR]\[Quest校验] 全部通过，继续构建。");

&#x20;       }

&#x20;       public static List\<CheckResult> Validate()

&#x20;       {

&#x20;           var list = new List\<CheckResult>();

&#x20;           // 1. IL2CPP

&#x20;           ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android);

&#x20;           list.Add(new CheckResult(

&#x20;               "Android 脚本后端为 IL2CPP",

&#x20;               backend == ScriptingImplementation.IL2CPP,

&#x20;               "菜单【① 修复】，或 Player Settings > Android > Other Settings > Scripting Backend 选 IL2CPP"));

&#x20;           // 2. ARM64

&#x20;           bool arm64 = (PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) != 0;

&#x20;           list.Add(new CheckResult(

&#x20;               "目标架构包含 ARM64",

&#x20;               arm64,

&#x20;               "菜单【① 修复】，或 Player Settings > Android > Other Settings > Target Architectures 勾选 ARM64（Quest 不接受 ARMv7-only）"));

&#x20;           // 3. minSdk >= 29

&#x20;           bool minSdkOk = PlayerSettings.Android.minSdkVersion >= AndroidSdkVersions.AndroidApiLevel29;

&#x20;           list.Add(new CheckResult(

&#x20;               "Minimum API Level ≥ 29（Quest 2 要求）",

&#x20;               minSdkOk,

&#x20;               "菜单【① 修复】，或 Player Settings > Android > Other Settings > Min SDK Version 设为 API 29+"));

&#x20;           // 4. 包名

&#x20;           string appId = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);

&#x20;           list.Add(new CheckResult(

&#x20;               "Android 包名已设置",

&#x20;               !string.IsNullOrWhiteSpace(appId) && appId != "{}",

&#x20;               "菜单【① 修复】，或手动填写 Package Name（应为 com.chemvr.lab）"));

&#x20;           // 5. OpenXR Android 设置资产存在

&#x20;           OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);

&#x20;           list.Add(new CheckResult(

&#x20;               "Android 的 OpenXR Package Settings 存在",

&#x20;               settings != null,

&#x20;               "打开一次 Project Settings > XR Plug-in Management 的 Android 标签页，再运行【① 修复】"));

&#x20;           if (settings != null)

&#x20;           {

&#x20;               // 6. Multiview

&#x20;               list.Add(new CheckResult(

&#x20;                   "渲染模式为 Multiview(Single Pass Instanced)",

&#x20;                   settings.renderMode == OpenXRSettings.RenderMode.SinglePassInstanced,

&#x20;                   "菜单【① 修复】，或 XR Plug-in Management > OpenXR(Android) > Render Mode 选 Single Pass Instanced"));

&#x20;               // 7-10. 必开特性

&#x20;               list.Add(FeatureCheck\<MetaQuestFeature>(settings, "Meta Quest Support（特性组）"));

&#x20;               list.Add(FeatureCheck\<OculusTouchControllerProfile>(settings, "Oculus Touch Controller Profile"));

&#x20;               list.Add(FeatureCheck\<HandTracking>(settings, "Hand Tracking Subsystem"));

&#x20;               list.Add(FeatureCheck\<MetaHandTrackingAim>(settings, "Meta Hand Tracking Aim"));

&#x20;               // 11. 可选项：固定注视点（不通过也不阻断构建）

&#x20;               bool foveation = FeatureEnabled\<FoveatedRenderingFeature>(settings);

&#x20;               list.Add(new CheckResult(

&#x20;                   "Foveated Rendering（可选，性能加分项）",

&#x20;                   true,

&#x20;                   foveation ? "已启用" : "未启用，不阻断构建；建议在 OpenXR(Android) 特性列表手动勾选 Foveated Rendering"));

&#x20;           }

&#x20;           else

&#x20;           {

&#x20;               for (int i = 0; i < 5; i++)

&#x20;                   list.Add(new CheckResult("OpenXR 特性检查（因设置资产缺失跳过）", false, "先修复上一项"));

&#x20;           }

&#x20;           // 12. Android 已分配 OpenXRLoader

&#x20;           XRGeneralSettings general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);

&#x20;           bool loaderOk = general != null && general.Manager != null &&

&#x20;               general.Manager.activeLoaders.Any(l => l is OpenXRLoader);

&#x20;           list.Add(new CheckResult(

&#x20;               "Android 已分配 OpenXR Loader",

&#x20;               loaderOk,

&#x20;               "XR Plug-in Management > Android 勾选 OpenXR 并在其下的 OpenXR 页签完成初始化"));

&#x20;           // 13. 主场景在 Build Settings

&#x20;           bool sceneOk = EditorBuildSettings.scenes.Any(s => s.enabled && s.path.EndsWith("ChemVRMain.unity"));

&#x20;           list.Add(new CheckResult(

&#x20;               "Build Settings 包含并启用 ChemVRMain.unity",

&#x20;               sceneOk,

&#x20;               "File > Build Profiles/Build Settings，把 Assets/Scenes/ChemVRMain.unity 加入并勾选、置于 index 0"));

&#x20;           return list;

&#x20;       }

&#x20;       private static CheckResult FeatureCheck\<T>(OpenXRSettings settings, string displayName) where T : OpenXRFeature

&#x20;       {

&#x20;           bool found = false;

&#x20;           bool enabledNow = false;

&#x20;           foreach (var item in settings.GetFeatures\<OpenXRFeature>())

&#x20;           {

&#x20;               if (item.feature is T typed)

&#x20;               {

&#x20;                   found = true;

&#x20;                   enabledNow = typed.enabled;

&#x20;                   break;

&#x20;               }

&#x20;           }

&#x20;           return new CheckResult(

&#x20;               "OpenXR 特性已启用：" + displayName,

&#x20;               found && enabledNow,

&#x20;               found

&#x20;                   ? "菜单【① 修复】会勾选它；或手动在 OpenXR(Android) 特性列表勾选"

&#x20;                   : "特性实例缺失：先在 OpenXR(Android) 特性列表中展开对应特性组一次，再运行【① 修复】");

&#x20;       }

&#x20;       private static bool FeatureEnabled\<T>(OpenXRSettings settings) where T : OpenXRFeature

&#x20;       {

&#x20;           foreach (var item in settings.GetFeatures\<OpenXRFeature>())

&#x20;               if (item.feature is T typed) return typed.enabled;

&#x20;           return false;

&#x20;       }

&#x20;   }

}

\#endif

\`\`\`

\### 3) 最小修改 Assets/Editor/ChemVRBuildScript.cs

在 BuildAndroidApk() 方法体的第一行插入一行（构建前强制校验，不通过直接终止批处理）：

\`\`\`csharp

ChemistryLab.EditorTools.QuestBuildValidator.RequireValid();

\`\`\`

不要改动该文件其他逻辑（Windows 构建、receipt 写入保持原样）。

\### 4) 自检与交付

\- 运行：dotnet build Assembly-CSharp-Editor.csproj --no-restore 和 dotnet build Assembly-CSharp.csproj --no-restore，必须 0 error（warning 列出即可）。

\- 不要替我打开 Unity 或跑构建；在交付说明中列出我需要在 Editor 点击的菜单顺序和预期弹窗内容。

\- 若某个特性类型在编译期确实无法解析（理论上不会，包均已安装且 autoReferenced），停止并报告具体 using/类型名，不要自行换 API 硬写。

\- 在 docs/ 下新增或追加《VR侧改进说明.md》的"任务1 Quest 构建配置"小节：改动文件清单、每个开关的 Editor 手动核对路径、真机验收步骤。
```

**===== 复制终点 =====**



***

## 二、Codex 跑完后，你在 Unity 里的操作（约 5 分钟）



1. 切回 Unity Editor，等右下角编译 / 导入完成，确认 **Console 0 个红色报错**。

2. 顶部菜单点 **Tools > VR 化学实验室 > Quest 构建 > ① 修复 Quest 构建配置**。

* 预期弹窗：`== 校验结果 ==` 全部 `[通过]`，标题 "Quest 构建配置：完成"。

* 如果弹出 "存在未通过项"，按每条后面的 `→` 提示处理（最常见：先打开一次 Project Settings > XR Plug-in Management 的 **Android 机器人标签页**，让特性资产生成，再点一次①）。

1. 再点 **Tools > VR 化学实验室 > Quest 构建 > ② 校验 Quest 构建配置**，应 13 项全部 `[通过]`（Foveated Rendering 标 "可选"，不通过也不阻断）。

2. 人工抽查三处（防止团结引擎个别开关脚本写不进去）：

* **Project Settings > Player > Android > Other Settings**：Scripting Backend = IL2CPP、Target Architectures 仅勾 ARM64、Min API Level = 29；

* **XR Plug-in Management（Android 标签页）**：OpenXR 勾选；OpenXR 页里 Meta Quest Support、Oculus Touch、Hand Tracking Subsystem、Meta Hand Tracking Aim 勾选；Render Mode = Single Pass Instanced；

* **File > Build Profiles**：ChemVRMain.unity 在场景列表且勾选。

## 三、打 APK + 装机验证（关键，约 30–60 分钟，首次最慢）

前置：Unity 安装时必须带 **Android Build Support（含 SDK/NDK/OpenJDK）**。没装的话用 Unity 安装中心给 2022.3.62t15 加模块。



```
\# 在工程根目录

powershell -ExecutionPolicy Bypass -File scripts\build-apk.ps1

\# 若编辑器不在 D:\tuanjie\2022.3.62t15：

powershell -ExecutionPolicy Bypass -File scripts\build-apk.ps1 -UnityPath "你的Tuanjie.exe完整路径"
```



* 构建前会自动跑 `QuestBuildValidator.RequireValid()`，配置不对会直接终止（看 `%TEMP%\chemvr-unity-build.log`）。

* 成功产物：`Builds\Android\ChemVR.apk`。

装机（Quest 开开发者模式、USB 连电脑、头显里允许调试）：



```
adb install -r "Builds\Android\ChemVR.apk"

\# 覆盖安装签名冲突时：adb uninstall com.chemvr.lab 后重装
```

头显内最小验收（3 分钟，录屏存档）：



1. 应用列表找到 "VR 化学实验室" 并启动，**不黑屏、不闪退**，实验室场景出现；

2. 两个手柄模型 / 射线可见，摇杆 / 扳机有响应；

3. 能抓起烧杯、倾倒流程能触发（危险弹窗能用手柄点 "取消 / 继续"）；

4. 取下头显前在菜单里退出。

## 四、常见问题速查



| 现象                                                | 原因 / 处理                                                                                                           |
| ------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| 菜单【① 修复】报 "未找到 Android 的 OpenXR Package Settings" | 先打开 Project Settings > XR Plug-in Management 切到 Android 标签页一次，再点菜单                                                |
| 编译报找不到 `UnityEngine.XR.Hands.OpenXR`              | 确认 Packages/manifest.json 有 com.unity.xr.hands（本工程为 1.4.4-t2）；让 Unity 重新导入后再编译                                    |
| build-apk.ps1 报找不到 AndroidPlayer                  | 编辑器没装 Android Build Support 模块（SDK+NDK+OpenJDK）                                                                   |
| 构建卡在 IL2CPP/gradle 很久                             | 首次 ARM64+IL2CPP 构建 20–60 分钟正常，别中断；第二次会快                                                                           |
| 装上手柄没反应 / 黑屏                                      | 99% 是 OpenXR Android 特性没勾或还是 ARMv7 包；跑【② 校验】对照修复                                                                  |
| 校验全绿但构建失败                                         | 看 `%TEMP%\chemvr-unity-build.log` 第一条 error；常见为 NDK 版本不匹配，用 Unity 自带 NDK（Player Settings 里选 Installed with Unity） |

## 五、本任务完成标志（达成后再进入任务 2 Locomotion）



* [ ] ① 修复菜单弹窗全通过；② 校验 13 项全通过

* [ ] `Builds\Android\ChemVR.apk` 构建成功

* [ ] Quest 真机安装启动成功，手柄可交互（最小验收 4 步录屏）

* [ ] Windows 版与 F8/F9 桌面演示未受影响（在编辑器里跑一次 Standalone 走查）



***

*本文件为新增任务书，未改动项目任何现有文件；真正的代码改动由你把第一节发给 Codex 后执行。*