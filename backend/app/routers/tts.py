"""TTS 语音合成路由：/api/vr/tts/speak —— 中文女声，双引擎

优先 edge-tts（在线"晓晓"，音质好）；网络不可达时自动降级 pyttsx3
（Windows SAPI 离线中文女声 Huihui）。返回 audio/mpeg 或 audio/wav。
"""
import asyncio
import io
import os
import tempfile
import threading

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

    # 引擎 1：edge-tts（在线女声晓晓）
    if _EDGE:
        try:
            data = await _synth_edge(text)
            if data:
                return Response(content=data, media_type="audio/mpeg")
        except Exception:
            pass  # 降级到离线

    # 引擎 2：pyttsx3（Windows SAPI 离线女声 Huihui）
    if _SAPI:
        try:
            data = await _synth_sapi(text)
            if data:
                return Response(content=data, media_type="audio/wav")
        except Exception:
            pass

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
        tmp = os.path.join(tempfile.gettempdir(), "chemvr_tts_sapi.wav")
        engine.save_to_file(text, tmp)
        engine.runAndWait()
        with open(tmp, "rb") as f:
            return f.read()
    finally:
        engine.stop()
