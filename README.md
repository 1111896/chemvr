# ChemVR 智慧化学实验平台

面向高风险化学实验的 AI + VR 虚拟仿真教学系统。学生通过 VR 完成实验操作，AI 在后台持续监测操作过程；识别到潜在危险时立即给出分级警告，学生确认风险后仍可选择继续体验危险后果。实验过程中学生可随时向 AI 提问，教师端提供成绩、危险事件与学情分析看板。

## 核心能力

- **VR 实验操作**：基于 Unity + XR Interaction Toolkit 的沉浸式化学实验操作。
- **AI 危险监测**：对浓硫酸稀释、钠与水反应、氯气制备等高风险操作进行实时分级预警（提示 / 警告 / 危险）。
- **危险自主选择**：学生收到警告后可选择“取消”或“继续体验”，选择结果会记录到后端日志。
- **智能问答**：内置离线化学知识库，支持文本与语音提问，覆盖浓硫酸、中和反应、沉淀、氧化还原、焰色反应等知识点。
- **计算机视觉识别**：OpenCV 进行颜色区域、液位、容器倾角、手部距离等分析。
- **语音识别**：本地 Vosk 中文模型 + 流式识别接口，支持命令识别与提问识别。
- **教学统计**：教师端危险统计、成绩查询、操作日志、学生个人报告与危险分析。

## 当前验证状态

- 后端：`mvn -q test` 与 `mvn -q -DskipTests package` 均通过，Java 21 环境；集成测试含真实 JPEG 视觉帧。
- Unity：`Assembly-CSharp.csproj` 与 `Assembly-CSharp-Editor.csproj` 均编译通过，0 个错误。
- 结题 PPT：共 12 页，已逐页预览检查，无页面级排版问题。
- 一键复核：`powershell -ExecutionPolicy Bypass -File scripts\verify.ps1`，自动执行后端测试/打包与 Unity C# 编译。
- 运行冒烟：`powershell -ExecutionPolicy Bypass -File scripts\smoke.ps1`，启动打包后服务并实测危险识别、自主选择、文本/离线问答、真实 JPEG 视觉帧、语音状态与教师端学生报告。
- 冒烟脚本新增安全操作对照：验证“将浓硫酸倒入水”返回 `OK`，并断言“继续体验/取消”选择均写入危险日志。
- 局域网准备：`powershell -ExecutionPolicy Bypass -File scripts\prepare-lan.ps1 -Start`，自动打包、显示本机 IPv4、提示防火墙命令并可选启动面向 Quest/PICO 的后端。
- APK 构建：`powershell -ExecutionPolicy Bypass -File scripts\build-apk.ps1`，调用 Unity 批处理生成 `Builds\Android\ChemVR.apk`；需本机 Unity 已激活并安装 Android Build Support。
- 真机：Quest/PICO 安装、真实麦克风、真实摄像头与局域网联调仍需人工验收，按 `Assets/Documentation/真机验收脚本.md` 记录。

### VR 实验室 Bug 修复（2026-09-24）

- **GUID 机制澄清**：团结引擎启用了 GUID 加密授权（`com.unity.editor.guid.encryption`）。新建脚本 `.meta` 中的 `guid` 为加密 base64，属正常加密态；引擎内部与场景/预制体引用使用解密后的标准 32 位十六进制 guid，二者由引擎映射对应。
- **脚本同名化**：Unity 仅序列化与文件同名的 MonoBehaviour。已将混写在其它文件中的类拆为独立同名文件：`SolidSource.cs`、`SolidSink.cs`（出自 Scoopable.cs）、`UIThemeManager.cs`（出自 VRUIStyle.cs）、`ReagentLabelBillboard.cs`（出自 RuntimeLabBuilder.cs）、`ShowcaseRuntimeRepair.cs`（出自 VRShowcaseDirector.cs）。
- **一键重挂组件**：菜单 `Tools/VR化学实验室/0. 一键修复全部`（批处理 `ChemistryLab.EditorTools.ChemVRRepairAll.BatchRunAll`），串行重挂器材工位、倾倒、音频、手部、Shader 各系统组件。
- **结果（引擎自身审计）**：151 个预制体与主场景 `ChemVRMain.unity` 的 missing script 总数为 **0**；`Assembly-CSharp` 与 `Assembly-CSharp-Editor` 两个程序集编译 **0 错误**。氯气工位药勺 `Scoopable`、粉末源 `SolidSource`、烧瓶接收端 `SolidSink` 均已正确挂载；10 个试剂瓶/酒精灯预制体悬空的 `PourReceiver` 已重挂修复。
- 审计/修复工具：`Assets/Editor/Quest/ChemVRMissingAudit.cs`（`BatchAudit` / `BatchResolveDangling` / `BatchFixReagentPrefabs`）。

