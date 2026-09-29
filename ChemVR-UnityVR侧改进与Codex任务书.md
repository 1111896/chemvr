# ChemVR Unity VR 侧专项诊断 + Codex 任务书（含实现方案）

> 基于 
>
> `Assets/Scripts`
>
> （38 个 C# 文件）、
>
> `Packages/manifest.json`
>
> 、
>
> `ProjectSettings`
>
> 、
>
> `Assets/XR`
>
> 、场景 
>
> `ChemVRMain.unity`
>
>  与资源目录的只读审查，
>
> **未修改任何项目文件**
>
> 。
> 引擎：团结引擎 Tuanjie 2022.3.62t15（Unity 2022.3 LTS 分支）；XRI 3.2.2、OpenXR 1.14.4、XR Hands 1.4.4。



***

## 一、总体判断

**后端是 "能用的系统"，Unity 侧目前更像 "一个能自动演示的桌面程序，外加一套没在真机上验证过的 VR 壳"。** 最有说服力的数字：演示 / 录制 / 展示代码 **4,678 行**（AutoPourDemo、DesktopDemoController、VRShowcaseDirector、VRStepFocusDirector、ShowcaseSpatialCues、VRLabPresentationController、VRShowcaseCaptureProbe、DesktopMouseLabController），而核心 VR 交互代码只有 **3,379 行**—— 投入在 "怎么把它拍得好看" 上的工程量超过了 "它实际怎么用"。

国奖答辩时评委若要求**摘下头显让学生真实操作**，以下问题会直接暴露。



***

## 二、VR 侧问题清单（按严重程度，全部带证据）

### P0-A｜Android/Quest 构建配置就是错的（真机可能根本跑不起来）



| 证据                                                                                                                            | 说明                                                         |
| ----------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------- |
| `ProjectSettings.asset`：`AndroidTargetArchitectures: 1`                                                                       | 仅 ARMv7；Quest 2/3 强制要求 **ARM64（值应为 2 或 3）**                |
| `scriptingBackend: {}`                                                                                                        | 未显式指定 IL2CPP；Quest 必须 IL2CPP + ARM64                       |
| OpenXR 设置：`OculusTouchControllerProfile Android`、`MetaQuestFeature Android`、`MetaHandTrackingAim Standalone` 均 `m_enabled: 0` | Android 目标下 Quest 特性组与手柄配置未启用；当前生效的是 Windows/Standalone 配置 |
| `Builds/` 下只有 Windows 包，无 APK                                                                                                 | 与 "真机待验收" 互为因果                                             |

### P0-B｜没有移动系统，学生被钉在原地



* 全部脚本检索 `Locomotion/Teleport/SnapTurn/ContinuousMove/CharacterController`：**0 处**。

* 场景无 TeleportationArea/Anchor。学生不能走近通风橱、不能后退、不能转向。

### P0-C｜8 个实验，只有 1 个有实体器材



* 实体只有：水烧杯、酸烧杯、碱烧杯、量筒、玻璃棒（4 容器 + 1 棒）。

* 滴定管 / 铁架台、气体发生器 / 导管 / 集气瓶、通风橱 / 尾气瓶、水槽 / 镊子 / 钠块、铂丝 / 酒精灯、滴管 / 试管架全部不存在。

* 二氧化锰、金属钠、高锰酸钾等**固体 / 金属全部按&#x20;**`requiredAction="pour"`**&#x20;液体倾倒处理**，无药勺 / 镊子交互。

### P1-D｜交互判定浅且脆弱



* 倾倒（`PourableLiquid.cs`）：倾角 >45° 后从杯口**垂直向下 Raycast**，失败再用 0.85m 球体找最近容器；无 Socket 吸附；倒歪了液体直接 `RemoveLiquid` **凭空消失**。

* 搅拌仅按移动速度阈值判定；无双手交互、旋钮 / 活塞、点火交互。

* 触觉（`VRHapticsManager.cs` 70 行）：5 种固定脉冲；反应时**双手柄无差别一起震**。

### P1-E｜零音频



* 整个 `Assets/` **0 个** .wav/.mp3/.ogg；`ChemVRAssets/Audio/` 全是 README 占位。

### P1-F｜视觉：液体和玻璃是 "彩色圆柱"



* `RuntimeLabBuilder.CreateContainer()` 用代码生成缩放圆柱 + 纯色材质；无玻璃 / 折射 Shader、无液面动态。

* Built-in 管线（`m_CustomRenderPipeline: {fileID: 0}`），无 URP；FFR、Multiview、移动端光照预算均未配置。

* 反应现象靠 `ReactionVisualDirector` 运行时代码生成；`ChemVRAssets/Reactions/` 8 个目录全是 README，零 VFX 资源。

### P1-G｜资源空心化



* `ChemVRAssets/`：60 个 .meta + 27 个 .md + 1 个 .json，**零实际美术资源**。真实模型仅一个第三方低模包（42 FBX/41 prefab）+ Resources 下 1 个 chemistry\_set FBX；自制 prefab 为 0。

### P2-H｜手部追踪 "装了没用"



* `com.unity.xr.hands` 1.4.4 在依赖中，全代码 0 处 `XRHandSubsystem/HandVisualizer`；OpenXR 手部瞄准特性未启用。

### P2-I｜三套场景兜底路径 + 中文字体运行时补丁



