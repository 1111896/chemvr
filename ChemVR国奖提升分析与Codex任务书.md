# ChemVR 国奖提升分析报告 + Codex 任务书

> 分析范围：`Assets/Scripts`（38 个 C# 文件）、`chemvr-springboot/src`（Java 源码与测试）、`scripts`、`Assets/Documentation`、README 等，全部为只读审阅，**未修改任何项目文件**。
> 评分为基于仓库证据的专家评估（0–10 分），非实测数据；代码行数为实际统计。

---

## 一、结论先行

项目底子不差：危险自主选择机制是真创新点，机器验证闭环（mvn test + smoke 20+ 断言 + 集成测试）做得比多数省级项目扎实，文档/证据意识也强。

但按**国奖**标准，卡在四块硬伤，按致命程度排序：

1. **"AI"名不副实** —— 全仓库没有任何大模型/机器学习接入，"AI 问答"是子串匹配，"AI 危险监测"是硬编码规则匹配。评委技术组一追问"用的什么模型"就会穿帮。
2. **零真实用户数据** —— 所有"教学价值"结论都来自机器自测，没有学生试用、前后测、识别准确率、教师反馈，无法证明"有效果"。
3. **真机验收全空** —— Quest/PICO、真实麦克风/摄像头、局域网联调全部"待验收"，23 项验收表未填，完成度存疑。
4. **工程规范缺位** —— 无 git 仓库、无 CI、Unity 无自动化测试；教师端 API 无鉴权、CORS 全开，学生成绩/日志任何人可读。

一句话：**省级比"做了没有"，国级比"是真 AI 还是演示、效果能不能证明、工程能不能推"。** 后三件事正是现在的分水岭。

---

## 二、做得不好的地方（9 项，带证据）

### P0-1｜AI 名不副实 —— 最大战略风险
| 项 | 证据 |
| --- | --- |
| 无任何 LLM/大模型接入 | 全仓库检索 `gpt/openai/deepseek/qwen/llm/大模型/apiKey`：0 处真实接入 |
| 问答=关键词匹配 | `SmartQAService.java`（624 行）42 条知识库**硬编码在 Java 构造器**；回答靠 `calculateRelevance()` 的 `contains()` 子串打分；`accurate = bestScore >= 2`，阈值随意 |
| 危险监测=子串匹配 | `DangerMonitorService.java` 56 条规则 + 7 个别名，纯 `normalized.contains()` |
| 知识库有重复条目 | "焰色反应"×2、"原电池"×2、"蒸馏"×2、"氧化还原/氧化还原反应"并存，命中结果不确定 |
| 风险 | 申报书写"AI 智能问答""AI 危险监测"，国家级评审第一追问就是模型与算法；"关键词匹配=AI"是省级材料里最容易被一击致命的表述 |

### P0-2｜零真实用户数据，教学价值无法证明
| 项 | 证据 |
| --- | --- |
| 全部验证为机器自测 | `mvn test`、`smoke.ps1`、集成测试均无真实学生参与 |
| 教学价值项全部"待观察" | `项目完成度审计.md`：自主学习、课堂效果、教师减负均标注"待真机验收/待观察" |
| 无任何量化效果 | 无前后测、无任务完成时间、无错误率变化、无识别准确率、无教师访谈 |

国奖评审第一问："效果如何、有没有数据"。现状只能答"已具备采集能力"——这是省级话术，不是国级话术。

### P0-3｜真机验收全空
- `Builds` 仅 Windows 包；无 Android APK（构建脚本依赖本机 Unity 激活）。
- Quest/PICO 安装、手柄交互、真实麦克风识别、真实摄像头帧、局域网延迟：全部"待人工验收"。
- 评审看"完成度"时，演示只能给 Windows 镜像 + 预录视频，设备侧证据为零。

### P1-4｜教师端无鉴权 + CORS 全开 + 数据易失
- `TeacherApiController`、`VRApiController` 均 `@CrossOrigin(origins = "*")`，pom.xml 无 Spring Security。
- 教师端 dashboard/学生报告/危险日志接口**任何人可读**——与"学生隐私、数据脱敏"的叙事直接矛盾。
- `application.properties`：H2 内存库 + `ddl-auto=create-drop`，重启数据全丢（生产切 MySQL 但未验证）。

