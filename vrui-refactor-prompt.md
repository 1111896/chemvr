# 任务：ChemVR（Unity / Tuanjie）VR UI 层缺陷修复与样式体系统一

## 1. 角色与背景

你是资深 Unity（UGUI + TextMeshPro + XR Interaction Toolkit）工程师。本项目 ChemVR 是一个世界空间（World Space）VR 化学实验教学应用，使用 Unity 中国版 Tuanjie 引擎、C# 9、OpenXR，运行于 Windows 编辑器与 Android 头显（PICO/Quest）。

项目中 VR 界面的视觉样式由多个运行时脚本负责，但历史演进中形成了**多套互相竞争、重复执行、基于对象名字字符串猜测**的美化系统，存在若干确定性 bug 和持续性能开销。你的任务是：**修复 bug、统一为单一幂等的样式体系、补齐 UI 工厂能力，同时严格不改变任何业务逻辑与场景引用。**

设计基线（必须遵循）：`docs/2026-09-27-vr-deep-sea-ui-design.md`——「深海玻璃舱」风格：深海蓝黑背景、青绿色（teal/cyan）发光重点、半透明玻璃层、细边框、清晰层级；避免过强动画与大面积发光；不新增 UI 框架与依赖。

## 2. 现状架构（修改前必须先读的文件）

| 文件 | 职责 |
|---|---|
| `Assets/Scripts/UI/VRUIStyle.cs` | 静态设计令牌（颜色）+ 程序化生成圆角 Sprite/图标 + 对文本/按钮/面板的样式 pass |
| `Assets/Scripts/UI/UIThemeManager.cs` | 运行时自举，Start 时对所有 Canvas 执行 `VRUIStyle.ApplyAll()` |
| `Assets/Scripts/UI/UIVisualEnhancer.cs` | 运行时自举（2 秒后），把所有面板改成蓝色并叠加 GlowBorder/OuterGlow/TopHighlight |
| `Assets/Scripts/UI/ChemVRUIAesthetics.cs` | 运行时自举，为手部菜单加 4 边青色 UISprite 边框、标题改色 |
| `Assets/Scripts/UI/UIAnimationEnhancer.cs` | 运行时自举（1.5 秒后），为所有 Canvas 加 CanvasGroup 淡入、按钮 hover 缩放、标题打字机 |
| `Assets/Scripts/UI/TMPFontSafety.cs` | 运行时自举（**无开关**），每 0.5 秒全场景扫描修复字体，并改写“不支持”的字符 |
| `Assets/Scripts/UI/VRWorldSpaceUI.cs` | 主 HUD：跟随相机、进度/分数/液体遥测、Warning/Info/QA、运行时构建工作流按钮 |
| `Assets/Scripts/UI/VRHandMenu.cs` | 手部菜单：面板切换、设置滑条、运行时构建多个按钮 |
| `Assets/Scripts/UI/VRStepFocusDirector.cs` | 单步骤聚焦导演，运行时构建步骤 HUD |
| `Assets/Scripts/UI/VRDataWall.cs` | 运行时构建的世界空间数据大屏 |
| `Assets/Scripts/UI/VRLabPresentationController.cs` | 演示灯光/材质/粒子，含相机与环境配置 |
| `Assets/Scripts/UI/ContainerLabel.cs` | 容器世界空间小标签 |
| `Assets/Scripts/UI/VoiceHoldButton.cs` | 按住说话按钮（如无问题不要改动） |
| `Assets/Scripts/Core/ChemVRRuntimeBootstrap.cs` | 含 `ChemVRRuntimeFreeze` 开关（717 行起） |
| `Assets/Scripts/ExperimentFlowController.cs` | 业务逻辑，含选择卡片与翻页按钮构建（VRUIStyle 的调用方） |
| `Assets/Scripts/Interaction/LiquidGraduationScale.cs` | VRUIStyle 调用方 |

## 3. 范围

**在范围内**：上表所列文件中与 UI 视觉、字体、动画、运行时 UI 构建相关的代码。

**不在范围内（禁止改动）**：
- 实验流程、步骤判定、评分、器材解锁、QA 问答逻辑；
- `CriticalPanel`（危险确认大屏）的独占显示、取消与二次确认流程；
- 桌面端 HUD 的业务逻辑（`DesktopDemoController`/`DesktopMouseLabController` 等，仅允许在其调用样式 API 的位置做适配性改动）；
- 任何 `.cs.meta` 文件、任何 `.cs` 文件名与类名、任何已有序列化 public 字段的**名称与类型**（场景里有接线，改名会丢引用）；
- Packages、ProjectSettings、场景文件（`.unity`）、prefab。

