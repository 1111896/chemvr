# ChemVR 第二轮改进任务书（给 Codex）

> 项目：ChemVR（AI+VR 高危化学实验教学）
> 引擎：团结引擎 Tuanjie **2022.3.62t15**（注意不是标准 Unity，有 API 差异，见 §0）
> 项目根：`C:\Users\臣臣\Desktop\My project (1)`（**路径含空格，一切命令行参数必须整串带引号**）
> 编辑器：`D:\tuanjie\2022.3.62t15\Editor\Tuanjie.exe`
> 主场景：`Assets/Scenes/ChemVRMain.unity`
> 第一轮任务书（已完成 8 任务）：`ChemVR-UnityVR侧改进与Codex任务书.md`；完成记录见 `docs/VR侧改进说明.md`

---

## §0 环境硬约束（必须先读，避免踩已确认的坑）

1. **团结引擎 API 差异（已实测，勿再试错）**：
   - `PrefabUtility.GetPrefabAssetPath` 不存在 → 用 `AssetDatabase.GetAssetPath(prefab)`。
   - TMP 无 `TextAlignmentOptions.MiddleLeft` → 用 `TopLeft`。
   - `Assets/Audio/` 目录创建资产失败 → 资产放 `Assets/ChemVRAssets/` 下。
   - **asmdef 引用内置程序集有解析 bug**：`references` 写 `"Assembly-CSharp"`（名字）或 GUID 均不被解析进 rsp → 测试程序集无法编译。**NUnit 测试（Assets/Tests）不可用**，等价验证一律用 Editor 批处理自检（`-executeMethod` + 日志判定）。
