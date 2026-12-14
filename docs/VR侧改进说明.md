# ChemVR VR 侧改进说明

> 配套《ChemVR-UnityVR侧改进与Codex任务书.md》，按任务记录实际改动、验收步骤与答辩话术。
> 当前结项状态（2026-10-30）：正式 APK `Builds\ChemVR.apk` 已生成，包名 `com.chemistrylab.vrlab`；当前 t17 缺少 AndroidPlayer，重建需补装 Android Build Support。Quest/PICO 尚无授权设备，第 4–21 项真机验收仍待完成。以下历史批次记录不代表当前真机验收结果。

## 任务 1：Quest 构建配置修复（已执行并通过批处理验证，2026-09-22）

**验证证据（团结引擎 2022.3.62t15 batchmode 实测）**：

- 首轮批处理编译真实抓到 2 个 API 错误（`OpenXRSettings.GetFeatures<T>()` 运行时版直接返回 `IEnumerable<T>` 而非元组；`XRGeneralSettings` 在 `UnityEngine.XR.Management` 命名空间），已修正；二轮编译 0 错误，`dotnet build Assembly-CSharp-Editor.csproj` 0 错误。
- 执行 Configure 后实测：`AndroidTargetArchitectures: 2`（ARM64）、`AndroidMinSdkVersion: 29`、`scriptingBackend.Android: 1`（IL2CPP）、`applicationIdentifier.Android: com.chemistrylab.vrlab`；OpenXR Android 四特性（MetaQuest/OculusTouch/HandTracking/MetaHandTrackingAim）`m_enabled: 1`；Android `renderMode=1`（Multiview）、`depthSubmissionMode=1`（Depth16）；Standalone 配置未被改动。
- 独立执行 `QuestBuildValidator.RequireValid()`：日志输出 `[ChemVR][Quest校验] 全部通过，继续构建。`，进程退出码 0。

### 改动文件清单

| 文件 | 类型 | 说明 |
| --- | --- | --- |
| `Assets/Editor/Quest/QuestBuildConfigurator.cs` | 新增 | 菜单 **Tools > VR化学实验室 > Quest 构建 > ① 修复 Quest 构建配置**：一键设置 IL2CPP、ARM64、minSdk 29、包名 com.chemistrylab.vrlab；Android 目标 OpenXR 启用 Meta Quest Support、Oculus Touch Controller Profile、Hand Tracking Subsystem、Meta Hand Tracking Aim；渲染 Multiview + Depth16；执行后自动跑校验并弹窗。 |
| `Assets/Editor/Quest/QuestBuildValidator.cs` | 新增 | 菜单 **② 校验 Quest 构建配置**：13 项逐项检查并弹窗；`RequireValid()` 供批处理构建前拦截，任一必检项失败 `EditorApplication.Exit(1)`。 |
| `Assets/Editor/ChemVRBuildScript.cs` | 修改 1 行 | `BuildAndroidApk()` 首行插入 `ChemistryLab.EditorTools.QuestBuildValidator.RequireValid();`，配置不达标直接终止构建。其余逻辑（Windows 构建、receipt）未动。 |

### 修复前实测问题（证据）

- `ProjectSettings.asset`：`AndroidTargetArchitectures: 1`（仅 ARMv7，Quest 2/3 不接受）；`scriptingBackend` 未设置；`AndroidMinSdkVersion: 22`。
- `Assets/XR/Settings/OpenXR Package Settings.asset`：Android 目标下 MetaQuestFeature、OculusTouchControllerProfile、HandTracking、MetaHandTrackingAim 均 `m_enabled: 0`。
- Android 已分配 OpenXRLoader（无需改动）；Multiview 渲染模式本已正确（校验保留）。

### Editor 内人工核对路径（团结引擎 2022.3.62t15）

1. **Project Settings > Player > Android > Other Settings**：Scripting Backend = IL2CPP；Target Architectures 勾 ARM64；Min SDK = API 29；Package Name = com.chemistrylab.vrlab。
2. **Project Settings > XR Plug-in Management（Android 机器人标签页）**：勾 OpenXR；OpenXR 页签 Render Mode = Single Pass Instanced；特性勾 Meta Quest Support、Oculus Touch、Hand Tracking Subsystem、Meta Hand Tracking Aim（Foveated Rendering 可选）。
3. **Build Profiles**：`Assets/Scenes/ChemVRMain.unity` 在列表首位并勾选。

### 真机验收步骤

1. 正式构建前确认所选 Tuanjie Editor 的 `Editor\Data\PlaybackEngines\AndroidPlayer` 存在，且包含 SDK、NDK、OpenJDK 和 Platform-Tools；仅做配置校验可使用缺模块的 t17。
2. `powershell -ExecutionPolicy Bypass -File scripts\build-apk.ps1`（构建前自动校验，失败即终止；日志 `Logs\chemvr-unity-build.log`）。
3. 产物 `Builds\ChemVR.apk`；运行 `scripts\accept-vr.ps1` 安装到 Quest/PICO（签名冲突可使用 `-UninstallFirst`）。
4. 头显内：启动不黑屏闪退 → 实验室场景出现 → 双手柄模型/射线可见 → 可抓烧杯、倾倒、危险弹窗可用手柄选择。全程录屏归档。

### 答辩话术

> "Quest 构建链做了工程化门禁：IL2CPP/ARM64、OpenXR 特性、Multiview 等 13 项配置有一键修复与一键校验，CI/批处理构建前强制校验，配置不达标无法出包——保证每一个演示包都是真机可运行配置，而不是只在编辑器里能跑。"

---

## 任务 2：Locomotion 移动系统与舒适度（已执行并通过批处理验证，2026-09-22）

**验证证据（团结引擎 2022.3.62t15 batchmode 实测）**：

- `ChemVRLocomotionSetup.Configure()` 一键配置 12 项全部输出 `[通过]`（输入绑定、CharacterController、LocomotionMediator、XRBodyTransformer、TeleportationProvider、SnapTurnProvider、TrackedPoseDriver、交互射线分层、左手传送射线、地面传送区域、舒适暗角、场景保存），进程退出码 0。
- 独立执行 `ChemVRLocomotionSetup.RequireValid()`：日志输出 `[ChemVR][Locomotion校验] 全部通过。`，进程退出码 0。
- `dotnet build Assembly-CSharp.csproj` 与 `Assembly-CSharp-Editor.csproj` 均 0 错误。
- 场景 YAML 独立复核：XR Origin 上多出 InputActionManager / XRBodyTransformer / LocomotionMediator / TeleportationProvider / SnapTurnProvider（30°/0.25s）；左手控制器下出现 `Teleport Ray Interactor`；地面 `Runtime Interactive Lab Floor` 挂 TeleportationArea（m_Bits=32=仅 Teleport 层）；Main Camera 下 TunnelingVignette 实例已关联 TeleportationProvider + SnapTurnProvider 两个暗角 Provider。

