# ChemVR 视觉升级 Phase 0：Built-in 影响评估

## 结论

项目继续使用 Built-in Render Pipeline。目标文件明确禁止迁移到 URP/HDRP，因此本阶段不声明
`com.unity.render-pipelines.universal`，不绑定任何 SRP 资产，也不在场景中创建 URP Volume。

## 视觉入口

- `ChemVRVisualQualityDirector` 统一应用质量档位、HDR、MSAA、阴影距离、反射探针、LOD 和 XR 眼纹理缩放。
- `ChemVRVisualQualitySetup` 提供 `ChemVR/Visual Quality/` 下的配置、修复、烘焙和验证菜单。
- `SimpleBloom` 使用 Built-in `OnRenderImage`，不使用 GrabPass；在 HDR 相机上提供克制 Bloom 与 ACES 近似映射。

## Shader 兼容

- `ChemVR/Glass` 和 `ChemVR/Liquid` 保持原名称与关键属性，改为 Built-in CGPROGRAM。
- 透明队列固定为 Liquid `Transparent+1`、Glass `Transparent+2`，双面渲染、关闭深度写入。
- 反射优先使用 Built-in Reflection Probe (`unity_SpecCube0`)，可选材质 Cubemap 作为覆盖。
- 顶点与片元阶段包含 `UNITY_VERTEX_OUTPUT_STEREO`、`UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX`
  等宏，兼容 Single Pass Instanced。

## 运行时边界

- 视觉系统不写入 `LiquidContainer`、实验步骤、评分、危险确认和交互字段。
- 一体机质量档位关闭实时反射、降低 MSAA、粒子和逐像素灯数量；PCVR/捕获档位保留更高质量。
- 不新增联网资产或第三方插件；项目已有的内置 Bloom 资源用于轻量后处理。

## 验证重点

1. Tuanjie Console 无本次改动引入的编译错误。
2. `ChemVR/Visual Quality/Validate Scene` 报告无 SRP 绑定、粉 Shader 和空材质槽。
3. 主场景至少包含 Reflection Probe、Light Probe Group 和 Built-in 后处理组件。
4. PCVR 与 Android 构建仍需在目标设备上完成双目和帧率实测。
