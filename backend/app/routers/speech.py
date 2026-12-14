"""语音识别路由：/api/vr/speech/recognize 与 /speech/stream/*"""
from fastapi import APIRouter, File, Form, UploadFile

from .. import database
from ..services import intent, llm
from ..services.asr_engine import asr

router = APIRouter(prefix="/api/vr/speech", tags=["speech"])


@router.get("/status")
async def speech_status():
    """Return a non-blocking ASR readiness snapshot for VR startup checks."""
    return {
        "status": "READY" if asr.ready else "UNAVAILABLE",
        "engine": "vosk",
        "initialized": asr.ready,
        "modelPath": asr.model_path,
        "activeSessions": asr.active_session_count(),
        "message": "" if asr.ready else asr.status,
    }


async def _build_final_payload(text: str, confidence: float, student_id: str,
                               experiment_id: str, run_id: str, context: str = "",
                               defer_answer: bool = False) -> dict:
    """识别完成后的统一封装：意图判断 + 问答 + 危险提示 + 落库。"""
    payload = {
        "status": "COMPLETED",
        "text": text,
        "confidence": round(confidence, 3),
        "language": "zh-CN",
        "commandType": _command_type(text),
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

    if is_q and defer_answer:
        payload["answerDeferred"] = True
    elif is_q:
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


def _command_type(text: str) -> str:
    """Keep speech responses compatible with the Unity/Java command contract."""
    if not text:
        return "none"
    if any(word in text for word in ("确认", "是的", "确定", "同意", "执行")):
        return "confirm"
    if any(word in text for word in ("取消", "停止", "不要", "放弃", "拒绝")):
        return "cancel"
    if any(word in text for word in ("下一步", "继续实验", "下一个", "前进")):
        return "next_step"
    if any(word in text for word in ("上一步", "返回", "上一个", "后退")):
        return "previous_step"
    if any(word in text for word in ("重复", "再说一遍", "再讲一次")):
        return "repeat"
    if any(word in text for word in ("帮助", "帮忙", "怎么操作", "提示", "指引")):
        return "help"
    if any(word in text for word in ("重置", "重新开始", "重来", "重做")):
        return "restart"
    if any(word in text for word in ("暂停", "等一下", "停一下")):
        return "pause"
    if any(word in text for word in ("恢复", "开始")):
        return "resume"
    return "none"


# ---------------- 整句识别 ----------------
@router.post("/recognize")
async def recognize(audio: UploadFile = File(...),
                    sampleRate: int = Form(16000),
                    studentId: str = Form(""),
                    experimentId: str = Form(""),
                    runId: str = Form(""),
                    deferAnswer: bool = Form(False)):
    audio_bytes = await audio.read()
    database.ensure_run(runId, studentId, experimentId)
    if not asr.ready:
        return {
            "status": "UNAVAILABLE",
            "text": "",
            "confidence": 0.0,
            "language": "zh-CN",
            "commandType": "none",
            "isQuestion": False,
            "isDanger": False,
            "dangerWarning": "",
            "dangerLevel": 0,
            "answer": "",
            "engine": "none",
            "message": asr.status,
        }
    text, conf = asr.recognize_once(audio_bytes, sampleRate)
    result = await _build_final_payload(
        text, conf, studentId, experimentId, runId, defer_answer=deferAnswer)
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
        return {
            "status": "STARTED", "sessionId": session_id, "text": "",
            "confidence": 0.0, "commandType": "none", "isQuestion": False,
            "isDanger": False, "dangerLevel": 0, "answer": "",
        }
    return {
        "status": "UNAVAILABLE", "sessionId": session_id, "text": "",
        "confidence": 0.0, "commandType": "none", "isQuestion": False,
        "isDanger": False, "dangerLevel": 0, "answer": "",
        "message": asr.status,
    }


@router.post("/stream/chunk")
async def stream_chunk(audio: UploadFile = File(...),
                       sessionId: str = Form(""),
                       studentId: str = Form(""),
                       experimentId: str = Form(""),
                       runId: str = Form("")):
    audio_bytes = await audio.read()
    text = asr.stream_chunk(sessionId, audio_bytes)
    return {
        "status": "PARTIAL", "text": text, "sessionId": sessionId,
        "confidence": 0.0, "commandType": "none", "isQuestion": False,
        "isDanger": False, "dangerLevel": 0, "answer": "",
    }


@router.post("/stream/end")
async def stream_end(body: dict):
    session_id = body.get("sessionId", "")
    student_id = body.get("studentId", "")
    experiment_id = body.get("experimentId", "")
    run_id = body.get("runId", "")
    text, conf = asr.stream_end(session_id)
    return await _build_final_payload(
        text, conf, student_id, experiment_id, run_id,
        defer_answer=body.get("deferAnswer") is True)
