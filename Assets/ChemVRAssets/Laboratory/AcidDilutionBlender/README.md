# 酸稀释与中和：Blender 资源包

- 源工程在项目根目录外层的 `BlenderSource/AcidDilution/`；Unity `Assets` 中只放 FBX、预览图和运行时资源。
- `AcidDilutionLabware.fbx` 是总模型库，含独立命名的台柜、台面、烧杯、量筒、玻璃棒、温度计和三种试剂瓶网格。
- 同目录另有同名独立 FBX，便于单独替换或复用每件器材。
- `Assets/Resources/ChemVR/VFX/Blender/` 中的三个 FBX 含 Blender 烘焙的短动画：`AcidIntoWater`、`WaterIntoAcidSplash`、`NeutralizationBlend`。
- `Previews/AcidDilution_ReviewBoard.png` 汇总同视角前后对照和三段反应关键帧。

模型与反应网格由 `BlenderPilot/BuildAcidDilutionPackage.py` 生成；复核图由 `BlenderPilot/ComposeAcidDilutionReview.py` 生成。执行模型绑定需在 Tuanjie 导入资源后运行菜单 **ChemVR > Blender > Bind Acid Dilution Models**。绑定工具仅替换 MeshFilter 与对应材质，保留原物体、交互脚本和碰撞体。

反应资源由 `ReactionVisualDirector` 根据既有 reaction id 加载。液体类型、温度、安全流程和评分仍来自现有实验系统。
