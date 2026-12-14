"""中文语音合成。Windows 优先本地 SAPI，失败时尝试 edge-tts。"""
import asyncio
import io
import os
import tempfile

from fastapi import APIRouter
from fastapi.responses import Response

router = APIRouter(prefix="/api/vr/tts", tags=["tts"])

VOICE_ONLINE = "zh-CN-XiaoxiaoNeural"
VOICE_ONLINE_LABEL = "晓晓（在线女声）"
VOICE_OFFLINE = "Microsoft Huihui Desktop - Chinese (Simplified)"
VOICE_OFFLINE_LABEL = "Huihui（离线女声）"

try:
    import edge_tts
    _EDGE = True
except Exception:
    edge_tts = None
    _EDGE = False

try:
    import pyttsx3
    _SAPI = True
except Exception:
    pyttsx3 = None
    _SAPI = False


@router.get("/voice")
async def voice():
    return {
        "voice": VOICE_ONLINE,
        "label": VOICE_ONLINE_LABEL,
        "offlineVoice": VOICE_OFFLINE,
        "offlineLabel": VOICE_OFFLINE_LABEL,
        "edgeAvailable": _EDGE,
        "sapiAvailable": _SAPI,
    }


@router.post("/speak")
async def speak(body: dict):
    text = (body.get("text") or "").strip()
    if not text:
        return Response(status_code=400, content="empty text")
    text = text[:200]

    if _SAPI and os.name == "nt":
        try:
            data = await asyncio.wait_for(_synth_sapi(text), timeout=5)
            if data.startswith(b"RIFF") and len(data) > 44:
                return Response(content=data, media_type="audio/wav")
        except Exception:
            pass

    if _EDGE:
        try:
            data = await asyncio.wait_for(_synth_edge(text), timeout=8)
            if data:
                return Response(content=data, media_type="audio/mpeg")
        except Exception:
            pass  # 降级到离线

    return Response(status_code=502, content="tts unavailable")


async def _synth_edge(text: str) -> bytes:
    communicate = edge_tts.Communicate(text, VOICE_ONLINE, rate="+0%")
    buf = io.BytesIO()
    async for chunk in communicate.stream():
        if chunk["type"] == "audio":
            buf.write(chunk["data"])
    return buf.getvalue()


async def _synth_sapi(text: str) -> bytes:
    """pyttsx3 是同步 API，丢到线程里跑，输出 wav 字节。"""
    loop = asyncio.get_running_loop()
    return await loop.run_in_executor(None, _synth_sapi_sync, text)


def _synth_sapi_sync(text: str) -> bytes:
    engine = pyttsx3.init()
    try:
        engine.setProperty("rate", 180)
        for v in engine.getProperty("voices"):
            if VOICE_OFFLINE.lower() in v.name.lower():
                engine.setProperty("voice", v.id)
                break
        with tempfile.TemporaryDirectory(prefix="chemvr-tts-") as directory:
            tmp = os.path.join(directory, "voice.wav")
            engine.save_to_file(text, tmp)
            engine.runAndWait()
            with open(tmp, "rb") as f:
                return f.read()
    finally:
        engine.stop()