## 4. 具体任务

### P0 — 确定性 bug（必须修复）

1. **修复按钮双重着色导致整体偏暗** — `VRUIStyle.cs` `ApplyToButton`（约 178–219 行）
   - 现状：同时设置 `image.color = normal`（约 208 行）与 `ColorBlock.normalColor = normal`（约 191 行）。UGUI 的 ColorTint 会把 targetGraphic 颜色再乘一次 ColorBlock，最终渲染 = normal × normal（平方后明显偏暗）。
   - 证据：项目中手写按钮（`VRHandMenu.EnsureShowcaseButton`/`EnsureRecenterButton`、`ExperimentFlowController.CreatePageButton`）正确使用了「image.color = Accent，ColorBlock 全白」的模式。
   - 期望：统一为**一种**渲染约定——推荐：颜色全部由 ColorBlock 承载，targetGraphic 的 Image.color 保持 `Color.white`；保证 primary/default/danger 三类按钮颜色与设计令牌一致。所有调用点（`VRWorldSpaceUI.CreateWorkflowButton`、`VRHandMenu` 各按钮、`VRStepFocusDirector` inspect 按钮、`VRDataWall` 等）据此清理，不再预先设置会被覆盖的 Image.color。

2. **修复按钮语义分类错误** — `VRUIStyle.cs` 约 184 行
   - 现状：「Back」「返回」被归入 danger 红色。返回/上一级不是破坏性操作。
   - 期望：danger 仅保留真正的破坏性/紧急动作（Restart/重做/Cancel 关键场景/紧急停止）；Back/返回使用中性次级样式。注意 `VRWorldSpaceUI` 运行时按钮「返回选择」依赖此判定。

3. **修复 hover 缩放动画在 UGUI/VR 下完全不触发** — `UIAnimationEnhancer.cs` 的 `ButtonHoverAnimator`（约 180–223 行）
   - 现状：使用 `OnMouseEnter/Exit/Down/Up` 消息，这些消息只对带 Collider 的 3D 对象生效，Image（无 Collider）和 XR 射线指针都不会触发，组件实际为死代码。
   - 期望：改为实现 `IPointerEnterHandler/IPointerExitHandler/IPointerDownHandler/IPointerUpHandler`（配合 `using UnityEngine.EventSystems`）；移除无意义的空 `OnClick` 监听；缩放使用 `Time.unscaledDeltaTime`。验证世界空间 Canvas 下放大 1.08 倍不会与相邻按钮重叠或被裁剪，必要时降到 1.05。

4. **修复 CanvasGroup 淡入与菜单/HUD 持有方互相抢 alpha** — `UIAnimationEnhancer.cs` 约 41–53、85–95 行
   - 现状：对每个 Canvas「没有 CanvasGroup 就加一个并 alpha=0 再淡入」。若 Canvas 与 `VRHandMenu`（`[RequireComponent(typeof(CanvasGroup))]`）或 `VRWorldSpaceUI` 在同一 GameObject，会复用它们自己控制的 CanvasGroup，淡入协程把 alpha 拉向 1，而 `VRHandMenu.Update`（关闭时每帧把 alpha 拉回 0）与之形成每帧互相覆盖；`VRWorldSpaceUI` 还用 CanvasGroup alpha 做 XR 未初始化时的隐藏门控。
   - 期望：
     - 淡入逻辑**不得**为已由其他组件控制（或已存在）的 CanvasGroup 设置 alpha；
     - 只对“新增加的、归本组件所有的”CanvasGroup 执行一次性淡入，并用内部标记记录归属；
     - 不得在 `VRHandMenu`/`VRWorldSpaceUI` 所在对象上触发淡入。

5. **修复打字机效果对富文本与动态文本的破坏** — `UIAnimationEnhancer.cs` 约 64–71、97–108 行
   - 现状：对所有名字含 title 的 TMP 文本清空后逐字显示。富文本（richText）标签会被逐字暴露而闪烁；1.5 秒之后才更新的标题会状态不一致。
   - 期望：打字机默认关闭；仅对显式 opt-in（见 P1 语义标记）的静态标题生效；执行时正确处理 richText（可先剥离标签计算或对标签整体跳过）；不得在文本被外部更新后重复触发。