## 技术栈

- 前端/VR：Unity 2022.3 LTS、XR Interaction Toolkit、TextMeshPro
- 后端：Spring Boot 3.2.4、Spring Data JPA、H2 / MySQL
- AI 能力：OpenCV 4.9、Vosk 0.3.45（中文离线语音识别）、离线知识库

## 目录结构

```text
My project (1)
├── Assets/                  # Unity 工程资源与脚本
│   └── Scripts/
│       ├── AI/              # 问答、视觉、语音、危险预警、实验监控
│       ├── Chemistry/       # 化学反应与液体容器逻辑
│       ├── Core/            # 全局配置、模型、服务定位器
│       ├── Interaction/     # 倾倒、搅拌、物理稳定、触觉
│       ├── Menu/            # 主菜单与场景切换
│       └── UI/              # VR 世界空间 UI
├── chemvr-springboot/       # Spring Boot 后端
│   ├── src/main/java/com/example/chemvr/
│   │   ├── controller/      # REST API
│   │   ├── service/         # 业务与 AI 服务
│   │   ├── model/           # JPA 实体
│   │   ├── repository/      # Spring Data JPA 仓库
│   │   └── exception/       # 全局异常处理
│   ├── src/main/resources/  # 配置与教师端静态页面
│   └── models/              # Vosk 中文模型（需自行下载或已存在）
├── scripts/                 # 一键验证、运行冒烟、局域网准备脚本
├── Assets/Documentation/    # 真机验收、演示脚本与完成度审计
├── outputs/                 # 结题 PPT、真机验收表等交付物
└── README.md
```

## 后端运行

### 环境要求

- JDK 17 或 21
- Maven 3.9+
- Vosk 中文模型（可选，缺失时语音识别进入降级模式）

### 1. 准备语音模型

从 Vosk 官方下载 `vosk-model-small-cn-0.22`，解压到：

```text
chemvr-springboot/models/vosk-model-small-cn-0.22/
```

目录应包含 `am/`、`conf/`、`graph/`、`ivector/` 等子目录。

### 2. 开发环境启动

```bash
cd chemvr-springboot
mvn spring-boot:run
```

默认使用 H2 内存数据库，服务地址为 `http://localhost:8080`，H2 控制台为 `/h2-console`。

### 3. 测试与打包

```bash
mvn test
mvn clean package
java -jar target/chemvr-springboot-1.0.0.jar
```

生产环境可切换 MySQL：

```bash
mvn spring-boot:run -Dspring-boot.run.profiles=prod
```

生产配置位于 `src/main/resources/application-prod.properties`，运行前请修改数据库账号密码。

## Unity 客户端配置

1. 使用 Unity 2022.3.62f3c1 或更高 2022.3 LTS 版本打开项目根目录。
2. 在 `Resources` 下创建或编辑 `AppConfig` 资产，配置后端 `serverUrl`、学生 `studentId` 等。
3. 若未配置，脚本默认连接 `http://localhost:8080`；部署到 Quest/PICO 等设备时请改为局域网内后端 IP。

## 结题交付文档

