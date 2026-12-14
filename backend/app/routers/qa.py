"""AI 问答路由：POST /api/vr/qa 与看板查询 GET /api/vr/qa"""
import asyncio

from fastapi import APIRouter

from .. import database
from ..schemas import QARequest
from ..services import llm, rag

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
    "酸入水": "稀释浓硫酸必须酸入水、玻璃棒引流并不断搅拌；严禁把水倒入浓硫酸，会剧烈放热飞溅伤人。",
    "稀释": "稀释浓酸（浓硫酸）时把浓硫酸沿器壁缓慢倒入水中并搅拌，温度过高先暂停冷却；顺序反了会沸腾飞溅。",
    "酒精灯": "酒精灯用火柴点燃，用灯帽盖灭；严禁用点燃的酒精灯互点、严禁向燃着的灯添加酒精。",
    "加热": "加热液体时试管口不得朝向人，先预热再集中加热；试管夹夹在距管口约1/3处。",
    "过滤": "过滤操作一贴二低三靠：滤纸贴漏斗壁，液面低于滤纸边缘，漏斗颈紧靠烧杯壁。",
    "蒸发": "蒸发结晶用蒸发皿，边加热边搅拌防止局部过热；出现较多固体时停止加热用余热蒸干。",
    "闻气体": "闻气体必须扇闻（用手扇动少量气体），严禁把鼻子凑到瓶口直接闻。",
    "氢气": "氢气密度小于空气、可燃，点燃前必须先验纯；验纯时收集满试管靠近火焰，声音尖锐说明不纯。",
    "氧气": "氧气支持燃烧，用向上排空气法或排水法收集；检验用带火星的木条伸入瓶中复燃。",
    "二氧化碳": "CO2不支持燃烧、能使澄清石灰水变浑浊；用向上排空气法收集，验满用燃着木条放瓶口。",
    "碳酸钙": "CaCO3与盐酸反应：CaCO3+2HCl→CaCl2+H2O+CO2↑，用于实验室制取二氧化碳。",
    "氢氧化钙": "Ca(OH)2俗称熟石灰/消石灰，微溶，其溶液叫石灰水，用于检验CO2。",
    "量筒": "量筒只能量取液体不能加热不能作反应容器，读数时视线与凹液面最低处相平。",
    "托盘天平": "天平左物右码，药品不能直接放盘上需垫纸/用烧杯，称量后游码归零砝码放回盒。",
}

FALLBACK = "抱歉，这个问题我暂时不确定。你可以问我浓硫酸稀释、中和反应、氯气、金属钠、过氧化氢等问题，或请老师帮忙。"

EXPERIMENT_TOPICS = {
    "exp_acid_dilution": "浓硫酸稀释",
    "exp_neutralization": "酸碱中和 酚酞",
    "exp_precipitation": "沉淀反应",
    "exp_gas_generation": "二氧化碳",
    "exp_catalyst_decomposition": "过氧化氢催化分解",
    "exp_chlorine_preparation": "氯气风险识别",
    "exp_sodium_water": "金属钠与水",
    "exp_flame_test": "焰色反应",
}

def _local_answer(question: str) -> str:
    for key, val in LOCAL_KB.items():
        if key in question:
            return val
    return ""


@router.post("/qa")
async def qa(req: QARequest):
    database.ensure_run(req.runId, req.studentId, req.experimentId)

    local = _local_answer(req.question)
    topic = EXPERIMENT_TOPICS.get(req.experimentId, "")
    search_query = f"{topic} {req.question}".strip()
    retrieved = ""
    if llm.enabled():
        try:
            retrieved = await asyncio.wait_for(rag.retrieve(search_query), timeout=4)
        except asyncio.TimeoutError:
            retrieved = await asyncio.to_thread(rag.retrieve_local, search_query)
    prompt_context = "\n".join(part for part in (topic, req.context) if part)
    if retrieved:
        prompt_context = f"{prompt_context}\n\n知识库检索结果:\n{retrieved}".strip()
    answer = await llm.answer(req.question, prompt_context) if llm.enabled() else None
    used_retrieval = bool(answer and retrieved)
    engine = "llm" if answer else "knowledge-base"
    if not answer:
        answer = local or FALLBACK
        if answer == FALLBACK:
            engine = "fallback"
    accurate = bool(answer and answer != FALLBACK)

    database.insert(
        "qa_records", run_id=req.runId, student_id=req.studentId,
        experiment_id=req.experimentId, question=req.question, answer=answer,
        accurate=1 if accurate else 0, related_topic="", recommend_link="")

    return {"answer": answer, "accurate": accurate, "engine": engine, "usedRetrieval": used_retrieval,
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