* `RuntimeLabBuilder` + `ChemVRRuntimeBootstrap` + `LabSetupWizard` 并存，场景权威性不清。

* `TMPFontSafety.cs`（187 行）运行时修中文字体，说明字体资产未正确配置。

### P2-J｜Unity 零自动化测试



* 无 `Assets/Tests`、无 Test Assembly；稀释顺序反向类 bug 无回归拦截。



***

## 三、改进路线图



| 优先级    | 任务                            | 谁做                   | 验收                  |
| ------ | ----------------------------- | -------------------- | ------------------- |
| **P0** | 任务 1 Quest 构建配置修复             | Codex + 你在 Editor 确认 | 校验脚本全绿；APK 装机启动     |
| **P0** | 任务 2 Locomotion 与舒适度          | Codex                | 真机可传送 / 转向 / 回正视角   |
| **P0** | 真机最小闭环                        | 你（人工）                | 抓取→倾倒→拦截→选择→反应→计分录屏 |
| **P1** | 任务 3 氯气 / 钠实验实体 + 固体取用        | Codex 搭逻辑，你选模型授权     | 3 个实验独立器材布局         |
| **P1** | 任务 4 倾倒系统重写（Socket / 洒落 / 读数） | Codex                | 体积守恒测试、洒落有反馈        |
| **P1** | 任务 5 音频系统                     | Codex 建系统，你选 CC0 音效  | 关键操作 / 危险均有声        |
| **P1** | 任务 6 液体玻璃 Shader + 反应 VFX     | Codex                | 8 种现象肉眼可辨、符合化学事实    |
| **P2** | 任务 7 触觉升级 + 裸手交互              | Codex                | 左右手反馈可区分；裸手可回退      |
| **P2** | 任务 8 解耦 + 测试 + 中文字体           | Codex                | asmdef 隔离；测试 ≥10 全绿 |



***

## 四、给 Codex 的 VR 专项任务书（含最佳实现方案，可直接复制）



