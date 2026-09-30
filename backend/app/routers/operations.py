"""操作上报路由：POST /api/vr/uploadOperation（含安全判定）与看板查询。"""
import asyncio

from fastapi import APIRouter

from .. import config, database
from ..schemas import OperationPayload
from ..services import danger_rules, llm, java_forward

router = APIRouter(prefix="/api/vr", tags=["operations"])

# 危险等级 -> 扣分
_LEVEL_PENALTY = {2: -5, 3: -10, 4: -15}


@router.post("/uploadOperation")
async def upload_operation(req: OperationPayload):
    database.ensure_run(req.runId, req.studentId, req.experimentId)

    # 第一道：本地规则引擎（离线、即时）
    verdict = danger_rules.evaluate(
        req.operation, req.liquidA, req.liquidB, req.temperature, req.volume)

    # 第二道：规则未命中且开启大模型判定时，由大模型补充判断（限时，超时忽略）
    if (not verdict.danger) and llm.enabled() and config.LLM_DANGER_JUDGE:
        try:
            llm_result = await asyncio.wait_for(
                llm.judge_danger(req.operation, req.liquidA, req.liquidB,
                                 req.temperature, req.volume), timeout=4.0)
            if llm_result and llm_result.get("danger"):
                verdict = danger_rules.DangerVerdict(
                    True, max(2, min(4, llm_result.get("level", 2))),
                    llm_result.get("danger_type", "chemical_reaction"),
                    llm_result.get("feedback", "检测到危险操作，请停止并核对规范。"))
        except asyncio.TimeoutError:
            pass
        except Exception:  # noqa: BLE001
            pass

    log_id = database.insert(
        "operation_logs", run_id=req.runId, student_id=req.studentId,
        experiment_id=req.experimentId, operation=req.operation,
        operation_type=req.operationType, liquid_a=req.liquidA,
        liquid_b=req.liquidB, temperature=req.temperature, volume=req.volume,
        is_danger=1 if verdict.danger else 0, danger_level=verdict.level,
        feedback=verdict.feedback)

    # 回写 Java 主库（驼峰体透传 + Python 判定结果），教师看板统一可见
    java_forward.forward("/api/vr/uploadOperation", {
        "runId": req.runId, "studentId": req.studentId,
        "experimentId": req.experimentId, "operation": req.operation,
        "operationType": req.operationType, "liquidA": req.liquidA,
        "liquidB": req.liquidB, "temperature": req.temperature,
        "volume": req.volume, "dangerLevel": verdict.level,
        "dangerType": verdict.danger_type, "feedback": verdict.feedback,
        "isDanger": verdict.danger,
    })

    if verdict.danger:
        database.insert(
            "danger_events", run_id=req.runId, student_id=req.studentId,
            experiment_id=req.experimentId, danger_type=verdict.danger_type,
            level=verdict.level, message=verdict.feedback, choice="")
        return {
            "status": "DANGER",
            "feedback": verdict.feedback,
            "dangerLevel": verdict.level,
            "dangerType": verdict.danger_type,
            "scoreChange": _LEVEL_PENALTY.get(verdict.level, -5),
            "requiresConfirmation": verdict.level >= 3,
            "logId": log_id,
        }

    return {"status": "OK", "feedback": verdict.feedback, "dangerLevel": 0,
            "dangerType": "none", "scoreChange": 0,
            "requiresConfirmation": False, "logId": log_id}


@router.get("/operations")
async def list_operations(runId: str = "", studentId: str = ""):
    if runId:
        return database.fetchall(
            "SELECT * FROM operation_logs WHERE run_id=? ORDER BY id", (runId,))
    if studentId:
        return database.fetchall(
            "SELECT * FROM operation_logs WHERE student_id=? ORDER BY id DESC LIMIT 300",
            (studentId,))
    return database.fetchall("SELECT * FROM operation_logs ORDER BY id DESC LIMIT 300")
