# ChemVR Docker / WSL 部署

## 一次配置（WSL 原生 Docker）

Ubuntu WSL 已启用 systemd 时，直接在 WSL 内运行 Docker Engine，不依赖 Docker Desktop：

```bash
sudo systemctl enable --now docker
cp .env.docker.example .env.docker
```

`.env.docker` 中已使用现有 LLM 配置。RAG 默认在本地用 FastEmbed 的中文 `BAAI/bge-small-zh-v1.5` 生成向量，不要求额外的 Embedding API Key；首次导入时会下载模型并缓存到 `backend/models/fastembed/`。如需云端 Embedding，把 `EMBEDDING_PROVIDER` 设为 `api`，再填写兼容 OpenAI `/embeddings` 的地址、模型和 Key。

## 启动与访问

```bash
cd "/mnt/c/Users/臣臣/Desktop/My project (1)"
bash scripts/wsl-up.sh
```

- 教师端：`http://localhost:8080/`
- Java 健康检查：`http://localhost:8080/actuator/health`
- Python 健康检查：`http://localhost:8090/health`
- RAG 状态：`http://localhost:8090/api/rag/status`

容器使用 `restart: unless-stopped`。Ubuntu WSL 的 Docker Engine 已启用 systemd 开机启动；PowerShell 运行一次 `scripts\install-wsl-autostart.ps1` 会创建 Windows 登录任务，保持 Ubuntu WSL 运行并让容器自动恢复，不需要启动 Docker Desktop 或打开终端。

该脚本也会启用 WSL mirrored networking 与 `hostAddressLoopback=true`、只允许本地子网访问 TCP 8080，并关闭 Docker Desktop 登录自启。Quest 使用电脑 WLAN 的局域网 IP 加 `:8080` 访问；电脑本机使用 `http://localhost:8080/`。

## 导入知识库

项目的实验指导书和教师使用手册已放入 `deploy/knowledge/`。新增 Markdown、TXT 或 PDF 后运行：

```bash
bash scripts/rag-ingest.sh
```

本地 Embedding 模型首次加载需要网络；完成下载后模型缓存会保存在 `backend/models/fastembed/`。Embedding 或 Qdrant 不可用时，原有本地知识库仍可回答。RAG 状态可通过 `http://localhost:8090/api/rag/status` 查看。

## 常用运维

```bash
bash scripts/wsl-status.sh
bash scripts/wsl-down.sh
```

数据持久化目录：

- `chemvr-springboot/data/`：Java H2
- `backend/data/`：Python SQLite
- `chemvr-qdrant-data` Docker volume：Qdrant 向量数据（存放于 WSL Linux 文件系统）
- `backend/models/`：Vosk 语音模型和 FastEmbed 模型缓存
- `deploy/knowledge/`：待索引文档