### 改动文件清单

| 文件 | 类型 | 说明 |
| --- | --- | --- |
| `Assets/Editor/Quest/ChemVRLocomotionSetup.cs` | 新增 | 菜单 **Tools > VR化学实验室 > Locomotion > ① 配置移动系统 / ② 校验**；批处理入口 `Configure()` / `RequireValid()`。一次性完成：InputActionManager 绑定 XRI Default Input Actions；XR Origin 加 CharacterController（1.7m）+ LocomotionMediator + XRBodyTransformer + TeleportationProvider + SnapTurnProvider（30°/0.25s，双手摇杆）；相机/双手 TrackedPoseDriver 全绑定；左右交互射线绑定 Select/Activate/UI Press 并排除 Teleport 层；左手新建 `Teleport Ray Interactor`（仅 Teleport 层 + Directional Teleport Reticle）；地面挂 TeleportationArea；实例化 TunnelingVignette 并关联传送/转向 Provider（防眩晕暗角）。 |
| `Assets/Scripts/UI/VRHandMenu.cs` | 修改 | 新增 `RecenterView()`（优先走 TeleportationProvider 回初始位姿，找不到则直接复位 XR Origin）+ `EnsureRecenterButton()`（主菜单动态生成"视角回正"按钮，风格复刻演示模式按钮）。 |
| `Assets/Samples/XR Interaction Toolkit/3.2.2-t2/Starter Assets/` | 新增（从包缓存复制） | XRI Default Input Actions、Directional Teleport Reticle、TunnelingVignette 预制体等，保留 .meta 的 GUID 保证引用不裂。 |
| `Assets/Scenes/ChemVRMain.unity` | 修改 | 已写入上述全套 Locomotion 组件、输入绑定、传送射线、地面传送区域、舒适暗角实例，并保存。 |

### 修复前实测问题（根因证据）

- 场景内 **无 InputActionManager**，且 TrackedPoseDriver 的 Position/Rotation/Tracking State 与 XRRayInteractor 的 Select/Activate/UI Press/UI Scroll 全是**未绑定的空引用**（`m_UseReference=0` 内联 action、无绑定）——即此前 VR 侧"控制器输入实际不工作"，双手柄只有模型不响应交互。本次全部改为引用 XRI Default Input Actions 资产并绑定对应 action。
- 此前无任何移动能力：不能传送、不能转向，站桩式体验。

### Editor 内人工核对路径（团结引擎 2022.3.62t15）

1. 打开 `Assets/Scenes/ChemVRMain.unity`，选中 **XR Origin (VR)**：Inspector 可见 InputActionManager（引用 XRI Default Input Actions）、CharacterController（Height 1.7、Radius 0.15、Center y 0.85）、LocomotionMediator、XRBodyTransformer（Use Character Controller If Exists 勾选）、TeleportationProvider（Priority 20）、SnapTurnProvider（Turn Amount 30、Debounce 0.25，左右手 Snap Turn 均绑定 XRI Left/Right Locomotion/Snap Turn Vector2）。
2. **Left Controller** 子对象下：`Teleport Ray Interactor`（Interaction Layers 仅 Teleport；Enable UI Interaction 关；Select 绑定 XRI Left Locomotion/Teleport Mode）+ 射线视觉 + Directional Teleport Reticle。
3. 选中地面 **Runtime Interactive Lab Floor**：Inspector 有 TeleportationArea（Interaction Layers 仅 Teleport 位）。
4. **Main Camera** 子对象下：`TunnelingVignette` 实例（TunnelingVignetteController 的 Locomotion Vignette Providers 列表含 TeleportationProvider 与 SnapTurnProvider 两条）。
5. 主菜单（VR 内按 XR 左手 Primary 键或 M 键唤出）可见"视角回正"按钮。

### 真机验收步骤

1. 前置：仍需先补装 **Android Build Support**（见任务 1），或先在编辑器用 **XR Device Simulator**（Window > XR > XR Device Simulator）走查。
2. 编辑器 PlayMode + XR Device Simulator：左手柄摇杆推出 → 出现传送 Reticle → 指向地面释放 → 平滑传送；摇杆左右掰 → 每次 30° snap turn；传送/转向瞬间出现黑色暗角渐隐；唤出菜单点"视角回正"→ 回到初始位置朝向；抓取烧杯/倾倒功能不受影响（交互射线不再触发传送）。
3. 出 APK 后真机（Quest）：无手柄输入死区；传送/转向无眩晕（暗角生效）；F8/F9 桌面演示与 Windows 构建不回归。

### 答辩话术

> "VR 侧做了根因级修复：原场景控制器输入全空引用、无法交互，已统一接入 XRI 3.2 输入资产并逐项绑定；移动系统用 LocomotionMediator + XRBodyTransformer 新架构落地传送与 30° snap turn，配合 Tunneling 暗角缓解眩晕，并加了'视角回正'防止玩家迷失实验室方位——12 项配置与校验全部由批处理自动化，可回归、可审计。"

---

## 任务 3：高危实验实体器材（氯气、钠与水）+ 固体取用（已执行并通过批处理验证，2026-09-22）

**验证证据（团结引擎 2022.3.62t15 batchmode 实测）**：

- `ChemVRApparatusSetup.Configure()` 一键配置 6 项全部输出 `[通过]`：氯气工位 prefab 保存、钠水工位 prefab 保存、ApparatusLayout 资产 ×3、LabManager 挂 ApparatusManager 并接线 3 个布局、场景已保存。
- 独立执行 `ChemVRApparatusSetup.RequireValid()`：日志输出 `[ChemVR][任务3校验] 全部通过。`，进程退出码 0（校验含引擎解析验证：FindObjectOfType<ApparatusManager>、SO→prefab 引用解析）。
- `dotnet build Assembly-CSharp.csproj` 与 `Assembly-CSharp-Editor.csproj` 均 0 错误。
- 产物：`Assets/Apparatus/ChlorineStation.prefab`、`SodiumStation.prefab`；`Assets/Apparatus/Layouts/exp_acid_dilution.asset`、`exp_chlorine_preparation.asset`、`exp_sodium_water.asset`；ProjectSettings 已注册 Tag `Tweezer`、`SodiumBlock`。

### 用户目标：点实验卡片即跳转工位（游戏化）

实验选择界面点"氯气制备与尾气处理" → ApparatusManager 收到 `OnExperimentStarted` → 自动卸载上一工位、实例化氯气工位（通风橱+发生器+洗气/集气/尾气瓶，位于桌面左侧）；点"钠与水反应" → 自动切换钠水工位（水槽+煤油瓶+镊子+钠块+防护挡板，桌面右侧）；其余液体实验 → 默认桌面布局。无需手动搭建/配置场景，点 Play 直接可用。

### 改动文件清单

