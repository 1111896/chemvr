"""计算机视觉路由：/api/vr/vision/frame、/analyze、/upload 与看板查询。

当前为占位实现：图片/帧正常接收、保存、落库，返回“未发现危险”的安全结构，
客户端不会报错。后续可在 analyze_frame() 中接入 OpenCV / YOLO 做真实识别。
"""
import base64
import binascii
import time
from pathlib import Path

from fastapi import APIRouter, Request

from .. import database

router = APIRouter(prefix="/api/vr/vision", tags=["vision"])
FRAMES_DIR = Path(database.config.DB_PATH).parent / "frames"


def _save_image(raw: bytes, run_id: str) -> str:
    FRAMES_DIR.mkdir(parents=True, exist_ok=True)
    name = f"{run_id or 'frame'}_{int(time.time() * 1000)}.jpg"
    path = FRAMES_DIR / name
    path.write_bytes(raw)
    return name


def analyze_frame(_raw: bytes) -> dict:
    """占位识别：返回安全结果。接入 OpenCV/YOLO 时在此实现真实检测。"""
    return {
        "detectedObjects": [],
        "dangerAlerts": [],
        "objectCount": 0,
        "dangerCount": 0,
    }


async def _parse_body(request: Request) -> tuple:
    ctype = request.headers.get("content-type", "")
    if "application/json" in ctype:
        body = await request.json()
        b64 = body.get("frameData", body.get("image", ""))
        # 去掉可能的 data:image/...;base64, 前缀
        if "," in b64 and b64.startswith("data:"):
            b64 = b64.split(",", 1)[1]
        try:
            raw = base64.b64decode(b64) if b64 else b""
        except (binascii.Error, ValueError):
            raw = b""
        return raw, body
    form = await request.form()
    upload = form.get("image") or form.get("frame") or form.get("file")
    raw = await upload.read() if upload is not None and hasattr(upload, "read") else b""
    meta = {k: str(v) for k, v in form.items() if isinstance(v, str)}
    return raw, meta


@router.post("/frame")
async def frame(request: Request):
    started = time.time()
    raw, body = await _parse_body(request)
    run_id = str(body.get("runId", ""))
    student_id = str(body.get("studentId", ""))
    experiment_id = str(body.get("experimentId", ""))
    database.ensure_run(run_id, student_id, experiment_id)
    filename = _save_image(raw, run_id) if raw else ""
    result = analyze_frame(raw)
    database.insert("vision_frames", run_id=run_id, student_id=student_id,
                    experiment_id=experiment_id, filename=filename,
                    result="safe")
    return {
        "status": "OK",
        "analysis": {"detectedReaction": "", "alert": ""},
        "processingTimeMs": int((time.time() - started) * 1000),
        "engine": "placeholder-opencv",
    }


@router.post("/analyze")
async def analyze(request: Request):
    started = time.time()
    raw, body = await _parse_body(request)
    run_id = str(body.get("runId", ""))
    result = analyze_frame(raw)
    return {
        "status": "OK", **result,
        "processingTimeMs": int((time.time() - started) * 1000),
        "engine": "placeholder-opencv",
    }


@router.post("/upload")
async def upload(request: Request):
    raw, body = await _parse_body(request)
    run_id = str(body.get("runId", ""))
    student_id = str(body.get("studentId", ""))
    experiment_id = str(body.get("experimentId", ""))
    filename = _save_image(raw, run_id) if raw else ""
    database.insert("vision_frames", run_id=run_id, student_id=student_id,
                    experiment_id=experiment_id, filename=filename, result="uploaded")
    return {"status": "OK", "filename": filename}


@router.get("/list")
async def list_vision(runId: str = ""):
    if runId:
        return database.fetchall("SELECT * FROM vision_frames WHERE run_id=? ORDER BY id",
                                 (runId,))
    return database.fetchall("SELECT * FROM vision_frames ORDER BY id DESC LIMIT 200")