### P1-5｜规则与知识库硬编码，双端双实现
- 危险顺序判定在 Unity（`ChemicalReaction.cs`/`PourableLiquid.cs`）与后端各有一套，README 记载**已修过两次反向 bug**（"修复浓硫酸稀释顺序判定反向的问题"）——证明双实现必然漂移。
- 新增实验/规则/知识条目 = 改源码重编译，与"可配置可推广"的国奖叙事冲突。

### P1-6｜代码质量：巨型类 + 逻辑重复
- 后端：`TeacherApiController` 628 行、`VRApiController` 573 行、`SmartQAService` 624 行；`answer()` 与 `answerOffline()` 检索逻辑整段重复。
- Unity：`AutoPourDemo.cs` 1032 行、`ComputerVisionRecognizer.cs` 1024 行、`DesktopDemoController.cs` 980 行。
- `uploadOperationSimple` 绕过主流程入参校验。
- 影响：演示现场改 bug 成本高；答辩问"代码架构"拿不出分层。

### P1-7｜无 git、无 CI、Unity 无测试
- 根目录**无 .git**（`git log` 直接报 not a repository）。
- 后端 7 个测试文件共 38 个 `@Test`（集成测试较扎实）；Unity C# 零自动化测试。
- 影响：无法展示工程管理能力；版本回溯、协作、回归全部缺失。

### P2-8｜可复现性细节
- README 要求手动下载 Vosk 模型（目录实际已存在，但无自动校验/下载脚本），换机器跑不起来。
- APK 构建依赖本机 Unity 许可证与 Android Support，无构建产物兜底。

### P2-9｜材料多而散，口径不统一
- README 234 行，"当前改进"流水账 20+ 条无优先级。
- 知识库口径：README/系统状态写"39 条"，源码实际 42 条 put（含重复）——答辩引用数字前必须先统一。
- 文档十余篇各说各话，缺少一份"总—分"的主叙事（好在已有 `结题报告大纲.md` 可作主线）。

---

## 三、改进路线图

| 优先级 | 任务 | 谁做 | 关键产出/验收 |
| --- | --- | --- | --- |
| **P0** | 真机验收 + 证据采集 | 你（人工） | Quest/PICO 录屏、语音 10 人×20 句准确率、摄像头延迟、局域网延迟；填满 `ChemVR真机验收表.xlsx` |
| **P0** | 教学实证实验 | 你（需教师配合） | 6–10 名学生：前后测 + 任务完成时间 + 错误率变化 + 问卷 + 教师访谈；产出可写进申报书的量化结论 |
| **P0** | LLM/RAG 升级（离线可降级） | Codex 为主，你部署 | 真 AI 问答通道（本地 Ollama+Qwen 或向量检索），答辩可演示"大模型回答 + 离线兜底"双路径 |
| **P0** | 成果物补齐 | 你为主，Codex 辅助起草 | 软著（代码即材料）、实用新型/发明专利（危险自主选择机制）、论文雏形（教育技术方向） |
| **P1** | 教师端鉴权 + 数据脱敏 + CORS 收紧 | Codex | 登录 + 401 + 脱敏 + 演示模式开关；集成测试覆盖 |
| **P1** | 危险规则/知识库配置化 + 双端对账 | Codex | JSON 规则 + 否定语义 + 对账脚本 `check-rule-consistency.ps1` |
| **P1** | 代码重构拆分 + Unity 测试工程 | Codex | 大文件拆分、DTO 分层、NUnit 用例 ≥5 |
| **P1** | git 初始化 + CI | Codex | 规范提交 + `scripts/ci.ps1`（后端 test/package + Unity 编译 + smoke） |
| **P1** | 可复现性 | Codex | Vosk 模型自动校验/下载脚本；APK 构建脚本补强 |
| **P2** | 材料整合 | 你 + Codex 辅助 | 报告按"问题—方法—实现—验证—价值—展望"主线重写；统一数字口径；答辩视频补头显实拍 |

---

## 四、给 Codex 的高标准任务书（可直接复制）

````markdown
# ChemVR 国奖冲刺：代码侧改进任务书

## 角色与目标
你是资深全栈工程师 + 大学生竞赛技术顾问。项目 ChemVR（AI+VR 高危化学实验虚拟仿真教学系统）现为省级优秀，目标国奖。你的职责：在不破坏任何已验证功能的前提下，把代码工程质量提升到国家级竞赛标准。你只负责代码侧工程改进；真机验收、教学数据采集、软著/论文申报由人工完成，不在你的范围内。