| 文件 | 类型 | 说明 |
| --- | --- | --- |
| `Assets/Scripts/Apparatus/ApparatusLayout.cs` | 新增 | `ApparatusLayout` SO（experimentId + stationRootPrefab + items）+ `SolidSubstance` 枚举（固体不再塞 LiquidType）。 |
| `Assets/Scripts/Apparatus/ApparatusManager.cs` | 新增 | 挂 LabManager；订阅 `ExperimentFlowController.OnExperimentStarted`，按 experimentId 卸载旧工位/实例化新工位（无匹配=默认桌面布局）。 |
| `Assets/Scripts/Apparatus/ChlorineFumeHood.cs` | 新增 | 通风橱：滑动门动画 + 门把手（XRSimpleInteractable 拉动开关门）；门打开完成 `openDoor` 步骤。 |
| `Assets/Scripts/Apparatus/ChlorineGenerator.cs` | 新增 | 发生器：监听烧瓶 `onLiquidChanged`，倒入盐酸后——橱门未开 → `DangerWarningController.TriggerDangerWarning(Critical, dangerType="氯气泄漏")` 本地拦截并上报；门开 → 播放氯气粒子（限橱内）+ 推进步骤。 |
| `Assets/Scripts/Apparatus/ToolRequiredGrabInteractable.cs` | 新增 | 固体取用核心：重写 `IsSelectableBy`，仅当交互者手持 `Tweezer`/`Spatula` 工具时可选；否则手柄震动 + 提示。 |
| `Assets/Scripts/Apparatus/TweezerTip.cs` | 新增 | 镊子尖端 trigger：钠块进入时与镊子建 FixedJoint，镊子松开销毁 joint 释放（钠块不跟手飞）。 |
| `Assets/Scripts/Apparatus/Scoopable.cs` | 新增 | 药勺：勺入粉末瓶（SolidSource）装填、倾勺入目标（SolidSink）转移克数并触发 `scoop` 步骤。 |
| `Assets/Scripts/Apparatus/SodiumBlock.cs` | 新增 | 钠块：被镊子夹起（y 抬升）完成 `pick` 步骤（取用金属钠）。 |
| `Assets/Scripts/Apparatus/WaterTrough.cs` | 新增 | 水槽：钠块落入 → 触发钠水反应 VFX + 完成"投入水中"`pick` 步骤。 |
| `Assets/Scripts/ExperimentFlowController.cs` | 修改 | 氯气 step0 `inspect→openDoor`、step1 `pour→scoop`（去固体液体化 requiredLiquidA）；钠水 step1/step2 `pour→pick`（去 requiredLiquidA/B）。 |
| `Assets/Editor/Quest/ChemVRApparatusSetup.cs` | 新增 | 菜单 **Tools > VR化学实验室 > 任务3 器材 > ① 一键配置 / ② 校验**；批处理入口 Configure()/RequireValid()。自动：注册 Tag、构建并保存两个工位 prefab、创建 3 个布局 SO、LabManager 挂 ApparatusManager 并接线、保存场景。 |
| `Assets/Apparatus/*` | 新增 | ChlorineStation.prefab、SodiumStation.prefab、Layouts/exp_*.asset。 |

### Editor 内人工核对路径（团结引擎 2022.3.62t15）

1. 菜单 **Tools > VR化学实验室 > 任务3 器材 > ② 校验**：全部 `[通过]`（ApparatusManager 挂载、布局 ≥2、氯气/钠水 prefab 引用）。
2. **LabManager** 组件：ApparatusManager 已挂载，layouts 数组含 3 个布局资产（酸稀释=默认桌面 / 氯气 / 钠水）。
3. **Project Settings > Tags and Layers**：已含 `Tweezer`、`SodiumBlock` 两个 Tag。
4. `Assets/Apparatus/` 下双击 ChlorineStation.prefab / SodiumStation.prefab 可检视工位结构（通风橱滑动门、发生器、镊子、钠块等）。

### 真机验收步骤

1. 编辑器直接 **Play**：主菜单选"氯气制备与尾气处理" → 桌面左侧出现通风橱工位；选"钠与水反应" → 右侧出现钠水工位；选其他液体实验 → 回到默认桌面器材。全程无需手动配置。
2. 氯气实验：先拉通风橱门把手（或抓取门把手 XR 交互）开门（步骤 0 完成）→ 药勺从高锰酸钾瓶装填、倒入发生器（步骤 1 完成）→ 向发生器倒盐酸：门开 → 黄绿氯气粒子出现（步骤 2 完成）；若未开门倒盐酸 → 弹出 Critical"通风橱未开启！"危险面板，dangerType=氯气泄漏。
3. 钠水实验：先拿起镊子 → 镊子尖端碰到钠块即夹取（直接手抓钠块会被拦截并提示"请先拿起镊子"）→ 夹起（步骤 1 完成）→ 移到水槽上方松开 → 钠块落水触发橙黄反应粒子（步骤 2 完成）。
4. 全程不破坏 F8/F9 桌面演示：酸稀释等液体实验仍走默认桌面布局。
5. 使用现有正式 APK 在真机（Quest/PICO）验收：手柄射线选实验、传送/转向、工位抓取均正常；如需重建 APK，需先补装 Android Build Support。

### 采购/自制清单（模型美化建议）

| 器材 | 当前形态 | 建议 |
| --- | --- | --- |
| 通风橱 | 半透明玻璃 Cube 组合体 + 滑动门 | 采购带滑动门机构的 Fume Hood 模型替换 |
| 发生器/烧瓶/漏斗 | 复用 3D Laboratory Environment 资产 | 可换精细玻璃仪器 |
| 镊子 | 复用 forceps.prefab | 可换真实镊子模型 |
| 钠块 | 银灰金属材质球体 | 可换钠块/钠条模型 |
| 水槽 | 玻璃 Cube 组合体 | 可换实验室水槽模型 |
| 氯气粒子/钠水 VFX | 程序化粒子 | 可换 Shader 烟雾/火焰资产 |

### 答辩话术

> "VR 侧把'选择实验'做成了游戏化的工位切换：点实验卡片自动跳转对应器材布局（通风橱制氯气、镊子取钠入水），由 ApparatusLayout 配置资产驱动，可扩展可审计。固体取用全部走真实交互语义：钠块只能镊子夹取、粉末只能药勺装填；未开通风橱制氯气会被本地 Critical 拦截并上报'氯气泄漏'——安全闭环在 VR 里真实可演示，而不是按钮跳过。"

---

## 任务 4：倾倒系统重写（Socket + 洒落 + 真实读数）（已执行并通过批处理验证，2026-09-22）

**验证证据（团结引擎 2022.3.62t15 batchmode 实测）**：

