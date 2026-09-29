"""AI 问答路由：POST /api/vr/qa 与看板查询 GET /api/vr/qa"""
from fastapi import APIRouter

from .. import database
from ..schemas import QARequest
from ..services import llm

router = APIRouter(prefix="/api/vr", tags=["qa"])

# 离线本地知识库（无大模型 Key 时兜底，关键词命中即答）
LOCAL_KB = {
    "浓硫酸": "浓硫酸无色油状液体，稀释时必须酸入水并不断搅拌，严禁水入酸；沾到皮肤立即用大量水冲洗再涂NaHCO3。",
    "盐酸": "盐酸是HCl水溶液，强酸性、易挥发，与金属反应放出氢气。",
    "氢氧化钠": "NaOH俗称烧碱，强碱强腐蚀、易潮解；沾到皮肤用大量水冲洗并涂稀硼酸。",
    "中和反应": "中和反应本质 H+ + OH- → H2O，可用酚酞或石蕊判断终点。",
    "过氧化氢": "双氧水在MnO2催化下分解：2H2O2 →(MnO2) 2H2O + O2↑。",
    "氯气": "氯气黄绿色有毒，须在通风橱中操作，尾气用NaOH溶液吸收。",
    "金属钠": "钠与水剧烈反应2Na+2H2O→2NaOH+H2↑，只取绿豆大小，余钠放回煤油。",
    "酚酞": "酚酞pH<8.2无色，8.2~10红色，浓碱中又变无色，滴1~2滴即可。",
}

FALLBACK = "抱歉，这个问题我暂时不确定。你可以问我浓硫酸稀释、中和反应、氯气、金属钠、过氧化氢等问题，或请老师帮忙。"


def _local_answer(question: str) -> str:
    for key, val in LOCAL_KB.items():
        if key in question:
            return val
    return ""


@router.post("/qa")
async def qa(req: QARequest):
    database.ensure_run(req.runId, req.studentId, req.experimentId)

    local = _local_answer(req.question)
    answer = await llm.answer(req.question, req.context) if llm.enabled() else None
    if not answer:
        answer = local or FALLBACK
    accurate = bool(answer and answer != FALLBACK)

    database.insert(
        "qa_records", run_id=req.runId, student_id=req.studentId,
        experiment_id=req.experimentId, question=req.question, answer=answer,
        accurate=1 if accurate else 0, related_topic="", recommend_link="")

    return {"answer": answer, "accurate": accurate,
            "recommendLink": "", "relatedTopic": ""}


@router.get("/qa")
async def list_qa(runId: str = "", studentId: str = ""):
    if runId:
        return database.fetchall(
            "SELECT * FROM qa_records WHERE run_id=? ORDER BY id", (runId,))
    if studentId:
        return database.fetchall(
            "SELECT * FROM qa_records WHERE student_id=? ORDER BY id DESC LIMIT 200",
            (studentId,))
    return database.fetchall("SELECT * FROM qa_records ORDER BY id DESC LIMIT 200")
