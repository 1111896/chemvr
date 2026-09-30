"""危险拦截与上报路由：/api/vr/danger/intercept、/danger/report 与看板查询。"""
from fastapi import APIRouter

from .. import database
from ..services import java_forward

router = APIRouter(prefix="/api/vr/danger", tags=["danger"])


@router.post("/intercept")
async def intercept(body: dict):
    """AI 边界拦截时刻：记录一条待决策危险事件。"""
    run_id = body.get("runId", "")
    student_id = body.get("studentId", "")
    experiment_id = body.get("experimentId", "")
    database.ensure_run(run_id, student_id, experiment_id)
    level = int(body.get("dangerLevel", body.get("level", 2)) or 2)
    message = body.get("message", "")
    danger_type = body.get("dangerType", "chemical_reaction")

    database.insert(
        "danger_events", run_id=run_id, student_id=student_id,
        experiment_id=experiment_id, danger_type=danger_type, level=level,
        message=message, choice="")
    java_forward.forward("/api/vr/danger/intercept", dict(body))
    return {"status": "INTERCEPTED", "feedback": message,
            "requiresConfirmation": True, "dangerLevel": level}


@router.post("/report")
async def report(body: dict):
    """学生对危险事件做出选择后的上报。"""
    run_id = body.get("runId", "")
    student_id = body.get("studentId", "")
    experiment_id = body.get("experimentId", "")
    database.ensure_run(run_id, student_id, experiment_id)
    level = int(body.get("dangerLevel", body.get("level", 2)) or 2)
    proceeded = bool(body.get("studentProceeded", False))
    message = body.get("message", "")
    danger_type = body.get("dangerType", "chemical_reaction")

    database.insert(
        "danger_events", run_id=run_id, student_id=student_id,
        experiment_id=experiment_id, danger_type=danger_type, level=level,
        message=message, choice="proceed" if proceeded else "cancel")
    java_forward.forward("/api/vr/danger/report", dict(body))
    return {"status": "OK"}


@router.get("/list")
async def list_danger(runId: str = "", studentId: str = ""):
    if runId:
        return database.fetchall(
            "SELECT * FROM danger_events WHERE run_id=? ORDER BY id", (runId,))
    if studentId:
        return database.fetchall(
            "SELECT * FROM danger_events WHERE student_id=? ORDER BY id DESC LIMIT 200",
            (studentId,))
    return database.fetchall("SELECT * FROM danger_events ORDER BY id DESC LIMIT 200")