## 项目背景（已核实，直接采信）
- 结构：Unity 2022.3 LTS VR 客户端（Assets/Scripts，38 个 C# 文件）+ Spring Boot 3.2.4 后端（chemvr-springboot，Java 17）+ 教师端静态看板（chemvr-springboot/src/main/resources/static/index.html）。
- 现有能力：VR 实验操作；危险规则监测（DangerMonitorService.java 56 条硬编码规则 + 7 个别名）；学生"继续/取消"自主选择并落库；关键词匹配问答（SmartQAService.java 42 条硬编码知识）；OpenCV 视觉；Vosk 离线语音；教师端学情看板 + SSE 实时联动。
- 验证基线（必须持续通过）：
  - cd chemvr-springboot && mvn -q test
  - cd chemvr-springboot && mvn -q -DskipTests package
  - powershell -ExecutionPolicy Bypass -File scripts\verify.ps1
  - powershell -ExecutionPolicy Bypass -File scripts\smoke.ps1  （20+ 断言，覆盖 DANGER/OK、proceed/cancel 落库、问答、视觉帧、教师报告、integration 时间线）
  - dotnet build Assembly-CSharp.csproj --no-restore（0 错误）
  - dotnet build Assembly-CSharp-Editor.csproj --no-restore（0 错误）

## 硬约束（不可违背）
1. 不破坏任何已通过测试的行为：smoke.ps1 全部断言必须继续通过。
2. 保持"全离线可用"能力：任何新增 AI 能力必须有离线降级路径，云端 API 不得设为唯一通道。
3. 不改实验内容、危险扣分（-5/-15/-30）、评分逻辑的对外语义；只允许重构实现。
4. 不修改已有 API 的路径与响应字段（向后兼容）；不修改 README/已有文档/PPT；不删除任何现有文件。
5. 不硬编码任何 API 密钥；新增密钥/账号一律走配置。
6. 新代码必须配测试；Java 17 兼容；Unity 侧不改变 MonoBehaviour 引用与运行时行为。

## 任务清单（按顺序，每完成一个模块跑一次验证）

### 任务 A：AI 问答升级为混合检索（最高优先级）
现状：SmartQAService.java 纯子串匹配；42 条知识硬编码；存在重复条目（"焰色反应""原电池""蒸馏"各 2 条）。
目标：
1. 知识库外置为 src/main/resources/knowledge/knowledge-base.json（结构：id、keywords、answer、formula、relatedTopics、safety），启动加载，新增 KnowledgeBaseLoader。
2. 引入本地向量检索：轻量中文嵌入（如 bge-small-zh-v1.5 的 ONNX 或等价方案）构建内存向量索引；问题先向量召回 Top5，再与关键词得分融合排序。知识量小，可接受暴力余弦检索。
3. 无向量模型文件时自动降级为纯关键词匹配，行为不劣于现状。
4. 合并去重重复条目；知识条目数以加载后统计为准，并写入 system/status。
5. 接口不变：/api/vr/qa 与 /api/vr/qa/offline 响应结构（answer/accurate/source/relatedTopics/formula/processingTimeMs）不变。
6. 可选增强：application.properties 支持配置"本地 LLM 通道"（Ollama 兼容 HTTP 接口）；存在时用 LLM 基于召回段落生成答案并标注 source="llm+rag"，不存在时用离线答案。必须一键开关。
验收：新增单元测试——同义表述命中、重复条目已合并、无向量模型时降级正常、响应结构兼容；mvn test 全过；smoke.ps1 问答断言仍过。

### 任务 B：危险规则配置化 + 双端单一判定源
现状：DangerMonitorService.java 规则硬编码；Unity 侧 ChemicalReaction.cs/PourableLiquid.cs 另有一套顺序判定（历史上出现过两端不一致 bug）。
目标：
1. 规则外置为 src/main/resources/rules/danger-rules.json（id、dangerType、description、level、aliases、keywords、negation 可选），启动加载；保留内存缓存。
2. 匹配增强：支持否定语义（如"不是水入酸"不触发）、短语变体、返回命中原因；保持 detectDanger/detectAllDangers/getAllDangerRules 签名兼容。
3. Unity 侧提供"规则副本一致性对账"：新增 scripts/check-rule-consistency.ps1，比较 Unity 内嵌规则与后端 JSON，输出差异清单。
4. 不改变等级与扣分语义。
验收：否定句/变体/别名单元测试 ≥10 例；对账脚本可运行；smoke.ps1 全过。

