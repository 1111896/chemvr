"""系统状态路由：/api/vr/system/status（与 Java 后端对齐，供 Unity 状态页与验收表第 2 项使用）。"""
from fastapi import APIRouter

from .. import config
from ..services.asr_engine import asr
from ..services import llm
from ..services import rag
from .qa import LOCAL_KB

router = APIRouter(prefix="/api/vr", tags=["system"])


@router.get("/system/status")
async def system_status():
    """speech / vision / qa 三链路可用性 + 离线/联网标记。

    与 Java 后端的 VRApiController#getSystemStatus 字段对齐：
    speech、vision、qa、allOffline、networkRequired。
    qa.engine 在配置了大模型 Key 后为 "llm"，否则为 "offline-knowledge-base"。
    """
    llm_ok = llm.enabled()
    return {
        "speech": "ready" if asr.ready else ("unavailable" if asr.status == "error" else "starting"),
        "vision": "placeholder-available",  # 占位实现：接收正常、识别为安全结果
        "qa": {
            "engine": "rag-llm" if rag.enabled() and llm_ok else ("llm" if llm_ok else "offline-knowledge-base"),
            "knowledgeBaseSize": len(LOCAL_KB),
            "llmEnabled": llm_ok,
            "ragEnabled": rag.enabled(),
            "llmModel": config.LLM_MODEL if llm_ok else "",
        },
        "allOffline": not llm_ok,
        "networkRequired": False,
    }
