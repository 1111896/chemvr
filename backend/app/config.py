"""全局配置：所有参数都可通过 backend/.env 或环境变量覆盖。"""
import os
from pathlib import Path

from dotenv import load_dotenv

BASE_DIR = Path(__file__).resolve().parent.parent
load_dotenv(BASE_DIR / ".env")
# Keep personal provider credentials out of the tracked project defaults.
load_dotenv(BASE_DIR / ".env.local", override=True)


def _get(key: str, default: str = "") -> str:
    return os.environ.get(key, default)


# 服务监听（Python AI 服务固定 8090；Java 业务服务占 8080，避免端口冲突）
HOST = _get("CHEMVR_HOST", "0.0.0.0")
PORT = int(_get("CHEMVR_PORT", "8090"))

# Java 主业务服务地址：Python 处理完业务事件后，把结果回写 Java 统一落库
# （教师看板只从 Java 读）。留空则不回写（纯 AI 独立模式）。
JAVA_FORWARD_URL = _get("JAVA_FORWARD_URL", "http://localhost:8080").rstrip("/")

# CORS 允许来源（逗号分隔；VR 客户端非浏览器不受 CORS 约束，教师看板同源）
# 局域网演示时把教师电脑/平板访问来源加入 CHEMVR_CORS_ORIGINS
ALLOWED_ORIGINS = [o.strip() for o in _get(
    "CHEMVR_CORS_ORIGINS", "http://localhost:8080,http://127.0.0.1:8080").split(",") if o.strip()]

# 数据库
DB_PATH = str(BASE_DIR / "data" / "chemvr.db")

# Vosk 模型目录（解压后的模型文件夹放在 models/ 下）
MODELS_DIR = BASE_DIR / "models"


def _safe_model_root() -> Path:
    """Vosk 原生层在 Windows 无法打开含中文/空格/括号的路径。
    若工程路径含非 ASCII 或空格，改用纯英文根目录存放模型，保证可加载。"""
    path_str = str(BASE_DIR)
    need_safe = any(ord(ch) > 127 for ch in path_str) or " " in path_str or "(" in path_str
    if not need_safe:
        MODELS_DIR.mkdir(parents=True, exist_ok=True)
        return MODELS_DIR
    import tempfile
    for candidate in (Path(r"C:\voskmodels"),
                      Path(tempfile.gettempdir()) / "voskmodels"):
        try:
            candidate.mkdir(parents=True, exist_ok=True)
            probe = candidate / ".write_test"
            probe.write_text("ok")
            probe.unlink()
            print(f"[ASR] 工程路径含中文/空格，模型改用英文目录: {candidate}")
            return candidate
        except Exception:  # noqa: BLE001
            continue
    MODELS_DIR.mkdir(parents=True, exist_ok=True)
    return MODELS_DIR


SAFE_MODELS_DIR = _safe_model_root()
# 为空时自动在模型目录下寻找 vosk-model-* 目录
VOSK_MODEL_PATH = _get("VOSK_MODEL_PATH", "")
# 模型缺失时默认不自动下载，答辩环境保持启动确定性；需要时显式打开。
AUTO_DOWNLOAD_MODEL = _get("AUTO_DOWNLOAD_MODEL", "false").lower() == "true"
VOSK_SMALL_CN_URL = "https://alphacephei.com/vosk/models/vosk-model-small-cn-0.22.zip"

# ASR 引擎：vosk（离线，默认） | none（仅返回空，走客户端本地识别）
ASR_ENGINE = _get("ASR_ENGINE", "vosk")
ASR_SAMPLE_RATE = 16000

# ---- 大模型（OpenAI 兼容接口，DeepSeek / 通义千问 / 智谱GLM / 本地Ollama 均可）----
# DeepSeek:   LLM_BASE_URL=https://api.deepseek.com            LLM_MODEL=deepseek-chat
# 通义千问:    LLM_BASE_URL=https://dashscope.aliyuncs.com/compatible-mode/v1  LLM_MODEL=qwen-plus
# 智谱GLM:     LLM_BASE_URL=https://open.bigmodel.cn/api/paas/v4  LLM_MODEL=glm-4-flash
# 本地Ollama:  LLM_BASE_URL=http://localhost:11434/v1          LLM_MODEL=qwen2.5:7b  LLM_API_KEY=ollama
LLM_API_KEY = _get("LLM_API_KEY", "")
LLM_BASE_URL = _get("LLM_BASE_URL", "https://api.deepseek.com").rstrip("/")
LLM_MODEL = _get("LLM_MODEL", "deepseek-chat")
LLM_TIMEOUT = float(_get("LLM_TIMEOUT", "20"))
LLM_MAX_TOKENS = int(_get("LLM_MAX_TOKENS", "220"))
LLM_ENABLED = bool(LLM_API_KEY)

# ---- RAG / Qdrant ----
QDRANT_URL = _get("QDRANT_URL", "")
QDRANT_API_KEY = _get("QDRANT_API_KEY", "")
RAG_COLLECTION = _get("RAG_COLLECTION", "chemvr_knowledge")
RAG_TOP_K = int(_get("RAG_TOP_K", "5"))
EMBEDDING_MODEL = _get("EMBEDDING_MODEL", "text-embedding-3-small")
EMBEDDING_DIMENSION = int(_get("EMBEDDING_DIMENSION", "1536"))
EMBEDDING_BASE_URL = _get("EMBEDDING_BASE_URL", "https://api.openai.com/v1").rstrip("/")
EMBEDDING_API_KEY = _get("EMBEDDING_API_KEY", "")
EMBEDDING_PROVIDER = _get(
    "EMBEDDING_PROVIDER", "api" if EMBEDDING_API_KEY else "local"
).lower()
LOCAL_EMBEDDING_MODEL = _get("LOCAL_EMBEDDING_MODEL", "BAAI/bge-small-zh-v1.5")
LOCAL_EMBEDDING_DIMENSION = int(_get("LOCAL_EMBEDDING_DIMENSION", "512"))
LOCAL_EMBEDDING_CACHE_DIR = Path(_get(
    "LOCAL_EMBEDDING_CACHE_DIR", str(MODELS_DIR / "fastembed")))
EMBEDDING_CONFIGURED = (
    EMBEDDING_PROVIDER == "local"
    or (EMBEDDING_PROVIDER == "api" and bool(EMBEDDING_API_KEY))
)
RAG_ENABLED = bool(QDRANT_URL and LLM_API_KEY and EMBEDDING_CONFIGURED)
RAG_DOCUMENTS_DIR = Path(_get(
    "RAG_DOCUMENTS_DIR", str(BASE_DIR.parent / "deploy" / "mentor-knowledge")))

# 是否让大模型参与危险操作判定（否则只用本地规则引擎）
LLM_DANGER_JUDGE = _get("LLM_DANGER_JUDGE", "true").lower() == "true"
