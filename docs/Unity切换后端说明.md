# Unity 切换后端说明（Java Spring Boot ↔ Python FastAPI + LLM）

> 两种后端实现的是同一套 `/api/vr/*` 接口（字段与 Unity JsonUtility 小驼峰对齐），
> Unity 端只通过 `AppConfig.asset` 的 `serverUrl` 决定连哪个，**切换不需要改任何 C# 代码**。

## 1. 两种后端对比（答辩叙事有用）

| 维度 | Java 后端（chemvr-springboot，默认） | Python 后端（backend/，LLM 增强） |
|---|---|---|
| 技术栈 | Spring Boot 3.2 + H2/JPA + OpenCV + Vosk | FastAPI + SQLite + Vosk + OpenAI 兼容 LLM |
| AI 问答 | 离线知识库（42 条，子串匹配） | **LLM 优先**（DeepSeek/通义/智谱/Ollama），失败兜底本地知识库 |
| 危险判定 | 本地规则引擎（contains 匹配） | 本地规则引擎 + **LLM 补充判定**（超时 4s 忽略） |
| 语音 | Vosk 离线中文 | Vosk 离线中文（同） |
| 视觉 | OpenCV 占位 | 占位（`placeholder-opencv`） |
| 教师端 | 功能完整（看板/大屏/导出/SSE） | 简洁看板（/web） |
| 启动 | `java -jar` / scripts | `start.bat` / uvicorn |
| 适合 | 稳定、离线演示、教师看板 | 展示"真 AI"能力、教学问答增强 |

## 2. 切换步骤

Unity 切换配置：`Assets/Resources/AppConfig.asset` → `serverUrl` 字段。

| 场景 | serverUrl 填什么 | 备注 |
|---|---|---|
| Unity 编辑器 + Java 后端（默认） | `http://localhost:8080` | 现有配置 |
| Unity 编辑器 + Python 后端 | `http://localhost:8090` | Python 用 8090 与 Java 并存，避免关停 |
| Quest 真机 + 任一后端 | `http://<电脑局域网IP>:8080` 或 `:8090` | 需同一局域网 + 防火墙放行 |

> 推荐**双端口并存**方案（答辩时可现场演示切换）：
> - Java 后端：`scripts/run-backend.ps1`（8080）
> - Python 后端：`backend/.env` 设 `CHEMVR_PORT=8090` 后 `start.bat`（8090）
> 注意：8081 是本机其他服务（如 Nexus）的常用端口，**不要**把 Python 配到 8081。

## 3. Python 后端启动与 LLM 配置

1. 复制 `backend/.env.example` 为 `backend/.env`。
2. 填入一家大模型（三选一）：
   - DeepSeek：`LLM_API_KEY=sk-...`、`LLM_BASE_URL=https://api.deepseek.com`、`LLM_MODEL=deepseek-chat`
   - 通义千问：`LLM_BASE_URL=https://dashscope.aliyuncs.com/compatible-mode/v1`、`LLM_MODEL=qwen-plus`
   - 本地 Ollama：`LLM_API_KEY=ollama`、`LLM_BASE_URL=http://localhost:11434/v1`、`LLM_MODEL=qwen2.5:7b`
3. 启动：`backend\start.bat`（或 `.venv\Scripts\python.exe -m uvicorn app.main:app --host 0.0.0.0 --port 8090`）。
4. 验证：
   - `GET /health` → `llm_enabled: true`
   - `GET /api/vr/system/status` → `qa.engine: "llm"`、`allOffline: false`
   - `.venv\Scripts\python.exe tests\llm_check.py` → PASS（真实问答 + 危险判定）

## 4. 接口对齐说明（已核对）

| 接口 | Java | Python | 对齐 |
|---|---|---|---|
| POST /api/vr/qa | answer/accurate/recommendLink/relatedTopic | 同字段 | ✅ |
| POST /api/vr/uploadOperation | status/feedback/dangerLevel/dangerType/scoreChange/requiresConfirmation/logId | 同字段 | ✅ |
| POST /api/vr/danger/intercept | status=INTERCEPTED/feedback/requiresConfirmation/dangerLevel | 同字段 | ✅ |
| POST /api/vr/danger/report | status=OK | 同 | ✅ |
| POST /api/vr/speech/recognize | text/confidence/isQuestion/answer/... | 同字段 | ✅ |
| POST /api/vr/vision/frame | status=OK/processingTimeMs/engine | 同字段 | ✅ |
| GET /api/vr/system/status | speech/vision/qa/allOffline/networkRequired | 同字段（Python 已补齐） | ✅ |
| POST /api/vr/submitScore /progress | 落库 + 状态 | 同 | ✅ |

> 差异点：Java 的 qa.engine 恒为 `offline-knowledge-base`；Python 配置 LLM 后为 `llm`。
> Unity 端（AppConfig 状态页 / 验收表第 2 项）只读取 `speech`、`vision`、`qa` 可用性，两种后端都满足。

## 5. 风险与建议

- **Python vision 是占位**：倾斜告警等视觉链路在 Python 端不产生真实识别结果（Java 端同样为占位）。
  答辩演示视觉能力时用 Java 端或 Unity 本地规则；Python 端主打 LLM 问答与语音。
- **LLM 依赖网络**：现场无网时 `LLM_ENABLED=false`（不配 Key），自动回退本地知识库，行为与 Java 端一致。
- **数据不互通**：两种后端各自落库（H2 内存 / SQLite），切换后端 = 切换数据源，演示时注意从零开始或各备演示数据。