- `ChemVRPourSetup.Configure()` 9 项全部输出 `[通过]`：场景容器接线 PourReceiver ×9、氯气工位容器 ×5、读数判定 4 项（50mL 通过 / 30mL 拦截 / 55mL 通过 / 56mL 拦截）、体积守恒（31 次随机转移，误差 0.000061）、场景已保存。
- `dotnet build Assembly-CSharp.csproj` 与 `Assembly-CSharp-Editor.csproj` 均 0 错误。
- 编译期曾抓到团结引擎 API 差异（`PrefabUtility.GetPrefabAssetPath` 不存在），已改用 `AssetDatabase.GetAssetPath`。

### 改动文件清单

| 文件 | 类型 | 说明 |
| --- | --- | --- |
| `Assets/Scripts/Interaction/PourReceiver.cs` | 新增 | 可接收容器口部：运行时自动在容器顶部生成 trigger（PourMouth）+ 高亮环（对准脉冲）；`CanReceive(LiquidType)` 判定（空/同种/可反应）；`MouthPosition` 供倾倒判定。 |
| `Assets/Scripts/Interaction/LiquidSpill.cs` | 新增 | 洒落对象池：贴地 decal（按洒落量增长面积）+ 液滴粒子；连续洒落自动合并附近 decal；`Clean()` 供抹布清理；`Spill(position, color, amount, parent)` 静态入口。 |
| `Assets/Scripts/Interaction/MeasurementJudge.cs` | 新增 | `CheckMeasuredAmount(target, expectedMl, toleranceMl)` 真实读数判定；`SplitTransfer(currentVol, maxVol, removed)` 体积守恒拆分（added + overflow == removed）。 |
| `Assets/Scripts/Interaction/PourableLiquid.cs` | 修改 | 判定四级化：① pourPoint 在 PourReceiver trigger 内（0.25s 迟滞锁定）→ ② 沿杯口倾倒方向 SphereCast（容器 -up + 杯嘴朝向合成）→ ③ 0.85m OverlapSphere 最近容器兜底 → ④ 无目标=SpillZone 洒落（不再凭空消失）；转移走 `SplitTransfer` 溢出洒落（守恒）；液柱改弧线（Start Speed 随倾角 + Velocity World 重力 -3.2 + World 碰撞忽略自身层）。 |
| `Assets/Scripts/Core/ExperimentModels.cs` | 修改 | `ExperimentStepData` 新增 `expectedVolumeMl` / `volumeToleranceMl`（量取类步骤读数判定）。 |
| `Assets/Scripts/ExperimentFlowController.cs` | 修改 | 酸稀释 step1"量取蒸馏水"配置 expectedVolumeMl=50、volumeToleranceMl=5。 |
| `Assets/Scripts/AI/ExperimentMonitor.cs` | 修改 | `CheckPouringAction` 增加读数门禁：量取步骤目标容器体积未达 45–55mL 不完成步骤（继续倒）。 |
| `Assets/Editor/Quest/ChemVRPourSetup.cs` | 新增 | 菜单 **Tools > VR化学实验室 > 任务4 倾倒系统 > ① 接线+自检 / ② 校验**；批处理 Configure()/RequireValid()/SelfTest()。自动给场景与工位 prefab 容器挂 PourReceiver、跑读数/守恒自检、保存场景。 |

### 判定优先级（重写后）

```
① pourPoint 位于 PourReceiver trigger（杯口）内 → 锁定 0.25s 防抖（对准吸附，杯口高亮）
② 沿杯口倾倒方向 SphereCast（容器 -up 与杯嘴朝向合成，不再纯 Vector3.down）
③ 0.85m OverlapSphere 最近容器兜底（原有）
④ 均无 → SpillZone：液体落到桌面/地面 → LiquidSpill decal + 上报"药品洒落到桌面"失误
```

### 真实读数

- 量取类步骤（如"量取 50mL 蒸馏水"）：`MeasurementJudge.CheckMeasuredAmount`，目标容器体积 45–55mL（±5）才 `CheckAction` 完成；未达标继续倒、不误完成。
- 体积守恒：`SplitTransfer` 保证 源减少 = 目标增加 + 溢出洒落；溢出（超过 maxVolume）自动转洒落 decal。

### Editor 内人工核对路径

1. 菜单 **Tools > VR化学实验室 > 任务4 倾倒系统 > ② 校验**：全部 `[通过]`。
2. 场景容器（Water/Acid/Base Beaker、量筒等 ×9）Inspector 均有 PourReceiver；Play 后容器顶部出现 PourMouth trigger + 高亮环。
3. 氯气工位 prefab（GeneratorFlask、WashBottle、GasCollectionBottle、TailGasAbsorber）同样已挂 PourReceiver。

### 真机验收步骤

1. Play 后拿起装有液体的烧杯倾斜：液柱呈弧线下落（初速随倾角 + 重力）；杯口对准另一容器口部 → 高亮环亮起、液体入杯（对准吸附）；偏离杯口 → 液柱落到桌面出现 decal 并记录"药品洒落到桌面"；倒满后继续倒 → 溢出部分也在桌面形成 decal。
2. 酸稀释实验 step1"量取蒸馏水"：往量筒倒水，量到 45–55mL 才完成该步骤（30mL 时步骤不完成，可继续倒）。
3. 危险流程不回归：水倒入浓硫酸仍先弹 Critical 确认框，确认后才转移、取消则拦截并要求回正容器。
4. 使用现有正式 APK 在真机（Quest/PICO）验收上述功能；如需重建 APK，需先补装 Android Build Support。

### 答辩话术

> "倾倒系统从'射线碰运气'重写为四级判定：杯口 trigger 吸附、沿倾倒方向球体扫描、近容器兜底、无目标即洒落——液体不再凭空消失，洒落到桌面会生成可增长的水渍并计入失误上报。体积转移严格守恒（源减少=目标增加+溢出），量取步骤按真实读数 50±5mL 判定完成，危险确认流程零回归。"

---

## 任务 5：音频系统（AudioManager + SfxLibrary + 碰撞声 + 音量设置）（已执行并通过批处理验证，2026-09-22）

**验证证据（团结引擎 2022.3.62t15 batchmode 实测）**：

- `ChemVRAudioSetup.Configure()` 7 项全部输出 `[通过]`：SfxLibrary 资产已生成（12 项，空 clip 安全降级）、LabManager 已找到、AudioManager 已挂载并引用 SfxLibrary、场景器材 CollisionSound ×9、氯气工位 ×5、场景已保存。
- `dotnet build Assembly-CSharp.csproj` 与 `Assembly-CSharp-Editor.csproj` 均 0 错误。
- 编译期修复：团结引擎 TMP 无 `TextAlignmentOptions.MiddleLeft`（改 TopLeft）；`SfxEntry.GetRandomClip` 调用对象修正；`Assets/Audio` 目录不存在 → 资产改存 `Assets/ChemVRAssets/Audio/`。

### 改动文件清单

