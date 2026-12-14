

## Codely Structured Memories

### User

### Feedback

### Project
- [2026-10-28 20:39:43] ChemVR 当前冲刺方向：学校大创演示，PCVR 化工实验/危化品安全实训，目标约一个月；优先完成真实头显闭环和可验证教学证据，同时打磨旗舰演示视觉。本地 `.codely-cli/extensions/TJGenerators/Packages/cn.tuanjie.ai.generators/package.json` 当前存在，但 `Packages/packages-lock.json` 未记录该依赖，需在 Tuanjie 编辑器确认 UPM 解析；此前“该 package.json 缺失”的记录已过时。
- [2026-10-28 21:13:44] 2026-10-28 实测开发机为 NVIDIA GeForce RTX 5070 Laptop GPU + AMD Ryzen 9 8945HX；ChemVR Windows Player 当前使用 SteamVR/OpenXR，但本次启动日志报 XR_ERROR_FORM_FACTOR_UNAVAILABLE，且 vrserver/vrmonitor 未运行，因此 PCVR 头显与帧率尚未验收。此信息用于后续质量档位与设备验证。
- [2026-10-29 16:18:57] 2026-10-29：在 ChemVRMain 编辑器运行时诊断中确认 VR 输入阻塞点：EventSystem 启用 InputSystemUIInputModule、XRUIInputModule 为 disabled；VR_LabUI 世界空间 Canvas 的 TrackedDeviceGraphicRaycaster 为 disabled、GraphicRaycaster 为 enabled。左右 XRRayInteractor 的 UI Press Reader 指向 XRI Default Input Actions，但对应动作在诊断时未启用。后续应优先修复 XRUIInputModule + TrackedDeviceGraphicRaycaster + XRI UI action map，并在 SteamVR/OpenXR 真正 Ready 后验收；不要把桌面 F9 捕获通过当作头显通过。

### Reference