```
\# ChemVR Unity VR 侧改进任务书（国奖冲刺·含实现方案）

\## 角色与目标

你是资深 Unity VR 工程师（XRI 3.x / OpenXR / Quest 方向）。项目 ChemVR 基于团结引擎 Tuanjie 2022.3.62t15（Unity 2022.3 LTS 分支）+ XRI 3.2.2 + OpenXR 1.14.4 + XR Hands 1.4.4。当前 VR 侧存在 Quest 构建配置错误、无移动系统、8 个实验仅 1 个有实体器材、零音频、液体/玻璃无 Shader 等问题。按下列 8 个任务把 VR 客户端提升到"真机可跑、真操作可看、真实验可辨"。

\## 工程现状（已核实，直接采信）

\- 场景：Assets/Scenes/ChemVRMain.unity（含 XR Origin (VR)、Left/Right Controller、XR Interaction Manager、World Space UI）。

\- 核心脚本：Assets/Scripts/Interaction（PourableLiquid、LiquidContainer、StirringRod、PhysicsStabilizer、RuntimeLabBuilder）、Chemistry（ChemicalReaction、ReactionVisualProfile、Visualizer）、ExperimentFlowController.cs、AI/DangerWarningController.cs、UI/（VRWorldSpaceUI、VRHandMenu、ReactionVisualDirector）、Core/（ServiceLocator、AppConfig、ChemVRRuntimeBootstrap）。

\- 桌面镜像与自动演示：F8 人工演示、F9 自动录制（AutoPourDemo、DesktopDemoController、VRShowcaseDirector 等），是答辩录制兜底，不得破坏。

\- 后端契约：AppConfig.serverUrl 调 Spring Boot（uploadOperation/danger/check/danger/report/qa/progress/submitScore/vision/speech），字段与枚举字符串保持现状。

\- 编译基线（每次改动后必须通过）：

&#x20; \- dotnet build Assembly-CSharp.csproj --no-restore（0 错误）

&#x20; \- dotnet build Assembly-CSharp-Editor.csproj --no-restore（0 错误）

\## 全局硬约束

1\. 兼容团结引擎 2022.3.62t15；新增包必须兼容 XRI 3.2.2；团结引擎包名带 -t 后缀，API 名以本机 IDE 解析为准，遇 -t 版本差异以实际类型为准并在交付说明记录。

2\. 不改后端 API 契约（路径、字段、枚举字符串）；不改危险分级（-5/-15/-30）与计分口径。

3\. 不破坏桌面镜像（DesktopDemoController/DesktopMouseLabController）与 F8/F9 演示。

4\. 新器材一律 prefab + ScriptableObject 配置，禁止再往 RuntimeLabBuilder 堆 CreatePrimitive；运行时兜底只保留最小逃生路径。

5\. 中文 UI 一律 TextMeshPro；禁止运行时查找/替换字体的补丁式做法。

6\. 移动 .cs/.prefab 等资源时必须连同 .meta 一起移动（GUID 不能变，否则场景引用全断）；建议在 Unity Editor 内移动。

7\. VR 舒适原则：默认 snap turn + 传送（不用平滑移动）；禁止任何头显震动/相机抖动；世界空间特效可以有，相机不能动。

8\. 每个任务完成后跑两个 csproj 编译；交互逻辑必须配 EditMode/PlayMode 测试或给出 Editor 手动验收步骤。

9\. 不删除现有文件，以新增组件 + 迁移为主；不修改后端代码。

\---

\### 任务 1：Quest 构建配置修复（最高优先级）

\#### 实现方案

1\. 新建 Editor 脚本 \`Assets/Editor/QuestBuildConfigurator.cs\`，提供菜单 \`Tools > VR化学实验室 > 修复 Quest 构建配置\` 与 \`Tools > VR化学实验室 > 校验 Quest 构建配置\`：

&#x20;  \- \`PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP)\`

&#x20;  \- \`PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64\`

&#x20;  \- \`minSdkVersion = AndroidApiLevel29\`（Quest 2 最低 API 29），targetSdkVersion 用 Auto

&#x20;  \- 切换 Android 平台：\`EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.Android, BuildTarget.Android)\`

&#x20;  \- OpenXR（编辑器 API：\`UnityEditor.XR.OpenXR.Features.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android)\`）：

&#x20;    \- \`renderMode = OpenXRSettings.RenderMode.SinglePassInstanced\`（即 Multiview）

&#x20;    \- 遍历 \`GetFeatures\<OpenXRFeature>()\`，按 \`nameUi\`/\`name\` 匹配并启用：Meta Quest Support 特性组（Quest2/3/3S 清单已 enabled:1，保留）、Oculus Touch Controller Profile（Android）、Hand Tracking Subsystem、Meta Hand Tracking Aim、Foveated Rendering（设 Medium，若特性暴露等级 API）、Depth Submission（Depth 16/24）

&#x20;    \- 用 XR Plug-in Management 编辑器 API（\`UnityEditor.XR.Management.Metadata.XRPackageMetadataStore.AssignLoader\`）确保 Android 的 XRManagerSettings 中存在 OpenXRLoader；若该 API 在团结引擎版本不可用，跳过并在报告中列为"需人工勾选"

&#x20;  \- 质量/性能：Android 平台 MSAA 2x、默认 72Hz（若 Meta Display Refresh Rate 特性可脚本化则设置，否则人工）、固定包名 \`com.\<team>.chemvr\`、bundleVersionCode 递增

&#x20;  \- \`EditorBuildSettings.scenes\` 确保包含 Assets/Scenes/ChemVRMain.unity 且为首场景

2\. 新建 \`Assets/Editor/QuestBuildValidator.cs\`：公开静态方法返回逐项 \`(名称, 是否通过, 修复建议)\`，菜单一键弹窗展示；并提供 \`public static void RequireValid()\`（批处理用，任一失败 \`EditorApplication.Exit(1)\`）。

3\. 改 \`scripts/build-apk.ps1\`：构建前先 \`-executeMethod QuestBuildValidator.RequireValid\`，失败即终止；构建产物输出 Builds/Android/ChemVR.apk。

4\. AndroidManifest 现状（INTERNET/RECORD\_AUDIO/CAMERA/usesCleartextTraffic）保持不变。

\#### 避坑

\- OpenXR 特性按 BuildTarget 分别存储：在 Standalone 上看到启用不等于 Android 启用，校验必须显式传 BuildTargetGroup.Android。

\- Foveated Rendering / Refresh Rate 的具体类名随 OpenXR 包版本变化，\*\*按 nameUi 模糊匹配（含 "Foveat"/"Refresh"）并反射设值\*\*，匹配不到就列入人工清单，不要硬编码类名导致编译失败。

\- IL2CPP + ARM64 首次构建很慢（20–60 分钟），属正常；不要因此回退 Mono/ARMv7。

\#### 验收

\- 校验菜单对当前错误配置必须报出 ARMv7/IL2CPP/特性未启用等问题；执行修复后全绿。

\- 两个 csproj 0 错误；build-apk.ps1 校验段通过。

\- 交付说明列出必须在 Unity Editor 人工确认的开关位置。

\---

\### 任务 2：Locomotion 与舒适度

\#### 实现方案（XRI 3.2 用 LocomotionMediator，不是旧版 LocomotionSystem）

1\. 通过 Package Manager 导入 XRI 3.2.2 的两个 Sample：\*\*Starter Assets\*\*（输入 Action 与控制器预设）、\*\*Locomotion\*\*（TeleportationArea/Anchor、Tunneling 暗角）。

2\. 层级结构（挂在现有 XR Origin (VR) 下，不要新建第二个 XR Origin）：

\`\`\`

XR Origin (VR)

├── CharacterController（radius≈0.15, height≈1.7, center.y≈0.85）

├── LocomotionMediator

├── CharacterControllerDriver（驱动胶囊体跟随相机）

├── TeleportationProvider

├── SnapTurnProvider（右手摇杆，turnAmount=30°，debounce≈0.25s）

├── Camera Offset

│   └── Main Camera

├── Left Controller

│   ├── PokeInteractor / XRDirectInteractor（近距抓取）

│   ├── Interaction Ray Interactor（UI + 远距抓取）

│   └── Teleport Ray Interactor（左手摇杆，仅命中 Teleport 层，带 Reticle）

└── Right Controller（抓取/UI/转向；不挂传送射线）

\`\`\`

3\. Interaction Layers（菜单脚本 \`Assets/Editor/ChemVRLayerSetup.cs\` 用 SerializedObject 写 TagManager.asset，缺失才建）：新增 \`Teleport\`、\`Station\`、\`Spill\` 三个用户层；Teleport Ray 的 Interaction Layers 只勾 Teleport；抓取射线只勾 Default/Grab/UI。

4\. 地面：给现有 "Runtime Interactive Lab Floor" 与实验室地面加 \`TeleportationArea\`（命名空间 UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation）；在三个工位放 \`TeleportationAnchor\`：实验台、通风橱、水槽（任务 3 器材就位后锚点对齐工位）。

5\. 视角回正：VRHandMenu 增加"视角回正/坐姿校准"按钮，调用：

\`\`\`csharp

var req = new TeleportRequest {

&#x20;   destinationPosition = anchor.position,

&#x20;   destinationRotation = anchor.rotation,

&#x20;   matchOrientation = MatchOrientation.TargetUpAndForward

};

teleportationProvider.QueueTeleportRequest(req);

\`\`\`

站姿校准：CameraYOffset 默认 1.65；坐姿：提示学生坐好后测量相机本地高度并反推 offset，使地面在脚下。

6\. 舒适暗角：使用 Locomotion Sample 的 Tunneling 预制体，仅在传送与 snap turn 瞬间显示（传送 0.3s 淡入淡出，转向 0.15s）。

7\. 无设备兜底：参照 ChemVRRuntimeBootstrap 现有 XRSettings.isDeviceActive 模式，Locomotion 组件在非 XR 设备（桌面镜像）下禁用，桌面演示仍走鼠标路径。

\#### 避坑

\- XRI 3.2 命名空间：LocomotionMediator 在 \`...Locomotion\`；TeleportationProvider/Area/Anchor 在 \`...Locomotion.Teleportation\`；SnapTurnProvider 在 \`...Locomotion.Turning\`；CharacterControllerDriver 在 \`...Locomotion\`；不要用 2.x 的 LocomotionSystem。

\- CharacterController 与可抓取器材不要互相推挤：玩家胶囊体与器材的碰撞矩阵分层（器材不阻塞胶囊，或只阻塞桌面高度以上）。

\- 传送射线和 UI 射线必须分层，否则传送时会误点面板。

\#### 验收

\- PlayMode + XR Device Simulator（项目已导入 Simulator Sample）验证：摇杆传送、30° snap turn、视角回正、暗角出现/消失；抓取倾倒中原位不漂移。

\- 真机（人工）：可走到通风橱/水槽锚点，无眩晕感；F8/F9 演示不回归。

\---

\### 任务 3：高危实验实体器材（氯气、钠与水）+ 固体取用

\#### 实现方案

1\. 配置化实验布局（替代"8 实验共用一桌"）：

\`\`\`csharp

\[CreateAssetMenu(menuName = "ChemVR/Apparatus Layout", fileName = "ApparatusLayout")]

public class ApparatusLayout : ScriptableObject {

&#x20;   public string experimentId;              // 与后端 exp\_xxx 对齐

&#x20;   public GameObject stationRootPrefab;     // 整套工位 prefab

&#x20;   public ApparatusItem\[] items;            // 器材及初始状态

}

\[Serializable] public class ApparatusItem {

&#x20;   public GameObject prefab;

&#x20;   public Vector3 localPosition;

&#x20;   public Vector3 localEuler;

&#x20;   public LiquidType initialLiquid;

&#x20;   \[Range(0,1)] public float fillRatio;

}

\`\`\`

新建 \`ApparatusManager\`（挂 LabManager）：实验开始时按 experimentId 实例化对应 stationRootPrefab、卸载上一个工位；酸稀释工位由当前场景对象迁移为 prefab（Editor 菜单：选中工位根物体 → Tools > VR化学实验室 > 器材转 Prefab）。布局资产放 Assets/Apparatus/。

2\. 氯气工位 prefab 层级（模型复用 Assets/3D Laboratory Environment with Appratus，缺件用组合体并在交付说明列采购/自制清单）：

\`\`\`

ChlorineStation

├── FumeHood（通风橱：可上下滑动玻璃门 SlidingDoor + FumeHoodDoorSensor）

├── Generator（分液漏斗 + 烧瓶 + 铁架台；导管接口为 Socket）

├── WashBottle（洗气瓶）→ GasCollectionBottle（向上排空气集气瓶）

├── TailGasAbsorber（NaOH 尾气吸收瓶）

└── 工位 TeleportationAnchor

\`\`\`

规则：通风橱门未开时加盐酸/加热 → 本地 Critical 拦截（复用 DangerWarningController 现有 CriticalPanel），并以 danger/report 上报 dangerType="氯气泄漏"；门打开作为步骤 0 完成条件。

3\. 钠与水工位：WaterTrough（水槽）、KeroseneBottle（煤油瓶）、Tweezers（镊子，可抓取）、SodiumBlock（钠块，仅可被镊子夹取）、Shield（透明防护挡板）；步骤含"镊子取钠→滤纸吸煤油→投入水槽→观察"。

4\. 固体取用交互（新增组件，放 Assets/Scripts/Interaction/）：

&#x20;  \- \`ToolRequiredGrabInteractable : XRGrabInteractable\`：重写 \`IsSelectableBy(IXRSelectInteractor)\`，仅当交互者手持指定工具（按 tag "Tweezer"/"Spatula"，工具自身处于 selectEntered 持握状态）时可选中；否则手柄震动 + 文字/语音提示"请使用镊子/药勺"。

&#x20;  \- \`TweezerTip\`：镊子尖端 trigger；夹取钠时在钠块与尖端间运行时建立 FixedJoint，松开即销毁 joint 释放（钠落水触发钠水反应 VFX）。

&#x20;  \- \`Scoopable\`（药勺 + 粉末瓶 MnO₂/KMnO₄/Na₂CO₃）：勺入瓶 trigger 装填（勺头显示粉末量），倾勺入目标容器按克数转移 + 少量颗粒粒子。

5\. 扩展 \`ExperimentStepData.requiredAction\`：新增 \`scoop\`、\`pick\`、\`ignite\`、\`openDoor\`、\`connectTube\`；ExperimentFlowController 的步骤完成必须由真实交互事件驱动（接入现有 OnStepCompleted 事件链），"下一步"按钮仅作兜底；固体操作上报后端的 operation 用中文短语（如"用镊子取用金属钠""向发生器加入高锰酸钾"），命中后端现有危险关键词（金属钠/高锰酸钾）。

6\. 本地安全规则用 ScriptableObject（\`LocalSafetyRule\`：条件 + level + 文案 + 上报 dangerType）表达，与后端规则的对账纳入后端任务书的 check-rule-consistency 流程。

\#### 避坑

\- 固体不要再塞进 LiquidType 当液体；新增 SolidSubstance 枚举与容器字段，液体/固体转移管线分开。

\- FixedJoint 夹取要在 Release 时销毁 joint 并恢复钠块 Rigidbody 参数，否则钠块会跟着镊子飞。

\- 氯气粒子限定在通风橱内（粒子 Collision 模块 + 最大范围）；化学事实：氯气密度大于空气，向上排空气法收集。

\#### 验收

\- 酸稀释/氯气/钠水三个实验进入后器材布局明显不同；固体全部走 scoop/pick；未开橱门制氯气被拦截、开橱后放行；危险闭环对新器材生效；编译 0 错误；补 PlayMode 用例。

\---

\### 任务 4：倾倒系统重写（Socket + 洒落 + 真实读数）

\#### 实现方案

1\. 接收端：每个可接收容器口部加 trigger Collider + \`PourReceiver : MonoBehaviour\`（\`public bool CanReceive(LiquidType t)\`；源液柱进入时高亮杯口，复用现有 Reagent Halo 或新增描边环）。

2\. 判定优先级（替换 PourableLiquid.FindPourTarget）：

&#x20;  \- ① pourPoint 位于某 PourReceiver trigger 内 → 锁定（带 0.25s 迟滞防抖）；

&#x20;  \- ② 沿杯口倾倒方向 \`Physics.SphereCast\`（方向 = 容器 down 与杯嘴朝向合成，不再是纯 Vector3.down）；

&#x20;  \- ③ 现有 0.85m OverlapSphere 最近容器兜底；

&#x20;  \- ④ 均无 → 命中 \`SpillZone\`（桌面/地面 trigger），触发洒落。

3\. 洒落反馈（不再凭空消失）：\`LiquidSpill\` 对象池（10 个贴地 quad decal + 小液滴粒子），按洒落量增长面积；上报 operation="药品洒落到桌面"（ExperimentMonitor 记为失误事件）；可选"抹布清理" XRSimpleInteractable 清除 decal。

4\. 液柱：ParticleSystem 改为带初速度弧线（Start Speed 随倾角、Velocity over Lifetime 重力、Collision 模块开 World 并忽略液体自身层），颜色取液体颜色；流速 = 现有 normalized \* maxPourSpeed。

5\. 真实读数与步骤判定：

&#x20;  \- 量筒/烧杯刻度：杯体贴带刻度纹理或 3D TMP 刻度，液面 mesh 高度严格映射 volume/maxVolume（复用 LiquidContainer 现有缩放，修正 minLiquidY/maxLiquidY 使 50/100/…mL 刻度线对齐）。

&#x20;  \- 步骤"量取 50mL 蒸馏水"完成条件：目标烧杯中水体积在 45–55mL（容差 ±10%，可在步骤数据配置）；新增 \`MeasurementJudge.CheckMeasuredAmount(target, expectedMl, toleranceMl)\`。

6\. 体积守恒：转移一律以 RemoveLiquid 返回值为准（源实际减少量 = 目标增加量），溢出（超过 maxVolume）部分走洒落。

\#### 验收（任务 8 测试工程建立后回填为自动化用例）

\- 体积守恒：N 次随机转移，源减少总量 = 目标增加总量 + 洒落量，误差为 0。

\- 对准吸附、偏差落空、溢出、读数判定（45–55mL 通过、30mL 不通过）各一条 PlayMode 用例。

\- 水入酸拦截/继续/取消流程在新判定下不回归。

\---

\### 任务 5：音频系统

\#### 实现方案

1\. \`SfxLibrary : ScriptableObject\`（Assets/Audio/SfxLibrary.asset）：枚举 \`Sfx { PourLoop, Bubble, GlassClink, HeatingLoop, UiTap, WarningL1, WarningL2, WarningL3, ReactionBoom, GasHiss, Ignite, AmbientLab }\`，每项 AudioClip\[]（随机变体）+ 音量/音高随机区间。

2\. \`AudioManager : MonoBehaviour\`（注册进现有 ServiceLocator，与 VRHapticsManager 同模式）：8–12 个 AudioSource 池；\`PlayOneShot(Sfx, Vector3 pos, float vol)\`、\`PlayLoop(Sfx)\`/\`StopLoop\`（倾倒、加热、环境用循环，淡入淡出 0.2s）；循环音源 SpatialBlend=1 并跟随器材。

3\. 碰撞声：所有玻璃器材挂 \`CollisionSound : MonoBehaviour\`，OnCollisionEnter 按 \`collision.relativeVelocity.magnitude\`（钳制 0.2–3）映射音量，0.08s 冷却，播放 GlassClink；同时触发任务 7 的接触触觉。

4\. 业务接线：PourableLiquid 倾倒中按流速调 PourLoop 音量；ReactionVisualDirector 按反应播放 Bubble/GasHiss/ReactionBoom；DangerWarningController 三级警告分别播 WarningL1/2/3（与触觉脉冲同时）；环境底噪 AmbientLab 音量 ≤0.08。

5\. 设置：VRHandMenu 加主音量/音效/语音三个滑条，PlayerPrefs 持久化（设备上无法写 Resources 资产，禁止用 SO 持久化用户设置）。

6\. 资源缺失安全降级：clip 为空时 no-op 并在首次打一条日志，禁止 NullRef 崩溃。

\#### 资源选型（人工，登记到 ChemVRAssets/Licenses/asset-manifest.json）

\- CC0 来源：freesound.org（筛选 License=CC0）、Pixabay Sound Effects、OpenGameArt；每类 2–3 个变体；统一 44.1kHz 单声道短音、循环音无缝。

\#### 验收

\- 无音频文件时编译/运行正常；文件就位后：抓取碰撞、倾倒、反应、三级警告、UI 均有声；音源有 3D 方位感；音量设置重启后保留。

\---

\### 任务 6：液体/玻璃 Shader 与反应 VFX

\#### 实现方案（Built-in 管线下做，不迁 URP，避免团结引擎渲染管线迁移风险）

1\. \`Assets/Shaders/Glass.shader\`：Surface Shader，Tags Transparent、alpha≈0.12、metallic=0、smoothness≈0.9、菲涅耳边缘高光（viewDir·normal 决定 rim 透明度/亮度）、Cubemap 环境反射。\*\*禁止 GrabPass 折射\*\*（VR 单通道实例化下 GrabPass 不保证工作）。骨架：

\`\`\`shaderlab

Shader "ChemVR/Glass" {

&#x20; Properties { \_Color("Color",Color)=(0.8,0.9,1,0.12) \_Rim("Rim",Range(0,4))=2.2 \_Cube("Env",Cube)=""{} }

&#x20; SubShader { Tags {"Queue"="Transparent" "RenderType"="Transparent"}

&#x20;   CGPROGRAM

&#x20;   \#pragma surface surf Standard alpha:blend

&#x20;   // surf: o.Albedo=\_Color.rgb; o.Smoothness=0.9;

&#x20;   //   fresnel=pow(1-saturate(dot(normalize(IN.viewDir),o.Normal)),2);

&#x20;   //   o.Alpha=saturate(\_Color.a + fresnel\*0.25);

&#x20;   //   o.Emission=\_Color.rgb\*fresnel\*\_Rim\*0.15;

&#x20;   ENDCG }

}

\`\`\`

2\. \`Assets/Shaders/Liquid.shader\`：透明 Surface + 顶点微波（sin 波，幅度 \_Wave）、\_Heat(0–1) 驱动自发光暖色与扰动；液面高度继续由 LiquidContainer 的 mesh 缩放表达（最省性能、最稳），脚本在放热反应时把 \_Heat 从 0 升到目标值再回落。

3\. VFX 预制化：\`ReactionVfxProfile : ScriptableObject\`（reactionId、ParticleSystem vfxPrefab、duration、primaryColor、Sfx、HapticPattern、可选 Light flash），ReactionVisualDirector 按 ChemicalReaction 的 reactionId 查 profile 播放，替代写死在导演脚本里的粒子。8 个 profile 参数表：

\| 反应 | VFX 构成 | 主色 | 时长 | 备注 |

\| --- | --- | --- | --- | --- |

\| 酸入水（安全） | 少量蒸汽 + 液面暖色 | 白汽/暖橙 | 3s | \_Heat≈0.25，温和 |

\| 水入酸（确认后） | 液滴飞溅约 200 粒 + 蒸汽冲击波环 + 世界空间红光闪烁 | 透明/白/红 | 2.5s | 禁止相机震动 |

\| 钠与水 | 钠球游动（发光小球随机水平力）+ H₂ 点燃火焰 + 爆鸣烟团 | 橙黄 | 4s | 投钠后约 0.5s 触发 |

\| 氯气制备 | 黄绿色缓升气体，限制在通风橱内 | 黄绿 | 持续 | 橱门关闭时气体被挡在橱内 |

\| CO₂ 制取 | 气泡流 + 集气瓶气体 + 澄清石灰水变浑浊 | 无色/乳白 | 持续 | |

\| 催化分解 H₂O₂ | 密集气泡流 + 泡沫 | 白 | 5s | 气泡量随催化剂量 |

\| 沉淀反应 | 液体内絮状颗粒下沉（Cu(OH)₂ 蓝/Fe(OH)₃ 红褐/BaSO₄ 白） | 按沉淀 | 4s | 粒子限制在容器碰撞体内 |

\| 焰色反应 | 火焰锥 + 离子颜色（Na 黄/K 紫/Li 紫红/Ca 砖红/Sr 洋红/Ba 黄绿/Cu 绿） | 七色 | 持续 | 见钴玻璃机制 |

4\. 蓝色钴玻璃亮点：新增可抓取钴玻璃片；当它位于相机与火焰之间（圆锥判定）时，K 的焰色从钠干扰黄切换为紫色——直接呼应知识库"透过蓝色钴玻璃观察钾"，是答辩高分细节。

5\. 滴定终点：酚酞在碱中红、加酸至终点时液体颜色红→无色，用液体材质颜色 Lerp 表达，与步骤判定联动。

\#### 避坑

\- Quest 移动端粒子预算：单特效峰值 ≤150 粒子、同屏总量 ≤500；粒子用 Simple 材质、关闭阴影。

\- Soft Particles 依赖深度纹理，Built-in 下用透明排序 + 短生命周期替代。

\#### 验收

\- 8 种现象在桌面镜像与头显内肉眼可辨且符合化学事实；液体体积/温度变化可见；两个 csproj 0 错误。

\---

\### 任务 7：触觉升级 + 裸手交互（加分项）

\#### 实现方案

1\. 触觉（重构 VRHapticsManager，保持现有公开方法签名兼容）：

&#x20;  \- 接触反馈：CollisionSound 触发时，向"当前持握该器材的控制器"（XRGrabInteractable.interactorsSelecting）发脉冲，幅度 = 碰撞速度映射；

&#x20;  \- 倾倒：SendContinuousHaptic 幅度 = 当前流速/maxPourSpeed × 0.3；

&#x20;  \- 分级：L1 单击 0.15s；L2 双击（间隔 0.18s）；L3 三击 + 0.6s 长振（学生确认继续时）；

&#x20;  \- 反应：按每个控制器到事件源距离衰减（1 - d/1.5m，钳制 0–1），左右手独立路由。

2\. 裸手（两阶段，先做零交互改动的 A 阶段）：

&#x20;  \- 任务 1 已启用 OpenXR Hand Tracking Subsystem + Meta Hand Tracking Aim；导入 XR Hands 1.4.4 的 Samples（HandVisualizer 手部模型、XRHandTrackingEvents、XRHandSkeletonDriver），挂到左右手锚点；

&#x20;  \- 子系统获取：

\`\`\`csharp

var loader = UnityEngine.XR.Management.XRGeneralSettings.Instance?.Manager?.activeLoader;

var handSubsystem = loader != null

&#x20;   ? loader.GetLoadedSubsystem\<Unity.XR.Hands.XRHandSubsystem>() : null;

// handSubsystem == null（桌面/不支持/未授权）时保持手柄路径，不报错

\`\`\`

&#x20;  \- A 阶段：Meta Hand Tracking Aim 使捏合=Trigger、手心 Aim 姿态=射线，\*\*现有射线抓取/UI 交互零改动\*\*即可用裸手；用 XRI Sample 的 XRInputModalityManager 按模态自动切换手柄模型/手模型显示。

&#x20;  \- B 阶段（可选）：基于 XRHandJointID.ThumbTip/IndexTip 距离判定捏合，在捏合点放 XRDirectInteractor 实现近距离抓杯。

3\. VRHandMenu 增加"手柄/裸手/自动"切换，默认自动。

\#### 验收

\- 桌面无手部设备时不报错；真机（人工）裸手捏合可点 UI、抓杯子；切回手柄正常；触觉左右手可区分。

\---

\### 任务 8：工程解耦、测试与中文字体

\#### 实现方案

1\. Assembly Definition（在 Unity Editor 内操作，.meta 随文件移动）：

&#x20;  \- \`Assets/Scripts/ChemVR.Runtime.asmdef\`（产品代码；references：Unity.XR.Interaction.Toolkit、Unity.XR.Hands、Unity.TextMeshPro、Unity.InputSystem，需要时 Unity.XR.OpenXR）

&#x20;  \- \`Assets/Showcase/ChemVR.Showcase.asmdef\`（8 个演示/录制脚本迁入：AutoPourDemo、DesktopDemoController、VRShowcaseDirector、VRStepFocusDirector、ShowcaseSpatialCues、VRLabPresentationController、VRShowcaseCaptureProbe、DesktopMouseLabController；只允许 Showcase 引用 Runtime，禁止反向）

&#x20;  \- \`Assets/Tests/EditMode/ChemVR.EditMode.Tests.asmdef\`（nunit.framework、UnityEngine.TestRunner、UnityEditor.TestRunner）

&#x20;  \- \`Assets/Tests/PlayMode/ChemVR.PlayMode.Tests.asmdef\`（同上 + 引用 ChemVR.Runtime）

2\. 测试用例 ≥10：

&#x20;  \- ChemicalReaction 判定矩阵：IsDangerousCombination(酸,水)=false、IsDangerousCombination(水,酸)=true（按实际方法签名核对）、钠水、氯气；

&#x20;  \- LiquidContainer 体积守恒、溢出钳制；

&#x20;  \- PourReceiver 优先级（吸附>射线>兜底>洒落）；

&#x20;  \- 计分权重归一化到 100、危险扣分；

&#x20;  \- 危险状态机：idle→blocked，cancel 不混合、proceed 只混合一次；

&#x20;  \- ApparatusManager 按 experimentId 加载正确工位；

&#x20;  \- PlayMode：实例化容器 prefab、模拟倾角、断言转移与事件。

3\. \`scripts/run-unity-tests.ps1\`：从 chemvr-launch.json 读取团结引擎路径，批处理 \`-runTests -testPlatform EditMode -testResults ... -quit -batchmode\`，再跑 PlayMode；非零退出码即失败。

4\. 中文字体：下载 OFL 授权的 Noto Sans SC / 思源黑体（登记 Licenses）；Window > TextMeshPro > Font Asset Creator 生成 SDF，\*\*Atlas Population Mode = Dynamic\*\*（缺字运行时补字，避免方块），静态常用 3500 字打底；放入 Assets/Fonts；Editor 脚本 ChemVRFontSetup 批量把场景与 prefab 中 TMP 组件字体指到新资产、设置 TMP Settings 默认字体；验证全部面板中文正常后，移除 TMPFontSafety 组件与运行时替换逻辑。

5\. RuntimeLabBuilder 收敛为"仅相机/EventSystem 最小兜底"，器材全部来自 prefab；ChemVRRuntimeBootstrap 不再重复创建场景已有对象（保留 FindObjectOfType 判空）。

\#### 验收

\- 两个 asmdef 编译 0 错误；F8/F9 演示在 Showcase 解耦后仍可运行；EditMode/PlayMode 全绿；真机与桌面中文均无方块、无运行时替换日志。

\---

\## 质量门禁（每任务完成后执行，全绿才算完成）

\`\`\`

dotnet build Assembly-CSharp.csproj --no-restore

dotnet build Assembly-CSharp-Editor.csproj --no-restore

Unity 批处理 EditMode/PlayMode 测试（任务 8 起）

QuestBuildValidator.RequireValid（任务 1 起）

桌面 F8/F9 走查：酸入水安全、水入酸拦截、继续体验后果、AI 问答、教师端埋点不回归

\`\`\`

\## 禁止事项

\- 不改后端代码与 API 契约；不删除现有文件/场景对象；不让桌面无设备路径报错。

\- 不引入付费或授权不明资源；第三方资源必须登记 ChemVRAssets/Licenses/asset-manifest.json。

\- 不用"自动演示通过"代替"真机交互可用"；Editor 无法验证的项必须写入真机验收清单。

\- 不硬编码 OpenXR 特性类名（按 nameUi 匹配 + 反射）；不使用 GrabPass；不做头显相机震动。

\## 完成标准

1\. 任务 1–6 全部完成，任务 7 至少完成 A 阶段，任务 8 与各任务并行收尾。

2\. 新增 docs/VR侧改进说明.md：逐模块写改动、prefab/组件/SO 清单、Editor 验收步骤、真机验收步骤、答辩话术（每模块一句"评委看到什么、说明什么"）。

3\. 更新 Assets/Documentation/真机验收脚本.md：新增器材、移动、固体取用、音频、裸手验收项。

4\. 所有新增菜单项集中在 Tools > VR化学实验室 下，可一键：修复配置、校验配置、建层、器材转 prefab、字体设置。
```