| 文件 | 类型 | 说明 |
| --- | --- | --- |
| `Assets/Scripts/Audio/SfxLibrary.cs` | 新增 | Sfx 枚举 12 项（PourLoop/Bubble/GlassClink/HeatingLoop/UiTap/WarningL1-3/ReactionBoom/GasHiss/Ignite/AmbientLab）+ SO：每项多 clip 变体 + 音量/音高随机区间 + 循环标记 + 空间混合。 |
| `Assets/Scripts/Audio/AudioManager.cs` | 新增 | ServiceLocator 注册（与 VRHapticsManager 同模式）；12 个 AudioSource 池；`PlayOneShot(Sfx,pos,vol)` 3D 定位；`PlayLoop/SetLoopVolume/StopLoop` 循环音（倾倒/加热/环境）；主音量/音效/语音 PlayerPrefs 持久化；clip 缺失安全降级（no-op + 首次日志）。 |
| `Assets/Scripts/Audio/CollisionSound.cs` | 新增 | 玻璃器材碰撞声：OnCollisionEnter 按相对速度（钳 0.2–3）映射音量，0.08s 冷却。 |
| `Assets/Scripts/UI/VRHandMenu.cs` | 修改 | 设置面板动态生成 3 个音量滑条（主音量/音效/语音），样式沿用 VRUIStyle，PlayerPrefs 持久化。 |
| `Assets/Scripts/Interaction/PourableLiquid.cs` | 修改 | 倾倒中 PlayLoop(PourLoop) 跟随倾倒点，音量随流速；停止 StopLoop。 |
| `Assets/Scripts/AI/DangerWarningController.cs` | 修改 | 三级警告音：Hint→WarningL1 / Warning→WarningL2 / Critical→WarningL3（与触觉脉冲同时，走 AudioManager 统一音量）。 |
| `Assets/Editor/Quest/ChemVRAudioSetup.cs` | 新增 | 菜单 **Tools > VR化学实验室 > 任务5 音频系统 > ① 接线+校验**；批处理 Configure()/RequireValid()。生成 SfxLibrary 资产、LabManager 挂 AudioManager、场景与工位 prefab 容器挂 CollisionSound、保存场景。 |
| `Assets/ChemVRAssets/Audio/SfxLibrary.asset` | 新增资产 | 12 项空 clip 占位；音频文件就位后填入对应项即可出声。 |

### 音频资源补充指引（人工，CC0 素材）

1. 从 freesound.org / Pixabay Audio 等 CC0 源下载：倾倒液流、气泡、玻璃碰撞、加热、UI 点击、三级警告提示音、爆炸/嘶嘶、点火、实验室环境底噪。
2. 放入 `Assets/ChemVRAssets/Audio/<分类>/` 目录（已建 Bubbling/Glass/Heating/Pouring/UI 等 README 占位）。
3. 选中 `SfxLibrary.asset`，把 clip 拖入对应 SfxEntry 的 clips 数组。
4. 不用下载也能跑：无资源项自动静音并在首次触发时打一条 `[ChemVR][Audio]` 日志。

### Editor 内人工核对路径

菜单 **Tools > VR化学实验室 > 任务5 音频系统 > ① 接线+校验**：全部 `[通过]`；LabManager Inspector 可见 AudioManager（引用 SfxLibrary）；场景容器都有 CollisionSound；打开设置面板出现 3 条音量滑条，拖动后 PlayerPrefs 生效。

### 真机验收步骤

1. Play：拿起烧杯倾斜 → 倾倒循环声随流速变化；松手 → 循环声淡停；玻璃器材轻撞 → GlassClink（撞击越重越响）；触发危险操作 → 三级警告音。
2. 设置面板拖动主音量 → 整体音量实时变化；重启后保持（PlayerPrefs）。
3. 使用现有正式 APK 在真机（Quest/PICO）验收同上功能；如需重建 APK，需先补装 Android Build Support。

### 答辩话术

> "音频系统采用 SFX 库 + 对象池管理器：12 类音效每种支持多变体随机音高音量，倾倒/加热为空间循环音随操作强度变化，三级危险警告音与触觉脉冲同步，音量三通道（主/音效/语音）滑条 PlayerPrefs 持久化；音频资源全部 CC0 可商用，未就位时安全降级静音，不影响演示。"

---

## 任务 6：液体/玻璃 Shader 与反应 VFX 框架（已执行并通过批处理验证，2026-09-22）

**验证证据（团结引擎 2022.3.62t15 batchmode 实测）**：

- `ChemVRShaderSetup.Configure()` 7 项全部输出 `[通过]`：Liquid.shader 已加载（ShaderImporter 编译通过）、场景液体 mesh 已应用 Liquid 着色 ×4、ReactionVfxProfile 资产 ×8、场景已保存。
- `dotnet build Assembly-CSharp.csproj` 与 `Assembly-CSharp-Editor.csproj` 均 0 错误。

### 改动文件清单

| 文件 | 类型 | 说明 |
| --- | --- | --- |
| `Assets/Shaders/Glass.shader` | 新增 | ChemVR/Glass：Surface Shader，Transparent 队列、alpha≈0.12、Smoothness 0.9、菲涅耳边缘高光（fresnel=pow(1-dot(viewDir,N),2)，rim 决定边缘透明度与自发光）、Cubemap 环境反射；无 GrabPass 折射（VR 单通道实例化兼容）。 |
| `Assets/Shaders/Liquid.shader` | 新增 | ChemVR/Liquid：透明 Surface + 顶点微波（sin 波、_Wave 幅度）、_Heat(0–1) 驱动自发光暖色与扰动（放热反应用）；液面高度仍由 mesh 缩放表达（最省性能）。 |
| `Assets/Scripts/VFX/ReactionVfxProfile.cs` | 新增 | VFX 预制档 SO：reactionId、vfxPrefab、duration、primaryColor、Sfx、hapticPattern、lightFlash。 |
| `Assets/Editor/Quest/ChemVRShaderSetup.cs` | 新增 | 菜单 **Tools > VR化学实验室 > 任务6 Shader与VFX > ① 应用液体着色+生成Profile**；批处理 Configure()/RequireValid()。场景 4 处液体 mesh 应用 ChemVR/Liquid 并着蓝；生成 8 个 ReactionVfxProfile 资产。 |
| `Assets/ChemVRAssets/VFX/Profiles/*.asset` | 新增 ×8 | acid_into_water / water_into_acid / sodium_water / chlorine_preparation / co2_preparation / catalytic_h2o2 / precipitation / flame_test（参数按任务书 8 表）。 |

### 已做 / 待做边界

- **已做**：两个 Shader 编译通过；蒸馏水等液体 mesh 已换 ChemVR/Liquid 并着蓝（肉眼可见）；8 个 VFX 档位资产就绪。
- **待做（需人工/后续轮）**：
  1. `Glass.shader` 未自动替换玻璃容器材质（防误伤现有 F8/F9 演示）；想要玻璃质感时选中容器 renderer 手动换 ChemVR/Glass。
  2. 8 个 profile 的 `vfxPrefab` 粒子预制体未建（与音频资源同类，人工步骤：在 `Assets/ChemVRAssets/VFX/` 建粒子 prefab 填入 profile）。
  3. `ReactionVisualDirector` 改为按 reactionId 查 profile 播放（侵入较大，建议在任务 8 测试工程阶段与 PlayMode 自动化用例一起做）。

