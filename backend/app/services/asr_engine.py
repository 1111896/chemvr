"""离线中文语音识别（ASR）引擎，基于 Vosk。

- 整句识别：recognize_once()
- 流式识别：stream_start / stream_chunk / stream_end（每个 session 一个识别器）
- 模型目录：backend/models/vosk-model-...；缺失时可自动下载中文小模型
- vosk 未安装或模型未就绪时 ready=False，路由层据此降级，不影响其它接口
"""
import json
import struct
import threading
import zipfile
from pathlib import Path
from typing import Dict, Optional, Tuple
from urllib.request import urlretrieve

from .. import config


def _strip_wav_header(data: bytes) -> bytes:
    """若为 RIFF/WAV，定位 data 块并返回裸 PCM；否则原样返回。"""
    if len(data) >= 12 and data[:4] == b"RIFF" and data[8:12] == b"WAVE":
        pos = 12
        while pos + 8 <= len(data):
            chunk_id = data[pos:pos + 4]
            chunk_size = struct.unpack("<I", data[pos + 4:pos + 8])[0]
            if chunk_id == b"data":
                return data[pos + 8:pos + 8 + chunk_size]
            pos += 8 + chunk_size + (chunk_size & 1)
        return data[44:]
    return data


class ASREngine:
    def __init__(self) -> None:
        self.model = None
        self.ready = False
        self.status = "not_initialized"
        self.model_path = ""
        self._sessions: Dict[str, object] = {}
        self._lock = threading.Lock()

    # ---------- 初始化 ----------
    def startup(self) -> None:
        if config.ASR_ENGINE.lower() == "none":
            self.status = "disabled"
            return
        model_dir = self._find_model_dir()
        if model_dir:
            self._load_model(model_dir)
        elif config.AUTO_DOWNLOAD_MODEL:
            self.status = "downloading"
            threading.Thread(target=self._download_and_load, daemon=True).start()
        else:
            self.status = "model_missing"

    def _find_model_dir(self) -> Optional[Path]:
        if config.VOSK_MODEL_PATH and Path(config.VOSK_MODEL_PATH).exists():
            return Path(config.VOSK_MODEL_PATH)
        models = sorted(config.SAFE_MODELS_DIR.glob("vosk-model*"))
        dirs = [m for m in models if m.is_dir() and (m / "am").exists()]
        return dirs[0] if dirs else None

    def _load_model(self, model_dir: Path) -> None:
        try:
            from vosk import Model, SetLogLevel
            SetLogLevel(-1)
            self.model = Model(str(model_dir))
            self.model_path = str(model_dir)
            self.ready = True
            self.status = "ready"
            print(f"[ASR] Vosk 模型已加载: {model_dir.name}")
        except Exception as exc:  # noqa: BLE001
            self.ready = False
            self.status = f"load_failed: {exc}"
            print(f"[ASR] Vosk 模型加载失败: {exc}")

    def _download_and_load(self) -> None:
        try:
            config.SAFE_MODELS_DIR.mkdir(parents=True, exist_ok=True)
            zip_path = config.SAFE_MODELS_DIR / "vosk-small-cn.zip"
            print("[ASR] 开始下载中文小模型（约42MB）...")
            urlretrieve(config.VOSK_SMALL_CN_URL, zip_path)
            with zipfile.ZipFile(zip_path) as zf:
                zf.extractall(config.SAFE_MODELS_DIR)
            zip_path.unlink(missing_ok=True)
            model_dir = self._find_model_dir()
            if model_dir:
                self._load_model(model_dir)
        except Exception as exc:  # noqa: BLE001
            self.status = f"download_failed: {exc}"
            print(f"[ASR] 模型下载失败: {exc}")

    def _new_recognizer(self, sample_rate: int):
        from vosk import KaldiRecognizer
        return KaldiRecognizer(self.model, sample_rate)

    # ---------- 整句 ----------
    def recognize_once(self, audio: bytes, sample_rate: int) -> Tuple[str, float]:
        if not self.ready:
            return "", 0.0
        pcm = _strip_wav_header(audio)
        with self._lock:
            rec = self._new_recognizer(sample_rate)
            rec.AcceptWaveform(pcm)
            result = json.loads(rec.FinalResult())
        text = result.get("text", "").replace(" ", "")
        conf = float(result.get("conf", 0.9 if text else 0.0))
        return text, conf

    # ---------- 流式 ----------
    def stream_start(self, session_id: str, sample_rate: int) -> bool:
        if not self.ready or not session_id:
            return False
        with self._lock:
            self._sessions[session_id] = self._new_recognizer(sample_rate)
        return True

    def stream_chunk(self, session_id: str, audio: bytes) -> str:
        with self._lock:
            rec = self._sessions.get(session_id)
            if rec is None:
                return ""
            pcm = _strip_wav_header(audio)
            if rec.AcceptWaveform(pcm):
                result = json.loads(rec.Result())
                return result.get("text", "").replace(" ", "")
            partial = json.loads(rec.PartialResult())
            return partial.get("partial", "").replace(" ", "")

    def stream_end(self, session_id: str) -> Tuple[str, float]:
        with self._lock:
            rec = self._sessions.pop(session_id, None)
            if rec is None:
                return "", 0.0
            result = json.loads(rec.FinalResult())
        text = result.get("text", "").replace(" ", "")
        conf = float(result.get("conf", 0.9 if text else 0.0))
        return text, conf

    def stream_cancel(self, session_id: str) -> None:
        with self._lock:
            self._sessions.pop(session_id, None)

    def active_session_count(self) -> int:
        with self._lock:
            return len(self._sessions)


asr = ASREngine()
