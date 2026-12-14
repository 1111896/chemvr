# ChemVR Built-in 视觉升级交付记录

更新时间：2026-10-20（Asia/Shanghai）

## 决策边界

本交付严格采用 `Built-in Render Pipeline`。目标文件 `b96c0717-186d-4d92-89b2-7ccc8b666b06`
明确禁止迁移 URP/HDRP，因此 URP 仅保留为影响评估文档，不绑定项目、不进入最终产物。
不修改实验流程、评分、QA、CriticalPanel、器材解锁、桌面 HUD 或既有序列化字段。

## 已完成

- 新增统一运行时入口 `ChemVRVisualQualityDirector` 与三档资源：
  `Premium`、`Ultimate`、`DesktopCapture`。
- `ChemVR/Glass`：IOR 约 1.45、平滑 Fresnel、厚度衰减、轻微色散、双面透明；
  反射/折射优先取 Built-in Reflection Probe，材质 `_Cube` 作为可选覆盖，
  不使用 GrabPass，保留 Single Pass Instanced 兼容宏。
- `ChemVR/Liquid`：深度吸收近似、meniscus 高光圈、液面高度、波纹和 `_Heat`
  暖色自发光；由 `LiquidContainer` 只读驱动 `_Heat`、`_Wave`、
  `_RippleStrength`、`_SurfaceLevel`。
- Built-in `SimpleBloom`：高阈值、克制强度、ACES 近似映射、中性调色；
  不使用 Motion Blur、DoF、Vignette 或 GrabPass。
- 主场景配置冷白实验室光照、Reflection Probe、Light Probe Group、GI 数据和保守 LOD。
- 材质工厂、材质修复与验证工具统一放在 `ChemVR/Visual Quality/`；
  旧科幻网格、霓虹和发光地板自动增强被门控。
- Android Premium 档设置固定注视点渲染等级 `0.5`（OpenXR `XRDisplaySubsystem` API）。
- 关键环境工具链补齐 `clang++.exe`、`llvm-strip.exe`，Android ARM64 IL2CPP 可离线构建。

## 一键菜单

菜单路径：`ChemVR/Visual Quality/`

- `Setup Realistic Lab`：幂等配置材质、光照、探针、质量资源与 Built-in 后处理。
- `Configure Built-in Pipeline`：清除 SRP 绑定并恢复内置管线默认质量基线。
- `Repair Materials`：仅修复空材质槽。
- `Generate Conservative LODs`：为大型静态渲染器创建单级保守 LODGroup。
- `Bake Lighting`：配置 Built-in GI 并执行烘焙。
- `Validate Scene`：输出 `Logs/ChemVR-VisualQuality-Validate.txt`。
- `Revert to Built-in`：清除 SRP 绑定并保存场景。

## 当前验证证据

- Tuanjie Editor 导入/编译：`Logs/chemvr-builtin-validate-post-probe.log`，
  Glass/Liquid Shader 无新增错误；仅保留既有 `XRController` 与未使用字段警告。
- 场景验证：`Logs/ChemVR-VisualQuality-Validate.txt`：
  `Pipeline=Built-in`、`Errors=0`、`Warnings=0`、`Renderers=1364`、
  `MissingMaterials=0`、`UnsupportedMaterials=0`。
- Built-in GI：`Logs/chemvr-builtin-bake.log` 中 `ImmediateBaker ... succeeded`。
- Windows x64：`Builds/Windows/ChemVR.exe`，构建结果为 `Succeeded`。
- Android ARM64/OpenXR：`Builds/ChemVR.apk`，包名 `com.chemistrylab.vrlab`，
  `minSdk=29`、`targetSdk=34`，构建结果为 `Build Finished, Result: Success`。
- 当前 APK 收据：`Builds/ChemVR.apk.build-info.txt`；构建日志：
  `Logs/chemvr-android-build.log`。
- `Packages/manifest.json` 与 `Packages/packages-lock.json` 为有效 JSON，最终项目无
  URP 包声明和项目级 SRP 绑定。

## 验收状态

| 项目 | 状态 | 证据/说明 |
| --- | --- | --- |
| Built-in 管线、无 SRP 绑定 | 通过 | Validate Scene |
| Glass/Liquid Shader 可导入、关键属性兼容 | 通过 | Tuanjie 导入日志、场景验证 |
| 材质缺失、粉 Shader、空槽 | 通过 | Errors 0、MissingMaterials 0 |
| Reflection Probe / Light Probe / GI | 通过 | 场景验证、GI 烘焙日志 |
| 透明排序、液面、热驱动 | 通过 | Shader + `LiquidContainer` 静态代码核对 |
| Windows 构建 | 通过 | `Builds/Windows/ChemVR.exe` |
| Android ARM64/OpenXR 构建 | 通过 | `Builds/ChemVR.apk` |
| Quest/PICO 真机双目与帧率 | 未覆盖 | 本机未连接头显/未安装 APK |
| GPU Frame Debugger / Profiler 数据 | 未覆盖 | 需目标机实测 |
| 72/90Hz、GPU 余量、三角面、SetPass、显存、GC | 未覆盖 | 需目标机 Profiler 实测 |

## 已知风险

- Android 构建仍提示 `Active Input Handling is set to Both`；项目同时保留桌面与旧输入调用，
  贸然切换为单一输入系统会改变桌面行为，因此暂不自动切换。
- OpenXR 原生库日志提示 Android 15+ 的 16KB 对齐风险；这是当前引擎/包内二进制问题，
  已记录但未替换第三方二进制。
- APK 已离线构建成功，但没有声称真机安装、双目观察、目标刷新率或 Profiler 已通过。
- Built-in 后处理是项目内轻量实现，不是 `com.unity.postprocessing` v3；需在目标头显确认
  `OnRenderImage` 的双目表现。