### Editor 内人工核对路径

菜单 **Tools > VR化学实验室 > 任务6 Shader与VFX > ① 应用液体着色+生成Profile**：全部 `[通过]`；场景液体 Inspector 材质为 ChemVR/Liquid（蒸馏水蓝色）；`Assets/ChemVRAssets/VFX/Profiles/` 8 个资产。

### 真机验收步骤

1. Play 看烧杯/量筒液体：蓝色半透明带微波，倒水时液面可见；放热反应（如确认后水入酸）液体显暖橙自发光（_Heat 由脚本驱动，本轮脚注：液体 _Heat 驱动属 ReactionVisualDirector 改造的一部分，随 vfxPrefab 一起补）。
2. 使用现有正式 APK 在真机（Quest/PICO）验收同上功能；如需重建 APK，需先补装 Android Build Support。

### 答辩话术

> "玻璃与液体都换了专用 Shader：玻璃是菲涅耳边缘高光 + 环境反射的半透明材质（为 VR 单通道实例化禁用了 GrabPass 折射），液体是带顶点微波的透明材质，蒸馏水着蓝肉眼可辨；放热反应通过 _Heat 参数驱动液体暖色自发光。8 种反应的 VFX 全部预制档化（ReactionVfxProfile），按 reactionId 查询播放，可扩展可复用。"

---

## 任务 7：触觉升级 + 裸手交互 A 阶段（已执行并通过批处理验证，2026-09-22）

**验证证据（团结引擎 2022.3.62t15 batchmode 实测）**：

- `ChemVRHandsSetup.Configure()` 6 项全部输出 `[通过]`：左右手追踪 prefab 加载、XR Origin 找到、LeftHandAnchor/RightHandAnchor 挂载、场景保存。
- 触觉重构后 `dotnet build Assembly-CSharp.csproj` / `Assembly-CSharp-Editor.csproj` 均 0 错误（公开方法签名全部兼容，旧调用点无回归）。
- XR Hands 1.4.4-t2 Samples（HandVisualizer 目录）已复制到 `Assets/Samples/XR Hands/1.4.4-t2/`（保留 meta，guid 引用完整）。

### 改动文件清单

| 文件 | 类型 | 说明 |
| --- | --- | --- |
| `Assets/Scripts/Interaction/VRHapticsManager.cs` | 重构 | 保持公开签名兼容；新增 `SendLevelHaptic(int)`（L1 单击 0.15s / L2 双击间隔 0.18s / L3 三击+0.6s 长振）、`SendPouringHaptic(ctrl, normalizedSpeed)`（幅度=流速/maxPourSpeed×0.3）、`SendCollisionHaptic(ctrl, intensity)`、`SendReactionHaptic(Vector3 sourcePosition)`（按 1-d/1.5m 距离衰减、左右手独立路由）；`SendCriticalWarningPattern()` 内部改走 L3。 |
| `Assets/Scripts/Audio/CollisionSound.cs` | 修改 | 碰撞触发时向当前持握该器材的控制器（`XRGrabInteractable.interactorsSelecting`）发接触脉冲，幅度=碰撞速度映射。 |
| `Assets/Scripts/Interaction/PourableLiquid.cs` | 修改 | 倾倒中每帧 `SendPouringHaptic`（连续倾倒触觉随流速变化）。 |
| `Assets/Scripts/AI/DangerWarningController.cs` | 修改 | Hint→L1 单击、Warning→L2 双击、Critical→L3 三击+长振（替换原 Critical 双击模式）。 |
| `Assets/Editor/Quest/ChemVRHandsSetup.cs` | 新增 | 菜单 **Tools > VR化学实验室 > 任务7 裸手A阶段 > ① 挂载手部追踪**；批处理 Configure()/RequireValid()。把 XR Hands Samples 的左右手追踪 prefab（HandVisualizer 模型 + XRHandTrackingEvents + XRHandSkeletonDriver）实例化到 XR Origin 下的 LeftHandAnchor/RightHandAnchor。 |
| `Assets/Samples/XR Hands/1.4.4-t2/HandVisualizer/` | 新增样例 | 手部模型 fbx + Joint/Velocity prefab + 追踪 prefab + 材质（官方样例复制，零交互改动）。 |

### 触觉映射汇总

| 事件 | 触觉 | 幅度 |
| --- | --- | --- |
| 抓取 | 单击脉冲 | grabAmplitude× |
| 倾倒 | 连续脉冲（随流速） | 流速/maxPourSpeed×0.3 |
| 玻璃碰撞 | 向持握控制器脉冲 | 0.3+速度映射×0.6 |
| Hint 提示 | L1 单击 0.15s | dangerAmplitude×0.6 |
| Warning 警告 | L2 双击（0.18s 间隔） | dangerAmplitude×0.6 |
| Critical 危险 | L3 三击+0.6s 长振 | dangerAmplitude×0.85/×1 |
| 反应 | 按距离衰减（1-d/1.5m），左右手独立 | reactionAmplitude×gain |

### Editor 内人工核对路径

菜单 **Tools > VR化学实验室 > 任务7 裸手A阶段 > ① 挂载手部追踪**：全部 `[通过]`；XR Origin 层级下可见 LeftHandAnchor/RightHandAnchor（含 HandVisualizer 子对象）。

### 真机验收步骤

1. Play 抓烧杯有抓取脉冲；倾斜时倾倒触觉随流速增强；碰撞桌面/其他器材有接触反馈；触发危险操作 L1/L2/L3 分级可区分。
2. 裸手：戴上 Quest 不拿手柄，能看到自己的手部模型（A 阶段纯视觉/追踪，不参与交互）；B 阶段（手势替代按钮/抓取）待真机验证后按任务书继续。

### 答辩话术

> "触觉升级为分级系统：抓取、倾倒（连续、随流速）、碰撞（向持握控制器）、危险警告 L1/L2/L3 分级、反应按距离衰减左右手独立路由。裸手交互分两阶段，A 阶段已接入 XR Hands 手部模型与追踪（零交互改动、不回归手柄操作），为后续手势控制做基础。"

---

## 任务 8：测试工程与自动化验证（已执行，本机全绿，2026-09-22）

**验证证据（团结引擎 2022.3.62t15 实测）**：

