# Unity 切换后端说明（Java Spring Boot ↔ Python FastAPI + LLM）

> Unity 的业务/数据库 API 使用 Spring Boot `8080/api/v1/vr/*`；Python FastAPI `8090` 提供辅助 AI/TTS，并把需进入教师看板的数据回写 Java。Unity 不直接连接数据库。

## 1. 服务职责

| 维度 | Java 业务后端（chemvr-springboot，8080） | Python AI 辅助服务（backend/，8090） |
|---|---|---|
| 技术栈 | Spring Boot 3.2 + H2/JPA + OpenCV + Vosk | FastAPI + SQLite + Vosk + OpenAI 兼容 LLM |
| AI 问答 | 离线知识库（42 条，子串匹配） | **LLM 优先**（DeepSeek/通义/智谱/Ollama），失败兜底本地知识库 |
| 危险判定 | 本地规则引擎（contains 匹配） | 本地规则引擎 + **LLM 补充判定**（超时 4s 忽略） |
| 语音 | Vosk 离线中文 | Vosk 离线中文（同） |
| 视觉 | OpenCV 占位 | 占位（`placeholder-opencv`） |
| 数据库 | H2 文件库，教师看板唯一数据源 | SQLite 辅助日志库，并将业务结果回写 Java |
| 教师端 | 功能完整（看板/大屏/导出/SSE），读 Java 数据库 | 简洁 Python 看板，仅用于 AI 服务观测 |
| 启动 | `java -jar` / scripts | `start.bat` / uvicorn |
| 用途 | Unity 操作、进度、危险事件、成绩的主 API 与持久化 | 可选 LLM 增强及 TTS；不替代 Unity 的数据库 API |

## 2. 切换步骤

Unity 主业务 API 固定连接 Java：编辑 `Assets/Resources/AppConfig.asset` 的 `serverUrl` 与 `androidServerUrl`。Python 只作为 AI/TTS 辅助服务使用 `aiServerUrl` 与 `androidAiServerUrl`。

| 配置字段 | PC / Unity 编辑器 | Quest / PICO 真机 |
|---|---|---|
| `serverUrl` / `androidServerUrl` | `http://localhost:8080` | `http://<电脑局域网IP>:8080` |
| `aiServerUrl` / `androidAiServerUrl` | `http://localhost:8090` | `http://<电脑局域网IP>:8090` |
| Java API 前缀 | `/api/v1/vr` | `/api/v1/vr` |

> 推荐**双端口并存**方案（Java 为业务/数据库主服务，Python 为 AI/TTS 辅助服务）：
> - Java 后端：`scripts/run-backend.ps1`（8080）
> - Python 后端：`backend/.env` 设 `CHEMVR_PORT=8090` 后 `start.bat`（8090）
> `serverUrl` 始终指向 Java 8080；不要把 Unity 主 API 改为 Python 8090。Quest 不能用 `localhost`，必须填运行服务电脑的 WLAN 地址。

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

## 4. 接口路由

| 能力 | Java Unity 主 API | Python 辅助 API |
|---|---|---|---|
| 操作/进度/成绩/危险事件 | `/api/v1/vr/*`，写入 H2 并被教师端读取 | Python 可记录副本并转发 Java | Unity 直接使用 Java |
| 问答 | `/api/v1/vr/qa`，Java 本地知识库或内部调用 Python LLM | `/api/vr/qa` | Unity 使用 Java |
| 语音识别 | `/api/v1/vr/speech/*`，Java Vosk | `/api/vr/speech/*` | Unity 使用 Java |
| 视觉 | `/api/v1/vr/vision/*` | `/api/vr/vision/*` | Unity 使用 Java |
| 服务状态 | `/api/v1/vr/system/status` | `/api/vr/system/status` 与 `/health` | Unity 探测 Java |
| TTS | 无 | `/api/vr/tts/speak` | Unity 可选调用 Python |

> 注意：Spring Boot 自动加 `/api/v1`，Python FastAPI 仍为 `/api/vr`，路由前缀不能混用。Java 内部可调用 Python LLM，Unity 业务请求仍保持走 Java。

## 5. 风险与建议

- **Python vision 是占位**：倾斜告警等视觉链路在 Python 端不产生真实识别结果（Java 端同样为占位）。
  答辩演示视觉能力时用 Java 端或 Unity 本地规则；Python 端主打 LLM 问答与语音。
- **LLM 依赖网络**：现场无网时 `LLM_ENABLED=false`（不配 Key），自动回退本地知识库，行为与 Java 端一致。
- **数据落点**：教师看板从 H2 文件库读取，路径为 `chemvr-springboot/data/chemvr.mv.db`。Python SQLite 是辅助服务日志，不是 Unity 主数据源。
