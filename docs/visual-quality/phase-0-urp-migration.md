# ChemVR Phase 0：Built-in 到 URP 14.2 迁移影响评估

## 决策与证据

- 目标引擎：Tuanjie 2022.3.62t15。
- 目标管线：`com.unity.render-pipelines.universal` `14.2.0-t1`。
- 依赖锁定：`com.unity.render-pipelines.core`、`com.unity.shadergraph`、`com.unity.render-pipelines.universal-config` 均锁定为 `14.2.0-t1`；Universal RP 还引入 Tuanjie GI 与 Burst 依赖。
- 解析证据：`Logs/urp-package-resolve.log` 已出现 Universal RP、Universal Renderer、URP Volume、XRSystemData 导入记录；未发现 URP/OpenXR 的阻断性编译错误。
- 回滚方式：`ChemVR/Visual Quality/Revert to Built-in` 清除项目 SRP 绑定；URP 资产独立放在 `Assets/ChemVRAssets/VisualQuality/URP/`，不覆盖现有材质 GUID。

## 受影响面与迁移方案

| 领域 | 当前 Built-in 依赖 | URP 方案 | 风险与验证 |
| --- | --- | --- | --- |
| Glass/Liquid Shader | `UnityCG.cginc`、`ForwardBase`、Reflection Probe 宏 | URP `Core.hlsl`、`Lighting.hlsl`、`UniversalForward`；Ultimate 使用 Camera Opaque Texture，Premium 使用探针/Cubemap | 透明排序、SPI 双目、Opaque Texture 在 XR 下验证 |
| 环境材质 | Standard、Legacy/Diffuse、无贴图占位 | 原地映射到 `Universal Render Pipeline/Lit`，保留材质文件和 GUID | Mask/Normal 通道、透明模式、材质引用完整性 |
| RenderSettings | Built-in Ambient、Reflection、雾、Area Light | URP Asset + Volume；场景光照/探针继续由 Unity LightingData 管理 | URP Asset 与质量档位绑定、烘焙后反射验证 |
| QualitySettings | `antiAliasing`、`shadowDistance`、`realtimeReflectionProbes` | URP Asset 的 MSAA、阴影、附加灯；QualitySettings 只保留平台级 LOD/纹理预算 | Premium/Ultimate 分档切换 |
| 相机 | `allowHDR`、`depthTextureMode`、`OnRenderImage` | `UniversalAdditionalCameraData`、URP Volume、Opaque/Depth Texture | XR Single Pass Instanced，禁止继续依赖 `OnRenderImage` |
| 后处理 | `SimpleBloom` + `OnRenderImage` | URP Volume：ACES、Bloom、Color Adjustments；SimpleBloom 作为 Built-in 回滚路径保留 | 左右眼一致、无运动模糊、VR 舒适 |
| 反射/GI | Built-in Reflection Probe、Light Probe、烘焙 LightingData | URP 继续消费同一套探针/GI 数据；Ultimate 可启用实时探针，Premium 以烘焙为主 | 探针覆盖、无纯色反射、无 UV2 错误 |
| XR/OpenXR | `XRSettings`、OpenXR 1.14、SPI | 保持 OpenXR/XRI 配置；URP 相机数据和 Shader 使用 SPI 宏 | 编辑器双目、Android 构建、头显实测 |
| 自定义脚本 | `GraphicsSettings.defaultRenderPipeline = null`、Standard/OnRenderImage | Director 统一设置 URP；编辑器提供明确 Revert | 避免并行视觉入口和运行时反复创建 |
| 陈设增强器 | 运行时 primitive 创建 | 保留业务脚本，但迁移入口禁用科幻地板/霓虹；后续 Phase 7 替换为 FBX | 不影响抓取、射线、导航 |

## Checkpoint

1. 包解析完成并锁定 URP 14.2。
2. `Migrate to URP` 幂等创建 URP Asset、Renderer、Volume Profile，并绑定 Graphics/Quality。
3. Glass/Liquid 保持 Shader 名称和序列化属性兼容。
4. Validate Scene 报告管线、Shader、Volume、探针、材质和 SPI 风险。
5. 未宣称 Android、双目、Profiler 或真机验收已完成；这些属于后续 Phase 8/9 的实测项。