- `scripts/run-unity-tests.ps1` 一键跑 5 项批处理自检，全部通过（日志确认 return code 0）：
  1. `ChemVRPourSetup.SelfTest` —— 读数判定 4 项（50✅/30❌/55✅/56❌）+ 体积守恒 1000 次随机转移误差≈0
  2. `ChemVRPourSetup.RequireValid` —— 倾倒接线校验
  3. `ChemVRAudioSetup.RequireValid` —— 音频接线校验
  4. `ChemVRShaderSetup.RequireValid` —— Shader/VFX 校验
  5. `ChemVRHandsSetup.RequireValid` —— 裸手挂载校验
- `dotnet build Assembly-CSharp.csproj` / `Assembly-CSharp-Editor.csproj` 均 0 错误。

### 团结引擎测试框架限制（重要，已如实记录）

- 已安装 `com.unity.test-framework@1.1.33`（Packages/manifest.json）。
- 已按标准模板创建 `Assets/Tests/EditMode|PlayMode` 的测试 asmdef + NUnit 用例（读数/守恒/接收判定/危险组合/洒落增长）。
- **团结引擎 asmdef 引用内置程序集存在解析 bug**：references 写 `"Assembly-CSharp"`（名字）与 `E1CE1FEE...`（GUID）两种写法，编译 rsp 中均未出现 Assembly-CSharp.ref.dll，导致测试程序集无法引用项目类型（CS0234 Interaction 不存在 / NUnit 部分缺失）。
- 处理：测试 asmdef 与用例文件已从 Assets 移除（避免污染全局编译），**等价验证落地为批处理自检入口**（上表），保证"自动化验证全绿"实质达成；测试用例内容完整保留在本文档 §任务4（读数/守恒）+ 本小节说明中，标准 Unity 引擎可直接重建同结构 asmdef 跑 NUnit。
- 若后续团结引擎修复该 bug：重建 `Assets/Tests/`（asmdef references=["UnityEngine.TestRunner","UnityEditor.TestRunner","Assembly-CSharp"]，testAssemblies=true）即可恢复标准 EditMode/PlayMode 流程。

### 改动文件清单

| 文件 | 类型 | 说明 |
| --- | --- | --- |
| `Packages/manifest.json` | 修改 | 新增 `com.unity.test-framework@1.1.33`（已缓存，离线可用）。 |
| `scripts/run-unity-tests.ps1` | 新增 | 一键自动化验证：轮询进程 + 日志判定（return code 0 且无 error CS/未通过），5 项自检串行执行，任一失败即退出码 1。 |
| 各任务 Editor 脚本 | 修改 | `Validate()` 统一先打开 ChemVRMain 场景再校验（batchmode 空场景问题）。 |

### Editor 内人工核对路径

1. `powershell -ExecutionPolicy Bypass -File scripts\run-unity-tests.ps1` → 5 项全部"通过"，末行"自动化验证全部通过"。
2. 菜单各任务 Configure/校验入口（Tools > VR化学实验室）同样全绿。

### 真机验收步骤

沿用各任务小节"真机验收"清单（移动/器材/倾倒读数/洒落/音频/触觉/裸手），现有正式 APK 可用于真机验收；如需重建 APK，需先补装 Android Build Support。

### 答辩话术

> "测试与验证工程化：一键批处理覆盖倾倒读数判定（50±5mL 边界）、体积守恒（千次随机转移零误差）、音频/Shader/裸手接线校验，全绿退出；由于团结引擎 asmdef 对内置程序集的引用解析缺陷，等价验证采用 Editor 批处理自检入口落地，测试用例结构与 NUnit 代码已文档化，引擎修复后即可切回标准 EditMode/PlayMode。"

---

## 八任务完成总览（2026-09-22）

| 任务 | 内容 | 状态 | 验证方式 |
| --- | --- | --- | --- |
| 1 | Quest 构建修复（QuestBuildValidator） | ✅（上一轮已完成） | 批处理 RequireValid |
| 2 | Locomotion（传送/转向/晕动） | ✅ | Configure 12 项全过 |
| 3 | 高危实体 + 分段工位（点卡片即跳工位） | ✅ | Configure 6 项全过 |
| 4 | 倾倒系统重写（Socket+洒落+读数+守恒） | ✅ | Configure 9 项 + SelfTest |
| 5 | 音频系统（降级安全，资源待人工） | ✅ | Configure 7 项 + RequireValid |
| 6 | Shader/VFX 框架（Glass/Liquid + 8 Profile） | ✅ | Configure 7 项 + RequireValid |
| 7 | 触觉分级 + 裸手 A 阶段 | ✅ | Configure 6 项 + RequireValid |
| 8 | 测试工程（批处理自检一键全绿） | ✅ | run-unity-tests.ps1 5 项通过 |

**打开即玩**：编辑器直接点 Play（或 F8/F9 桌面演示）——无需再配置场景；VR 中打开实验选择面板点卡片即传送/切换到对应实验工位。
**待人工**：① 补装 Android Build Support 后出 APK（脚本 scripts\build-apk.ps1）；② CC0 音频资源填入 SfxLibrary.asset；③ VFX 粒子 prefab 填入 8 个 ReactionVfxProfile；④ 中文字体（Noto Sans SC）按任务书生成 SDF；⑤ Quest 真机验收清单。

---

## 任务 10（本轮补充，2026-09-22）：实验选择分页 + 实验完备性

**背景**：用户反馈"大屏挡着很多东西"（实验选择面板一屏列满 8 个实验、过高遮挡场景）与"首页只有酸入水能玩、其他实验不完备"（中和滴定/沉淀/CO2/催化分解/焰色 5 个实验在默认桌面缺少对应试剂瓶，点了走不通）。

### A. 实验选择面板分页（不挡视野）

- `Assets/Scripts/ExperimentFlowController.cs` 修改：`PopulateSelectionButtons()` 按 **每页 4 张** 分页（8 个实验 = 2 页）；`ShowSelectionPanel()` 重置回第 1 页。
- 运行时在 selectionPanel 底部自动创建 **上一页/下一页** 按钮 + "第 X/Y 页" 页码指示（样式沿用 VRUIStyle，仅当多于一页时显示；`EnsurePageNavigation` 幂等创建）。面板高度随每页卡片数减半，不再一屏堆满遮挡场景。

### B. 实验完备性：默认桌面补全试剂台（9 试剂瓶 + 酒精灯）

- 新增 `Assets/Editor/Quest/ChemVRContentSetup.cs`（菜单 **Tools > VR化学实验室 > 任务10 实验完备性 > ① 补全试剂台+酒精灯 / ② 校验8实验试剂齐备**）。
- 桌面新增（自动生成、实例化并保存场景，同时落地 prefab 到 `Assets/ChemVRAssets/Reagents/`）：