2. **batchmode 验证模板（唯一可靠）**：
   ```powershell
   $argLine = "-batchmode -quit -projectPath `"C:\Users\臣臣\Desktop\My project (1)`" -executeMethod <Class.Method> -logFile `"$logPath`""
   Start-Process -FilePath "D:\tuanjie\2022.3.62t15\Editor\Tuanjie.exe" -ArgumentList $argLine -PassThru -NoNewWindow
   # 轮询 Get-Process 直到进程消失；日志判定：含 "return code 0" 且无 "error CS|未通过|失败|Exception"
   ```
   GUI exe 的 `$LASTEXITCODE`/`$p.ExitCode` 读不回，不要用。参考 `scripts/run-unity-tests.ps1`（现成可用）。
3. **编译门禁**：`dotnet build Assembly-CSharp.csproj --no-restore -v q -nologo` 与 `Assembly-CSharp-Editor.csproj` 同参数，必须 0 错误。
4. **不要动的红线**：
   - 不删改现有文件（新增/修改按"新增文件 + 精准 Edit"原则）；不破坏 F8/F9 桌面演示；不改后端 AI 服务。
   - `Packages/manifest.json` 中 `cn.tuanjie.codely.bridge` **保持 1.0.81**（1.0.85 不存在，勿改回）。
   - 新器材/新行为用 **prefab + ScriptableObject**，不往 `RuntimeLabBuilder` 堆逻辑。
   - 涉及场景修改的 Editor 脚本，`Validate()` 必须先 `EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)` 再校验（batchmode 空场景问题）。
5. **包缓存/离线**：所有 com.unity.* / cn.tuanjie.* 包必须在本地缓存（`C:\Users\臣臣\AppData\Local\Tuanjie\cache\packages`），**禁止依赖在线下载新包**；没有缓存的包不要引入。
6. 服务器注册模式：新 Manager 用 `ServiceLocator.Register(this)`（Awake）/ `Unregister`（OnDestroy），见 `Assets/Scripts/Core/ServiceLocator.cs` 与 `AudioManager`、`VRHapticsManager`。

---

## §1 待办任务（按优先级，全部是代码/工程类，Codex 可独立完成）

### T1 反应 VFX 播放器：ReactionVisualDirector 按 reactionId 查 profile 播放 + 液体 _Heat 驱动
- 目标：任务 6 遗留。新建 `Assets/Scripts/VFX/ReactionVisualDirector.cs`：挂 LabManager 或单例，订阅 `ExperimentMonitor` 反应事件；按 reactionId 查 `Assets/ChemVRAssets/VFX/Profiles/*.asset`（8 个 ReactionVfxProfile），命中则播放（vfxPrefab 为空时安全降级 no-op），未命中打 `[ChemVR][VFX]` 日志。
- 同时实现 `_Heat` 驱动：放热反应（sodium_water、acid_into_water 等，按 profile.primaryColor/heat 档位）时把目标容器液体材质 `_Heat` 从 0 平滑升到 1 再回落（协程），配 profile.lightFlash 灯光闪烁（可降级为材质 Emission 变化）。
- 验收：batchmode `ChemVRShaderSetup` 增加校验项（ReactionVisualDirector 挂载、8 个 profile 可解析）→ 新增/扩展 `RequireValid` 全绿；双 csproj 0 错误；编辑器 Play 时倒硫酸入水/钠入水能看到液体暖色自发光（真机待人工验收）。

### T2 裸手 B 阶段：手势替代手柄（任务书两阶段，A 阶段已完成）
- 目标：A 阶段已有 XR Hands 手部模型与追踪（`Assets/Samples/XR Hands/1.4.4-t2/HandVisualizer/`、`ChemVRHandsSetup` 挂载到 LeftHandAnchor/RightHandAnchor）。
- 实现：手部捏合手势（index+thumb pinch）触发抓取/按钮选择——用 `XRHandTrackingEvents`/手部关节数据判断 pinch，替代手柄射线点击：
  - 捏合对准交互射线（Ray Interactor）→ 触发 Select（实现"裸手点按钮/抓器材"最小闭环）。
  - 注意：**不能回归手柄操作**——手柄射线交互保持原样，手势只在检测到手部时叠加生效（参考 XRI 3.2 的 `XRHands` 集成或自定义 `HandPinchInteractor` 思路，优先走官方 XRI+XRI Hands 样例方案，避免重造轮子）。
- 验收：新 Editor 配置入口 `ChemVRHandsSetup` 扩展 Configure/RequireValid 全绿；双 csproj 0 错误；桌面/模拟器可验证 pinch 状态变化日志（真机手势灵敏度待人工）。

### T3 洒落清理：抹布 XRSimpleInteractable 清理 LiquidSpill
- 目标：任务 4 遗留。新建抹布物体（prefab，可抓取）挂 `XRSimpleInteractable`；对 `LiquidSpill` 增加可清理对象识别（decal 挂专用 Tag `SpillDecal` 或组件 `SpillDecal`），抹布接触 decal 区域 → 调 `LiquidSpill.Clean()`（既有 API）+ 上报 `RecordOperation("清理桌面洒落", +1 分)`（可选加分，不改变既有失误计分）。
- 验收：场景/工位 prefab 挂抹布（Editor Configure 项），`ChemVRPourSetup.RequireValid` 扩展校验全绿；双 csproj 0 错误。

### T4 杯体刻度线：minLiquidY / maxLiquidY 校准 + 量筒刻度显示
- 目标：任务 4/任务书遗留。给烧杯/量筒的液体 mesh 增加液面上下限校准（minLiquidY 空杯液面、maxLiquidY 满杯液面，Editor 里按容器实际尺寸写进 `LiquidContainer`/`PourReceiver` 配置，或运行时按 bounds 计算）；量筒表面显示刻度（TMP 或纹理条，Editor 生成）。
- 验收：`ChemVRPourSetup.Configure` 增加刻度校准项全绿；读数判定（`MeasurementJudge`）仍按既有 45–55mL 逻辑，不破坏。

### T5 VFX 粒子 prefab：程序化生成填入 8 个 ReactionVfxProfile
- 目标：任务 6 遗留。新建 Editor 脚本在 `Assets/ChemVRAssets/VFX/Prefabs/` 程序化生成 8 个粒子系统 prefab（氯气黄绿烟雾、钠水橙黄火焰/溅射、气泡、白烟沉淀、H2O2 剧烈气泡等），不依赖外部素材；生成后写入对应 profile 的 `vfxPrefab` 引用并保存。
- 验收：Editor Configure 校验 8 个 profile 的 vfxPrefab 非空全绿；双 csproj 0 错误；Play 触发反应可见粒子（真机待人工）。

### T6 Glass.shader 应用：玻璃容器材质替换（可选开关，不误伤 F8/F9）
- 目标：任务 6 遗留。新增 Editor 菜单项"应用玻璃材质到场景玻璃容器"（仅 `ChemVRMain.unity` 场景内容器 renderer，不碰 prefab/其他场景），把 `Assets/Shaders/Glass.shader` 应用到指定名称容器（Beaker/Flask/Bottle/Cylinder 等）；默认不自动执行，菜单手动触发（防回归 F8/F9）。
- 验收：菜单执行后场景容器材质为 ChemVR/Glass，日志 `[通过]`；F8/F9 桌面演示不回归（未动其他场景）。

### T7 扩展批处理自检（团结引擎 asmdef bug 下的等价测试扩展）
- 目标：任务 8 既有 `scripts/run-unity-tests.ps1` 5 项全绿；在 `ChemVRPourSetup.SelfTest` 等入口扩展用例：倾倒四级判定各分支、危险组合（水入浓硫酸确认/取消）、洒落增长与 Clean 幂等、`MeasurementJudge` 更多边界（0/负值/超大值）、`SplitTransfer` 千次守恒重复跑。输出 `[ChemVR][自检] 通过/失败` 明细。
- 验收：扩展后 run-unity-tests.ps1 全绿，末行"自动化验证全部通过"。

### T8 构建脚本完善：build-apk.ps1 双平台可执行性
- 目标：检查 `scripts/build-apk.ps1` 参数与流程（Android Build Support 未装时给出明确前置提示并不崩溃）；若用户已补装（`D:\tuanjie\2022.3.62t15\Editor\Data\PlaybackEngines\AndroidPlayer` 存在）则 batchmode 构建 APK 到 `Builds/Android/ChemVR.apk`，构建前 `QuestBuildValidator.RequireValid()` 拦截。
- 验收：脚本逻辑自检（无 AndroidPlayer 时输出"请先补装 Android Build Support"并退出码 1，不静默失败）；有 AndroidPlayer 时（如已补装）出包成功。

### T9（脚本/登记类，素材仍待人工）音频与字体工程化
- 目标：
  - 新建 `Assets/Editor/Quest/ChemVRContentSetup.cs`：生成/登记 `Assets/ChemVRAssets/Licenses/asset-manifest.json`（CC0 素材登记模板：名称/来源 URL/授权/使用位置），音频与字体下载仍由用户执行，脚本只做登记与校验占位。
  - 中文字体 SDF：新建 Editor 脚本检测 `Assets/ChemVRAssets/Fonts/` 是否有 Noto Sans SC；存在则用 `TMPro.TMP_FontAsset` 动态生成 SDF 并赋值给场景 TMP（UI/提示面板）；不存在则日志提示不崩溃。
- 验收：Configure 全绿（检测类校验）；无素材时安全降级。

---

## §2 完成顺序与总验收

1. 建议顺序：T1 → T2 → T3 → T4 → T5 → T7 → T6 → T8 → T9（T1/T2 是体验主项；T9 最后）。
2. 每个任务完成即跑：`dotnet build` 双 csproj 0 错误 + 对应 Editor Configure/RequireValid（或新增入口）batchmode 全绿。
3. 全部完成后跑 `powershell -ExecutionPolicy Bypass -File scripts/run-unity-tests.ps1`：5 项（或扩展后更多项）全部"通过"，末行"自动化验证全部通过"。
4. 完成记录追加到 `docs/VR侧改进说明.md`：每个任务按"验证证据 / 改动文件清单 / Editor 核对路径 / 真机验收步骤 / 答辩话术"五段式写小节，末尾更新八任务总览表为"十项"（8 已完成 + T1/T2 等新项）。
5. 新增代码统一 `[ChemVR]` 前缀日志；所有资产引用 GUID 化；不引入新包。

## §3 明确不做（避免越界）

- 不下载/不引入任何外部素材（音频/字体/模型）——素材由用户提供后填入。
- 不修团结引擎自身 bug（codely 报错、asmdef bug）——记录即可，不换引擎不 hack。
- 不改后端 AI 服务、不改 `Assets/Scripts/AI/ExperimentMonitor.cs` 既有上报接口签名（可加新重载）。
- 不做 APK 真机联调（无设备/未装 Android Build Support 时）。
