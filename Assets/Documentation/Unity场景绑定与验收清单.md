# ChemVR Unity 场景绑定与验收清单

本文用于把“代码已实现”推进到“场景可运行”。后端与 Unity 脚本已完成编译验证，剩余工作主要在 Unity Editor 中绑定资源、预制体和 VR 设备联调。

## 1. 目标闭环

```
VR 操作
  -> 上传操作/视觉检测
  -> AI 判定危险
  -> VR 内分级警告
  -> 学生选择“继续体验/取消”
  -> 后端记录 studentProceeded
  -> 学生语音/文字向 AI 提问
  -> 提交成绩
  -> 教师端 dashboard/报告
```

## 2. 启动顺序

1. 先启动后端：
   - 开发环境：进入 `chemvr-springboot`，执行 `mvn spring-boot:run`
   - 验证：浏览器打开 `http://localhost:8080/` 能看到教师端看板
   - 健康检查：`http://localhost:8080/api/vr/system/status` 应返回 JSON
2. 再打开 Unity 工程：
   - 版本建议：Unity 2022.3 LTS
   - 项目根目录：当前工程根目录
   - 首次导入后等待包依赖和脚本编译完成

## 3. 一键场景搭建（推荐）

推荐直接使用 Unity Editor 菜单，无需手动挂脚本：

1. 打开目标场景。
2. 执行 `Tools > VR化学实验室 > 1. 一键配置VR场景 (Full VR Setup)`。
3. 执行 `Tools > VR化学实验室 > 10. 检查VR场景完整性`，按输出补缺。
4. 保存场景后进入 Play Mode 验证。

该流程会自动完成：

- 创建或复用 XR Origin、EventSystem、XR Interaction Manager。
- 在 `LabManager` 上补齐核心组件，包括视觉识别、语音识别、AI 问答、危险监控和实验流程控制。
- 生成完整世界空间 UI：实验选择、步骤引导、危险警告、AI 问答、语音面板、完成页。
- 自动绑定上述 UI 引用，不需要再逐个拖拽。

轻量备用方式：仍可在空物体挂载 `Assets/Scripts/LabSetupWizard.cs`，右键执行其 ContextMenu。但推荐优先使用 `Tools > VR化学实验室` 菜单。

## 4. 需要重点人工确认的引用

自动生成已绑定绝大多数字段。如果你使用自己的 UI/预制体，或自动生成后仍看到缺失，请按下面表格核对：

| 组件 | 关键引用 | 说明 |
| --- | --- | --- |
| `ExperimentFlowController` | `guidancePanel`, `selectionPanel`, `completePanel` | 步骤引导、实验选择、完成页 |
| `ExperimentFlowController` | `stepTitleText`, `stepDescriptionText`, `stepProgressBar`, `completeScoreText` | 分数与进度显示 |
| `ExperimentMonitor` | `warningText`, `visualWarningUI`, `progressPanel`, `scoreText` | 警告与监控信息 |
| `DangerWarningController` | `warningPanel`, `criticalPanel`, 对应按钮和文本 | 学生“继续/取消”选择 |
| `AIQuestionAnswering` | `textInputField`, `answerDisplay`, `statusText` | 文字提问与回答显示 |
| `VoiceRecognitionManager` | `recognizedTextDisplay`, `statusDisplay`, `recordingIndicator` | 语音识别反馈 |
| `ComputerVisionRecognizer` | `leftHand`, `rightHand`, `headTransform` | VR 手部和头部追踪 |
| `VRWorldSpaceUI` | `mainCanvas`, `scoreValueText`, `stepText`, `qaPanel` | 世界空间 HUD |

检查方式：运行 `Tools > VR化学实验室 > 10. 检查VR场景完整性`，直到没有“未绑定”警告。
## 5. VR 场景手动验收项

以下项目无法仅靠 `dotnet build` 验证，需要在 Unity Editor Play Mode 或真机完成。

- [ ] 打开场景后控制台无红色脚本错误
- [ ] `AppConfig` 的 `serverUrl` 能访问当前后端
- [ ] 实验选择页能列出默认 8 个中文实验
- [ ] 选择“酸稀释与中和反应”后出现步骤引导
- [ ] VR 手柄能抓取烧杯和试剂瓶
- [ ] 水入酸操作触发 `CRITICAL/WARNING` 警告
- [ ] 警告面板出现“取消 / 继续体验”按钮
- [ ] 点击“继续体验”后，教师端日志显示 `studentProceeded = true`
- [ ] 点击“取消”后，教师端日志显示 `studentProceeded = false`
- [ ] 语音说出“浓硫酸怎么稀释”，AI 回答面板出现答案
- [ ] 麦克风不可用时，文字提问仍可返回答案
- [ ] 完成实验后成绩提交成功，教师端 dashboard 可查到记录
- [ ] 教师端“智能问答学情”页显示提问总量、识别准确率、高频主题和最近提问
- [ ] Quest/PICO 真机上视角、手柄射线、震动反馈正常