6. **修复 TMPFontSafety 的破坏性降级与永久扫描** — `TMPFontSafety.cs`
   - 6a. `GetSafeFont`（约 71–86 行）：在找不到安全字体时先 `TMP_Settings.fallbackFontAssets.Clear()` 再返回 null，配置的 fallback 被永久抹除且不恢复，反而让缺字更严重。期望：**任何情况下都不得清空/破坏全局 fallback 列表**；查找失败时保持原配置不变并安全返回。
   - 6b. `SanitizeUnsupportedGlyphs`（约 153–187 行）：把化学式下标（H₂SO₄→H2SO4）、上标、箭头（→）、⚠/✅ 等全部改写为 ASCII，对化学教学场景属于内容损坏，且每 0.5 秒对全场景执行一次。期望：**默认彻底移除文本改写**，缺字通过字体 fallback / 动态字体解决；如确需保留，必须改为显式 opt-in 且仅执行一次。
   - 6c. `ApplyToText`（约 128–140 行）：无条件 `fontSharedMaterial = safeFont.material`，会覆盖使用特殊材质预设（发光/underlay）的文字。期望：仅修复 font 本身，不覆盖材质；只有材质与字体明显不匹配时才修复。
   - 6d. `Update`（约 31–36 行）：每 0.5 秒 `FindObjectsOfType<TMP_Text>(true)` 全场景扫描并强制重设字体，永不停止。期望：改为场景初始化时修复一次；之后对动态创建的文本，由各 UI builder 显式调用样式 API（项目已有此模式，如 `VRUIStyle.ApplyToRoot`）。如保留巡检，间隔不得小于 3 秒且必须以“仅修复缺失/无效字体”为前提，不得反复重设。
   - 6e. `AutoInstall`（约 21–27 行）：不受 `ChemVRRuntimeFreeze` 开关控制，与其他自举组件不一致。期望：与其余自举组件保持同一套开关门控。

7. **修复图标语义错误** — `VRUIStyle.cs`
   - 现状：Microphone/Mic 映射到 `Book` 图标（约 261–266 行）；Hint/Info 映射到 `Circle`（一个无信息量的圆点）。
   - 期望：在 `VRUIIconKind` 中补齐需要的图标（至少新增 `Microphone`、`Info`（i 字符样式），Warning 三角已存在），以程序化方式生成（与现有 sprite 生成同一套路径）；修正映射：Mic→Microphone，Info/Hint→Info；`ApplyIconIfNeeded` 中颜色赋值必须放在「sprite 为 null 才处理」的分支内（现状是先无条件改色、274 行才判断 sprite==null），避免误染同名但已有自定义 sprite 的 Image。

8. **修复面板样式无差别覆盖** — `VRUIStyle.cs` `ApplyToPanel`（约 221–242 行）
   - 现状：对任何按名字判定为 panel 的 Image 直接 `image.sprite = RoundedRect`，覆盖作者已配置的自定义背景。
   - 期望：仅当 `image.sprite == null` 时赋默认圆角 sprite；颜色/边框处理同理保留对已有配置的尊重。

9. **修复暂停（timeScale=0）时 UI 跟随/回退冻结**
   - `VRHandMenu.FollowHead`（约 147–148 行）：`Time.deltaTime` 改为 `Time.unscaledDeltaTime`（该文件其余动画均用 unscaled）。
   - `VRLabPresentationController.UpdateFocusLight`（约 229–230 行）：同样改为 `Time.unscaledDeltaTime`。

10. **修复自举日志与实际开关矛盾** — `ChemVRRuntimeBootstrap.cs` 约 731 行
    - 现状：`Announce` 日志称自动视觉生成与运行时 fallback “are disabled”，但 `AutomaticVisualEnhancementsEnabled = true`。
    - 期望：日志如实反映三个开关的当前取值（直接打印各字段值），不得改变开关取值。

11. **修复设置面板覆盖已存在布局** — `VRHandMenu.EnsureSettingsPanel`（约 303–342 行）
    - 现状：无论面板是运行时新建还是场景中已存在，都强制 `sizeDelta/anchoredPosition`（约 313–315 行），破坏作者布局。
    - 期望：尺寸/位置等仅对“本次新建”的面板设置；已存在面板保持原样，仅补齐缺失子对象。

### P1 — 样式体系统一（架构收敛）