### 任务 C：教师端鉴权与数据安全
现状：TeacherApiController/VRApiController 全部 @CrossOrigin("*")、无鉴权；任何知道 IP 者可读所有学生成绩/日志。
目标：
1. 引入 Spring Security 或轻量 Filter+Token 方案（二选一，自选并说明理由）；教师端 API 增加登录（默认账号密码从配置读取），未登录返回 401；VR 端 API 保持内网可用并增加可选来源 token 校验。
2. CORS 收紧：教师端仅允许配置的 origin。
3. 非授权角色访问学生报告时对学号等敏感字段脱敏（如保留前 2 后 2）。
4. 提供演示模式开关 chemvr.demo-mode=true：关闭鉴权，保证现场演示不断链。
验收：新增集成测试——未登录 401、登录后可访问、脱敏生效；demo-mode 下 smoke.ps1 全过。

### 任务 D：代码重构（可控范围）
现状：TeacherApiController 628 行、VRApiController 573 行、SmartQAService 624 行；answer/answerOffline 重复；uploadOperationSimple 绕过校验；Unity 侧 AutoPourDemo.cs 1032 行、ComputerVisionRecognizer.cs 1024 行。
目标：
1. Controller 瘦身：抽 DTO 与 Bean Validation 校验类；扩展 GlobalExceptionHandler 统一错误响应。
2. 合并 answer/answerOffline 为单一检索管线（接口各自保留）。
3. uploadOperationSimple 与主流程共用校验。
4. Unity 侧仅做低风险拆分：将巨型类中的纯逻辑抽出到独立类（不改 MonoBehaviour 引用与行为），编译 0 错误。
验收：mvn test 全过；Unity 两个 csproj 编译 0 错误；smoke.ps1 全过。

### 任务 E：工程化基建
目标：
1. 初始化 git 仓库（根目录已有 .gitignore，按 Unity/Java 规范补全），按模块提交，commit message 用 feat/fix/refactor/test 前缀。
2. 新增 scripts/ci.ps1（或 GitHub Actions）：后端 test+package、Unity 两个 csproj 编译、smoke 冒烟，一键可跑。
3. 新增 scripts/setup-models.ps1：检测 chemvr-springboot/models/vosk-model-small-cn-0.22，缺失时给出下载指引或自动下载。
4. Unity 测试工程：为纯逻辑（ChemicalReaction、计分逻辑）建立 NUnit 测试（Assets/Tests），提供批处理运行方式。
验收：CI 脚本在新克隆环境可跑通；Unity NUnit 用例 ≥5。

## 质量门禁（完成前必须全部通过）
```powershell
cd chemvr-springboot; mvn -q test
cd chemvr-springboot; mvn -q -DskipTests package
powershell -ExecutionPolicy Bypass -File scripts\verify.ps1
powershell -ExecutionPolicy Bypass -File scripts\smoke.ps1
dotnet build Assembly-CSharp.csproj --no-restore
dotnet build Assembly-CSharp-Editor.csproj --no-restore
```
任意一条失败 = 任务未完成，先修复再继续，不得跳过或声称通过。

## 禁止事项
- 不得编造或篡改测试结果。
- 不得重写已有 API 路径/字段；不得改变扣分、评分、实验语义。
- 不得改动 Assets/Scenes 场景文件与已有 prefab（除非任务明确要求）。
- 教师端 index.html 只允许新增鉴权所需的最小改动（如登录框），demo-mode 下隐藏。

## 完成标准
1. 任务 A–E 全部完成且质量门禁全过。
2. 新增 docs/国奖代码工程改进说明.md：逐模块写清改了什么、为什么、怎么验证、答辩时怎么讲（每模块给一句给评委的话术）。
3. git 提交信息规范、可回溯。
````

---

## 五、附：评审维度差距（对应图表）

图表评分为基于仓库证据的专家评估（0–10 分制），非实测数据；维度取自大创/互联网+ 常见评审框架。最大短板为**教学价值实证（3→9）**，其次是**成果与知识产权（4→8.5）**与**可推广性（5→8.5）**；这两块的补齐依赖 P0 的真机验收、教学实验与成果申报，代码侧任务 A（真 AI 问答）直接支撑"创新性"与"技术难度"两维。

---

*本文件为新增分析文档，未改动项目任何现有文件。*