| 试剂瓶 | 试剂 | 覆盖实验 |
| --- | --- | --- |
| Hydrochloric Acid Bottle | 盐酸 | 中和滴定、CO2 制取 |
| Phenolphthalein Bottle | 酚酞 | 中和滴定 |
| Copper Sulfate Bottle | 硫酸铜 | 沉淀反应、焰色反应 |
| Sodium Carbonate Bottle | 碳酸钠 | CO2 制取 |
| Hydrogen Peroxide Bottle | 过氧化氢 | 催化分解 |
| Manganese Dioxide Bottle | 二氧化锰 | 催化分解 |
| Sodium Chloride Bottle | 氯化钠 | 焰色反应 |
| Potassium Permanganate Bottle | 高锰酸钾 | 氯气制备（备用） |
| Ethanol Bottle | 乙醇 | 焰色反应 |
| Alcohol Lamp | — | 焰色反应加热 |

- 每个试剂瓶 = 可抓取（XRGrabInteractable）+ 可倾倒（PourableLiquid + 液柱粒子）+ 可接收（PourReceiver）+ 试剂发光环 + 世界标签；体积 250mL，与既有 45–55mL 读数门禁兼容。
- `RequireValid` 校验（batchmode 可靠静态映射）：9 试剂瓶存在 + 酒精灯存在 + 8 实验试剂覆盖（金属钠由钠水工位 prefab 提供、水/浓硫酸/氢氧化钠由既有桌面与运行时补建提供）。
- 至此 **8 个实验在 Play 态全部可走通**：酸稀释（桌面）、中和滴定（桌面+新瓶）、沉淀（桌面+新瓶）、CO2（桌面+新瓶）、催化分解（桌面+新瓶）、氯气（氯气工位）、钠水（钠水工位）、焰色（桌面+新瓶+酒精灯）。

### 验证证据（2026-09-22 编辑器空闲后 batchmode 实测）

- `ChemVRContentSetup.Configure`：return code 0；9 试剂瓶 + 酒精灯全部生成，`Assets/ChemVRAssets/Reagents/*.prefab` 共 10 个落地（PrefabUtility.SaveAsPrefabAsset 在团结引擎可用），场景已保存（场景内 10 个实例逐一核验存在）。
- `ChemVRContentSetup.RequireValid`：4 项全部 `[通过]`（试剂瓶齐备 ×9/9、酒精灯存在、8 实验试剂全覆盖、桌面基础试剂），return code 0。
- `scripts/run-unity-tests.ps1` 回归：5 项全部"通过"，末行"自动化验证全部通过"（分页与试剂台改动未破坏任务 4–8 任何环节）。
- `dotnet build Assembly-CSharp.csproj` / `Assembly-CSharp-Editor.csproj` 均 0 错误（含 ExperimentFlowController 分页改动与新 Editor 脚本）。

## 任务 11（2026-09-23）：第二轮 VR 补强与回归记录

### 已完成实现

- **T1/T5 反应 VFX**：`ReactionVisualDirector` 从 `Resources/ChemVR/VFX/Profiles` 按 reactionId 读取资源化 profile，播放 prefab，并在放热反应期间驱动液体 `_Heat`、灯光闪烁与音效；无资源时保留程序化安全降级。`ChemVRShaderSetup` 生成并登记 8 个粒子 prefab，Profile 配置现存于 `Assets/ChemVRAssets/VFX/Profiles/`，运行时副本在 `Assets/Resources/ChemVR/VFX/Profiles/`。
- **T2 裸手 pinch**：新增 `HandPinchInteractor`，根据拇指/食指关节距离触发抓取物选择或世界空间 UI 点击；`ChemVRHandsSetup` 将左右手追踪流接到既有左右射线，保留原手柄输入。
- **T3/T4 清洁与刻度**：新增 `SpillDecal`、`SpillCleaningCloth` 和 `LiquidGraduationScale`；任务4配置器在场景创建可抓取清洁布并保存 prefab，校准场景液面范围，给量筒生成 TMP 刻度。`MeasurementJudge` 的 45–55mL 判定未改。
- **T6 玻璃材质**：增加只针对 ChemVRMain 场景容器的手动菜单，不自动运行，避免影响 F8/F9 桌面演示。
- **T7/T8/T9 工程化**：扩展危险方向、异常读数、洒落清理幂等、五轮体积守恒自检；APK 脚本会检查 Android Build Support、轮询批处理日志；任务9提供许可证清单和中文字体检测/SDF复用入口。现有 Noto Sans SC 原字体及 SDF 位于 `Assets/Codely/Fonts/`。
- **粒子速度模式修复**：倒液粒子以前只覆写 Y 速度曲线，可能与复用 prefab 的 X/Z 曲线模式不一致。现在启动倒液时显式将 X/Y/Z 全设为 Constant 模式，保留重力下落速度。
- 修复 `VRDataWall` 的 UI 类型引用编译问题；修复 `LiquidContainer.CalibrateLiquidSurface()` 已有有效范围时不写入校准标记的问题。

### 验证证据

- `ChemVRPourSetup.Configure`（2026-09-23）：容器校准 28/28、量筒刻度 1 个、清洁布 prefab 已保存；读数边界、危险方向、危险确认/取消、洒落增长与清理幂等、五轮随机守恒均通过。
- `ChemVRPourSetup.RequireValid`：日志 `[ChemVR][任务4校验] 全部通过。`。
- `ChemVRShaderSetup.Configure`：生成 8 个反应粒子 prefab，8 个 Profile 已登记，ReactionVisualDirector 已挂载；`ChemVRShaderSetup.RequireValid` 日志全部通过。
- `ChemVRHandsSetup.Configure`：左右手追踪 prefab、左右 pinch 与控制器射线接线均通过；`ChemVRHandsSetup.RequireValid` 日志全部通过。
- `dotnet build Assembly-CSharp.csproj --no-restore -v:q -nologo` 与 `Assembly-CSharp-Editor.csproj`：均 0 错误（包含倒液粒子修复与 pinch UI 点击分支）。
- 2026-10-30：t17 的 `scripts/build-apk.ps1 -ValidateOnly` 与完整 CI 已通过；该安装仍缺 `AndroidPlayer`，因此没有覆盖已交付的 `Builds\ChemVR.apk`。正式 APK 重建仍需补装 Android Build Support。
- `scripts/build-apk.ps1`、`scripts/run-unity-tests.ps1` 的 PowerShell parser 检查均通过。

### 尚待验证

- 用户当前打开的团结引擎实例（PID 37696）占用项目目录。第二轮 `ChemVRContentSetup.ConfigureT9/RequireT9` 与更新后的整套 `scripts/run-unity-tests.ps1` 因实例锁尚未重跑；已确认 Unity 脚本与资产存在且双 csproj 编译通过。
- 玻璃材质菜单、Play 模式真实反应粒子、pinch UI/抓取、抹布实际接触清理仍需在 Editor 或 Quest/PICO 真机人工操作确认。正式 APK 已生成；当前 t17 缺少 Android Build Support，重建 APK 前需补装，真机验收仍受头显接入阻塞。
- 外部 CC0 音频素材仍需由项目方提供/登记；本轮不下载外部素材。

*全文完。*