- `Assets/Documentation/Unity场景绑定与验收清单.md`：Unity 场景绑定、一键配置与手动验收项。
- `Assets/Documentation/真机验收脚本.md`：VR、危险闭环、语音、视觉、学情与局域网真机验收脚本。
- `Assets/Documentation/结题演示脚本.md`：结题答辩每页讲稿、VR 演示步骤、异常兜底和常见答辩问题。
- `Assets/Documentation/结题报告大纲.md`：结题报告章节结构、写作重点、证据清单与撰写建议。
- `Assets/Documentation/项目完成度审计.md`：原始目标到证据的逐项映射，明确机器已验证与真机待验收边界。
- Assets/Documentation/省级优秀大创提升方案.md：省级优秀评审对标、创新点、量化结论与短期成果清单。
- `outputs/019ffa30-1095-7a50-83ee-eebc90a05084/ChemVR结题答辩.pptx`：结题答辩 PPT。
- `outputs/019ffa30-1095-7a50-83ee-eebc90a05084/ChemVR真机验收表.xlsx`：真机逐项验收记录表。
## 主要 API

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| POST | `/api/vr/uploadOperation` | 上报实验操作并返回危险判定 |
| POST | `/api/vr/progress` | 上报 VR 当前步骤、进度和成绩快照 |
| POST | `/api/vr/submitScore` | 提交实验成绩 |
| POST | `/api/vr/qa` | 智能问答 |
| POST | `/api/vr/qa/offline` | 离线知识库问答 |
| POST | `/api/vr/danger/check` | 危险操作检测 |
| POST | `/api/vr/danger/report` | 记录危险事件及学生选择 |
| POST | `/api/vr/speech/recognize` | 音频语音识别 |
| POST | `/api/vr/speech/stream/start` | 开始流式语音识别 |
| POST | `/api/vr/speech/stream/chunk` | 上传流式音频块 |
| POST | `/api/vr/speech/stream/end` | 结束流式识别 |
| POST | `/api/vr/vision/upload` | 上报视觉数据 |
| POST | `/api/vr/vision/analyze` | OpenCV 图像分析 |
| POST | `/api/vr/vision/frame` | OpenCV 帧分析 |
| GET | `/api/teacher/dashboard` | 教师端总览 |
| GET | `/api/teacher/student/{studentId}/report` | 学生个人报告 |
| GET | `/api/teacher/dangerAnalysis` | 危险事件分析 |
| GET | `/api/teacher/realtime` | 返回 VR、AI、Web 三层联动快照与统一时间线 |
| GET | `/api/teacher/realtime/stream` | SSE 实时事件流；VR 上报进度、AI 拦截/选择、问答时即时通知教师端，断线自动回退快照轮询 |

教师端静态看板默认位于 `http://localhost:8080/`。

## 当前改进

- 初始化数据幂等，避免持久化数据库重复插入，并预置 8 个中文实验与 3 名学生。
- 初始数据初始化由“全建或全跳”改为按实验名称与学生学号逐项补齐，避免部分已有数据时漏建。
- 危险事件新增 `studentProceeded` 字段，完整记录“确认继续”选择；教师端可查看该选择。
- 危险识别支持空格/标点归一化与常见同义表述，如“向浓硫酸中加水”。
- 上传操作增加入参校验，成绩增加 0~满分范围校验。
- 新增全局异常处理，统一返回 JSON 错误。
- 关闭 JPA Open Session in View，消除长事务警告。
- 移除重复 `org.json` 依赖，避免运行时冲突。
- 优化智能问答相关度计算，移除无效示例链接。
- Unity 客户端视觉、语音接口统一从 `AppConfig` 读取，并将危险选择与成绩/操作字段对齐后端接口。
- 修复浓硫酸稀释顺序判定，明确区分“水入酸”与“酸入水”，并同步 `HasReaction` / `GetReactionResult`。
- 修复 `LiquidType.DiluteSulfuric` 枚举名错误，当前 Unity C# 脚本已通过本机编译检查。
- 重构 Unity 计分逻辑：按步骤权重归一化到满分，`ExperimentFlowController` 为唯一计分源，监控端不再逐帧累加；危险次数可正确提交。
- 后端成绩提交增加空值、学生 ID、实验 ID 校验。
- 新增端到端集成测试，覆盖“危险上报 → 学生选择 → AI 问答 → 成绩提交 → 教师报告”完整闭环。
- Unity 场景搭建向导支持一键补齐核心服务组件，并提供“检查场景配置”诊断入口。
- 修复 Unity 语音接口路径、语音提问直达 AI、语音重置命令等串联问题。
- 新增 `Assets/Documentation/Unity场景绑定与验收清单.md`，指导场景绑定与真机验收。
- Editor 一键场景配置升级：`Tools > VR化学实验室` 现在会自动补齐视觉/语音组件，并生成实验选择、步骤引导、危险警告、AI 问答、语音面板与完成页，同时自动绑定脚本引用。
- 场景完整性检查扩展为组件与 UI 引用级别，缺失项会逐条提示。
- 新增 AI 问答日志：文字、离线、语音和流式语音提问均会记录问题、答案、实验 ID、来源与准确率。
- 教师端“智能问答学情”页新增提问总量、识别准确率、高频主题和最近提问列表。
- 教师端预览提问使用 `teacher_preview` 来源标记，不再混入学生提问总量、准确率与问答日志统计。
- OpenCV 帧分析接口统一为 `frameData + width + height + context`，Unity 端发送真实摄像头画面，后端按 JPEG 解码。
- 语音识别后端支持 WAV 音频解码并统一为 16kHz 单声道 PCM，Unity 麦克风录音可直接识别。
- 智能问答在匹配前归一化空格与标点，语音识别带空格的结果也能命中浓硫酸、中和反应等知识条目。
- Build Settings 已预置实验室场景；新增编辑器菜单一键生成并保存 `ChemVRMain.unity`。
- 新增 `Assets/Documentation/真机验收脚本.md`，用于真机逐项验收并记录证据。
- OpenCV 视觉颜色分布补充粉色（酚酞遇碱变红）检测区间，修复该分支无法命中的问题。
- 危险识别增强空格、标点与常见中文标点归一化，并新增对应单元测试。
- Unity 视觉识别改为同时追踪液体器材与非液体工具（玻璃棒、滴管、酒精灯等），不再只依赖 `LiquidContainer`。
- Unity 语音流式启动增加取消竞态保护，用户快速开始/取消时不会产生迟到录音。
- 修复 Unity 端浓硫酸稀释顺序判定反向的问题：酸入水为安全放热，水入酸为危险喷溅，与后端危险规则保持一致。
- Unity 语音命令解析改为仅在危险确认状态下拦截“确认/取消”，避免“继续实验”被误判为危险确认。
- Unity 危险倾倒改为先拦截并等待学生选择：选择“继续”才实际混合并体验后果，选择“取消”则不发生危险混合。
- Unity 学习模式切换和提示请求新增过程埋点，作为 utonomous_mode / hint_requested 操作日志上传，教师端可追溯自主学习行为。
- 教师端新增“VR · AI · Web 三层联动”面板：以同一学生/实验为主键聚合 VR 进度快照、AI 危险事件/学生选择、AI 问答和 Web 刷新时间，并按时间倒序展示统一时间线。
- `/api/teacher/realtime` 新增 `integration` 对象；端到端测试与 `scripts\smoke.ps1` 均验证了进度上报、危险选择和问答可在同一对象中回溯。
- 新增 `/api/teacher/realtime/stream` SSE 通道：VR/AI 事件发生后主动通知教师端，教师网页立即拉取权威快照；EventSource 不可用或断线时自动回退原有 3 秒轮询，不改变 Unity 离线可运行能力。

