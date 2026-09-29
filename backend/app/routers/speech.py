"""语音识别路由：/api/vr/speech/recognize 与 /speech/stream/*"""
from fastapi import APIRouter, File, Form, UploadFile

from .. import database
from ..services import intent, llm
from ..services.asr_engine import asr

router = APIRouter(prefix="/api/vr/speech", tags=["speech"])


async def _build_final_payload(text: str, confidence: float, student_id: str,
                               experiment_id: str, run_id: str, context: str = "") -> dict:
    """识别完成后的统一封装：意图判断 + 问答 + 危险提示 + 落库。"""
    payload = {
        "status": "COMPLETED",
        "text": text,
        "confidence": round(confidence, 3),
        "language": "zh-CN",
        "commandType": "",
        "isQuestion": False,
        "isDanger": False,
        "dangerWarning": "",
        "dangerLevel": 0,
        "answer": "",
        "accurate": False,
        "engine": asr.status if asr.ready else "none",
    }
    if not text:
        return payload

    is_q = intent.is_question(text)
    is_d = intent.is_danger(text) and not is_q
    payload["isQuestion"] = is_q
    payload["isDanger"] = is_d

    if is_q:
        answer = await llm.answer(text, context)
        if answer:
            payload["answer"] = answer
            payload["accurate"] = True
        database.insert(
            "qa_records", run_id=run_id, student_id=student_id,
            experiment_id=experiment_id, question=text,
            answer=answer or "", accurate=1 if answer else 0,
            related_topic="", recommend_link="")

    if is_d:
        warning = intent.danger_message(text)
        payload["dangerWarning"] = warning
        payload["dangerLevel"] = 3
        database.insert(
            "danger_events", run_id=run_id, student_id=student_id,
            experiment_id=experiment_id, danger_type="voice", level=3,
            message=warning, choice="")

    return payload


# ---------------- 整句识别 ----------------
@router.post("/recognize")
async def recognize(audio: UploadFile = File(...),
                    sampleRate: int = Form(16000),
                    studentId: str = Form(""),
                    experimentId: str = Form(""),
                    runId: str = Form("")):
    audio_bytes = await audio.read()
    database.ensure_run(runId, studentId, experimentId)
    text, conf = asr.recognize_once(audio_bytes, sampleRate)
    result = await _build_final_payload(text, conf, studentId, experimentId, runId)
    result.pop("status", None)
    return result


# ---------------- 流式识别 ----------------
@router.post("/stream/start")
async def stream_start(body: dict):
    session_id = body.get("sessionId", "")
    sample_rate = int(body.get("sampleRate", 16000))
    student_id = body.get("studentId", "")
    experiment_id = body.get("experimentId", "")
    run_id = body.get("runId", "")
    database.ensure_run(run_id, student_id, experiment_id)

    if asr.stream_start(session_id, sample_rate):
        return {"status": "STARTED", "sessionId": session_id}
    return {"status": "UNAVAILABLE", "sessionId": session_id,
            "reason": asr.status}


@router.post("/stream/chunk")
async def stream_chunk(audio: UploadFile = File(...),
                       sessionId: str = Form(""),
                       studentId: str = Form(""),
                       experimentId: str = Form(""),
                       runId: str = Form("")):
    audio_bytes = await audio.read()
    text = asr.stream_chunk(sessionId, audio_bytes)
    return {"status": "PARTIAL", "text": text, "sessionId": sessionId}


@router.post("/stream/end")
async def stream_end(body: dict):
    session_id = body.get("sessionId", "")
    student_id = body.get("studentId", "")
    experiment_id = body.get("experimentId", "")
    run_id = body.get("runId", "")
    text, conf = asr.stream_end(session_id)
    return await _build_final_payload(text, conf, student_id, experiment_id, run_id)