## 6. 验收用例

| 用例 | 操作 | 期望结果 |
| --- | --- | --- |
| 水入酸危险识别 | 将水倒入浓硫酸 | 危险警告，要求确认 |
| 酸入水安全操作 | 将浓硫酸缓慢倒入水 | 安全通过或提示正确搅拌 |
| 学生继续危险 | 在警告面板选择继续 | 播放危险后果，后端记录 `true` |
| 学生取消危险 | 在警告面板选择取消 | 停止操作，后端记录 `false` |
| AI 文字问答 | 输入“中和反应是什么” | 返回包含 H⁺ + OH⁻ → H₂O 的答案 |
| AI 语音问答 | 按住录音说出“酚酞变色范围” | 识别文本并显示答案 |
| 问答学情记录 | 学生完成一次文字提问 | 教师端“智能问答学情”页出现该提问记录 |
| 视觉危险 | 将容器倾斜超过阈值 | 视觉服务返回 `dangerAlerts`，VR 内触发警告 |
| 成绩提交 | 完成全部步骤 | 教师端 dashboard 分数与完成步骤正确 |

## 7. 常见问题

- **场景配置缺失**：先执行 `LabSetupWizard > 1`，再手动绑定第 4 节引用。
- **语音无反应**：确认 `AppConfig.speech` 路径为 `/api/vr/speech/recognize`，并确认后端 `speech/status` 返回可用状态。
- **视觉警告不出现**：检查 `ComputerVisionRecognizer` 的 `leftHand/rightHand` 是否绑定到 XR 控制器。
- **真机连不上后端**：将 `serverUrl` 改为电脑局域网 IP，例如 `http://192.168.1.100:8080`，并确保防火墙放行 8080。
- **H2/MySQL 切换**：开发用 H2；生产按 `application-prod.properties` 修改后启动。

## 8. 当前仍建议人工完成

- Quest/PICO 真机安装与手部追踪联调
- 实际麦克风权限与中文语音识别准确率调优
- 实际摄像头/OpenCV 帧数据上传与延迟调优
- 危险后果的粒子/音效/视觉表现按实验逐项打磨
- 教师端看板真实课堂数据压测与权限控制

## 9. 构建场景与验收脚本

- Build Settings 已预置实验室场景和 `SampleScene`，可在 Unity 的 File > Build Settings 中确认。
- 新增菜单 `Tools > VR化学实验室 > 12. 创建并保存完整 ChemVR 场景`，用于基于实验室场景生成 `ChemVRMain.unity` 并写入构建列表。
- 真机联调请按 `Assets/Documentation/真机验收脚本.md` 逐项记录实测结果和证据。

## 10. Android 真机权限与局域网访问

APK 构建前需确认以下前置配置，否则真机语音/摄像头会失败：

- [ ] `Assets/Plugins/Android/AndroidManifest.xml` 存在，包含：
  - [ ] `INTERNET`
  - [ ] `ACCESS_NETWORK_STATE`
  - [ ] `RECORD_AUDIO`
  - [ ] `CAMERA`
  - [ ] `android:usesCleartextTraffic="true"`
- [ ] `VoiceRecognitionManager` 首次录音会弹出麦克风权限，拒绝后不重复弹窗。
- [ ] `ComputerVisionRecognizer` 摄像头采集前会弹出摄像头权限，拒绝后不重复弹窗。
- [ ] Unity `AppConfig.serverUrl` 使用局域网 IP，而非 `localhost`。
- [ ] 电脑防火墙已放行后端端口，Quest/PICO 能访问系统状态接口。

常见失败排查：

- 无法连接后端：检查是否仍使用 `localhost`，并确认 Android 清单允许明文 HTTP。
- 录音无波形：确认首次启动时允许麦克风；若曾拒绝，请到系统设置中重新授权。
- 摄像头黑屏：确认首次启动时允许摄像头；若曾拒绝，请到系统设置中重新授权。