12. **收敛为单一、幂等的样式 pass**
    - 当前同一块面板可能被叠加多层装饰：`VRUIStyle` 的 Outline + Shadow、`UIVisualEnhancer` 的 GlowBorder + OuterGlow + TopHighlight（蓝色系）、`ChemVRUIAesthetics` 的 4 边 UISprite 边框（青色系）。三者还基于对象名字字符串猜测、配色互相冲突（蓝 vs 青绿）。
    - 期望：
      - 以 `VRUIStyle` 为**唯一**样式入口，维护全部设计令牌（颜色、字号、圆角、间距、描边透明度），并提供统一的 `ApplyToRoot`；
      - 边框方案二选一（推荐单个 9-sliced Image、`fillCenter=false` 的 hairline 边框），**禁止**同一面板出现多种边框实现；
      - 样式 pass 必须幂等：重复执行不重复添加组件/子对象、不产生重复边框。建议引入内部标记组件（如 `UIStyledStamp`，记录已应用的版本/角色），替代纯名字判断；
      - 处理 `UIVisualEnhancer` 与 `ChemVRUIAesthetics`：删除与统一 pass 重复的部分；如保留其独有能力（如外发光氛围），须改为 `VRUIStyle` 内的可选、默认关闭、配色统一为青绿令牌的实现，且同样幂等。二者的自举与开关门控保持一致。

13. **统一字体修复为一个 FontResolver**
    - 现状：`VRUIStyle.GetValidFontAsset`（接受任意有 atlas 的字体）与 `TMPFontSafety.GetSafeFont`（优先 “NotoSansSC-Regular SDF”、还会动全局 fallback）是两套逻辑，可能选中不同字体。
    - 期望：收敛为单一字体解析入口（推荐放在 `VRUIStyle`，`TMPFontSafety` 改为调用它）：优先项目中文字体资产（含 TMP_Settings 默认字体与已配置 fallback），校验 atlas 有效；全局 fallback 列表只读不写；中文必须沿用现有 TMP 中文字体，不得回退 LiberationSans。

14. **引入显式语义标记，替代名字猜测**
    - 新增一个轻量 MonoBehaviour（例如 `UISemantic`，放在 `Assets/Scripts/UI/`）：含 `TextRole`（Title/Body/Label/Value/Accent/Warning/Danger）、`PanelRole`（Default/Elevated）、`IconKind`、以及“是否启用打字机/hover 缩放”等可选开关，均带安全默认值。
    - 样式 pass 优先读取语义标记；现有的对象名字匹配保留为 legacy fallback 路径。
    - 该组件为本任务新增的公共 API，需写 XML 注释；不得破坏现有未挂载对象的表现。

15. **补齐 UI 工厂，消除重复构建代码**
    - 现状：`VRWorldSpaceUI.CreateWorkflowButton`（约 337–369 行）、`VRHandMenu.CreateMenuButton`（约 359–392 行）、`ExperimentFlowController.CreatePageButton`（约 448–492 行）、`VRStepFocusDirector` 的 inspect 按钮/`CreateHudText` 等是大段重复的“建 RectTransform + Image + Button + Label”样板。
    - 期望：在 `VRUIStyle`（或同命名空间下新增 `UIFactory` 静态类）中提供统一工厂方法，如 `CreateButton(Transform parent, string name, string label, ButtonStyle style, Vector2 size, Vector2 position)`、`CreateLabel(...)`，内部完成字体、颜色、raycastTarget 等设置；上述各调用点改为复用工厂，行为保持不变。新增工厂方法需有 XML 注释与安全默认值。

### P2 — 行为与性能打磨

16. **消除逐帧分配与查找** — `VRWorldSpaceUI.UpdateWorkflowNavigation`（约 98–111 行）
    - 现状：每帧 `transform.Find("CompletePanel")`、每帧 new 一个标签字符串数组。
    - 期望：缓存 4 个 stage 节点与 CompletePanel 引用；仅在 stage（或 qaPanel 激活态）变化时更新颜色。

17. **修正跟随相机的旋转计算** — `VRWorldSpaceUI.FollowActiveCamera`（约 200–205 行）
    - 现状：`LookRotation` 使用 mainPanel **当前**位置而非目标位置，跟随过程中会产生轻微偏差。
    - 期望：使用刚算出的 targetPosition 计算目标旋转；位置/旋转的平滑（指数 Lerp）保持现状参数不变。

18. **Info 提示的状态语义** — `VRWorldSpaceUI.ShowInfo`（约 444 行）
    - 现状：信息提示播放 `Success` 状态过渡。
    - 期望：改为中性/Active 视觉（如 `PresentationState` 无合适项，可复用 Active；不得改变触发条件与 API 签名）。

