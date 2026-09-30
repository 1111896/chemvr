"""成绩、进度、学生、实验运行路由，以及看板所需的汇总查询。"""
from fastapi import APIRouter

from .. import database
from ..schemas import ProgressPayload, ScorePayload
from ..services import java_forward

router = APIRouter(prefix="/api/vr", tags=["scores"])


@router.post("/submitScore")
async def submit_score(req: ScorePayload):
    database.ensure_run(req.runId, req.studentId, req.experimentId)
    database.insert(
        "scores", run_id=req.runId, student_id=req.studentId,
        experiment_id=req.experimentId, score=req.score, max_score=req.maxScore)
    if req.runId:
        database.execute(
            "UPDATE experiment_runs SET final_score=?, status='finished', ended_at=? "
            "WHERE run_id=?", (req.score, database.now_str(), req.runId))
    java_forward.forward("/api/vr/submitScore", {
        "runId": req.runId, "studentId": req.studentId,
        "experimentId": req.experimentId, "score": req.score,
        "maxScore": req.maxScore,
    })
    return {"status": "OK", "score": req.score}


@router.post("/progress")
async def progress(req: ProgressPayload):
    database.ensure_run(req.runId, req.studentId, req.experimentId)
    database.insert(
        "progress_records", run_id=req.runId, student_id=req.studentId,
        experiment_id=req.experimentId, step_index=req.stepIndex,
        step_title=req.stepTitle, progress=req.progress)
    java_forward.forward("/api/vr/progress", {
        "runId": req.runId, "studentId": req.studentId,
        "experimentId": req.experimentId, "stepIndex": req.stepIndex,
        "stepTitle": req.stepTitle, "progress": req.progress,
    })
    return {"status": "OK"}


@router.get("/scores")
async def list_scores(studentId: str = "", runId: str = ""):
    if runId:
        return database.fetchall("SELECT * FROM scores WHERE run_id=? ORDER BY id",
                                 (runId,))
    if studentId:
        return database.fetchall(
            "SELECT * FROM scores WHERE student_id=? ORDER BY id DESC LIMIT 100",
            (studentId,))
    return database.fetchall("SELECT * FROM scores ORDER BY id DESC LIMIT 100")


@router.get("/progress")
async def list_progress(runId: str = ""):
    if runId:
        return database.fetchall(
            "SELECT * FROM progress_records WHERE run_id=? ORDER BY id", (runId,))
    return database.fetchall(
        "SELECT * FROM progress_records ORDER BY id DESC LIMIT 200")


@router.get("/students")
async def list_students():
    return database.fetchall(
        "SELECT s.*, "
        "(SELECT COUNT(*) FROM experiment_runs r WHERE r.student_id=s.student_id) AS runs, "
        "(SELECT MAX(final_score) FROM experiment_runs r WHERE r.student_id=s.student_id) AS best_score "
        "FROM students s ORDER BY s.created_at DESC")


@router.get("/runs")
async def list_runs(studentId: str = "", experimentId: str = ""):
    sql = "SELECT * FROM experiment_runs WHERE 1=1"
    params: list = []
    if studentId:
        sql += " AND student_id=?"
        params.append(studentId)
    if experimentId:
        sql += " AND experiment_id=?"
        params.append(experimentId)
    sql += " ORDER BY started_at DESC LIMIT 200"
    return database.fetchall(sql, tuple(params))


@router.get("/experiments")
async def list_experiments():
    return database.fetchall("SELECT * FROM experiments ORDER BY created_at DESC")
