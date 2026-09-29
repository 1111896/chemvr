"""请求体模型。字段名与 Unity 端 JsonUtility 序列化结果保持一致（小驼峰）。"""
from typing import Optional

from pydantic import BaseModel


class QARequest(BaseModel):
    studentId: str = ""
    experimentId: str = ""
    runId: str = ""
    question: str = ""
    context: str = ""


class OperationPayload(BaseModel):
    studentId: str = ""
    experimentId: str = ""
    runId: str = ""
    operation: str = ""
    operationType: str = ""
    liquidA: str = ""
    liquidB: str = ""
    temperature: float = 0.0
    volume: float = 0.0


class StreamStartPayload(BaseModel):
    sessionId: str = ""
    sampleRate: int = 16000
    studentId: str = ""
    experimentId: str = ""
    runId: str = ""


class StreamEndPayload(BaseModel):
    sessionId: str = ""
    studentId: str = ""
    experimentId: str = ""
    runId: str = ""


class ScorePayload(BaseModel):
    studentId: str = ""
    experimentId: str = ""
    runId: str = ""
    score: float = 0.0
    maxScore: float = 100.0


class ProgressPayload(BaseModel):
    studentId: str = ""
    experimentId: str = ""
    runId: str = ""
    stepIndex: int = 0
    stepTitle: str = ""
    progress: float = 0.0


class DangerInterceptPayload(BaseModel):
    studentId: str = ""
    experimentId: str = ""
    runId: str = ""
    operation: str = ""
    liquidA: str = ""
    liquidB: str = ""
    dangerType: str = ""
    level: int = 0
    message: str = ""


class VisionAnalyzePayload(BaseModel):
    studentId: str = ""
    experimentId: str = ""
    runId: str = ""
    frameId: Optional[str] = ""
    prompt: str = ""