***

## 五、推荐目录结构（交给 Codex 落地）



```
Assets/

├── Scripts/                    # ChemVR.Runtime asmdef（产品代码）

│   ├── Core/ Chemistry/ Interaction/ AI/ UI/ Menu/

├── Showcase/                   # ChemVR.Showcase asmdef（8 个演示/录制脚本迁入）

├── Apparatus/                  # 工位 prefab + ApparatusLayout SO 资产

│   ├── AcidDilution/ Chlorine/ SodiumWater/

├── VFX/                        # 反应粒子 prefab + ReactionVfxProfile SO

├── Audio/                      # CC0 音效 + SfxLibrary.asset

├── Shaders/                    # Glass.shader / Liquid.shader

├── Fonts/                      # Noto Sans SC SDF

├── Editor/                     # QuestBuildConfigurator/Validator、LayerSetup、Prefab 迁移、FontSetup

└── Tests/

&#x20;   ├── EditMode/  PlayMode/    # 两个测试 asmdef
```

## 六、人工侧提醒（Codex 替代不了）



1. **真机是第一优先级**：任务 1 配置修完立刻装机跑最小闭环；"编译通过" 不等于 "头显里不晕、不漂、抓得到"。

2. **资源选型授权**：音效、字体（OFL）、缺口模型（通风橱 / 导管 / 水槽 / 镊子）需你确定授权，Codex 只建插槽与占位。

3. **答辩策略**：VR 主演示只打一个高危实验做深做透（建议钠与水：镊子取钠→投入→钠球游动→爆鸣，视觉冲击最强；酸稀释作为安全对照），氯气展示通风橱机制作为第二亮点，其余实验用教师端 / 视频带过。

4. **团结引擎注意**：若 Codex 遇到 -t 版本包 API 对不上，以本机 IDE 补全为准，不要让它猜 API 硬写。



***

*本文件为新增分析文档，未改动项目任何现有文件。*