## 真机权限与局域网准备

真机 APK 已补充 Android 清单和运行时权限请求：

- `Assets/Plugins/Android/AndroidManifest.xml`
  - 声明 `INTERNET`、`ACCESS_NETWORK_STATE`、`RECORD_AUDIO`、`CAMERA`
  - 声明麦克风/摄像头为可选硬件，避免无摄像头的设备无法安装
  - 设置 `android:usesCleartextTraffic="true"`，允许访问局域网 HTTP 后端
- `Assets/Scripts/AI/VoiceRecognitionManager.cs`
  - 录音前请求 Android 麦克风权限，拒绝时给出明确提示，不重复弹窗
- `Assets/Scripts/AI/ComputerVisionRecognizer.cs`
  - 摄像头帧采集前请求 Android 摄像头权限，拒绝后停止本次采集并避免高频重试

真机联调顺序：

1. 构建 APK：`powershell -ExecutionPolicy Bypass -File scripts\build-apk.ps1`（脚本会先检查 Android Build Support）
2. 运行 `powershell -ExecutionPolicy Bypass -File scripts\prepare-lan.ps1 -Start`
3. 在 Quest/PICO 首次进入实验时，允许麦克风和摄像头权限
4. 将 Unity 的 `AppConfig.serverUrl` 改为电脑局域网地址
5. 按 `Assets/Documentation/真机验收脚本.md` 完成语音、视觉、危险闭环和局域网验收
## 一键查看最新 VR 演示

首次编辑 `chemvr-launch.json`，确认团结引擎路径和演示分辨率。之后双击 `ChemVR-Init.cmd`：工具会检查 `Assets`、`Packages` 和 `ProjectSettings`，发现项目比 Windows 演示包更新时自动构建，然后打开最新 VR。进入窗口后按 `F8` 播放交互演示，按 `F9` 播放自动录制的逐步骤演示。

生成并校验五张证据帧：

```powershell
.\ChemVR-Init.cmd capture
```

查看并校验当前配置：

```powershell
.\ChemVR-Init.cmd configure
```

查看构建是否过期及原因：

```powershell
.\ChemVR-Init.cmd status
```

强制重新构建或只校验证据帧：

```powershell
.\ChemVR-Init.cmd rebuild
.\ChemVR-Init.cmd verify
```
