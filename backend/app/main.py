"""ChemVR 后端入口。

启动：uvicorn app.main:app --host 0.0.0.0 --port 8080（或用 start.bat）
- VR 客户端接口：/api/vr/*
- 教师看板：浏览器访问 http://localhost:8080/
"""
from contextlib import asynccontextmanager
from pathlib import Path

from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import RedirectResponse
from fastapi.staticfiles import StaticFiles

from . import database
from .routers import danger, operations, qa, scores, speech, system, tts, vision
from .services.asr_engine import asr
from .services import llm as llm_service


@asynccontextmanager
async def lifespan(app: FastAPI):
    database.init_db()
    asr.startup()
    yield


app = FastAPI(title="ChemVR Backend", version="1.0", lifespan=lifespan)

# Quest / Web 跨域访问全部放行
app.add_middleware(
    CORSMiddleware, allow_origins=["*"], allow_credentials=False,
    allow_methods=["*"], allow_headers=["*"])

for module in (speech, qa, operations, danger, scores, vision, tts, system):
    app.include_router(module.router)

WEB_DIR = Path(__file__).parent / "web"
app.mount("/web", StaticFiles(directory=str(WEB_DIR), html=True), name="web")


@app.get("/")
async def root():
    return RedirectResponse("/web/index.html")


@app.get("/health")
async def health():
    return {
        "status": "ok",
        "asr": asr.status,
        "asr_ready": asr.ready,
        "llm_enabled": llm_service.enabled(),
        "llm_model": config.LLM_MODEL if llm_service.enabled() else "",
        "llm_base_url": config.LLM_BASE_URL if llm_service.enabled() else "",
    }