19. **安全提示自动隐藏策略** — `VRWorldSpaceUI.ShowWarning/ShowInfo`（约 421–422、447–448 行）
    - 现状：Warning 5 秒、Info 6 秒后自动隐藏，安全关键信息可能在学生未读时消失。
    - 期望：自动隐藏时长改为可配置字段（保留现有默认值）；Critical 级警告不得自动隐藏（需学生手动处理）；Warning 不应在仍处于触发条件时被隐藏。不改变调用方代码。

20. **程序化 Sprite/Texture 生成的小完善** — `VRUIStyle.cs`
    - 为生成的 Texture2D 设置 `wrapMode = TextureWrapMode.Clamp`；保持现有尺寸与视觉不变；确认这些运行时资源不会以任何方式被序列化保存。

## 5. 硬约束

1. 不新增任何 NuGet/UPM 包、不引入新依赖、不引入新框架；仅使用 UnityEngine.UI、TMPro、XR Interaction Toolkit 现有 API。
2. 不重命名任何 .cs 文件、类、命名空间（保持 `ChemistryLab.UI` 等），不新增/不修改 .meta；允许新增 .cs 文件（需符合上述目录约定），新增文件的 .meta 由 Unity 生成即可。
3. 不删除、不重命名、不改类型任何已序列化的 public 字段（场景与 prefab 有接线）；允许新增字段（必须有安全默认值）、允许改 private 实现。
4. 不改业务逻辑、评分、步骤判定、CriticalPanel 流程、桌面 HUD 行为；任何公共方法签名保持兼容（可新增重载/可选参数，不可破坏现有调用）。
5. 所有动画/UI 时间在暂停时也必须可用的场景统一使用 `Time.unscaledDeltaTime`/`Time.unscaledTime`，与现有约定一致；协程等待用 `WaitForSecondsRealtime`。
6. 兼容 Windows 编辑器与 Android（OpenXR）两个平台；代码风格与现有代码一致（显式类型、私有字段 `_camelCase`、XML 注释）。
7. 全部代码可编译进 Assembly-CSharp；遵循现有 C# 语言版本可用特性，不使用更高版本语法。
8. 所有运行时自举组件（RuntimeInitializeOnLoadMethod）必须遵守 `ChemVRRuntimeFreeze` 同一套门控，且单例/重复实例处理方式一致。

## 6. 验收标准（逐条自测，全部通过才算完成）

1. Unity 编辑器中重新编译：Console 0 error，且无本次修改引入的新 warning。
2. 幂等性：在同一根节点上连续调用两次 `VRUIStyle.ApplyToRoot`（或等效入口），不新增任何重复组件/子对象/边框；场景中所有面板仅有**一种**边框实现。
3. 按钮颜色：primary/default/danger 三类按钮在正常、悬停、按下、禁用态颜色与设计令牌一致，无平方变暗；Back/返回为中性色而非红色。
4. 手部菜单：关闭状态下 alpha 始终为 0（打开 1.5 秒后自举组件执行也不会把它显示出来）；打开/关闭动画、M 键、手柄 primary 键切换正常；暂停（timeScale=0）时菜单跟随与动画仍正常。
5. 字体与文本：所有中文正常显示，无 TMP 缺字方块；化学式（H₂SO₄、上标、箭头、⚠ 等符号）按原文保留不被改写；特殊材质预设文字样式不被覆盖；不再有每 0.5 秒全场景扫描。
6. 图标：Mic 显示麦克风图标、Info/Hint 显示信息图标、Warning 显示三角；已有自定义 sprite 的同名 Image 不被换色/替换。
7. 主 HUD：跟随相机平滑且无旋转偏差；stage 导航仅在阶段变化时更新，无逐帧 Find/数组分配；Info 不显示为 Success；Critical 警告不自动隐藏，Warning/Info 的隐藏时长可配置。
8. 已存在的设置面板/布局不被运行时重置；运行时新建面板的尺寸/位置行为与之前一致。
9. CriticalPanel 独占流程、实验选择、步骤判定、评分、QA 问答行为与修改前完全一致；桌面 HUD 表现无变化。
10. Windows 编辑器与 Android 头显均无本次修改引入的运行时异常日志。

## 7. 交付方式

- 提交最小必要 diff，按 P0→P1→P2 顺序组织；每条任务在提交说明中注明改动文件与要点。
- 如认为某条任务不应执行或需偏离本规格，**先停下并明确说明理由与替代方案**，不要静默降级或忽略。
- 完成后输出：改动文件清单、每个文件的关键改动点、第 6 节验收清单的逐条自测结果、以及未覆盖/有风险的事项。
